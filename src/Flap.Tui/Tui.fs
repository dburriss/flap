namespace Flap.Tui

#if !FABLE_COMPILER

open System
open System.Runtime.ExceptionServices
open System.Threading

/// How a program is run.
type Options =
    {
        /// The alternate screen (the default) or inline.
        Mode: Mode
        /// What to do when there is no terminal. The default is to fail.
        NoTerminal: NoTerminal
        /// How long to wait after a lone Escape for the rest of a key sequence, in milliseconds.
        EscapeTimeoutMs: int
        /// Whether Ctrl+C quits without the program seeing it (the default). In raw mode it is the byte 3, not a
        /// signal, so a program that ignored it would trap the user; set false to receive it as `Event.Key`.
        CtrlCQuits: bool
        /// Whether to ask the terminal for mouse reports (off by default; see `MouseMode`). Only used in the
        /// alternate screen. With `Off`, any `Event.Mouse` that arrives is dropped before the program sees it.
        Mouse: MouseMode
    }

/// Why the loop ended. The first reason wins: a later one in the same loop turn is ignored.
[<RequireQualifiedAccess>]
type QuitReason =
    /// The program asked: `Cmd.Quit`.
    | Requested
    /// Ctrl+C was typed (the byte 3 in raw mode; only when `Options.CtrlCQuits` is on).
    | CtrlC
    /// SIGINT came from outside (`kill -INT`, or Ctrl+C sent to the process group).
    | Interrupted
    /// SIGTERM came from outside.
    | Terminated
    /// Stdin was closed: there will be no more input.
    | InputClosed

/// How a run ended.
[<RequireQualifiedAccess>]
type Outcome<'model> =
    /// The loop ran and ended, with the last model and why (see `QuitReason`).
    | Quit of 'model * QuitReason
    /// Nothing ran: there is no terminal (`NoTerminal.Fail`) or raw mode could not be entered. Print the message
    /// and exit non-zero.
    | Failed of message: string
    /// There is no terminal and the program asked for a static view: it was written once.
    | Printed
    /// There is no terminal and the program asked for its own handler (`NoTerminal.Custom`): nothing ran, the
    /// caller runs it.
    | UseCustom

