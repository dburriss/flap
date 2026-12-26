/// One world for a `flap` test: the same environment, width and terminals for the parser (`Flap.Testing`'s
/// `Cli.run`) and for the ports the handlers read. `Cli.run` gives a handler captured stdout and stderr and a fixed
/// environment for parsing, but a handler cannot see that environment, whether stderr or stdin is a terminal, or
/// stdin itself: those come from `Ports`, so a test builds both from one `World`.
module Flap.Cli.Tests.TestCli

open Flap
open Flap.Console
open Flap.Testing
open Flap.Cli

type World =
    { /// Environment variables, for the parser and the ports alike.
      Env: (string * string) list
      Width: int
      Height: int
      /// The clock: what `Ports.Now` returns.
      Now: System.DateTime
      OutTty: bool
      ErrTty: bool
      /// Whether keys can be read (a terminal to ask on).
      KeysTty: bool
      /// The keys a prompt will read.
      Keys: Key list
      /// Whether stdin is a terminal (no data piped in).
      StdinTty: bool
      /// The lines piped in on stdin.
      Stdin: string list
      /// What `Ports.Launch` does.
      Launch: string -> string list -> Result<Launched, string>
      /// What `Ports.Spawn` does.
      Spawn: LaunchSpec -> Result<Spawned, LaunchFailure>
      /// Whether a Ctrl+C arrived as stdin ended: what `Ports.Interrupted` returns.
      Interrupted: bool
      /// The files there are, by path, with their text: what the config search finds (Linux paths).
      Files: (string * string) list
      /// The keys a full-screen view reads, as the bytes a terminal sends; `None` when there is no controlling
      /// terminal.
      Screen: string option
      /// The working directory `flap file` starts in.
      Cwd: string
      /// The directories `flap file` can browse, by absolute path: their entries, or why they cannot be read.
      Tree: Map<string, Result<Entry list, string>>
      /// The files `Ports.ReadBytes` finds, by path.
      Binary: Map<string, byte[]>
      /// What `Ports.ReadBytes` reads from stdin.
      StdinBytes: byte[]
      /// The terminal's answer to `Ports.AskTerminal`, given the query; `None` when it cannot be asked.
      Answer: string -> string option }

/// No terminals, an empty environment, 80 by 24, no stdin, and no program can be started.
let world : World =
    { Env = []
      Width = 80
      Height = 24
      Now = System.DateTime(2026, 12, 24, 10, 0, 0)
      OutTty = false
      ErrTty = false
      KeysTty = false
      Keys = []
      StdinTty = false
      Stdin = []
      Launch = fun program _ -> Error(program + ": not available in tests")
      Spawn = fun spec -> Error(LaunchFailure.CannotRun(spec.Program, "not available in tests"))
      Interrupted = false
      Files = []
      Screen = None
      Cwd = "/work"
      Tree = Map.empty
      Binary = Map.empty
      StdinBytes = [||]
      Answer = fun _ -> None }

let withEnv (vars: (string * string) list) (w: World) : World = { w with Env = w.Env @ vars }

/// Every stream a terminal: a person at the keyboard.
let withTty (w: World) : World =
    { w with
        OutTty = true
        ErrTty = true
        KeysTty = true
        StdinTty = true }

let withStdin (lines: string list) (w: World) : World = { w with Stdin = lines; StdinTty = false }

let withKeys (keys: Key list) (w: World) : World = { w with Keys = keys }

/// A controlling terminal for full-screen views, on which these bytes are typed (then it ends).
let withScreenKeys (typed: string) (w: World) : World = { w with Screen = Some typed }

/// The host of a full-screen view in this world: the real loop on the terminal given, keys scripted, raw mode a
/// no-op, and the facts of the test process (CI, redirected streams) left out.
let private fullScreen (w: World) (term: Terminal) : Flap.Tui.Host option =
    w.Screen
    |> Option.map (fun typed ->
        let keys () = Flap.Tui.InputSource.scripted [ Flap.Tui.ScriptStep.Bytes(System.Text.Encoding.UTF8.GetBytes typed) ]
        let host = Flap.Tui.Host.ofTerminalWith term keys (fun () -> Ok ignore)
        { host with
            Environment =
                { StdinIsTerminal = true
                  OutputIsTerminal = term.IsTty
                  Ci = false
                  Term = Some "xterm-256color" } })

