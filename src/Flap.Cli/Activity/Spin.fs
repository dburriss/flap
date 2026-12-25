/// `flap spin [--title TEXT] [--spinner NAME] [--show-output | --tail N] -- CMD ARGS...`: runs a program under a spinner drawn
/// on stderr, and exits with its exit code.
///
/// - stdout is the program's. When stdout is not a terminal (`x=$(flap spin -- cmd)`, `> file`) the program writes
///   to it directly, byte for byte; when it is the terminal the spinner is on, `flap` reads it and writes it above
///   the spinner line, so the two never garble each other.
/// - stderr: with a spinner, the program's stderr is held and written once the spinner is cleared (as gum does), or
///   with `--show-output` written above the spinner as it comes. With no spinner it is the program's directly.
/// - `--tail N`: the program's stderr (and its stdout when that is the terminal) is kept, and its last N lines are
///   shown under the spinner. They are cleared with it; when the program fails, all of the output is written to
///   stderr after.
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

let private tailArg : Arg =
    Arg.create "tail"
    |> Arg.long "tail"
    |> Arg.valueName "N"
    |> Arg.validate (fun v ->
        match Int32.TryParse v with
        | true, n when n >= 1 -> Ok()
        | _ -> Error "must be a whole number of at least 1")
    |> Arg.conflictsWith "show-output"
    |> Arg.help "Show the last N lines of the command's output under the spinner; cleared when it succeeds, all of it printed when it fails"

let private commandLine : Arg =
    Arg.create "command"
    |> Arg.positional 1
    |> Arg.valueName "COMMAND"
    |> Arg.required
    |> Arg.trailingVarArg
    |> Arg.help "The command and its arguments; put -- before it when it has flags of its own"

/// One line of a program's output as the tail shows it: what follows its last carriage return (a progress line
/// redraws itself with `\r`), without escape codes or tabs, cut to `room` columns.
let tailLine (glyphs: GlyphSet) (room: int) (line: string) : string =
    let line = line.TrimEnd('\r')
    let shown =
        match line.LastIndexOf '\r' with
        | -1 -> line
        | i -> line.Substring(i + 1)
    let plain = (Width.stripAnsi shown).Replace("\t", "    ")
    if room < 1 then "" else Width.truncateWith (Symbols.glyph glyphs Symbol.Ellipsis) room plain

/// A spinner on `err`, redrawn by `ticker`, with a way to write the program's output above it, or with `tail` above
/// zero to keep the output and show its last `tail` lines under the spinner instead. Every write and frame takes
/// one lock, so the spinner is always cleared before output and drawn again after a whole line (not after a
/// partial one: it would land in the middle of it).
type private Spinning(err: Terminal, ticker: Driver.Ticker, spinner: Spinner, title: string, tail: int) =
    let sync = obj ()
    let mutable state = Spinner.start (Spinner.forGlyphs err.Glyphs spinner)
    let mutable started = false
    let mutable finished = false
    // how many lines the spinner (and its tail) takes on screen now; 0 when nothing is drawn
    let mutable drawn = 0
    let mutable midLine = false
    let mutable timer: IDisposable = null
    // --tail: all of the output, the last complete lines and the line still being written
    let kept = Text.StringBuilder()
    let lines = Collections.Generic.Queue<string>()
    let mutable partial = ""

    // Back to the start of the spinner line, with it (and the tail under it) erased.
    let erase () =
        if drawn > 1 then "\u001b[" + string (drawn - 1) + "A\r\u001b[J" else clearLine

    let clear () =
        if drawn > 0 then
            err.Write(erase ())
            drawn <- 0

    let draw () =
        if started && not finished && not midLine then
            let next, frame = Spinner.tick state
            state <- next
            let width = err.Width()
            let room = width - 1 - Width.display frame - 1
            let text = if room > 0 then Width.truncateWith (Symbols.glyph err.Glyphs Symbol.Ellipsis) room title else ""
            let shown =
                if tail <= 0 then
                    []
                else
                    let all = List.ofSeq lines @ (if partial = "" then [] else [ partial ])
                    all
                    |> List.skip (max 0 (List.length all - tail))
                    |> List.map (fun l ->
                        "\n  " + Style.renderAt err.ColourLevel err.Theme.Muted (tailLine err.Glyphs (width - 3) l))
            err.Write(erase () + Style.renderAt err.ColourLevel err.Theme.Accent frame + " " + text + String.concat "" shown)
            drawn <- 1 + List.length shown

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
            clear ()
            write text
            midLine <- not (text.EndsWith "\n")
            draw ())

    /// Keep the program's `text` and show its last lines under the spinner (`--tail`).
    member _.Tail(text: string) =
        lock sync (fun () ->
            kept.Append text |> ignore
            let parts = (partial + text).Split('\n')
            for i in 0 .. parts.Length - 2 do
                lines.Enqueue parts.[i]
                if lines.Count > tail then lines.Dequeue() |> ignore
            partial <- parts.[parts.Length - 1]
            draw ())

    /// All the output kept by `Tail`.
    member _.Kept = lock sync (fun () -> kept.ToString())

    /// Stop the ticker, clear the spinner (and its tail) and show the cursor. Safe to call twice.
    member _.Finish() =
        lock sync (fun () ->
            if started && not finished then
                finished <- true

                if not (isNull timer) then
                    timer.Dispose()

                err.Write((if drawn > 0 then erase () else "") + showCursor)
                drawn <- 0)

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
    |> Command.arg tailArg
    |> Command.arg commandLine
    |> Command.handlerResult (fun ctx ->
        let s = Env.ofContext ports ctx
        let words = Context.getMany "command" ctx
        let program, args = List.head words, List.tail words
        let flags = Env.flags ports ctx
        let animate = s.Err.IsTty && not (flags.NonInteractive || Ask.isCi ports.Env)

        let spinner =
            Context.tryString "spinner" ctx
            |> Option.bind Spinner.tryName
            |> Option.defaultValue Spinner.dots

        let label = Context.tryString "title" ctx |> Option.defaultValue (String.Join(" ", words))
        let tail =
            match Context.tryString "tail" ctx |> Option.map Int32.TryParse with
            | Some(true, n) when animate -> n
            | _ -> 0
        let spinning = Spinning(s.Err, ports.Ticker, spinner, label, tail)
        let held = System.Text.StringBuilder()

        let spec =
            if not animate then
                { Program = program
                  Args = args
                  Out = Shared ctx.Out
                  Err = Shared ctx.Err }
            elif tail > 0 then
                // the tail shows stderr, and stdout when it is the terminal too; captured stdout stays the data
                { Program = program
                  Args = args
                  Out = (if ports.OutTty then Piped spinning.Tail else Shared ctx.Out)
                  Err = Piped spinning.Tail }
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
            let code = exitCode ended
            // --tail: on success the output is gone with the spinner; on a failure all of it is printed
            if tail > 0 && code <> 0 then
                let kept = spinning.Kept
                if kept <> "" then ctx.Err(if kept.EndsWith "\n" then kept else kept + "\n")
            Ok code)
