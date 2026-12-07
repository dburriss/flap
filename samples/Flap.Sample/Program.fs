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

/// The demo table. Each status has a display string (coloured) and a raw value (plain), so `--output json`
/// gets `"done"` and not an escape sequence; the elapsed time is a number for JSON and CSV, `1.5s` on screen.
let demoTable (theme: Theme) (level: ColourLevel) : Flap.Console.Table =
    let status = Cell.text "done" |> Cell.withDisplay (Theme.paint level theme ThemeElement.Success "done")
    let elapsed (ms: int64) = Cell.int ms |> Cell.withDisplay (string (float ms / 1000.0) + "s")

    Flap.Console.Table.empty
    |> Flap.Console.Table.column "Feature"
    |> Flap.Console.Table.column "Status"
    |> Flap.Console.Table.column "Elapsed"
    |> Flap.Console.Table.key 2 "elapsed_ms"
    |> Flap.Console.Table.alignAs 2 Right
    |> Flap.Console.Table.rowOf [ Cell.text "Tables"; status; elapsed 1500L ]
    |> Flap.Console.Table.rowOf [ Cell.text "Progress bars"; status; elapsed 250L ]
    |> Flap.Console.Table.rowOf [ Cell.text "Spinners"; status; elapsed 40L ]

/// Layout pieces composed: a tree inside a titled panel next to a list in another, under a divider. Each piece is
/// drawn for the width it has; the theme styles borders, titles and marks.
let layoutDemo (theme: Theme) (level: ColourLevel) (glyphs: GlyphSet) (width: int) : string =
    let deps =
        Tree.node "Flap 0.0.2"
            [ Tree.node "Flap.Console 0.0.2" [ Tree.leaf "Width"; Tree.leaf "Table"; Tree.leaf "Panel" ]
              Tree.leaf "Flexi.Json 0.2.1"
              Tree.leaf "Flexi.Yaml 0.2.1" ]

    let steps = Bullets.ofStrings [ "restore"; "build"; "test"; "publish" ]
    let total = max 40 (min 80 width)
    let right = 18
    let left = total - right - 2

    let tree =
        Panel.contentWith (fun w -> Tree.renderThemed theme level (TreeOptions.defaults |> TreeOptions.forGlyphs glyphs) [ deps ] w)
        |> Panel.title "Dependencies"
        |> Panel.subtitle "4 packages"
        |> Panel.subtitleAlign Right
        |> Panel.border Border.rounded
        |> Panel.padding 0 1
        |> Panel.forGlyphs glyphs

    let list =
        Panel.contentWith (fun w -> Bullets.renderThemed theme level (BulletOptions.defaults |> BulletOptions.forGlyphs glyphs) steps w)
        |> Panel.title "Steps"
        |> Panel.border Border.rounded
        |> Panel.padding 0 1
        |> Panel.forGlyphs glyphs

    Block.joinV Left 1
        [ Divider.renderThemed theme level (Divider.titled "Layout" |> Divider.forGlyphs glyphs) total
          Block.joinH Top 2
              [ Panel.renderThemed theme level tree left
                Panel.renderThemed theme level list right ] ]

/// A dashboard laid out with regions: a header, a sidebar of fixed width, a main area that takes the rest and a
/// footer. The main area is a grid of status panels, as many columns as fit. Each region is drawn for the width
/// it gets.
let dashboardDemo (theme: Theme) (level: ColourLevel) (glyphs: GlyphSet) (width: int) : string =
    let total = max 50 (min 80 width)

    let panel (title: string) (body: string) (w: int) =
        Panel.create body
        |> Panel.title title
        |> Panel.border Border.rounded
        |> Panel.expand
        |> Panel.forGlyphs glyphs
        |> fun p -> Panel.renderThemed theme level p w

    let services =
        [ "api", "12 req/s"; "web", "40 req/s"; "db", "3 conns"; "cache", "98% hit"; "queue", "4 pending" ]

    let main (w: int) =
        let cells = services |> List.map (fun (name, body) -> panel name body 16)
        Block.grid GridOptions.defaults cells w

    let menu (w: int) =
        Panel.contentWith (fun i -> Bullets.renderThemed theme level (BulletOptions.defaults |> BulletOptions.forGlyphs glyphs) (Bullets.ofStrings [ "Overview"; "Builds"; "Tests" ]) i)
        |> Panel.title "Menu"
        |> Panel.border Border.rounded
        |> Panel.padding 0 1
        |> Panel.expand
        |> Panel.forGlyphs glyphs
        |> fun p -> Panel.renderThemed theme level p w

    Region.column 0
        [ Region.leaf "header" (RegionSize.Fixed 3) (panel "Flap.Console" "Dashboard")
          Region.row 1 [ Region.leaf "menu" (RegionSize.Fixed 18) menu; Region.leaf "main" RegionSize.Fill main ]
          Region.leaf "footer" (RegionSize.Fixed 1) (fun w -> Width.truncateWith (Symbols.glyph glyphs Symbol.Ellipsis) w "regions: header, menu, main, footer") ]
    |> fun r -> Region.render r total

