/// The Flap sample: a tour of most of Flap and Flap.Console. Run it with no arguments for a menu (`ui`, the default
/// command), or run a command directly:
///   sample greet --name Ada --loud        (settings from flags, SAMPLE_GREET_NAME, sample.yaml or defaults)
///   sample demo charts --theme winter     (tables, layouts, charts, progress and spinners; `--ascii`, `-o json`)
///   sample values --timeout 5s --port 80  (typed values: durations, sizes, ports, `-` for stdin)
///   sample hello --who Ada                (also runs as a program called `hello`)
///   sample completion zsh                 (a completion script)
module Sample.Program

open Flap
open Flap.Console

/// The theme named by `--theme NAME` or `--theme=NAME` in the arguments. Help and errors are drawn while the
/// command line is parsed, so the theme has to be known before parsing: look for it in `argv` first.
let themeFromArgs (argv: string list) : Theme option =
    let rec go (args: string list) =
        match args with
        | "--theme" :: name :: _ -> Theme.tryFind name
        | a :: rest ->
            if a.StartsWith "--theme=" then Theme.tryFind (a.Substring 8) else go rest
        | [] -> None
    go argv

/// The language named by `--lang CODE` or `--lang=CODE` in the arguments (`en`, `nl`, `de`). Like the theme, it has
/// to be known before parsing: help and errors are worded while the command line is parsed.
let langFromArgs (argv: string list) : Messages option =
    let rec go (args: string list) =
        match args with
        | "--lang" :: code :: _ -> Messages.tryFind code
        | a :: rest ->
            if a.StartsWith "--lang=" then Messages.tryFind (a.Substring 7) else go rest
        | [] -> None
    go argv

let env (name: string) : string option =
    match System.Environment.GetEnvironmentVariable name with
    | null -> None
    | v -> Some v

// ---- Global options: how everything looks. Global, so `sample demo --ascii` and `sample --ascii demo` both work. ----

// `sample --theme winter --help`, or SAMPLE_THEME=winter: the colours of help, errors, prompts and demos
let theme =
    Arg.create "theme" |> Arg.long "theme" |> Arg.noConfig |> Arg.valueName "NAME" |> Arg.possibleValues Theme.names |> Arg.ignoreCase
    |> Arg.global' |> Arg.help "Colour theme for help, errors and demos (or set SAMPLE_THEME)"

// `sample --lang nl --help`, or SAMPLE_LANG=nl: the language of Flap's own text
let lang =
    Arg.create "lang" |> Arg.long "lang" |> Arg.noConfig |> Arg.valueName "CODE" |> Arg.possibleValues Messages.names |> Arg.ignoreCase
    |> Arg.global' |> Arg.help "Language of help and errors (or set SAMPLE_LANG; the default follows LANG)"

let ascii = Arg.create "ascii" |> Arg.long "ascii" |> Arg.flag |> Arg.global' |> Arg.help "Draw with ASCII symbols and borders"

let hyperlinks =
    Arg.create "hyperlinks" |> Arg.long "hyperlinks" |> Arg.valueName "WHEN" |> Arg.possibleValues [ "auto"; "always"; "never" ] |> Arg.defaultValue "auto"
    |> Arg.global' |> Arg.help "Write hyperlinks (auto detects the terminal)"

// `--output table|json|yaml|csv|tsv|markdown`: the same rows in the format a script or a person wants.
let output =
    Arg.create "output" |> Arg.short 'o' |> Arg.long "output" |> Arg.possibleValues Output.names |> Arg.defaultValue "table"
    |> Arg.global' |> Arg.help "Format of data: the demo table and `values`" |> Arg.typedWith Output.parser

let showSources =
    Arg.create "show-sources" |> Arg.long "show-sources" |> Arg.flag |> Arg.noConfig |> Arg.global'
    |> Arg.help "Also print where each value came from: command line, environment, config file or default"

// ---- Commands ----

let times = Arg.create "times" |> Arg.short 't' |> Arg.long "times" |> Arg.defaultValue "1" |> Arg.help "How many times" |> Arg.typed (Value.int |> Value.range 1 100)