/// A file at `path` with this text (a config file for the search to find).
let withFile (path: string) (text: string) (w: World) : World = { w with Files = w.Files @ [ path, text ] }

/// A file, a directory or a link in a fake tree.
let file (name: string) (size: int64) : Entry =
    { Name = name
      Kind = EntryKind.File
      Size = Some size
      Mode = Some(enum<System.IO.UnixFileMode> 0o644)
      Link = None
      Hidden = name.StartsWith '.'
      Error = None }

let dir (name: string) : Entry =
    { file name 0L with Kind = EntryKind.Directory; Size = None; Mode = Some(enum<System.IO.UnixFileMode> 0o755) }

let link (target: string) (e: Entry) : Entry = { e with Link = Some target }

/// These directories to browse.
let withTree (dirs: (string * Result<Entry list, string>) list) (w: World) : World = { w with Tree = Map.ofList dirs }

let private fileSystem (w: World) : FileSystem =
    { Current = fun () -> w.Cwd
      List = fun path -> Map.tryFind path w.Tree |> Option.defaultValue (Error "not found")
      Find =
        fun path ->
            match System.IO.Path.GetDirectoryName path with
            | null -> Some(dir path)
            | parent ->
                match Map.tryFind parent w.Tree with
                | Some(Ok entries) -> entries |> List.tryFind (fun e -> e.Name = System.IO.Path.GetFileName path)
                | _ -> if w.Tree.ContainsKey path then Some(dir (System.IO.Path.GetFileName path)) else None }

/// The ports a handler gets in this world.
let ports (w: World) : Ports =
    let vars = Map.ofList w.Env
    let lines = ref w.Stdin
    { Env = fun name -> Map.tryFind name vars
      OutTty = w.OutTty
      ErrTty = w.ErrTty
      StdinTty = w.StdinTty
      ReadLine =
        fun () ->
            match lines.Value with
            | l :: rest ->
                lines.Value <- rest
                Some l
            | [] -> None
      Keys = TerminalInput.scripted w.KeysTty w.Keys []
      FullScreen = fullScreen w
      Width = fun () -> w.Width
      Height = fun () -> w.Height
      Now = fun () -> w.Now
      OnResize = Terminal.noResize
      IsWindows = false
      Launch = w.Launch
      Spawn = w.Spawn
      Ticker = fun _ -> { new System.IDisposable with member _.Dispose() = () }
      Clock = fun () -> 0L
      Interrupted = fun () -> w.Interrupted
      Config =
        let files = Map.ofList w.Files
        fun () -> Settings.load (fun path -> Map.tryFind path files) (fun name -> Map.tryFind name vars) Os.Linux
      Files = fileSystem w
      ReadBytes =
        fun path ->
            match path with
            | None -> Ok w.StdinBytes
            | Some p ->
                match Map.tryFind p w.Binary with
                | Some b -> Ok b
                | None -> Error "not found"
      AskTerminal = fun query _ -> w.Answer query }

/// The `Cli.run` options of this world (no colour level forced: colour is decided from the ports).
let options (w: World) : CliOptions =
    { (Cli.defaults |> Cli.withEnv w.Env |> Cli.withWidth w.Width) with
        OutTty = w.OutTty
        ErrTty = w.ErrTty }

/// Run `flap` (or `flap` with test commands added, see `withCommand`) in this world.
let run (w: World) (argv: string list) (app: Ports -> App) : CliResult = Cli.run (options w) argv (app (ports w))

/// The `flap` app with a test-only subcommand added, built from the same ports: for exercising the handler
/// plumbing before real commands exist, without shipping a fake command.
let withCommand (command: Ports -> Command) (ports: Ports) : App =
    Flap.Cli.Cli.app ports |> App.map (Command.subcommand (command ports))

/// The flags with nothing given.
let noFlags : Flags =
    { Theme = None
      NoColor = false
      Ascii = false
      Width = None
      NonInteractive = false
      Settings = Settings.empty }

let levelName (level: ColourLevel) : string =
    match level with
    | NoColour -> "none"
    | Colour16 -> "16"
    | Colour256 -> "256"
    | TrueColour -> "true"

let glyphName (g: GlyphSet) : string =
    match g with
    | GlyphSet.Unicode -> "unicode"
    | GlyphSet.Ascii -> "ascii"

/// Whether the text holds an escape sequence.
let hasEscape (text: string) : bool = text.Contains "\u001b"
