/// `flap progress` and `flap track`: a bar on stderr for work that is going on elsewhere.
///
/// - `progress [--total N] [--template T] [--title TEXT]` reads progress lines from stdin and draws a bar (or the
///   line `--template` describes, see `Line.ofTemplate`) until stdin ends. A line is `N/TOTAL`, `N` (needs
///   `--total`, or it is a count with no bar) or a percentage `42%`. Lines that are none of these are ignored, and
///   nothing is written to stdout: it is a display, not a filter.
/// - `track [--total N] [--title TEXT]` copies stdin to stdout line by line while a bar counts them on stderr (a bar
///   with the time left with `--total`, a counter and rate without), as `pv` or tqdm do. Lines come out as they
///   came in, each ending in a newline.
/// - Both draw only when stderr is a terminal that can redraw (not `TERM=dumb`), not under CI and not with
///   `--non-interactive`. Elsewhere `progress` shows nothing and `track` is a plain copy, with nothing on stderr:
///   a log is not the place for a bar.
/// - The bar is `Driver`'s `Group`: it hides the cursor and leaves it shown again when stdin ends (Ctrl+C is
///   `Program.fs`'s job). When stdout is a terminal too, each line is written with the bar cleared and drawn again.
/// - `--total` is a positive whole number, a `--template` that cannot be read is exit 2 (before anything is read),
///   and nothing piped in from a terminal is exit 2 rather than a wait for typing.
module Flap.Cli.Activity.ProgressCmd

open System
open System.Globalization
open Flap
open Flap.Console
open Flap.Cli

/// One progress line, as read from stdin.
type Reading =
    /// `N/TOTAL`: N done out of TOTAL.
    | Of of int64 * int64
    /// `N`: N done; the total is `--total`, if any.
    | Count of int64
    /// `42%` or `42.5%`, from 0 to 100.
    | Percent of float

let private isDigits (s: string) = s <> "" && s.Length < 18 && s |> Seq.forall Char.IsAsciiDigit