/// Settings from the command line, the environment (SAMPLE_GREET_NAME), a config file (`greet:` in `sample.yaml`)
/// or a default, in that order.
let greet =
    Command.create "greet"
    |> Command.about "Greet someone"
    |> Command.arg (Arg.create "name" |> Arg.short 'n' |> Arg.long "name" |> Arg.help "Who to greet" |> Arg.defaultValue "world")
    // `--shout` and `-L` are other spellings of `--loud` (`-L` is listed in help, `--shout` is not); `--no-loud`
    // turns it off again, also when the config file turns it on
    |> Command.arg (Arg.create "loud" |> Arg.short 'l' |> Arg.long "loud" |> Arg.visibleShortAlias 'L' |> Arg.hiddenAlias "shout" |> Arg.flag |> Arg.negatable |> Arg.help "Shout")
    |> Command.argKey times
    |> Command.example "sample greet --name Ada --loud" "HELLO, ADA!"
    |> Command.example "SAMPLE_GREET_NAME=Bo sample greet" "the name from the environment"

let demo =
    Command.create "demo"
    |> Command.about "Show what Flap.Console draws: tables, layouts, charts, progress bars and spinners"
    |> Command.arg (
        Arg.create "which" |> Arg.positional 1 |> Arg.valueName "DEMO" |> Arg.possibleValues Demos.names |> Arg.keepOrder |> Arg.defaultValue "all" |> Arg.noConfig
        |> Arg.help "The demo to show"
    )
    |> Command.arg (Arg.create "html" |> Arg.long "html" |> Arg.valueName "FILE" |> Arg.valueHint FilePath |> Arg.noEnv |> Arg.noConfig |> Arg.help "Save the drawings as a standalone HTML page (a recording terminal, in the theme's colours)")
    |> Command.example "sample demo charts --theme cyberpunk" "the charts, in another theme"
    |> Command.example "sample demo table -o json" "the demo table as JSON"
    |> Command.example "sample demo --ascii --html demo.html" "everything, with ASCII glyphs, saved as a page"

// The value parsers: a duration (`5s`, `1h30m`), a byte size (`10MB`, `1.5GiB`), a port in a range, and a file or `-` for stdin.
let timeout = Arg.create "timeout" |> Arg.long "timeout" |> Arg.help "Wait at most this long, e.g. 5s, 250ms, 1h30m" |> Arg.typedWith Value.Described.duration
let maxSize = Arg.create "max-size" |> Arg.long "max-size" |> Arg.help "Largest input to read, e.g. 10MB, 1.5GiB, 512k" |> Arg.typedWith Value.Described.size
let port = Arg.create "port" |> Arg.long "port" |> Arg.valueName "PORT" |> Arg.defaultTyped string 8080 |> Arg.help "Port to listen on" |> Arg.typed (Value.uint |> Value.map int |> Value.range 1 65535)
let input = Arg.create "input" |> Arg.short 'i' |> Arg.long "input" |> Arg.help "Read this file, or - for standard input" |> Arg.typedWith Value.Described.fileOrStdin

let values =
    Command.create "values"
    |> Command.about "Parse typed values and print them (as a table, or JSON with -o json)"
    |> Command.argKey timeout
    |> Command.argKey maxSize
    |> Command.argKey port
    |> Command.argKey input
    // completion directives: keep this order instead of sorting; complete `key=` without a trailing space
    |> Command.arg (Arg.create "level" |> Arg.long "level" |> Arg.possibleValues [ "trace"; "debug"; "info" ] |> Arg.keepOrder |> Arg.help "Log level")
    |> Command.arg (Arg.create "set" |> Arg.long "set" |> Arg.completerValues (fun _ -> [ "name="; "mode=" ]) |> Arg.noSpace |> Arg.noFileFallback |> Arg.help "key=value")
    // a completer that sees the args typed so far: `sample values --remote upstream --branch <TAB>`
    |> Command.arg (Arg.create "remote" |> Arg.long "remote" |> Arg.possibleValues [ "origin"; "upstream" ] |> Arg.help "Remote to use")
    |> Command.arg (
        Arg.create "branch" |> Arg.long "branch" |> Arg.help "Branch on the remote"
        |> Arg.completerValuesWith (fun ctx ->
            (match CompletionContext.tryString "remote" ctx with
             | Some "upstream" -> [ "main"; "release" ]
             | _ -> [ "main"; "develop" ])
            |> List.filter (fun b -> b.StartsWith ctx.Word))
    )
    |> Command.example "sample values --timeout 1h30m --max-size 1.5GiB --port 80" "durations, sizes and a port"
    |> Command.example "echo hi | sample values -i - -o json" "read stdin, print JSON"