/// Charts: the app name as a FIGlet banner, build durations as a bar chart and package sizes as a breakdown side by side in panels, and the demo
/// table's JSON output highlighted next to a calendar of the month of `today`, with a deadline marked. Each is drawn
/// for the width it has; at `NoColour` (a pipe) the colour is simply absent. The library never reads the clock, so
/// `today` is passed in from the edge of the program.
let chartsDemo (theme: Theme) (level: ColourLevel) (glyphs: GlyphSet) (width: int) (today: CalendarDate) (table: Flap.Console.Table) : string =
    let total = max 50 (min 80 width)

    let durations =
        BarChart.create [ "Restore", 1.2; "Build", 8.4; "Test", 5.1; "Pack", 0.35; "Publish", 3.0 ]
        |> BarChart.format (fun v -> string v + "s")
        |> fun c -> if glyphs = GlyphSet.Ascii then BarChart.ascii c else c

    let sizes =
        Breakdown.create [ "Flap", 412.0; "Flap.Console", 268.0; "Flexi.Json", 96.0; "Flexi.Yaml", 71.0; "Other", 12.0 ]
        |> Breakdown.format (fun v -> string v + " KiB")
        |> fun b -> if glyphs = GlyphSet.Ascii then Breakdown.ascii b else b

    let boxed (title: string) (draw: int -> string) (w: int) =
        Panel.contentWith draw
        |> Panel.title title
        |> Panel.border Border.rounded
        |> Panel.padding 0 1
        |> Panel.width w
        |> Panel.forGlyphs glyphs
        |> fun p -> Panel.renderThemed theme level p w

    let left = (total - 2) / 2
    let right = total - 2 - left

    // The table as JSON, laid out and highlighted. `Output.render` is in Flap; `JsonHighlight` knows nothing of it.
    let json = Output.render OutputFormat.Json total table |> JsonHighlight.pretty 2

    // The app name as a banner, in the theme's own font and colours; plain text on a pipe.
    Block.joinV Left 1
        [ Figlet.renderThemedIn theme level total "Flap"
          Divider.renderThemed theme level (Divider.titled "Charts" |> Divider.forGlyphs glyphs) total
          Block.joinH Top 2
              [ boxed "Build durations" (fun w -> BarChart.renderThemed theme level durations w) left
                boxed "Package sizes" (fun w -> Breakdown.renderThemed theme level sizes w) right ]
          (let calendar =
              let deadline = CalendarDate.addDays 10 today |> Option.filter (fun d -> d.DayMonth = today.DayMonth)

              Calendar.month today.DayYear today.DayMonth
              |> Calendar.today today
              |> Calendar.markDates (Option.toList deadline)
              |> fun c -> if glyphs = GlyphSet.Ascii then Calendar.ascii c else c

           let drawJson w = JsonHighlight.renderWrapped JsonStyle.themed theme level w json
           let drawCalendar w = Calendar.renderThemed theme level calendar w

           // A month needs 22 columns with a marked day, and its panel four more.
           if total >= 70 then
               Block.joinH Top 2
                   [ boxed "Table as JSON" drawJson (total - 28)
                     boxed "Calendar" drawCalendar 26 ]
           else
               Block.joinV Left 0 [ boxed "Table as JSON" drawJson total; boxed "Calendar" drawCalendar (min total 26) ]) ]

