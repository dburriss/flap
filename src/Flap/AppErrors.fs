namespace Flap

/// Who the program is called, how errors raised by the app are built, and which colours and theme output uses.
module internal AppErrors =

    // Whether the host started this program as its plugin (`App.plugin`). A plugin of any host (`App.pluginAnyHost`)
    // trusts only a contract that came on the command line (`PluginHost.peel`); one with a declared host also takes
    // the inherited variables, when they name that host and this command.
    let private asPlugin (env: string -> string option) (app: App) : PluginOptions option =
        app.Options.Plugin
        |> Option.filter (fun o ->
            if o.AnyHost then
                PluginHost.viaFlag env && env "FLAP_PLUGIN_NAME" = Some app.Command.Name && (env "FLAP_PLUGIN_HOST").IsSome
            else
                PluginHost.isFor o.ForHost app.Command.Name env)

    // The name usage, help and errors use: `app foo` for a plugin its host started, the command's name otherwise.
    let programOf (env: string -> string option) (app: App) : string =
        match asPlugin env app with
        | Some o when o.AnyHost -> (env "FLAP_PLUGIN_HOST" |> Option.defaultValue "") + " " + app.Command.Name
        | Some o -> o.ForHost + " " + app.Command.Name
        | None -> app.Command.Name

    // The contract the host gave this program, when it was started as a plugin.
    let pluginHostOf (env: string -> string option) (app: App) : PluginHost option =
        match asPlugin env app with
        | Some o when o.AnyHost -> PluginHost.tryReadAny app.Command.Name env
        | Some o -> PluginHost.tryRead o.ForHost app.Command.Name env
        | None -> None

    let messagesOf (app: App) : Messages = Defaults.messagesOf app.Options

    let error (app: App) (msg: string) : ParseError =
        Custom(msg, None, Help.errorUsage (messagesOf app) app.Command.Name app.Command [])

    let errorWith (env: string -> string option) (app: App) (msg: string) : ParseError =
        Custom(msg, None, Help.errorUsage (messagesOf app) (programOf env app) app.Command [])

    let errorAtWith (env: string -> string option) (path: string list) (app: App) (msg: string) : ParseError =
        let m = messagesOf app
        let rec go (p: string) (cmd: Command) (globals: Arg list) (names: string list) =
            let inherited = globals |> List.filter (fun g -> not (cmd.Args |> List.exists (fun a -> a.Id = g.Id)))
            match names with
            | [] -> Custom(msg, None, Help.errorUsage m p cmd inherited)
            | n :: rest ->
                match cmd.Subcommands |> List.tryFind (fun s -> List.contains n (Help.commandNames s)) with
                | Some sub ->
                    go (p + " " + sub.Name) (Help.inheritFrom cmd sub) (if sub.Passthrough then [] else inherited @ (cmd.Args |> List.filter (fun a -> a.Global))) rest
                | None -> DefinitionError("no subcommand '" + n + "' under '" + p + "'")
        go (programOf env app) app.Command [] path

    let errorAt (path: string list) (app: App) (msg: string) : ParseError = errorAtWith (fun _ -> None) path app msg

    let private resolveLevel (env: string -> string option) (isTty: bool) (choice: ColourChoice) : Flap.Console.ColourLevel =
        match choice with
        | ColourChoice.Never -> Flap.Console.NoColour
        | ColourChoice.Auto -> Flap.Console.Capability.colourLevel env isTty
        | ColourChoice.Always ->
            match Flap.Console.Capability.colourLevel env true with
            | Flap.Console.NoColour -> Flap.Console.Colour16
            | level -> level

    // The theme: the one named in the environment, the host's for a plugin, or the app's own.
    let private chosenTheme (env: string -> string option) (app: App) : Flap.Console.Theme =
        let fromHost () =
            match asPlugin env app with
            | Some o when not o.OwnTheme -> env "FLAP_PLUGIN_THEME" |> Option.bind Flap.Console.Theme.tryFind
            | _ -> None
        app.Look.ThemeEnv
        |> Option.bind env
        |> Option.bind Flap.Console.Theme.tryFind
        |> Option.orElseWith fromHost
        |> Option.defaultValue app.Look.Theme

    // The app with the theme the command line names (`App.themeFlag`): the last `--theme NAME` or `--theme=NAME`
    // (or the short name) before a `--`. A name that is not a theme is left to the parser. The flag wins over the
    // environment variable, so that is dropped.
    let withThemeFlag (argv: string list) (app: App) : App =
        match app.Look.ThemeFlag |> Option.bind (fun id -> app.Command.Args |> List.tryFind (fun a -> a.Id = id)) with
        | None -> app
        | Some arg ->
            let longs = Arg.longNames arg |> List.map (fun l -> "--" + l)
            let shorts = Arg.shortNames arg |> List.map (fun c -> "-" + string c)
            let isName (word: string) = List.contains word longs || List.contains word shorts
            let named (found: Flap.Console.Theme option) (value: string) =
                match Flap.Console.Theme.tryFind value with
                | Some t -> Some t
                | None -> found
            let rec scan (found: Flap.Console.Theme option) (words: string list) =
                match words with
                | []
                | "--" :: _ -> found
                | w :: v :: rest when isName w -> scan (named found v) rest
                | w :: rest ->
                    match longs |> List.tryFind (fun l -> w.StartsWith(l + "=")) with
                    | Some l -> scan (named found (w.Substring(l.Length + 1))) rest
                    | None -> scan found rest
            match scan None argv with
            | Some t -> { app with Look = { app.Look with Theme = t; ThemeEnv = None } }
            | None -> app

    // What a host tells a plugin about how to draw, as environment variables: the host's theme by name when it is a
    // named one (a custom theme cannot be passed), and its colour choice when it overrides the environment
    // (`App.colour Never` or `Always`; with `Auto` the plugin decides from the same environment and terminal).
    let pluginDisplayVars (env: string -> string option) (app: App) : (string * string) list =
        let theme = chosenTheme env app
        let themeVar =
            match Flap.Console.Theme.tryFind theme.Name with
            | Some named when named = theme -> [ "FLAP_PLUGIN_THEME", theme.Name ]
            | _ -> []
        let colourVars =
            match app.Look.Colour with
            | ColourChoice.Never -> [ "NO_COLOR", "1" ]
            | ColourChoice.Always -> [ "CLICOLOR_FORCE", "1" ] @ (if (env "NO_COLOR" |> Option.defaultValue "") <> "" then [ "NO_COLOR", "" ] else [])
            | ColourChoice.Auto -> []
        themeVar @ colourVars

    let coloursFor (env: string -> string option) (outTty: bool) (errTty: bool) (app: App) : Colours =
        let theme = chosenTheme env app
        let out = resolveLevel env outTty app.Look.Colour
        let err = resolveLevel env errTty app.Look.Colour

        { Out = out <> Flap.Console.NoColour
          Err = err <> Flap.Console.NoColour
          OutTheme = Flap.Console.Theme.downgrade out theme
          ErrTheme = Flap.Console.Theme.downgrade err theme }

    // How a full-screen UI draws on stdout: its colour level, its theme and its glyphs.
    let lookFor (env: string -> string option) (outTty: bool) (app: App) : Flap.Console.Look =
        let level = resolveLevel env outTty app.Look.Colour
#if FABLE_COMPILER
        let isWindows = false
#else
        let isWindows =
            System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform System.Runtime.InteropServices.OSPlatform.Windows
#endif
        { Level = level
          Theme = Flap.Console.Theme.downgrade level (chosenTheme env app)
          Glyphs = Flap.Console.Capability.glyphSet env isWindows }

    let renderErrorWith (env: string -> string option) (outTty: bool) (errTty: bool) (app: App) (e: ParseError) : string =
        let colours = coloursFor env outTty errTty app
        let theme = if ParseError.exitCode e = 0 then colours.OutTheme else colours.ErrTheme
        ParseError.renderUsing app.Look.HelpRenderer { Theme = theme; Width = app.Look.HelpWidth; Messages = messagesOf app } e