/// Read a progress line; `None` for anything else (blank lines, log text, negative or fractional counts).
let tryParse (line: string) : Reading option =
    let text = line.Trim()

    if text.EndsWith "%" then
        match Double.TryParse(text.Substring(0, text.Length - 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture) with
        | true, p when not (Double.IsNaN p || Double.IsInfinity p) && p >= 0.0 -> Some(Percent(min 100.0 p))
        | _ -> None
    else
        match text.Split '/' with
        | [| n; total |] when isDigits (n.Trim()) && isDigits (total.Trim()) && int64 (total.Trim()) > 0L ->
            Some(Of(int64 (n.Trim()), int64 (total.Trim())))
        | [| n |] when isDigits n -> Some(Count(int64 n))
        | _ -> None

let private usage (message: string) : HandlerError =
    HandlerError.fail message |> HandlerError.withCode ExitCode.usage

let private title : Arg =
    Arg.create "title"
    |> Arg.long "title"
    |> Arg.valueName "TEXT"
    |> Arg.help "The text beside the bar"

let private total (what: string) : Arg =
    Arg.create "total"
    |> Arg.long "total"
    |> Arg.valueName "N"
    |> Arg.help what

let private template : Arg =
    Arg.create "template"
    |> Arg.long "template"
    |> Arg.valueName "TEMPLATE"
    |> Arg.help
        "The line to draw, with {msg} {bar} {bar:30} {percent} {pos} {len} {eta} {elapsed} {rate} {spinner} and [dim]markup[/] (e.g. '{msg} {bar} {pos}/{len} eta {eta}')"

/// `--total`: a positive whole number, or a usage error.
let private readTotal (ctx: Context) : Result<int64 option, HandlerError> =
    match Context.tryString "total" ctx with
    | None -> Ok None
    | Some text when isDigits text && int64 text > 0L -> Ok(Some(int64 text))
    | Some text -> Error(usage ("--total must be a positive whole number, not '" + text + "'"))

/// The lines on stdin; a usage error when stdin is a terminal (nothing piped in).
let private stdinLines (ports: Ports) (what: string) : Result<seq<string>, HandlerError> =
    if ports.StdinTty then
        Error(usage ("no input: pipe " + what + " on stdin"))
    else
        Ok(Seq.unfold (fun () -> ports.ReadLine() |> Option.map (fun line -> line, ())) ())

/// A guard that does nothing: `Program.fs` puts the cursor back on Ctrl+C.
let private noGuard: Driver.Guard = fun _ -> { new IDisposable with member _.Dispose() = () }

/// Whether to draw: stderr is a terminal that can redraw, and nobody asked for no animation.
let private animates (ports: Ports) (ctx: Context) (s: Screen) : bool =
    s.Err.IsTty && not ((Env.flags ports ctx).NonInteractive || Ask.isCi ports.Env)

/// The exit code once stdin has ended: 130 when it ended because of a Ctrl+C (the writer of the pipe died of the
/// same one, see `Ports.Interrupted`), else 0.
let private endCode (ports: Ports) : int =
    if ports.Interrupted() then ExitCode.cancelled else ExitCode.ok

let private newGroup (ports: Ports) (s: Screen) : Driver.Group =
    Driver.groupWith ports.Clock ports.Ticker noGuard 50 s.Err

/// The columns of the default `progress` line: the classic bar line when the length is known (`label [███░░]  42%`),
/// else a spinner, the title and the count. Drawn in the theme's accent.
let private defaultColumns (accent: Style) (len: int64 option) : LineColumn list =
    match len with
    | Some _ -> Line.classic |> List.map (fun c -> Styled(accent, c))
    | None -> [ Styled(accent, Spin Spinner.dots); Text " "; Message; Text " "; Position ]

let private progress (ports: Ports) : Command =
    Command.create "progress"
    |> Command.about "Draw a progress bar from the lines on stdin (N/TOTAL, N, or 42%)"
    |> Command.arg (total "The total, for lines that are just a count (N)")
    |> Command.arg template
    |> Command.arg title
    |> Command.handlerResult (fun ctx ->
        let s = Env.ofContext ports ctx

        let columns =
            match Context.tryString "template" ctx with
            | None -> Ok None
            | Some t ->
                match Line.ofTemplate t with
                | Ok cols -> Ok(Some cols)
                | Error e -> Error(usage ("bad --template: " + Line.describe e))

        match columns, readTotal ctx with
        | Error e, _
        | _, Error e -> Error e
        | Ok columns, Ok total ->
            match stdinLines ports "progress lines" with
            | Error e -> Error e
            | Ok lines ->
                let message = Context.tryString "title" ctx |> Option.defaultValue ""

                if animates ports ctx s then
                    let mutable group: Driver.Group option = None
                    let mutable task: Driver.TaskHandle option = None

                    // The bar is added when its length is known: now with --total, else at the first reading
                    // (so input with nothing to show draws nothing, not even the cursor going away and back).
                    let ensure (len: int64 option) =
                        match task with
                        | Some h -> h
                        | None ->
                            let g = newGroup ports s
                            group <- Some g
                            let cols = columns |> Option.defaultWith (fun () -> defaultColumns s.Err.Theme.Accent len)
                            let h = Driver.addTask g cols message len
                            task <- Some h
                            h

                    if total.IsSome then ensure total |> ignore

                    try
                        for line in lines do
                            match tryParse line with
                            | None -> ()
                            | Some(Of(n, len)) ->
                                let h = ensure (Some len)
                                Driver.setLen h (Some len)
                                Driver.setPos h n
                            | Some(Percent p) ->
                                let h = ensure (Some 100L)
                                Driver.setLen h (Some 100L)
                                Driver.setPos h (int64 (Math.Round p))
                            | Some(Count n) -> Driver.setPos (ensure total) n
                    finally
                        group |> Option.iter Driver.dispose
                else
                    // Nothing to draw, but the input is read to its end, as the writer expects.
                    for _ in lines do
                        ()

                Ok(endCode ports))

let private track (ports: Ports) : Command =
    Command.create "track"
    |> Command.about "Pass stdin to stdout, line by line, with a progress bar or counter on stderr"
    |> Command.arg (total "The number of lines expected: draws a bar with the time left (default: a counter and rate)")
    |> Command.arg (title |> Arg.help "The text beside the bar (default: lines)")
    |> Command.handlerResult (fun ctx ->
        let s = Env.ofContext ports ctx

        match readTotal ctx with
        | Error e -> Error e
        | Ok total ->
            match stdinLines ports "the lines to pass through" with
            | Error e -> Error e
            | Ok lines ->
                let write (line: string) = ctx.Out(line + "\n")

                if animates ports ctx s then
                    let g = newGroup ports s
                    let message = Context.tryString "title" ctx |> Option.defaultValue "lines"
                    let h = Driver.addTask g (Line.defaultTrack total) message total
                    let mutable count = 0L

                    // With stdout at the terminal too, the bar is cleared around each line.
                    let emit = if ports.OutTty then (fun line -> Driver.suspend g (fun () -> write line)) else write

                    try
                        for line in lines do
                            count <- count + 1L
                            Driver.incBy h 1L
                            emit line

                        let code = endCode ports

                        // The count stays on screen when the bar is done (not when Ctrl+C cut it short).
                        if code = ExitCode.ok then
                            let shown =
                                match total with
                                | Some n -> string count + "/" + string n
                                | None -> string count

                            Driver.finish h (message + " (" + shown + ")")

                        Ok code
                    finally
                        Driver.dispose g
                else
                    for line in lines do
                        write line

                    Ok(endCode ports))

/// The `progress` and `track` commands.
let commands (ports: Ports) : Command list = [ progress ports; track ports ]
