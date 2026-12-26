namespace Flap.Cli

open System
open Flap.Console
open Flap.Tui

/// Where a launched program's stdout or stderr goes.
type Sink =
    /// The same stream as `flap`'s: the program writes to it directly, byte for byte, and sees a terminal if there
    /// is one. The function is that stream as text, for a launcher that cannot hand a stream over (a fake in tests).
    | Shared of (string -> unit)
    /// Read by `flap` and given to the function as text (UTF-8), a chunk at a time as the program writes it.
    | Piped of (string -> unit)

/// A program for `Ports.Spawn` to start. Its stdin is always `flap`'s.
type LaunchSpec =
    { /// The program: a name looked up on `PATH`, or a path.
      Program: string
      /// Its arguments, passed as they are (no shell).
      Args: string list
      /// Where its stdout goes.
      Out: Sink
      /// Where its stderr goes.
      Err: Sink }

/// Why `Ports.Spawn` could not start a program.
[<RequireQualifiedAccess>]
type LaunchFailure =
    /// No program by that name (on `PATH`, or at that path).
    | NotFound of program: string
    /// It exists but could not be started (not executable, permission denied), with the reason.
    | CannotRun of program: string * reason: string

/// How a launched program ended.
type Ended =
    { /// Its exit code; 128 plus the signal's number when a signal ended it.
      Code: int
      /// The signal `flap` received while it ran and passed on to it (2 SIGINT, 15 SIGTERM, 1 SIGHUP), if any.
      Signal: int option }

/// A program started through `Ports.Spawn`.
type Spawned =
    { /// Wait for it to end (and for its piped output to be read to the end).
      Wait: unit -> Ended }

/// A program started through `Ports.Launch`.
type Launched =
    { /// Wait for it to end and return its exit code.
      Wait: unit -> int
      /// End it (and the processes it started) now.
      Stop: unit -> unit }

/// What `flap` needs from the process, injected so handlers never touch the real one: tests build these from a
/// fixed world (see tests/Flap.Cli.Tests/TestCli.fs), `Program.fs` uses `Ports.system ()`. Output is not here:
/// handlers write to `ctx.Out` and `ctx.Err` (through the terminals `Env.ofContext` builds), which `App.run` sends
/// to the process and `Flap.Testing`'s `Cli.run` captures.
type Ports =
    { /// Look up an environment variable.
      Env: string -> string option
      /// Whether stdout is a terminal.
      OutTty: bool
      /// Whether stderr is a terminal (prompts, spinners and bars draw there).
      ErrTty: bool
      /// Whether stdin is a terminal: `false` when data is piped in.
      StdinTty: bool
      /// The next line of stdin (the data of `choose`, `table` and friends); `None` at the end.
      ReadLine: unit -> string option
      /// Where prompt keys come from. Its `IsInputTty` says whether there is a terminal to read keys from.
      Keys: TerminalInput
      /// A host for a full-screen view (`flap pager`) that draws on the terminal given and reads keys from the
      /// controlling terminal, so stdin can carry the data; `None` when there is no controlling terminal. The real
      /// one is `Host.controlling`; tests script the keys.
      FullScreen: Terminal -> Host option
      /// The terminal's width in columns, when `--width` does not say.
      Width: unit -> int
      /// The terminal's height in rows.
      Height: unit -> int
      /// The current local date and time (`calendar` marks today and defaults to this month); fixed in tests.
      Now: unit -> DateTime
      /// Subscribe to terminal size changes (see `Terminal.OnResize`).
      OnResize: (int * int -> unit) -> (unit -> unit)
      /// Whether this is Windows (for the glyph detection).
      IsWindows: bool
      /// Start a program with arguments, sharing this process's stdin, stdout and stderr; `Error` when it cannot be
      /// started (not found, not executable), with the reason.
      Launch: string -> string list -> Result<Launched, string>
      /// Start a program with its stdout and stderr shared or piped (`flap spin`). While it runs, `flap` is not
      /// ended by SIGINT, SIGTERM or SIGHUP: the real one passes them on to the program and reports them in
      /// `Ended.Signal` (see `Ports.Child`).
      Spawn: LaunchSpec -> Result<Spawned, LaunchFailure>
      /// Starts a repeating callback (a spinner's frames) and returns what stops it: every 80 ms in the real process,
      /// never in tests.
      Ticker: Driver.Ticker
      /// Milliseconds on a monotonic clock, from any fixed start (bars throttle their redraws and work out the time
      /// left from it): the stopwatch in the real process, always 0 in tests so a bar draws only when it starts and
      /// when it ends.
      Clock: Driver.Clock
      /// Called when stdin has ended: whether a Ctrl+C arrived just then. In `producer | flap track`, Ctrl+C reaches
      /// both, the producer dies and stdin ends, and the read loop can finish before `Program.fs`'s Ctrl+C handler
      /// has run, which would exit 0. The real one waits up to 100 ms for that handler, and only when there is a
      /// terminal to press Ctrl+C at; `false` in tests unless the world says otherwise.
      Interrupted: unit -> bool
      /// The config files (see `Settings`): read once, the first time they are asked for. The real one reads the
      /// files from disk; tests give their text.
      Config: unit -> Result<Loaded, string list>
      /// The directories `flap file` browses; a fixed tree in tests.
      Files: FileSystem
      /// All the bytes of the file at a path, or of stdin for `None` (`flap image`); `Error` with the reason when it
      /// cannot be read.
      ReadBytes: string option -> Result<byte[], string>
      /// Send the terminal a query and return its answer, up to where the function says it is complete or as much as
      /// came in time (see `Tty.ask`). `None` when there is no controlling terminal to ask.
      AskTerminal: string -> (string -> bool) -> string option }