/// Shows the Flap.Console table, progress bar and spinner in `theme`. On a pipe it prints plain static lines.
/// Links and symbols. `[link=...]` is a hyperlink where the terminal supports them (otherwise `text (url)`), and
/// `[icon=...]` and the symbol list use the terminal's glyphs: Unicode, or ASCII with `--ascii` or on a terminal
/// that cannot show them. `--hyperlinks always|never` overrides the detection.
let linksAndSymbols (term: Terminal) =
    let glyphs =
        Symbols.all
        |> List.map (fun s -> Symbols.name s + " " + Symbols.glyph term.Glyphs s)
        |> String.concat "  "

    [ Terminal.markup term "[bold]Links and symbols[/]"
      Terminal.markup term "[icon=success] built  [icon=failure] failed  [icon=warning] slow  [icon=info] note  [icon=arrow] next"
      Terminal.markup term (
          "Docs: "
          + Markup.link "https://github.com/dburriss/flap" "github.com/dburriss/flap"
          + " and [link]https://www.nuget.org/packages/Flap[/]"
      )
      "Symbols: " + glyphs ]
    |> String.concat "\n"

/// `--output` picks the table's format: the terminal table (rounded, with a title, caption and footer), JSON, YAML,
/// CSV, TSV or a Markdown table. Only the terminal table is coloured.
let demo (theme: Theme) (format: OutputFormat) (glyphs: GlyphSet option) (links: bool option) (html: string option) =
    // The clock is read here, at the edge of the sample, and passed in.
    let today =
        let t = System.DateTime.Today
        (CalendarDate.tryCreate t.Year t.Month t.Day).Value

    let term =
        Terminal.system ()
        |> Terminal.withTheme theme
        |> fun t -> match glyphs with Some g -> Terminal.withGlyphs g t | None -> t
        |> fun t -> match links with Some l -> Terminal.withLinks l t | None -> t

    // `--html FILE`: draw the same output at a fixed size in true colour to a recording terminal and save it as
    // a standalone page, in the theme's palette (nothing is printed to the terminal for it).
    let recorder =
        html
        |> Option.map (fun _ ->
            Recording.capture (
                { term with ColourLevel = TrueColour; SupportsColour = true; Links = true }
                |> Terminal.withSize 100 40
            ))

    let term = match recorder with Some r -> r.Terminal | None -> term

    let table = demoTable theme term.ColourLevel

    match format with
    | OutputFormat.Table ->
        let pretty =
            table
            |> Flap.Console.Table.border Border.rounded
            |> Flap.Console.Table.title "Flap.Console"
            |> Flap.Console.Table.caption "three features"
            |> Flap.Console.Table.footer [ "Total"; ""; "1.79s" ]
            |> Flap.Console.Table.alignAs 1 Centre
            |> Flap.Console.Table.forGlyphs term.Glyphs

        // The theme styles the header and borders; the footer is bold and the elapsed column is dim.
        let style =
            TableStyle.themed
            |> TableStyle.footer (TableLook.Fixed(Style.empty |> Style.bold))
            |> TableStyle.column 2 (TableLook.Themed ThemeElement.Muted)

        term.Write(Flap.Console.Table.renderStyled style theme term.ColourLevel pretty (term.Width()) + "\n")
        term.Write("\n" + linksAndSymbols term + "\n")
        term.Write("\n" + layoutDemo theme term.ColourLevel term.Glyphs (term.Width()) + "\n")
        term.Write("\n" + dashboardDemo theme term.ColourLevel term.Glyphs (term.Width()) + "\n")
        term.Write("\n" + chartsDemo theme term.ColourLevel term.Glyphs (term.Width()) today table + "\n")
    | OutputFormat.Json ->
        // Highlighted on a terminal; on a pipe the level is NoColour and the text is exactly the JSON.
        term.Write(JsonHighlight.renderThemed theme term.ColourLevel (Output.render OutputFormat.Json (term.Width()) table) + "\n")
    | other -> term.Write(Output.renderFor term.Glyphs other (term.Width()) table + "\n")

    match recorder, html with
    | Some r, Some path ->
        System.IO.File.WriteAllText(path, Recording.htmlPageWith (Ansi.defaultOptions |> Ansi.withTheme theme |> Ansi.withTitle "Flap.Console demo") r)
        System.Console.Error.WriteLine("wrote " + path)
    | _ -> ()

    // Status output goes to stderr, so `sample --demo | cat` pipes only the table. Its `✔` and `✘` use the theme.
    let status =
        Flap.Console.Terminal.stderr ()
        |> Terminal.withTheme theme
        |> fun t -> match glyphs with Some g -> Terminal.withGlyphs g t | None -> t

    let report = Flap.Console.Driver.progress status (Flap.Console.Progress.bar |> Flap.Console.Progress.withLabel "Copy")
    for i in 0..10 do
        report (float i / 10.0)
        System.Threading.Thread.Sleep 40

    // One run of each built-in spinner, one after the other.
    for name, spinner in
        [ "dots", Flap.Console.Spinner.dots
          "line", Flap.Console.Spinner.line
          "arrow", Flap.Console.Spinner.arrow
          "ascii", Flap.Console.Spinner.ascii ] do
        Flap.Console.Driver.run status spinner ("Spinner: " + name) (fun () -> System.Threading.Thread.Sleep 1200)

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