// `hello` is also a program of its own: a symlink called `hello` to this binary runs `sample hello` (busybox style)
let hello =
    Command.create "hello"
    |> Command.about "Say hello (also runs as a program called hello)"
    |> Command.arg (Arg.create "who" |> Arg.long "who" |> Arg.defaultValue "world" |> Arg.help "Whom to greet")

let ui = Command.create "ui" |> Command.about "Pick a command from a menu and run it"

let root =
    Command.create "sample"
    |> Command.version "0.2.0"
    |> Command.about "Flap sample (Native AOT). Run it with no arguments for a menu."
    |> Command.showConfigKeys
    |> Command.arg theme
    |> Command.arg lang
    |> Command.arg ascii
    |> Command.arg hyperlinks
    |> Command.argKey output
    |> Command.arg showSources
    // `--config FILE` (or SAMPLE_CONFIG): only .json, .yaml and .yml files (and directories) are completed
    |> Command.arg Arg.configFile
    // `sample --generate-docs docs/` writes the man pages, Markdown docs and JSON spec (hidden: it is for the maintainer, not the user)
    |> Command.arg (Arg.create "docs" |> Arg.long "generate-docs" |> Arg.valueName "DIR" |> Arg.valueHint DirPath |> Arg.hidden |> Arg.noEnv |> Arg.noConfig |> Arg.help "Write the man pages, Markdown docs and JSON spec to DIR")
    // `sample --the winter` for `--theme`, `sample comp bash` for `completion bash`
    |> Command.inferLongArgs
    |> Command.inferSubcommands
    |> Command.subcommand greet
    |> Command.subcommand demo
    |> Command.subcommand values
    |> Command.subcommand hello
    // `sample` on its own is `sample ui`
    |> Command.subcommand ui
    |> Command.defaultSubcommand "ui"

// ---- Running the commands ----

/// Writes the app's own documentation into `dir`. Flap's generators are pure; writing the files is the app's job.
let generateDocs (dir: string) (app: App) =
    System.IO.Directory.CreateDirectory dir |> ignore
    let write (name: string) (content: string) =
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, name), content)
    // The date is an input so the same command always gives the same page; here it is today's.
    let date = System.DateTime.UtcNow.ToString "yyyy-MM-dd"
    for name, page in Docs.manPages (ManOptions.create date) app do
        write name page
    // One Markdown reference, and the same as a file per command (for a docs folder).
    write "sample.md" (Docs.markdown MarkdownOptions.create app)
    // The command tree as JSON, for completion engines and AI agents.
    write "sample.json" (Docs.spec SpecOptions.create app)
    for name, doc in Docs.markdownFiles MarkdownOptions.create app do
        write ("md-" + name) doc
    System.Console.Error.WriteLine("wrote the docs to " + dir)

/// The matches that hold a global option: the command it was given on. A global given before the subcommand
/// (`sample -o json values`) is kept in the root's matches, while the subcommand only has its default.
let globalIn (root: Matches) (sub: Matches) (id: string) : Matches =
    let given (m: Matches) =
        match Matches.valueSource id m with
        | Some DefaultValue
        | None -> false
        | Some _ -> true
    if given sub then sub elif given root then root else sub

/// How to draw, from the global options of the command line.
let lookOf (theme: Theme) (root: Matches) (sub: Matches) : Demos.Look =
    let at = globalIn root sub
    { Theme = theme
      Glyphs = if Matches.flag "ascii" (at "ascii") then Some GlyphSet.Ascii else None
      Links =
        match Matches.getString "hyperlinks" (at "hyperlinks") with
        | "always" -> Some true
        | "never" -> Some false
        | _ -> None
      Format = Matches.get output (at "output") }

