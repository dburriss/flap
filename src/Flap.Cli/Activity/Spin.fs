/// `flap spin [--title TEXT] [--spinner NAME] [--show-output] -- CMD ARGS...`: runs a program under a spinner drawn
/// on stderr, and exits with its exit code.
///
/// - stdout is the program's. When stdout is not a terminal (`x=$(flap spin -- cmd)`, `> file`) the program writes
///   to it directly, byte for byte; when it is the terminal the spinner is on, `flap` reads it and writes it above
///   the spinner line, so the two never garble each other.
/// - stderr: with a spinner, the program's stderr is held and written once the spinner is cleared (as gum does), or
///   with `--show-output` written above the spinner as it comes. With no spinner it is the program's directly.
/// - No spinner, and nothing from `flap` on stderr, when stderr is not a terminal that can redraw a line (`TERM=dumb`
///   counts as none), under CI, or with `--non-interactive`: the program then runs as if `flap` were not there.
/// - No program by that name: `error:` and exit 127; one that cannot be started: 126 (the shell's codes).
/// - SIGINT, SIGTERM and SIGHUP are passed on to the program (see `Ports.Spawn`); `flap` ends when it does, with
///   the spinner cleared and the cursor shown, and exits with its code, or 128 plus the signal's number when the
///   program ended cleanly (130 for Ctrl+C).
module Flap.Cli.Activity.Spin

open System
open Flap
open Flap.Console
open Flap.Cli

let private clearLine = "\r\u001b[2K"
let private hideCursor = "\u001b[?25l"
let private showCursor = "\u001b[?25h"

/// The shell's exit code for a command that was not found.
let notFound = 127

/// The shell's exit code for a command that was found but could not be run.
let cannotRun = 126

let private title : Arg =
    Arg.create "title"
    |> Arg.long "title"
    |> Arg.valueName "TEXT"
    |> Arg.help "The text beside the spinner (default: the command line)"

let private spinnerName : Arg =
    Arg.create "spinner"
    |> Arg.long "spinner"
    |> Arg.valueName "NAME"
    |> Arg.possibleValues (Spinner.all |> List.map fst)
    |> Arg.defaultValue "dots"
    |> Arg.help "The spinner's frames (ASCII ones with --ascii)"

let private showOutput : Arg =
    Arg.create "show-output"
    |> Arg.long "show-output"
    |> Arg.flag
    |> Arg.help "Show the command's stderr above the spinner as it comes, instead of after it ends"

let private commandLine : Arg =
    Arg.create "command"
    |> Arg.positional 1
    |> Arg.valueName "COMMAND"
    |> Arg.required
    |> Arg.trailingVarArg
    |> Arg.help "The command and its arguments; put -- before it when it has flags of its own"

/// A spinner on `err`, redrawn by `ticker`, with a way to write the program's output above it. Every write and
/// frame takes one lock, so the spinner line is always cleared before output and drawn again after a whole line
/// (not after a partial one: it would land in the middle of it).
type private Spinning(err: Terminal, ticker: Driver.Ticker, spinner: Spinner, title: string) =
    let sync = obj ()
    let mutable state = Spinner.start (Spinner.forGlyphs err.Glyphs spinner)
    let mutable started = false
    let mutable finished = false
    let mutable drawn = false
    let mutable midLine = false
    let mutable timer: IDisposable = null

    let draw () =
        if started && not finished && not midLine then
            let next, frame = Spinner.tick state
            state <- next
            let room = err.Width() - 1 - Width.display frame - 1
            let text = if room > 0 then Width.truncateWith (Symbols.glyph err.Glyphs Symbol.Ellipsis) room title else ""
            err.Write(clearLine + Style.renderAt err.ColourLevel err.Theme.Accent frame + " " + text)
            drawn <- true

    /// Hide the cursor, draw the first frame and start the ticker.
    member _.Start() =
        lock sync (fun () ->
            started <- true
            err.Write hideCursor
            draw ())

        timer <- ticker (fun () -> lock sync draw)

    /// Write the program's `text` with `write`, above the spinner.
    member _.Above (write: string -> unit) (text: string) =
        lock sync (fun () ->
            if drawn then
                err.Write clearLine
                drawn <- false

            write text
            midLine <- not (text.EndsWith "\n")
            draw ())

    /// Stop the ticker, clear the spinner line and show the cursor. Safe to call twice.
    member _.Finish() =
        lock sync (fun () ->
            if started && not finished then
                finished <- true

                if not (isNull timer) then
                    timer.Dispose()

                err.Write((if drawn then clearLine else "") + showCursor))

/// The exit code for how the program ended: its own, or 128 plus the signal `flap` passed on when the program
/// ended cleanly anyway (it ignored or handled the signal).
let exitCode (ended: Ended) : int =
    match ended.Signal with
    | Some signal when ended.Code = 0 -> 128 + signal
    | _ -> ended.Code

let private launchError (failure: LaunchFailure) : HandlerError =
    match failure with
    | LaunchFailure.NotFound program -> HandlerError.fail (program + ": command not found") |> HandlerError.withCode notFound
    | LaunchFailure.CannotRun(program, reason) ->
        HandlerError.fail (program + ": cannot run: " + reason) |> HandlerError.withCode cannotRun

/// The `spin` command.
let command (ports: Ports) : Command =
    Command.create "spin"
    |> Command.about "Run a command under a spinner; its output and exit code are flap's"
    |> Command.arg title
    |> Command.arg spinnerName
    |> Command.arg showOutput
    |> Command.arg commandLine
    |> Command.handlerResult (fun ctx ->
        let s = Env.ofContext ports ctx
        let words = Context.getMany "command" ctx
        let program, args = List.head words, List.tail words
        let flags = Env.flags ctx
        let animate = s.Err.IsTty && not (flags.NonInteractive || Ask.isCi ports.Env)

        let spinner =
            Context.tryString "spinner" ctx
            |> Option.bind Spinner.tryName
            |> Option.defaultValue Spinner.dots

        let label = Context.tryString "title" ctx |> Option.defaultValue (String.Join(" ", words))
        let spinning = Spinning(s.Err, ports.Ticker, spinner, label)
        let held = System.Text.StringBuilder()

        let spec =
            if not animate then
                { Program = program
                  Args = args
                  Out = Shared ctx.Out
                  Err = Shared ctx.Err }
            else
                { Program = program
                  Args = args
                  Out = (if ports.OutTty then Piped(spinning.Above ctx.Out) else Shared ctx.Out)
                  Err =
                    if Context.flag "show-output" ctx then
                        Piped(spinning.Above ctx.Err)
                    else
                        Piped(fun text -> lock held (fun () -> held.Append text |> ignore)) }

        match ports.Spawn spec with
        | Error failure -> Error(launchError failure)
        | Ok launched ->
            if animate then spinning.Start()

            let ended =
                try
                    launched.Wait()
                finally
                    spinning.Finish()

            let rest = lock held (fun () -> held.ToString())
            if rest <> "" then ctx.Err rest
            Ok(exitCode ended))