// `--output table|json|yaml|csv|tsv|markdown`: the same rows in the format a script or a person wants.
let output = Arg.create "output" |> Arg.short 'o' |> Arg.long "output" |> Arg.possibleValues Output.names |> Arg.defaultValue "table" |> Arg.help "Format of the --demo table" |> Arg.typedWith Output.parser

let times = Arg.create "times" |> Arg.short 't' |> Arg.long "times" |> Arg.defaultValue "1" |> Arg.typed Value.int

// The value parsers: a duration (`5s`, `1h30m`), a byte size (`10MB`, `1.5GiB`), a port in a range, and a file or `-` for stdin.
let timeout = Arg.create "timeout" |> Arg.long "timeout" |> Arg.help "Wait at most this long, e.g. 5s, 250ms, 1h30m" |> Arg.typedWith Value.Described.duration
let maxSize = Arg.create "max-size" |> Arg.long "max-size" |> Arg.help "Largest input to read, e.g. 10MB, 1.5GiB, 512k" |> Arg.typedWith Value.Described.size
let port = Arg.create "port" |> Arg.long "port" |> Arg.valueName "PORT" |> Arg.defaultTyped string 8080 |> Arg.help "Port to listen on" |> Arg.typed (Value.uint |> Value.map int |> Value.range 1 65535)
let input = Arg.create "input" |> Arg.short 'i' |> Arg.long "input" |> Arg.help "Read this file, or - for standard input" |> Arg.typedWith Value.Described.fileOrStdin

/// The commands `sample ui` offers.
type MenuItem =
    | Greet
    | Demo
    | HelloApplet
    | Sources
    | CompletionScript
    | Help
    | Quit

let menuLabel (item: MenuItem) : string =
    match item with
    | Greet -> "Greet someone"
    | Demo -> "Show the Flap.Console demo (--demo)"
    | HelloApplet -> "Run the hello applet (hello)"
    | Sources -> "Show where settings come from (--show-sources)"
    | CompletionScript -> "Print a shell completion script (completion)"
    | Help -> "Show help (--help)"
    | Quit -> "Quit"

/// What `sample ui` did: the exit code of the last command it ran, or that there was no terminal to show the menu on.
[<RequireQualifiedAccess>]
type UiOutcome =
    | Exited of int
    | NoTerminal