/// Rows of data in the `--output` format: a table on screen, or JSON (highlighted on a terminal), YAML, CSV, ...
let printData (look: Demos.Look) (table: Flap.Console.Table) =
    let term = Terminal.system () |> Terminal.withTheme look.Theme |> fun t -> match look.Glyphs with Some g -> Terminal.withGlyphs g t | None -> t
    match look.Format with
    | OutputFormat.Json -> term.Write(JsonHighlight.renderThemed look.Theme term.ColourLevel (Output.render OutputFormat.Json (term.Width()) table) + "\n")
    | OutputFormat.Table -> term.Write(Flap.Console.Table.renderThemed look.Theme term.ColourLevel (table |> Flap.Console.Table.border Border.rounded |> Flap.Console.Table.forGlyphs term.Glyphs) (term.Width()) + "\n")
    | format -> term.Write(Output.renderFor term.Glyphs format (term.Width()) table + "\n")

let runGreet (m: Matches) =
    let msg = "Hello, " + Matches.getString "name" m + "!"
    for _ in 1 .. Matches.get times m do
        System.Console.WriteLine(if Matches.flag "loud" m then msg.ToUpperInvariant() else msg)
    0

let runValues (look: Demos.Look) (m: Matches) =
    // The parser only says `-` or a path; reading stdin happens here, at the edge.
    let read =
        Matches.tryGet input m
        |> Option.map (fun i ->
            let text = Input.readAllText i
            let limit = Matches.tryGet maxSize m |> Option.defaultValue System.Int64.MaxValue
            string text.Length + " characters" + (if int64 text.Length > limit then " (over --max-size)" else ""))

    let rows =
        [ "timeout", Matches.tryGet timeout m |> Option.map (fun t -> string t.TotalSeconds + "s")
          "max-size", Matches.tryGet maxSize m |> Option.map (fun b -> string b + " bytes")
          "port", Some(string (Matches.get port m))
          "input", read
          "level", Matches.tryString "level" m
          "set", Matches.tryString "set" m
          "remote", Matches.tryString "remote" m
          "branch", Matches.tryString "branch" m ]
        |> List.choose (fun (k, v) -> v |> Option.map (fun v -> [ Cell.text k; Cell.text v ]))

    Flap.Console.Table.empty
    |> Flap.Console.Table.column "Setting"
    |> Flap.Console.Table.column "Value"
    |> Flap.Console.Table.key 0 "setting"
    |> Flap.Console.Table.key 1 "value"
    |> fun t -> List.fold (fun t r -> Flap.Console.Table.rowOf r t) t rows
    |> printData look
    0

/// `--show-sources`: where each value of the command came from, on stderr so it does not mix with the output.
let printSources (m: Matches) =
    for KeyValue(id, source) in m.Sources do
        let from =
            match source with
            | CommandLine -> "command line"
            | EnvVar -> "environment"
            | Config origin -> "config " + origin
            | DefaultValue -> "default"
        let value = Matches.getMany id m |> String.concat ","
        System.Console.Error.WriteLine("  " + id + " = " + value + "  (" + from + ")")

/// The process's I/O, built from Flap's public parts instead of `App.parseWithConfigFiles`, because that one exits the
/// process after `--help` or an error. `App.parseIn` returns `Error code` instead, so the menu keeps running.
let private io (outTty: bool) : RunIo =
    { Env = env
      Out = fun s -> System.Console.Out.Write s
      Err = fun s -> System.Console.Error.Write s
      OutTty = outTty
      ErrTty = Terminal.isErrorTty ()
      // Only handlers listen for Ctrl+C, and this sample dispatches without them.
      OnInterrupt = fun _ -> ignore
      Exit = exit }

/// `@file` words (`sample @args.txt`, one argument per line) read real files.
let private readFile (path: string) : string option =
    if System.IO.File.Exists path then Some(System.IO.File.ReadAllText path) else None

/// Parse `argv` with config files: /etc/sample, ~/.config/sample, then `sample.yaml` or `sample.json` in the current
/// directory; `--config FILE` (or SAMPLE_CONFIG) is read last. Command line > env > config > default.
let parseArgs (app: App) (argv: string list) : Result<Matches, int> =
    let outTty = Terminal.isOutputTty ()
    // Called through a symlink named `hello`, the app is the applet (`App.multicall`).
    let app = app |> App.forProgram (System.Environment.GetCommandLineArgs().[0])
    // Help wraps to the terminal, at most 100 columns.
    let app = if outTty then app |> App.helpWidth (min 100 ((Terminal.system ()).Width())) else app
    let search = ConfigSearch.defaultFor "sample" |> ConfigSearch.layer [ "sample.yaml"; "sample.json" ]
    let config, problems = ConfigSearch.load (App.explicitConfigPath env search.ExplicitArg argv app) search
    let input =
        ParseInput.defaults
        |> ParseInput.withResponseFiles readFile
        |> ParseInput.withConfig config
        |> ParseInput.withConfigProblems (problems |> List.map ConfigError.render)
    App.parseIn (io outTty) input argv app