[<RequireQualifiedAccess>]
module Tui =

    /// The alternate screen, fail without a terminal, the default escape timeout, Ctrl+C quits, no mouse.
    let options: Options =
        { Mode = Mode.AlternateScreen
          NoTerminal = NoTerminal.Fail
          EscapeTimeoutMs = EventReader.defaultEscapeTimeoutMs
          CtrlCQuits = true
          Mouse = MouseMode.Off }

    let private isCtrlC (e: Event) : bool =
        match e with
        | Event.Key p -> p = KeyPress.withCtrl (KeyPress.ofChar "c")
        | _ -> false

    let private drive (host: Host) (options: Options) (program: Program<'model, 'msg>) : Outcome<'model> =
        let mode = options.Mode
        let mouse = Screen.effectiveMouse mode options.Mouse
        let gate = obj ()
        let left = ref false
        let rawRestore = ref (fun () -> ())
        let size = ref (host.Size())
        let state = ref (Render.initial size.Value)

        // nothing is written once the terminal has been handed back, from any thread
        let write (text: string) =
            if text <> "" then
                lock gate (fun () -> if not left.Value then host.Write text)

        // every way out goes through here: the loop's `finally`, and an unhandled exception on any thread
        let leave () =
            lock gate (fun () ->
                if not left.Value then
                    left.Value <- true

                    try
                        host.Write(Screen.stop mode mouse state.Value)
                    finally
                        rawRestore.Value())

        match host.Start options.EscapeTimeoutMs leave with
        | Error message -> Outcome.Failed message
        | Ok restore ->
            rawRestore.Value <- restore
            let cts = new CancellationTokenSource()
            let quit = ref false
            let reason = ref QuitReason.Requested

            // the first reason wins
            let stop (why: QuitReason) =
                if not quit.Value then
                    reason.Value <- why
                    quit.Value <- true

            let timers = ref Timers.empty<'msg>
            let model = ref Unchecked.defaultof<'model>

            let draw (m: 'model) =
                let text, next = Render.draw mode size.Value state.Value (program.View size.Value m)
                state.Value <- next
                write text

            let rec settle (m: 'model) (asked: Cmd<'msg> list) =
                for cmd in asked do
                    if not quit.Value then
                        match cmd with
                        | Cmd.Quit -> stop QuitReason.Requested
                        | Cmd.After(delay, msg) -> timers.Value <- Timers.after (host.Now()) delay msg timers.Value
                        | Cmd.Run work -> spawn work
                        | Cmd.Print text ->
                            let written, next = Render.print mode state.Value text
                            state.Value <- next
                            write written
                        | Cmd.Batch _ -> ()

                timers.Value <- Timers.sync (host.Now()) (program.Subscribe m) timers.Value
                draw m

            // the function runs on the pool; its result (or its exception) comes back on the loop's thread, where a
            // result after Quit is dropped and an exception is rethrown after the terminal is handed back
            and spawn (work: CancellationToken -> 'msg) =
                host.Spawn(fun () ->
                    let result =
                        try
                            Ok(work cts.Token)
                        with e ->
                            Error(ExceptionDispatchInfo.Capture e)

                    host.Post(
                        Signal.Call(fun () ->
                            if not quit.Value then
                                match result with
                                | Ok msg -> deliver (Input.Msg msg)
                                | Error captured -> captured.Throw())
                    ))

            and deliver (input: Input<'msg>) =
                match input with
                | Input.Event(Event.Resize s) -> size.Value <- s
                | _ -> ()

                let next, asked = Program.step program input model.Value
                model.Value <- next
                settle next asked

            let handle (signal: Signal) =
                match signal with
                | Signal.Interrupt -> stop QuitReason.Interrupted
                | Signal.Terminate -> stop QuitReason.Terminated
                | Signal.InputEnded -> stop QuitReason.InputClosed
                | Signal.Call f -> f ()
                | Signal.Event(Event.Mouse _) when mouse = MouseMode.Off -> ()
                | Signal.Event e ->
                    if options.CtrlCQuits && isCtrlC e then stop QuitReason.CtrlC else deliver (Input.Event e)

            try
                write (Screen.start mode mouse)
                let first, startCmds = Program.init program size.Value
                model.Value <- first
                settle first startCmds

                while not quit.Value do
                    let now = host.Now()

                    match Timers.take now timers.Value with
                    | Some(_, input, rest) ->
                        timers.Value <- Timers.skipMissed now rest
                        deliver input
                        // a program that keeps asking for zero-delay work must not starve input
                        if not quit.Value then
                            match host.Await(Some TimeSpan.Zero) with
                            | Some signal -> handle signal
                            | None -> ()
                    | None ->
                        let wait = Timers.nextDue timers.Value |> Option.map (fun due -> due - now)

                        match host.Await wait with
                        | Some signal -> handle signal
                        | None -> ()

                Outcome.Quit(model.Value, reason.Value)
            finally
                (try cts.Cancel() with _ -> ())
                leave ()

    /// Run `program` on `host`. With no terminal, do what `options.NoTerminal` says (see `NoTerminal.decide`).
    /// Otherwise take the terminal, run the loop until the program quits, and hand the terminal back on every way
    /// out: a quit, Ctrl+C, a signal, closed input, an exception from `Update`, `View` or a `Run` function (it
    /// propagates after the terminal is restored), and an unhandled exception on any thread.
    ///
    /// One queue merges decoded input, resizes, `Cmd.After` and `Sub.Tick` timers and `Cmd.Run` results, so
    /// `Init`, `Update`, `View` and `Subscribe` all run on the calling thread, one at a time. `Quit` cancels the
    /// token the `Run` functions got; a result that comes after it is dropped, and the loop does not wait for it.
    let runWith (host: Host) (options: Options) (program: Program<'model, 'msg>) : Outcome<'model> =
        match NoTerminal.decide host.Environment options.NoTerminal with
        | Launch.Fail message -> Outcome.Failed message
        | Launch.UseCustom -> Outcome.UseCustom
        | Launch.UseStaticView size ->
            let model, _ = Program.init program size
            let lines, _ = Render.clip options.Mode size (program.View size model)
            host.Write(String.concat "\n" lines + "\n")
            Outcome.Printed
        | Launch.Run -> drive host options program

    /// Run `program` on the real terminal (stdout, stdin): `runWith (Host.system ())`.
    let run (options: Options) (program: Program<'model, 'msg>) : Outcome<'model> =
        runWith (Host.system ()) options program
#endif
