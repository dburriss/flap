namespace Flap.Tui

#if !FABLE_COMPILER

open System
open System.Collections.Concurrent
open System.Diagnostics
open System.Threading
open Flap.Console

/// What can wake the loop.
[<RequireQualifiedAccess>]
type Signal =
    /// Decoded input, or a `Resize`.
    | Event of Event
    /// The process was asked to stop from outside with SIGINT.
    | Interrupt
    /// The process was asked to stop from outside with SIGTERM.
    | Terminate
    /// Stdin is closed; there will be no more input.
    | InputEnded
    /// Run this on the loop's thread. How a `Cmd.Run` result gets back in.
    | Call of (unit -> unit)

/// Everything the loop needs from the outside, as a record of functions like `Flap.Console.Terminal`, so a test
/// can drive the loop with a fake clock, fake input and no threads. `Host.system` is the real one.
type Host =
    {
        /// What the process is attached to, for `NoTerminal.decide`.
        Environment: Flap.Tui.Environment
        /// Write text to the terminal exactly as given.
        Write: string -> unit
        /// The terminal's size now.
        Size: unit -> Size
        /// A monotonic clock.
        Now: unit -> TimeSpan
        /// Wait for the next signal. `Some span` gives up after that long and returns `None` (zero polls); `None`
        /// waits for as long as it takes. The only place the loop blocks.
        Await: TimeSpan option -> Signal option
        /// Queue a signal from any thread.
        Post: Signal -> unit
        /// Run a function off the loop's thread (the thread pool).
        Spawn: (unit -> unit) -> unit
        /// Take the terminal: raw mode, and start feeding input, resizes and signals to the loop. Called with the
        /// escape timeout in milliseconds and `emergency`, the loop's idempotent hand-back, to call from an
        /// unhandled exception on any thread (where `finally` does not run). The result is the function that
        /// stops all of that and puts the terminal's mode back; the loop calls it once, last.
        Start: int -> (unit -> unit) -> Result<(unit -> unit), string>
    }

[<RequireQualifiedAccess>]
module Host =

    /// The facts about the real process: whether stdin and stdout are terminals, whether `CI` is set, and `TERM`.
    let environment () : Flap.Tui.Environment =
        { StdinIsTerminal = not Console.IsInputRedirected
          OutputIsTerminal = not Console.IsOutputRedirected
          Ci = not (String.IsNullOrEmpty(System.Environment.GetEnvironmentVariable "CI"))
          Term =
            match System.Environment.GetEnvironmentVariable "TERM" with
            | null
            | "" -> None
            | t -> Some t }

    /// The real host, drawing on `term`, with keys from the source `input ()` makes and raw mode from `raw` (the
    /// result is the restore, or why it could not be entered). Both are called by `Start`, not before. Its
    /// `Environment` says stdin is a terminal, since the keys come from one, whatever stdin is: for a program whose
    /// stdin carries data. `ofTerminal` (stdin) and `controlling` (`/dev/tty`) are built on it.
    ///
    /// `Start` enters raw mode, then routes into one queue: decoded input (a reader thread over the source),
    /// `Terminal.OnResize`, `Console.CancelKeyPress` (SIGINT from outside; a typed Ctrl+C is the byte 3 in raw mode)
    /// and SIGTERM. An unhandled exception on any thread calls `emergency`.
    let ofTerminalWith (term: Terminal) (input: unit -> InputSource) (raw: unit -> Result<unit -> unit, string>) : Host =
        let queue = new BlockingCollection<Signal>()
        let clock = Stopwatch.StartNew()

        { Environment =
            { environment () with
                StdinIsTerminal = true
                OutputIsTerminal = term.IsTty }
          Write = term.Write
          Size = fun () -> { Width = term.Width(); Height = term.Height() }
          Now = fun () -> clock.Elapsed
          Await =
            fun timeout ->
                match timeout with
                | None -> Some(queue.Take())
                | Some span ->
                    let ms = int (Math.Ceiling(max 0.0 span.TotalMilliseconds))
                    let mutable item = Unchecked.defaultof<Signal>
                    if queue.TryTake(&item, ms) then Some item else None
          Post = fun s -> queue.Add s
          Spawn = fun work -> ThreadPool.QueueUserWorkItem(fun _ -> work ()) |> ignore
          Start =
            fun escapeTimeoutMs emergency ->
                match raw () with
                | Error e -> Error e
                | Ok restoreRaw ->
                    let cancel = ConsoleCancelEventHandler(fun _ e -> e.Cancel <- true; queue.Add Signal.Interrupt)
                    Console.CancelKeyPress.AddHandler cancel
                    let crash = UnhandledExceptionEventHandler(fun _ _ -> emergency ())
                    AppDomain.CurrentDomain.UnhandledException.AddHandler crash
#if NET6_0_OR_GREATER
                    let sigterm =
                        System.Runtime.InteropServices.PosixSignalRegistration.Create(
                            System.Runtime.InteropServices.PosixSignal.SIGTERM,
                            fun ctx ->
                                ctx.Cancel <- true
                                queue.Add Signal.Terminate
                        )
#endif
                    let unresize =
                        term.OnResize(fun (w, h) -> queue.Add(Signal.Event(Event.Resize { Width = w; Height = h })))

                    let reader () =
                        try
                            let next = EventReader.create escapeTimeoutMs (input ())
                            let mutable go = true

                            while go do
                                match next () with
                                | Some e -> queue.Add(Signal.Event e)
                                | None -> go <- false
                        with _ ->
                            ()

                        queue.Add Signal.InputEnded

                    Thread(reader, IsBackground = true).Start()

                    Ok(fun () ->
                        unresize ()
                        Console.CancelKeyPress.RemoveHandler cancel
                        AppDomain.CurrentDomain.UnhandledException.RemoveHandler crash
#if NET6_0_OR_GREATER
                        sigterm.Dispose()
#endif
                        restoreRaw ()) }

    /// The real host, drawing on `term` (stdin is always the real stdin). Make one per process: it owns a reader
    /// thread over fd 0 that cannot be cancelled once started (see `Stdin.source`). Raw mode is `RawMode.enter`.
    let ofTerminal (term: Terminal) : Host =
        let host = ofTerminalWith term Stdin.source RawMode.enter
        { host with Environment = { environment () with OutputIsTerminal = term.IsTty } }

    /// The real host drawing on `term` with keys from the controlling terminal (`/dev/tty`, see
    /// `ControllingTerminal`), so the program can read data from stdin: `cat app.log | viewer`. `None` when there is
    /// no controlling terminal (`setsid`, a daemon, most CI) or on Windows. Make one per process (it opens
    /// `/dev/tty` each time).
    let controlling (term: Terminal) : Host option =
        ControllingTerminal.open' () |> Option.map (fun (source, raw) -> ofTerminalWith term (fun () -> source) raw)

    /// The real host on stdout.
    let system () : Host = ofTerminal (Terminal.system ())
#endif
