/// `sample ui`, the default command: a menu that builds a command line from your answers and runs it, as if you had
/// typed it. Prompts are drawn on stderr, so stdout carries only the commands' output.
module Sample.Menu

open Flap
open Flap.Console

/// The global options the menu adds to every command it runs (`--theme`, `--ascii`, ...). They last until the menu
/// closes; nothing is saved.
type Settings =
    { /// `None`: `SAMPLE_THEME`, or the default theme.
      Theme: string option
      /// `None`: `SAMPLE_LANG`, or the locale.
      Lang: string option
      Ascii: bool
      Output: string
      Hyperlinks: string
      ShowSources: bool }

module Settings =
    /// The options for these settings; a setting left at its default adds nothing.
    let toArgs (s: Settings) : string list =
        [ match s.Theme with
          | Some t -> yield! [ "--theme"; t ]
          | None -> ()
          match s.Lang with
          | Some l -> yield! [ "--lang"; l ]
          | None -> ()
          if s.Ascii then yield "--ascii"
          if s.Output <> "table" then yield! [ "--output"; s.Output ]
          if s.Hyperlinks <> "auto" then yield! [ "--hyperlinks"; s.Hyperlinks ]
          if s.ShowSources then yield "--show-sources" ]

    /// One line for the top of the menu.
    let summary (s: Settings) : string =
        [ "theme " + defaultArg s.Theme "default"
          "lang " + defaultArg s.Lang "auto"
          (if s.Ascii then "ASCII" else "Unicode")
          "output " + s.Output
          "links " + s.Hyperlinks
          "sources " + (if s.ShowSources then "on" else "off") ]
        |> String.concat " · "

/// What the menu did: the exit code of the last command it ran, or that there was no terminal to show it on.
[<RequireQualifiedAccess>]
type Outcome =
    | Exited of int
    | NoTerminal

type private Item =
    | Greet
    | Demos
    | Values
    | Hello
    | SettingsMenu
    | Completion
    | Docs
    | Help
    | Quit

type private Setting =
    | ThemeSetting
    | LangSetting
    | SymbolsSetting
    | OutputSetting
    | LinksSetting
    | SourcesSetting
    | Done

let private ( >>= ) r f = Result.bind f r

