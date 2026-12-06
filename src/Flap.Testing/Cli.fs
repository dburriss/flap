namespace Flap.Testing

open System.Text
open Flap
open Flap.Console

/// What a test fixes about the world a command runs in, so its output is the same on every machine.
type CliOptions =
    { /// Environment variables (the process environment is never read).
      Env: (string * string) list
      /// The width help is wrapped to.
      Width: int
      /// How many colours help, errors and tips use. `NoColour` (the default) gives plain text.
      Colour: ColourLevel
      /// Replace the command's theme; `None` keeps the command's own.
      Theme: Theme option
      /// What `Terminal`-aware handlers see for stdout.
      OutTty: bool
      /// What `Terminal`-aware handlers see for stderr.
      ErrTty: bool }

/// What a run produced.
type CliResult =
    { ExitCode: int
      /// Everything written to stdout, exactly as written.
      Stdout: string
      /// Everything written to stderr, exactly as written.
      Stderr: string
      /// The pure parse of the same command line: the `Matches`, or the `ParseError` (help and version
      /// included). Look here for what a handler would have been given.
      Parsed: Result<Matches, ParseError> }

/// Raised by `RunIo.Exit` during a test run (the second Ctrl+C path); `Cli.run` turns it into the exit code.
exception CliExit of code: int

/// Run a Flap command in memory: argv in, exit code, stdout, stderr and matches out. Nothing touches the process:
/// the environment, terminal width, colour and theme are inputs, so a test gives the same answer everywhere.
/// Knows nothing about test frameworks.
module Cli =

    /// 80 columns, no colour, the command's own theme, an empty environment, not a terminal.
    let defaults : CliOptions =
        { Env = []
          Width = 80
          Colour = NoColour
          Theme = None
          OutTty = false
          ErrTty = false }

    /// Add environment variables (a later one replaces an earlier one with the same name).
    let withEnv (vars: (string * string) list) (o: CliOptions) : CliOptions = { o with Env = o.Env @ vars }

    /// The width help is wrapped to (unless the command sets `Command.helpWidth`).
    let withWidth (width: int) (o: CliOptions) : CliOptions = { o with Width = width }

    /// The colour level of help, errors and tips: `NoColour`, `Colour16`, `Colour256` or `TrueColour`.
    let withColour (level: ColourLevel) (o: CliOptions) : CliOptions = { o with Colour = level }

    /// Run with this theme instead of the command's.
    let withTheme (theme: Theme) (o: CliOptions) : CliOptions = { o with Theme = Some theme }

    /// Make stdout and stderr look like terminals to the handler.
    let withTty (o: CliOptions) : CliOptions = { o with OutTty = true; ErrTty = true }

    // The environment the command sees: the colour level is expressed the way a real terminal would (so the
    // library's own detection gives that level), then the variables the test set win.
    let private envOf (o: CliOptions) : string -> string option =
        let level =
            match o.Colour with
            | NoColour -> []
            | Colour16 -> [ "TERM", "xterm" ]
            | Colour256 -> [ "TERM", "xterm-256color" ]
            | TrueColour -> [ "COLORTERM", "truecolor" ]
        let vars = Map.ofList (level @ o.Env)
        fun name -> Map.tryFind name vars

    let private prepare (o: CliOptions) (cmd: Command) : Command =
        { cmd with
            Colour = (if o.Colour = NoColour then ColourChoice.Never else ColourChoice.Always)
            Theme = (match o.Theme with Some t -> t | None -> cmd.Theme)
            HelpWidth = (match cmd.HelpWidth with None -> Some o.Width | w -> w) }

    /// Parse without running anything, in the same world as `run`: the `Matches`, or the `ParseError`.
    let parse (o: CliOptions) (argv: string list) (cmd: Command) : Result<Matches, ParseError> =
        Command.tryParseIn (ParseInput.defaults |> ParseInput.withEnv (envOf o)) argv (prepare o cmd)

    /// `parse` with config values layered under the command line and the environment.
    let parseWith (config: Config) (o: CliOptions) (argv: string list) (cmd: Command) : Result<Matches, ParseError> =
        Command.tryParseIn (ParseInput.defaults |> ParseInput.withEnv (envOf o) |> ParseInput.withConfig config) argv (prepare o cmd)

    /// Run the command like `Command.run` would, with the world `o` describes: help, version and errors are
    /// printed to the captured streams, the handler runs (middleware, async handlers and exit codes as in
    /// production), and nothing leaves the process. Never throws for a failing command: look at `ExitCode`.
    let run (o: CliOptions) (argv: string list) (cmd: Command) : CliResult =
        let out = StringBuilder()
        let err = StringBuilder()
        let cmd = prepare o cmd
        let env = envOf o
        let io : RunIo =
            { Env = env
              Out = fun s -> out.Append s |> ignore
              Err = fun s -> err.Append s |> ignore
              OutTty = o.OutTty
              ErrTty = o.ErrTty
              OnInterrupt = fun _ -> (fun () -> ())
              Exit = fun code -> raise (CliExit code) }
        let code =
            try
                Command.runWith io argv cmd
            with CliExit c ->
                c
        { ExitCode = code
          Stdout = out.ToString()
          Stderr = err.ToString()
          Parsed = Command.tryParseIn (ParseInput.defaults |> ParseInput.withEnv env) argv cmd }
