namespace Flap.Cli

open System
open Flap.Console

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
      Launch: string -> string list -> Result<Launched, string> }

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

    let private readLine () : string option =
        match Console.In.ReadLine() with
        | null -> None
        | line -> Some line

    /// Where keys come from. On Unix, the controlling terminal (`/dev/tty`, see `Tty`) whether or not stdin is
    /// one, so `ls | flap choose` reads data from stdin and keys from the person; with no controlling terminal
    /// (`setsid`, a daemon, most CI) `IsInputTty` is false and prompts are non-interactive. On Windows,
    /// `TerminalInput.system ()`: `Console.ReadKey` reads the console only when stdin is not redirected, so a piped
    /// stdin means no keys there yet (reading `CONIN$` is not implemented).
    let private keys () : TerminalInput =
        match Tty.open' () with
        | Some terminal -> Tty.input (Some terminal) (env "TERM") readLine
        | None when Runtime.InteropServices.RuntimeInformation.IsOSPlatform Runtime.InteropServices.OSPlatform.Windows ->
            TerminalInput.system ()
        | None -> Tty.input None (env "TERM") readLine

    /// The real process: its environment, terminals, stdin and console size. Keys come from the controlling
    /// terminal, not stdin (see `keys`).
    let system () : Ports =
        let size = Terminal.stderr ()
        { Env = env
          OutTty = Terminal.isOutputTty ()
          ErrTty = Terminal.isErrorTty ()
          StdinTty = Terminal.isInputTty ()
          ReadLine = readLine
          Keys = keys ()
          Width = size.Width
          Height = size.Height
          Now = fun () -> DateTime.Now
          OnResize = Terminal.watchResize
          IsWindows = Runtime.InteropServices.RuntimeInformation.IsOSPlatform Runtime.InteropServices.OSPlatform.Windows
          Launch = launch }