/// `sample ui`: pick a command from a menu, answer its questions, and it runs as if it had been typed (`run` is the
/// whole program, so the menu goes through the same parse, config and env as the command line). The command line
/// it runs is shown on stderr, so you learn the flags as you go. Esc in a question goes back to the menu; Esc in the
/// menu quits. Prompts are drawn on stderr, so stdout carries only the commands' output.
let ui (theme: Theme) (run: string list -> int) : UiOutcome =
    // `Fail`, not `UseDefault`: without a terminal there is no menu, and the caller decides what to do instead.
    let env =
        Ask.system ()
        |> Ask.withNonInteractive NonInteractive.Fail
        |> fun e -> { e with Output = e.Output |> Terminal.withTheme theme }

    let ( >>= ) r f = Result.bind f r
    let shells = [ "bash"; "zsh"; "fish"; "powershell"; "nushell"; "elvish" ]

    let argsFor (item: MenuItem) : Result<string list, PromptError> =
        match item with
        | Greet ->
            Ask.text env (Ask.Text.config "Name" |> Ask.Text.withDefault "world")
            >>= fun name ->
                Ask.text env (Ask.Text.config "How many times" |> Ask.Text.withDefault "1" |> Ask.Text.withParser Value.int)
                >>= fun times ->
                    Ask.confirm env (Ask.Confirm.config "Shout?" false)
                    |> Result.map (fun loud -> [ "--name"; name; "--times"; string times ] @ (if loud then [ "--loud" ] else []))
        | Demo ->
            Ask.select env (Ask.Select.config "Output format" id Output.names)
            >>= fun format ->
                Ask.confirm env (Ask.Confirm.config "ASCII symbols and borders?" false)
                |> Result.map (fun ascii -> [ "--demo"; "--output"; format ] @ (if ascii then [ "--ascii" ] else []))
        | HelloApplet ->
            Ask.text env (Ask.Text.config "Whom to greet" |> Ask.Text.withDefault "world")
            |> Result.map (fun who -> [ "hello"; "--who"; who ])
        | Sources -> Ok [ "--show-sources" ]
        | CompletionScript ->
            Ask.select env (Ask.Select.config "Shell" id shells)
            |> Result.map (fun shell -> [ "completion"; shell ])
        | Help -> Ok [ "--help" ]
        | Quit -> Ok []

    let menu =
        Ask.Select.config "What would you like to run?" menuLabel [ Greet; Demo; HelloApplet; Sources; CompletionScript; Help; Quit ]
        |> Ask.Select.withPageSize 7

    let rec loop (last: int) =
        match Ask.select env menu with
        | Ok Quit
        | Error PromptError.Cancelled
        | Error PromptError.EndOfInput -> UiOutcome.Exited last
        | Error(PromptError.NotInteractive _) -> UiOutcome.NoTerminal
        | Error e ->
            System.Console.Error.WriteLine("ui: " + Ask.describe e)
            UiOutcome.Exited 1
        | Ok item ->
            match argsFor item with
            | Ok args ->
                let shown = args |> List.map (fun a -> if a.Contains " " then "\"" + a + "\"" else a)
                System.Console.Error.WriteLine("$ sample " + String.concat " " shown)
                // `--help` and `completion` end the program, as they would from the command line.
                let code = run args
                System.Console.Error.WriteLine()
                loop code
            // Esc in a question: back to the menu.
            | Error PromptError.Cancelled -> loop last
            | Error e ->
                System.Console.Error.WriteLine("ui: " + Ask.describe e)
                UiOutcome.Exited 1

    loop 0

/// Root args that only change how things look; given alone they still open the menu (`sample --theme winter`).
let lookArgs = set [ "theme"; "lang"; "ascii"; "hyperlinks"; "config" ]