module Ports =

    /// All the lines left on stdin.
    let readLines (ports: Ports) : string list =
        let rec go (acc: string list) =
            match ports.ReadLine() with
            | Some line -> go (line :: acc)
            | None -> List.rev acc
        go []

    let private env (name: string) : string option =
        match Environment.GetEnvironmentVariable name with
        | null -> None
        | v -> Some v

    /// Whether a program started by `Ports.Spawn` is running, or a full-screen view: `Program.fs`'s Ctrl+C handler
    /// then leaves the interrupt to the launcher (which passes it on and lets the command finish), or to the view's
    /// loop (which hands the screen back), instead of exiting.
    module Child =
        let private running = ref 0

        let internal enter () = Threading.Interlocked.Increment(&running.contents) |> ignore
        let internal leave () = Threading.Interlocked.Decrement(&running.contents) |> ignore

        /// Whether a launched program is running.
        let isRunning () : bool = Threading.Volatile.Read(&running.contents) > 0

    /// Ctrl+C as `Program.fs`'s handler sees it, so a command that ends at the same moment can tell (see
    /// `Ports.Interrupted`).
    module Interrupt =
        let private arrived = new Threading.ManualResetEventSlim(false)

        /// Record that a Ctrl+C (SIGINT) arrived. Called by `Program.fs`'s handler before it exits.
        let signal () = arrived.Set()

        /// Whether a Ctrl+C has arrived, waiting up to `ms` milliseconds for one.
        let within (ms: int) : bool = arrived.Wait ms

    module private Native =
        [<Runtime.InteropServices.DllImport("libc", EntryPoint = "kill", SetLastError = true)>]
        extern int kill(int pid, int signal)

    let private isWindows () =
        Runtime.InteropServices.RuntimeInformation.IsOSPlatform Runtime.InteropServices.OSPlatform.Windows

    // The signals passed on to a launched program, with their numbers (the same on Linux and macOS).
    let private forwarded =
        [ Runtime.InteropServices.PosixSignal.SIGINT, 2
          Runtime.InteropServices.PosixSignal.SIGTERM, 15
          Runtime.InteropServices.PosixSignal.SIGHUP, 1 ]

    // Reads a redirected stream to its end on its own thread, handing each chunk to `write`.
    let private pump (reader: IO.StreamReader) (write: string -> unit) : Threading.Thread =
        let t =
            Threading.Thread(
                (fun () ->
                    let buffer = Array.zeroCreate<char> 4096
                    let mutable n = reader.Read(buffer, 0, buffer.Length)

                    while n > 0 do
                        write (String(buffer, 0, n))
                        n <- reader.Read(buffer, 0, buffer.Length)),
                IsBackground = true
            )

        t.Start()
        t

    // Process.Start reports a missing program as ENOENT (2) and one it may not run as EACCES (13) or ENOEXEC.
    let private failure (program: string) (ex: exn) : LaunchFailure =
        match ex with
        | :? ComponentModel.Win32Exception as w when w.NativeErrorCode = 2 -> LaunchFailure.NotFound program
        | _ -> LaunchFailure.CannotRun(program, ex.Message)

    let private spawn (spec: LaunchSpec) : Result<Spawned, LaunchFailure> =
        let info = Diagnostics.ProcessStartInfo spec.Program

        for a in spec.Args do
            info.ArgumentList.Add a

        info.UseShellExecute <- false
        let utf8 = Text.UTF8Encoding false

        match spec.Out with
        | Piped _ ->
            info.RedirectStandardOutput <- true
            info.StandardOutputEncoding <- utf8
        | Shared _ -> ()

        match spec.Err with
        | Piped _ ->
            info.RedirectStandardError <- true
            info.StandardErrorEncoding <- utf8
        | Shared _ -> ()

        let p = new Diagnostics.Process(StartInfo = info)
        let received = ref None
        // Counted as running before it starts, so an interrupt in between does not end `flap` with the program
        // left behind.
        Child.enter ()

        let started =
            try
                p.Start() |> ignore
                Ok()
            with ex ->
                Child.leave ()
                p.Dispose()
                Error(failure spec.Program ex)

        match started with
        | Error e -> Error e
        | Ok() ->
            // While it runs, a signal does not end `flap`: it is passed on to the program, and `flap` ends when the
            // program does, after the command has tidied up (the spinner cleared, the cursor shown). A Ctrl+C at a
            // terminal reaches the program directly too (it is in the same process group).
            let registrations =
                forwarded
                |> List.choose (fun (signal, number) ->
                    try
                        Some(
                            Runtime.InteropServices.PosixSignalRegistration.Create(
                                signal,
                                fun ctx ->
                                    ctx.Cancel <- true
                                    received.Value <- Some number

                                    if not (isWindows ()) then
                                        try
                                            Native.kill (p.Id, number) |> ignore
                                        with _ ->
                                            ()
                            )
                        )
                    with _ ->
                        None)

            let pumps =
                [ match spec.Out with
                  | Piped w -> pump p.StandardOutput w
                  | Shared _ -> ()
                  match spec.Err with
                  | Piped w -> pump p.StandardError w
                  | Shared _ -> () ]

            Ok
                { Wait =
                    fun () ->
                        try
                            p.WaitForExit()

                            for t in pumps do
                                t.Join()

                            { Code = p.ExitCode; Signal = received.Value }
                        finally
                            for r in registrations do
                                r.Dispose()

                            Child.leave ()
                            p.Dispose() }

    let private launch (program: string) (args: string list) : Result<Launched, string> =
        try
            let info = Diagnostics.ProcessStartInfo program
            for a in args do
                info.ArgumentList.Add a
            info.UseShellExecute <- false
            let p = Diagnostics.Process.Start info
            Ok
                { Wait =
                    fun () ->
                        p.WaitForExit()
                        p.ExitCode
                  Stop =
                    fun () ->
                        try
                            p.Kill true
                        with _ ->
                            () }
        with ex ->
            Error("could not start " + program + ": " + ex.Message)

    // A config file's text, or None when there is no such file (or it cannot be read).
    let private readFile (path: string) : string option =
        try
            if IO.File.Exists path then Some(IO.File.ReadAllText path) else None
        with _ ->
            None

    let private readBytes (path: string option) : Result<byte[], string> =
        try
            match path with
            | Some p when IO.Directory.Exists p -> Error "is a directory"
            | Some p -> Ok(IO.File.ReadAllBytes p)
            | None ->
                use stdin = Console.OpenStandardInput()
                use bytes = new IO.MemoryStream()
                stdin.CopyTo bytes
                Ok(bytes.ToArray())
        with ex ->
            Error(FileSystem.reason ex)

    let private readLine () : string option =
        match Console.In.ReadLine() with
        | null -> None
        | line -> Some line

    /// Where keys come from. On Unix, the controlling terminal (`/dev/tty`, see `Tty`) whether or not stdin is
    /// one, so `ls | flap choose` reads data from stdin and keys from the person; with no controlling terminal
    /// (`setsid`, a daemon, most CI) `IsInputTty` is false and prompts are non-interactive. On Windows,
    /// `TerminalInput.system ()`: `Console.ReadKey` reads the console only when stdin is not redirected, so a piped
    /// stdin means no keys there yet (reading `CONIN$` is not implemented).
    let private keys (terminal: (InputSource * (unit -> (unit -> unit))) option) : TerminalInput =
        match terminal with
        | Some terminal -> Tty.input (Some terminal) (env "TERM") readLine
        | None when Runtime.InteropServices.RuntimeInformation.IsOSPlatform Runtime.InteropServices.OSPlatform.Windows ->
            TerminalInput.system ()
        | None -> Tty.input None (env "TERM") readLine

    /// The real process: its environment, terminals, stdin and console size. Keys come from the controlling
    /// terminal, not stdin (see `keys`).
    let system () : Ports =
        let size = Terminal.stderr ()
        let terminal = Tty.open' ()
        let keys = keys terminal
        { Env = env
          OutTty = Terminal.isOutputTty ()
          ErrTty = Terminal.isErrorTty ()
          StdinTty = Terminal.isInputTty ()
          ReadLine = readLine
          Keys = keys
          FullScreen = Host.controlling
          Width = size.Width
          Height = size.Height
          Now = fun () -> DateTime.Now
          OnResize = Terminal.watchResize
          IsWindows = Runtime.InteropServices.RuntimeInformation.IsOSPlatform Runtime.InteropServices.OSPlatform.Windows
          Launch = launch
          Spawn = spawn
          Ticker = Driver.every 80
          Clock = Driver.systemClock
          Interrupted = fun () -> keys.IsInputTty && Interrupt.within 100
          Config =
            let loaded = lazy (Settings.load readFile env (Flap.Dirs.currentOs ()))
            fun () -> loaded.Force()
          Files = FileSystem.system (isWindows ())
          ReadBytes = readBytes
          AskTerminal =
            fun query isComplete ->
                terminal |> Option.bind (fun t -> Tty.askTerminal t query isComplete) }