/// Keep the text the user typed once `check` accepts it: Flap parses it again when the command runs.
let private checkedWith (check: string -> Result<'a, string>) (s: string) : Result<string, string> = check s |> Result.map (fun _ -> s)

let private indexOr (value: string) (items: string list) = List.tryFindIndex ((=) value) items |> Option.defaultValue 0

/// Show the menu until Quit (or Esc). `initial` are the settings this run was started with, `startTheme` the theme
/// they give (for when `Theme` is `None`), and `run` the whole program: the menu calls it with a command line.
let run (initial: Settings) (startTheme: Theme) (run: string list -> int) : Outcome =
    let mutable settings = initial
    let mutable last = 0

    // Rebuilt for each question, so a new theme or ASCII setting shows at once. `Fail`, not `UseDefault`: without a
    // terminal there is no menu, and the caller decides what to do instead.
    let env () =
        let theme = settings.Theme |> Option.bind Theme.tryFind |> Option.defaultValue startTheme
        let e = Ask.system () |> Ask.withNonInteractive NonInteractive.Fail
        let output = e.Output |> Terminal.withTheme theme |> fun t -> if settings.Ascii then Terminal.withGlyphs GlyphSet.Ascii t else t
        { e with Output = output }

    let select message label items (current: int) =
        Ask.select (env ()) (Ask.Select.config message label items |> Ask.Select.withDefault current |> Ask.Select.withPageSize 10)

    let text message (initialValue: string) check =
        Ask.text (env ()) (Ask.Text.config message |> Ask.Text.withDefault initialValue |> Ask.Text.withParser (checkedWith check))

    let confirm message value = Ask.confirm (env ()) (Ask.Confirm.config message value)

    // Runs `sample <global options> <args>`, showing the command line first so you learn the flags as you go.
    let runCommand (args: string list) =
        let full = Settings.toArgs settings @ args
        let shown = full |> List.map (fun a -> if a.Contains " " || a = "" then "\"" + a + "\"" else a)
        let e = env ()
        System.Console.Error.WriteLine(Terminal.markup e.Output ("[dim]$ sample " + Markup.escape (String.concat " " shown) + "[/]"))
        last <- run full
        System.Console.Error.WriteLine()

    // A command's questions: `Ok args` runs it, Esc (Cancelled) goes back to the menu.
    let ask (questions: Result<string list, PromptError>) =
        match questions with
        | Ok args -> runCommand args
        | Error _ -> ()

    let greet () =
        text "Name" "world" Ok
        >>= fun name ->
            text "How many times" "1" (Value.int |> Value.range 1 10)
            >>= fun times ->
                // `--no-loud` rather than nothing: `sample.yaml` may say `loud: true`.
                confirm "Shout?" false
                |> Result.map (fun loud -> [ "greet"; "--name"; name; "--times"; times; (if loud then "--loud" else "--no-loud") ])

    let values () =
        text "Timeout (e.g. 5s, 250ms, 1h30m)" "5s" Value.duration
        >>= fun timeout ->
            text "Largest input (e.g. 10MB, 1.5GiB, 512k)" "10MB" Value.size
            >>= fun size ->
                text "Port" "8080" (Value.int |> Value.range 1 65535)
                >>= fun port ->
                    // A file to read; `-` (stdin) would compete with the menu for the keyboard.
                    Ask.text (env ()) (Ask.Text.config "File to read (Enter for none)" |> Ask.Text.withParser (fun f ->
                        if f = "" || System.IO.File.Exists f then Ok f else Error("no such file: " + f)))
                    |> Result.map (fun file ->
                        [ "values"; "--timeout"; timeout; "--max-size"; size; "--port"; port ]
                        @ (if file = "" then [] else [ "--input"; file ]))

    let completion () =
        let shells = [ "bash"; "zsh"; "fish"; "powershell"; "nushell"; "elvish" ]
        select "Shell" id shells 0
        >>= fun shell ->
            confirm "How to install it, instead of the script?" false
            |> Result.map (fun how -> [ "completion"; shell ] @ (if how then [ "--instructions" ] else []))

    let help () =
        let commands = [ "sample"; "greet"; "demo"; "values"; "hello"; "completion" ]
        select "Help for" id commands 0
        |> Result.map (fun c -> if c = "sample" then [ "--help" ] else [ c; "--help" ])

    // The demos stay on their own menu, so you can go through them one after the other.
    let rec demos (current: int) =
        let items = Demos.names @ [ "html"; "back" ]

        let label (name: string) =
            match name with
            | "html" -> "Save everything as an HTML page…"
            | "back" -> "Back"
            | n -> n + " · " + Demos.describe n

        match select "Which demo?" label items current with
        | Ok "back"
        | Error _ -> ()
        | Ok "html" ->
            ask (text "File" "demo.html" Ok |> Result.map (fun file -> [ "demo"; "all"; "--html"; file ]))
            demos (indexOr "html" items)
        | Ok name ->
            runCommand [ "demo"; name ]
            demos (indexOr name items)

    let rec settingsMenu (current: int) =
        let s = settings
        let items = [ ThemeSetting; LangSetting; SymbolsSetting; OutputSetting; LinksSetting; SourcesSetting; Done ]

        let label (item: Setting) =
            match item with
            | ThemeSetting -> "Theme: " + defaultArg s.Theme "default"
            | LangSetting -> "Language of help and errors: " + defaultArg s.Lang "auto"
            | SymbolsSetting -> "Symbols and borders: " + (if s.Ascii then "ASCII" else "Unicode")
            | OutputSetting -> "Output format: " + s.Output
            | LinksSetting -> "Hyperlinks: " + s.Hyperlinks
            | SourcesSetting -> "Show where values came from: " + (if s.ShowSources then "on" else "off")
            | Done -> "Done"

        let change (item: Setting) : Result<Settings, PromptError> =
            match item with
            | ThemeSetting ->
                // Typing filters the list: there are a lot of themes.
                let names = Theme.names
                Ask.select (env ()) (Ask.Select.config "Theme" id names |> Ask.Select.withFilter |> Ask.Select.withPageSize 10 |> Ask.Select.withDefault (indexOr (defaultArg s.Theme "") names))
                |> Result.map (fun t -> { s with Theme = Some t })
            | LangSetting ->
                select "Language" id Messages.names (indexOr (defaultArg s.Lang "") Messages.names)
                |> Result.map (fun l -> { s with Lang = Some l })
            | SymbolsSetting ->
                select "Symbols and borders" id [ "Unicode"; "ASCII" ] (if s.Ascii then 1 else 0)
                |> Result.map (fun g -> { s with Ascii = (g = "ASCII") })
            | OutputSetting ->
                select "Output format (the demo table and values)" id Output.names (indexOr s.Output Output.names)
                |> Result.map (fun o -> { s with Output = o })
            | LinksSetting ->
                let whens = [ "auto"; "always"; "never" ]
                select "Hyperlinks" id whens (indexOr s.Hyperlinks whens)
                |> Result.map (fun h -> { s with Hyperlinks = h })
            | SourcesSetting -> confirm "Show where each value came from?" s.ShowSources |> Result.map (fun on -> { s with ShowSources = on })
            | Done -> Ok s

        match select "Settings" label items current with
        | Ok Done
        | Error _ -> ()
        | Ok item ->
            match change item with
            | Ok changed -> settings <- changed
            | Error _ -> ()
            settingsMenu (List.findIndex ((=) item) items)

    let items = [ Greet; Demos; Values; Hello; SettingsMenu; Completion; Docs; Help; Quit ]

    let label (item: Item) =
        match item with
        | Greet -> "Greet someone…"
        | Demos -> "Demos: tables, layouts, charts, progress, spinners…"
        | Values -> "Parse some values: durations, sizes, a port, a file…"
        | Hello -> "Run the hello applet…"
        | SettingsMenu -> "Settings: theme, language, ASCII, output format…"
        | Completion -> "Print a shell completion script…"
        | Docs -> "Generate man pages, Markdown and a JSON spec…"
        | Help -> "Show help…"
        | Quit -> "Quit"

    let rec loop (current: int) =
        let e = env ()
        System.Console.Error.WriteLine(Terminal.markup e.Output ("[dim]" + Markup.escape (Settings.summary settings) + "[/]"))

        match select "What would you like to do?" label items current with
        | Ok Quit
        | Error PromptError.Cancelled
        | Error PromptError.EndOfInput -> Outcome.Exited last
        | Error(PromptError.NotInteractive _) -> Outcome.NoTerminal
        | Error e ->
            System.Console.Error.WriteLine("ui: " + Ask.describe e)
            Outcome.Exited 1
        | Ok item ->
            match item with
            | Greet -> ask (greet ())
            | Demos -> demos 0
            | Values -> ask (values ())
            | Hello -> ask (text "Whom to greet" "world" Ok |> Result.map (fun who -> [ "hello"; "--who"; who ]))
            | SettingsMenu -> settingsMenu 0
            | Completion -> ask (completion ())
            | Docs -> ask (text "Directory" "sample-docs" Ok |> Result.map (fun dir -> [ "--generate-docs"; dir ]))
            | Help -> ask (help ())
            | Quit -> ()

            loop (List.findIndex ((=) item) items)

    // The same test the prompts make: keys from a terminal, drawn on a terminal, not CI.
    let e = env ()
    if e.Input.IsInputTty && e.Output.IsTty && not e.IsCi then loop 0 else Outcome.NoTerminal