/// The whole program for one command line. The menu calls it again with the command line it builds.
let rec run (argv: string list) : int =
    // The language of Flap's own text (help headings, errors, tips): `--lang nl`, then `SAMPLE_LANG`, then the
    // locale (LC_ALL, LC_MESSAGES, LANG), then English. Chosen here, at the edge, never inside the parse.
    let messages =
        langFromArgs argv
        |> Option.orElse (env "SAMPLE_LANG" |> Option.bind Messages.tryFind)
        |> Option.defaultWith (fun () -> Messages.fromLocale env)

    // The settings only the whole program has go on the `App`, once the tree is complete.
    let app =
        root
        |> App.ofCommand
        // set before `withCompletionCommand`, which words its own help when it is added
        |> App.messages messages
        // SAMPLE_GREET_NAME for `greet --name` and so on
        |> App.envPrefix "SAMPLE"
        |> App.configUnknownKeys UnknownConfigKeys.Warn
        // `sample completion <shell>` prints a completion script; `--instructions` says how to install it
        |> App.withCompletionCommand
        // `sample @args.txt`: one argument per line (`@@x` is a literal `@x`)
        |> App.responseFiles "@"
        // a symlink called `hello` to this binary runs `sample hello`
        |> App.multicall

    // `--theme` wins over `SAMPLE_THEME`, which `App.themeFromEnv` reads for help and errors.
    let fromArgs = themeFromArgs argv
    let app =
        match fromArgs with
        | Some t -> app |> App.theme t
        | None -> app |> App.themeFromEnv "SAMPLE_THEME"
    let theme =
        fromArgs
        |> Option.orElse (env "SAMPLE_THEME" |> Option.bind Theme.tryFind)
        |> Option.defaultValue Theme.defaultTheme

    match parseArgs app argv with
    // help, version, a completion script or an error was printed
    | Error code -> code
    | Ok m when Matches.tryString "docs" m |> Option.isSome ->
        generateDocs (Matches.getString "docs" m) app
        0
    // Called as `hello` the matches are those of the applet (its own root).
    | Ok m when m.CommandName = "hello" ->
        System.Console.WriteLine("Hello from the hello applet, " + Matches.getString "who" m + "!")
        0
    | Ok m ->
        match Matches.subcommand m with
        | Some("ui", sub) ->
            let at = globalIn m sub
            let initial: Menu.Settings =
                { Theme = Matches.tryString "theme" (at "theme")
                  Lang = Matches.tryString "lang" (at "lang")
                  Ascii = Matches.flag "ascii" (at "ascii")
                  Output = Matches.getString "output" (at "output")
                  Hyperlinks = Matches.getString "hyperlinks" (at "hyperlinks")
                  ShowSources = Matches.flag "show-sources" (at "show-sources") }

            match Menu.run initial theme run with
            | Menu.Outcome.Exited code -> code
            // `sample ui` asked for the menu, so no terminal is an error; plain `sample` (as in `sample | cat`) prints help.
            | Menu.Outcome.NoTerminal when List.contains "ui" argv ->
                System.Console.Error.WriteLine "error: 'sample ui' needs a terminal; run a command instead (see 'sample --help')"
                2
            | Menu.Outcome.NoTerminal -> run (argv @ [ "--help" ])
        | Some(name, sub) ->
            let code =
                match name with
                | "greet" -> runGreet sub
                | "demo" ->
                    Demos.run (lookOf theme m sub) (Matches.getString "which" sub) (Matches.tryString "html" sub)
                    0
                | "values" -> runValues (lookOf theme m sub) sub
                | _ ->
                    System.Console.WriteLine("Hello from the hello applet, " + Matches.getString "who" sub + "!")
                    0
            if Matches.flag "show-sources" (globalIn m sub "show-sources") then printSources sub
            code
        | None -> 0

[<EntryPoint>]
let main argv = run (List.ofArray argv)
