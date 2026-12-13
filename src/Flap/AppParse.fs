namespace Flap

/// The parse API: the pure parse of `ParseInput` and `argv` into `Matches` or errors, and the parse that talks
/// to a `RunIo`. No process, console or file is touched here.
module internal AppParse =

    open AppErrors

    // The text the built-in `completion` subcommand prints, when the parse matched it.
    let private completionText (app: App) (m: Matches) : string option =
        match app.Options.Completion, m.Sub with
        | Some o, Some(name, sm) when name = o.Name ->
            let shell = Matches.tryString "shell" sm |> Option.bind Complete.tryParseShell
            shell
            |> Option.map (fun sh ->
                let text = if Matches.flag "instructions" sm then Completions.installWith o.Name sh app.Command else Completions.generate sh app
                if text.EndsWith "\n" then text else text + "\n")
        | _ -> None

    // The text of `--flap-describe`, when it was given to a plugin.
    let private describeText (app: App) (m: Matches) : string option =
        match app.Options.Plugin with
        | Some o when Matches.flag PluginHost.describeFlag m -> Some(Docs.pluginEnvelope (if o.AnyHost then "*" else o.ForHost) o.MinHostApi app)
        | _ -> None

    // The shared parse: definition check, parser with config, validators, built-in completion command, and
    // (in `Reject` mode) unknown config keys.
    let private tryParseCore
        (env: string -> string option)
        (config: Config)
        (argv: string list)
        (app: App)
        : Result<Matches, ParseError> =
        let cmd = app.Command
        match CommandCheck.ofApp app with
        | [] ->
            let prog = programOf env app
            let parsed =
                Parser.parseCommandWithConfig env config app.Options prog cmd [] argv
                |> Result.bind (fun m ->
                    match describeText app m with
                    | Some text -> Error(DisplayOutput text)
                    | None -> Ok m)
                |> Result.bind (fun m -> Parser.runValidators app.Options prog cmd [] m |> Result.map (fun () -> m))
                |> Result.bind (fun m ->
                    match completionText app m with
                    | Some text -> Error(DisplayOutput text)
                    | None -> Ok m)
            // A typo in a config file is reported before other errors, but never hides help or version.
            match parsed with
            | Error(DisplayHelp _ | DisplayVersion _ | DisplayOutput _) -> parsed
            | _ when app.Options.ConfigUnknown = UnknownConfigKeys.Reject ->
                match Config.unknownKeys cmd config with
                | [] -> parsed
                | (key, origin) :: _ ->
                    let known = Config.knownKeys cmd |> Set.toList
                    let tip =
                        Parser.suggest key known |> Option.map (fun s -> (messagesOf app).TipSimilarKey s)
                    Error(Custom((messagesOf app).ErrUnknownConfigKey key origin, tip, Help.errorUsage (messagesOf app) prog cmd []))
            | _ -> parsed
        | errs -> Error(DefinitionError(String.concat "; " errs))

    let expandResponseFiles (read: string -> string option) (argv: string list) (app: App) : Result<string list, ParseError> =
        match app.Options.ResponseFiles with
        | None -> Ok argv
        | Some o ->
            let m = messagesOf app
            let usage () = Help.errorUsage m app.Command.Name app.Command []
            let fail path reason = Error(ResponseFileError(path, reason, usage ()))
            let lines (text: string) =
                text.Split('\n') |> Array.map (fun l -> l.TrimEnd '\r') |> Array.filter (fun l -> l <> "") |> List.ofArray
            // Returns the expanded words and whether a `--` was seen (it ends expansion for everything after it).
            let rec go (stack: string list) (afterDd: bool) (words: string list) : Result<string list * bool, ParseError> =
                match words with
                | [] -> Ok([], afterDd)
                | w :: rest ->
                    if afterDd then
                        go stack true rest |> Result.map (fun (r, d) -> w :: r, d)
                    elif w = "--" then
                        go stack true rest |> Result.map (fun (r, d) -> w :: r, d)
                    elif w.StartsWith(o.Prefix + o.Prefix) then
                        go stack false rest |> Result.map (fun (r, d) -> w.Substring o.Prefix.Length :: r, d)
                    elif w.StartsWith o.Prefix && w.Length > o.Prefix.Length then
                        let path = w.Substring o.Prefix.Length
                        if List.contains path stack then
                            fail path m.WhyIncludesItself
                        elif stack.Length >= o.MaxDepth then
                            fail path (m.WhyTooDeep o.MaxDepth)
                        else
                            match read path with
                            | None -> fail path m.WhyUnreadable
                            | Some text ->
                                match go (path :: stack) false (lines text) with
                                | Error e -> Error e
                                | Ok(inner, innerDd) ->
                                    go stack innerDd rest |> Result.map (fun (r, d) -> inner @ r, d)
                    else
                        go stack false rest |> Result.map (fun (r, d) -> w :: r, d)
            go [] false argv |> Result.map fst

    // The words to parse: `@file` words expanded when the input has a reader (`ParseInput.withResponseFiles`).
    let private expandWords (input: ParseInput) (argv: string list) (app: App) : Result<string list, ParseError> =
        match input.ReadFile with
        | Some read -> expandResponseFiles read argv app
        | None -> Ok argv

    // The parse of words `PluginHost.peel` has already been applied to, with `input.Env` the lookup it returned.
    let tryParseInPeeled (input: ParseInput) (argv: string list) (app: App) : Result<Matches, ParseError> =
        match expandWords input argv app with
        | Error e -> Error e
        | Ok argv ->
            match tryParseCore input.Env input.Config argv app, input.ConfigProblems with
            | (Error(DisplayHelp _ | DisplayVersion _ | DisplayOutput _ | DefinitionError _) as r), _ -> r
            | _, problem :: _ -> Error(Custom(problem, None, Help.errorUsage (messagesOf app) (programOf input.Env app) app.Command []))
            | r, [] -> r

    // The contract a host gave on the command line (`--flap-contract`) is taken off the words, and the environment
    // lookup answers for it, before anything else reads either.
    let private peeled (input: ParseInput) (argv: string list) : ParseInput * string list =
        let words, env = PluginHost.peel argv input.Env
        { input with Env = env }, words

    let tryParseIn (input: ParseInput) (argv: string list) (app: App) : Result<Matches, ParseError> =
        let input, argv = peeled input argv
        tryParseInPeeled input argv app

    let tryParseAllIn (input: ParseInput) (argv: string list) (app: App) : Result<Matches, ParseError list> =
        let input, argv = peeled input argv
        match expandWords input argv app with
        | Error e -> Error [ e ]
        | Ok argv ->
            match CommandCheck.ofApp app with
            | [] ->
                match Parser.parseCommandCollect input.Env input.Config app.Options (programOf input.Env app) app.Command [] argv with
                | Error e -> Error [ e ]
                | Ok(_, (_ :: _ as errors)) -> Error errors
                | Ok(_, []) -> tryParseInPeeled { input with ReadFile = None } argv app |> Result.mapError (fun e -> [ e ])
            | errs -> Error [ DefinitionError(String.concat "; " errs) ]

    // The program name from `argv[0]`: no directory, no `.exe`.
    let private programName (argv0: string) : string =
        let n = argv0.Substring(max (argv0.LastIndexOf '/') (argv0.LastIndexOf '\\') + 1)
        if n.ToLowerInvariant().EndsWith ".exe" then n.Substring(0, n.Length - 4) else n

    let forProgram (argv0: string) (app: App) : App =
        if not app.Options.Multicall then
            app
        else
            let cmd = app.Command
            let name = programName argv0
            match cmd.Subcommands |> List.tryFind (fun s -> List.contains name (Help.commandNames s)) with
            | None -> app
            | Some sub ->
                let sub = Help.inheritFrom cmd sub
                let globals =
                    cmd.Args
                    |> List.filter (fun g -> g.Global && not (sub.Args |> List.exists (fun a -> a.Id = g.Id)))
                let inheritsVersion = sub.VersionText.IsNone && sub.LongVersion.IsNone
                { app with
                    Command =
                        { sub with
                            Args = sub.Args @ globals
                            VersionText = (if inheritsVersion then cmd.VersionText else sub.VersionText)
                            LongVersion = (if inheritsVersion then cmd.LongVersion else sub.LongVersion) }
                    Options =
                        { app.Options with
                            Multicall = false
                            Completion = None
                            Plugin = None
                            HostPlugins = None
                            EnvPrefix = None } }

    let tryParsePartialIn (input: ParseInput) (argv: string list) (app: App) : Matches * ParseError list =
        let input, argv = peeled input argv
        let cmd = app.Command
        match expandWords input argv app with
        | Error e -> Matches.empty cmd.Name, [ e ]
        | Ok argv ->
            match CommandCheck.ofApp app with
            | [] ->
                match Parser.parseCommandCollect input.Env input.Config app.Options (programOf input.Env app) cmd [] argv with
                | Error e -> Matches.empty cmd.Name, [ e ]
                | Ok(m, (_ :: _ as errors)) -> m, errors
                | Ok(m, []) ->
                    match tryParseInPeeled { input with ReadFile = None } argv app with
                    | Ok m2 -> m2, []
                    | Error e -> m, [ e ]
            | errs -> Matches.empty cmd.Name, [ DefinitionError(String.concat "; " errs) ]

    // `parseIn` for words `PluginHost.peel` has already been applied to; `io.Env` is the lookup it returned.
    let parseInPeeled (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : Result<Matches, int> =
        let input = { input with Env = io.Env }
        let app = withThemeFlag argv app
        // Completion mode: a generated script calls the program with `<NAME>_COMPLETE=<shell>`
        // and the words typed so far. Print candidates and stop instead of parsing.
        match Complete.respond io.Env argv app with
        | Some text ->
            io.Out text
            Error 0
        | None ->
        match tryParseInPeeled input argv app with
        | Ok m ->
            // Deprecations go to stderr only, so nothing the program prints to stdout is changed.
            let theme = (coloursFor io.Env io.OutTty io.ErrTty app).ErrTheme
            m.Warnings |> List.iter (fun w -> io.Err(Warning.renderMessages (messagesOf app) theme w + "\n"))
            if app.Options.ConfigUnknown = UnknownConfigKeys.Warn then
                Config.unknownKeys app.Command input.Config
                |> List.iter (fun (key, origin) -> io.Err((messagesOf app).LabelWarning + " " + (messagesOf app).ErrUnknownConfigKey key origin + "\n"))
            Ok m
        | Error e ->
            let rendered = renderErrorWith io.Env io.OutTty io.ErrTty app e
            let text = if rendered.EndsWith "\n" then rendered else rendered + "\n"
            if ParseError.exitCode e = 0 then io.Out text else io.Err text
            Error(ParseError.exitCode e)

    let parseIn (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : Result<Matches, int> =
        let words, env = PluginHost.peel argv io.Env
        parseInPeeled { io with Env = env } input words app

    let explicitConfigPath (env: string -> string option) (explicitArg: string option) (argv: string list) (app: App) : string option =
        explicitArg
        |> Option.bind (fun id ->
            let rec chain (m: Matches) = m :: (match m.Sub with Some(_, s) -> chain s | None -> [])
            chain (Parser.parseLenient env app.Options app.Command argv)
            |> List.rev
            |> List.tryPick (fun m -> Map.tryFind id m.Values |> Option.bind List.tryLast))