let rec run (argv: string list) : int =
    // The language of Flap's own text (help headings, errors, tips): `--lang nl`, then `SAMPLE_LANG`, then the
    // locale (LC_ALL, LC_MESSAGES, LANG), then English. Chosen here, at the edge, never inside the parse.
    let env (name: string) = match System.Environment.GetEnvironmentVariable name with null -> None | v -> Some v
    let messages =
        langFromArgs argv
        |> Option.orElse (env "SAMPLE_LANG" |> Option.bind Messages.tryFind)
        |> Option.defaultWith (fun () -> Messages.fromLocale env)

    let cmd =
        Command.create "sample"
        |> Command.version "0.1.0"
        |> Command.about "Flap sample (Native AOT)"
        |> Command.showConfigKeys
        |> Command.arg (Arg.create "name" |> Arg.short 'n' |> Arg.long "name" |> Arg.help "Who to greet" |> Arg.defaultValue "world")
        // `--shout` and `-L` are other spellings of `--loud` (`-L` is listed in help, `--shout` is not)
        |> Command.arg (Arg.create "loud" |> Arg.short 'l' |> Arg.long "loud" |> Arg.visibleShortAlias 'L' |> Arg.hiddenAlias "shout" |> Arg.flag |> Arg.help "Shout")
        |> Command.argKey timeout
        |> Command.argKey maxSize
        |> Command.argKey port
        |> Command.argKey input
        |> Command.argKey output
        |> Command.arg (Arg.create "demo" |> Arg.long "demo" |> Arg.flag |> Arg.noEnv |> Arg.noConfig |> Arg.help "Show the Flap.Console table, progress bar and spinner")
        // `--ascii` draws --demo with ASCII symbols, `--hyperlinks always|never` overrides the link detection
        |> Command.arg (Arg.create "ascii" |> Arg.long "ascii" |> Arg.flag |> Arg.noEnv |> Arg.noConfig |> Arg.help "Draw --demo with ASCII symbols and borders")
        |> Command.arg (Arg.create "html" |> Arg.long "html" |> Arg.valueName "FILE" |> Arg.valueHint FilePath |> Arg.noEnv |> Arg.noConfig |> Arg.help "Save the --demo output as a standalone HTML page (a recording terminal, in the theme's colours)")
        |> Command.arg (Arg.create "hyperlinks" |> Arg.long "hyperlinks" |> Arg.valueName "WHEN" |> Arg.possibleValues [ "auto"; "always"; "never" ] |> Arg.defaultValue "auto" |> Arg.noEnv |> Arg.noConfig |> Arg.help "Write hyperlinks in --demo (auto detects the terminal)")
        |> Command.arg (Arg.create "sources" |> Arg.long "show-sources" |> Arg.flag |> Arg.noEnv |> Arg.noConfig |> Arg.help "Print where --name, --port and --timeout came from")
        // `sample --theme winter --help`, or SAMPLE_THEME=winter: the colours of help, errors and --demo
        |> Command.arg (Arg.create "theme" |> Arg.long "theme" |> Arg.noConfig |> Arg.valueName "NAME" |> Arg.possibleValues Theme.names |> Arg.ignoreCase |> Arg.help "Colour theme for help, errors and --demo (or set SAMPLE_THEME)")
        // `sample --lang nl --help`, or SAMPLE_LANG=nl: the language of Flap's own text
        |> Command.arg (Arg.create "lang" |> Arg.long "lang" |> Arg.noConfig |> Arg.valueName "CODE" |> Arg.possibleValues Messages.names |> Arg.ignoreCase |> Arg.help "Language of help and errors (or set SAMPLE_LANG; the default follows LANG)")
        |> Command.argKey times
        // `sample --generate-docs docs/` writes the man pages, Markdown docs and JSON spec (hidden: it is for the maintainer, not the user)
        |> Command.arg (Arg.create "docs" |> Arg.long "generate-docs" |> Arg.valueName "DIR" |> Arg.valueHint DirPath |> Arg.hidden |> Arg.noEnv |> Arg.noConfig |> Arg.help "Write the man pages, Markdown docs and JSON spec to DIR")
        // `--config FILE` (or SAMPLE_CONFIG): only .json, .yaml and .yml files (and directories) are completed
        |> Command.arg Arg.configFile
        // directives: keep this order instead of sorting; complete `key=` without a trailing space
        |> Command.arg (Arg.create "level" |> Arg.long "level" |> Arg.possibleValues [ "trace"; "debug"; "info" ] |> Arg.keepOrder |> Arg.help "Log level")
        |> Command.arg (Arg.create "set" |> Arg.long "set" |> Arg.completerValues (fun _ -> [ "name="; "mode=" ]) |> Arg.noSpace |> Arg.noFileFallback |> Arg.help "key=value")
        // a completer that sees the args typed so far: `sample --remote upstream --branch <TAB>`
        |> Command.arg (Arg.create "remote" |> Arg.long "remote" |> Arg.possibleValues [ "origin"; "upstream" ] |> Arg.help "Remote to use")
        |> Command.arg (
            Arg.create "branch" |> Arg.long "branch" |> Arg.help "Branch on the remote"
            |> Arg.completerValuesWith (fun ctx ->
                (match CompletionContext.tryString "remote" ctx with
                 | Some "upstream" -> [ "main"; "release" ]
                 | _ -> [ "main"; "develop" ])
                |> List.filter (fun b -> b.StartsWith ctx.Word))
        )
        // `sample --max 5MB` for `--max-size`, `sample comp bash` for `completion bash`; `--time` fits two options, so it is an error
        |> Command.inferLongArgs
        |> Command.inferSubcommands
        // `hello` is also a program of its own: a symlink called `hello` to this binary runs `sample hello` (busybox style)
        |> Command.subcommand (Command.create "hello" |> Command.about "Say hello (also runs as a program called hello)" |> Command.arg (Arg.create "who" |> Arg.long "who" |> Arg.defaultValue "world" |> Arg.help "Whom to greet"))
        // `sample ui` picks a command from a menu; it is the default, so plain `sample` opens it too (see `run` below
        // for when the root's own options win instead)
        |> Command.subcommand (Command.create "ui" |> Command.about "Pick a command from a menu and run it")
        |> Command.defaultSubcommand "ui"

    // The settings only the whole program has go on the `App`, once the tree is complete.
    let app =
        cmd
        |> App.ofCommand
        // set before `withCompletionCommand`, which words its own help when it is added
        |> App.messages messages
        // SAMPLE_PORT for --port and so on; settings also come from a config file (`sample.yaml` in the current
        // directory, ~/.config/sample/config.yaml, or `--config FILE`): command line > env > config > default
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
        |> Option.orElse (Option.ofObj (System.Environment.GetEnvironmentVariable "SAMPLE_THEME") |> Option.bind Theme.tryFind)
        |> Option.defaultValue Theme.defaultTheme

    // The layers: /etc/sample, ~/.config/sample, then `.sample.yaml` in the current directory; `--config FILE` is read last.
    let search = ConfigSearch.defaultFor "sample" |> ConfigSearch.layer [ "sample.yaml"; "sample.json" ]
    let m = app |> App.parseWithConfigFiles search argv
    // Called as `hello` the matches are those of the applet (its own root); `sample hello` has them under `Sub`.
    let hello = if m.CommandName = "hello" then Some m else Matches.trySubcommand "hello" m
    if hello.IsSome then
        System.Console.WriteLine("Hello from the hello applet, " + Matches.getString "who" hello.Value + "!")
        0
    else
    // `ui` is the default subcommand, so it is chosen whenever no other one is named. The menu opens only when the
    // command line asked for nothing else: `sample`, `sample ui` and `sample --theme winter` open it, while
    // `sample --demo` or `sample --name Ada` do what they say, as before.
    let askedForSomething =
        cmd.Args
        |> List.exists (fun a -> not (lookArgs.Contains a.Id) && Matches.valueSource a.Id m = Some CommandLine)
    let menuResult =
        if Matches.trySubcommand "ui" m |> Option.isSome && not askedForSomething then
            // The commands the menu runs keep the look options of this run (`--theme`, `--lang`, ...).
            let look = argv |> List.filter (fun a -> a <> "ui")
            Some(ui theme (fun args -> run (look @ args)))
        else
            None
    match menuResult with
    | Some(UiOutcome.Exited code) -> code
    | Some UiOutcome.NoTerminal when List.contains "ui" argv ->
        System.Console.Error.WriteLine "error: 'sample ui' needs a terminal; run a command instead (see 'sample --help')"
        2
    | _ ->
    // No menu (or no terminal for it, as in `sample | cat`): the root greets, as it always has.
    let name = Matches.getString "name" m
    let sourceText (id: string) =
        match Matches.valueSource id m with
        | Some CommandLine -> "command line"
        | Some EnvVar -> "environment"
        | Some(Config origin) -> "config " + origin
        | Some DefaultValue -> "default"
        | None -> "not set"
    if Matches.flag "sources" m then
        for id in [ "name"; "port"; "timeout"; "times" ] do
            System.Console.WriteLine(id + " = " + (Matches.tryString id m |> Option.defaultValue "-") + "  (" + sourceText id + ")")
    if Matches.tryString "docs" m |> Option.isSome then
        generateDocs (Matches.getString "docs" m) app
        0
    elif Matches.flag "demo" m then
        let glyphs = if Matches.flag "ascii" m then Some GlyphSet.Ascii else None

        let links =
            match Matches.getString "hyperlinks" m with
            | "always" -> Some true
            | "never" -> Some false
            | _ -> None

        demo theme (Matches.get output m) glyphs links (Matches.tryString "html" m)
        0
    else
    // The parser only says `-` or a path; reading stdin happens here, at the edge.
    match Matches.tryGet input m with
    | Some i ->
        let text = Input.readAllText i
        let limit = Matches.tryGet maxSize m |> Option.defaultValue System.Int64.MaxValue
        System.Console.WriteLine("read " + string text.Length + " characters" + (if int64 text.Length > limit then " (over --max-size)" else ""))
    | None -> ()
    Matches.tryGet timeout m |> Option.iter (fun t -> System.Console.WriteLine("timeout: " + string t.TotalSeconds + "s"))
    for _ in 1 .. Matches.get times m do
        let msg = "Hello, " + name + "!"
        System.Console.WriteLine(if Matches.flag "loud" m then msg.ToUpperInvariant() else msg)
    0

[<EntryPoint>]
let main argv = run (List.ofArray argv)
