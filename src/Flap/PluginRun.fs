namespace Flap

open System
open System.Threading.Tasks

/// Plugins as commands and as processes: the stub a plugin becomes under the host's command, and the handler
/// that starts it with the environment contract.
module internal PluginRun =

    open PluginScan

    // The stub a plugin becomes: its described tree (or just its name) as a passthrough, under the plugins
    // heading. The host looks plugins up by file name, so the aliases a plugin describes are dropped.
    let private stubOf (heading: string option) (handler: Handler option) (p: DiscoveredPlugin) : Command =
        let name = List.last p.Words
        // Nothing is known about an undescribed plugin, not even that it has `-h`: its own flags are all forwarded.
        let basis =
            match p.Description with
            | Some info -> info.Command
            | None -> { Command.create name with HelpFlag = false; VersionFlag = false }
        { basis with
            Name = name
            CommandAliases = []
            HiddenCommandAliases = []
            Passthrough = true
            Handler = handler
            CommandHelpHeading = heading }

    let named (word: string) (c: Command) = List.contains word (Help.commandNames c)

    // Put `stub` at `words` under `cmd`. A command already there wins (a plugin never replaces a built-in
    // one), and so does a passthrough on the way (it takes every word after its name).
    let rec private insert (heading: string option) (words: string list) (stub: Command) (cmd: Command) : Command =
        match words with
        | [] -> cmd
        | [ w ] -> if cmd.Subcommands |> List.exists (named w) then cmd else { cmd with Subcommands = cmd.Subcommands @ [ stub ] }
        | w :: rest ->
            match cmd.Subcommands |> List.tryFind (named w) with
            | Some s when s.Passthrough -> cmd
            | Some s ->
                { cmd with Subcommands = cmd.Subcommands |> List.map (fun x -> if obj.ReferenceEquals(x, s) then insert heading rest stub s else x) }
            | None ->
                let group = { Command.create w with SubcommandRequired = true; CommandHelpHeading = heading }
                { cmd with Subcommands = cmd.Subcommands @ [ insert heading rest stub group ] }

    let attachWith (handlerFor: DiscoveredPlugin -> Handler option) (plugins: DiscoveredPlugin list) (app: App) : App =
        let options = app.Options.HostPlugins
        let heading =
            match options with
            | Some o when o.PluginsAsCommands -> None
            | Some o -> Some(o.Heading.TrimEnd ':')
            | None -> Some "Plugins"
        let reserved = "help" :: (options |> Option.bind (fun o -> o.ManageCommand) |> Option.toList)
        app
        |> App.map (fun c ->
            plugins
            |> List.sortWith (fun a b -> String.CompareOrdinal(a.Name, b.Name))
            |> List.fold
                (fun (acc: Command) p ->
                    if p.Words.Length = 1 && List.contains p.Words.Head reserved then acc
                    else insert heading p.Words (stubOf heading (handlerFor p) p) acc)
                c)

    // The environment contract for one run (`FLAP_PLUGIN_API/HOST/NAME/HOST_BIN`, the theme and the colour choice, then the host's `passEnv` rules).
    let contract (env: PluginEnv) (io: RunIo) (o: PluginHostOptions) (root: App) (p: DiscoveredPlugin) : (string * string) list =
        [ "FLAP_PLUGIN_API", string PluginHost.version
          "FLAP_PLUGIN_HOST", o.App
          "FLAP_PLUGIN_NAME", p.Name ]
        @ (env.HostBin |> Option.map (fun b -> "FLAP_PLUGIN_HOST_BIN", b) |> Option.toList)
        @ App.pluginDisplayVars io.Env root
        @ (o.PassEnv
           |> List.filter (fun (only, _) -> only |> Option.forall (fun n -> n = p.Name))
           |> List.collect (fun (_, rule) -> rule io.Env)
           |> List.filter (fun (k, _) -> not (k.StartsWith("FLAP_PLUGIN_", System.StringComparison.Ordinal))))

    // Whether the contract goes on the command line: the plugin said so in its describe answer (`contractFlag`) and
    // is not a script (a script cannot be given arbitrary words safely). Anything else gets the variables.
    let private takesFlag (p: DiscoveredPlugin) : bool =
        not p.Script && (p.Description |> Option.exists (fun d -> d.ContractFlag))

    // The words and variables to start `p` with: for a plugin that takes the flag, the `FLAP_PLUGIN_*` variables
    // become `--flap-contract` words before its arguments and are no longer set, so no child of the plugin
    // inherits them; the rest (colour, `passEnv` rules) stay variables.
    let withContract (p: DiscoveredPlugin) (vars: (string * string) list) (args: string list) : string list * (string * string) list =
        if takesFlag p then
            let isContract (k: string) = k.StartsWith("FLAP_PLUGIN_", System.StringComparison.Ordinal)
            PluginHost.contractArgs vars @ args, vars |> List.filter (fun (k, _) -> not (isContract k))
        else
            args, vars

    let failure (code: int) (message: string) : HandlerError = { Message = message; Tip = None; Code = code }

    let private isPrefix (prefix: string list) (words: string list) : bool =
        prefix.Length <= words.Length && List.take prefix.Length words = prefix

    // The plugin to run and its arguments: the longest plugin whose words start the words typed (the path of the
    // stub and what followed it), so `app remote sync` runs `app-remote-sync` when it exists, not `app-remote`.
    let private resolve (plugins: DiscoveredPlugin list) (words: string list) : (DiscoveredPlugin * string list) option =
        plugins
        |> List.filter (fun p -> isPrefix p.Words words)
        |> List.sortByDescending (fun p -> p.Words.Length)
        |> List.tryHead
        |> Option.map (fun p -> p, List.skip p.Words.Length words)

    // The words of a stub's command line: its path, then what followed it.
    let stubWords (ctx: Context) : string list = ctx.Path @ (ctx.External |> Option.map snd |> Option.defaultValue [])

    let target (plugins: DiscoveredPlugin list) (ctx: Context) : (DiscoveredPlugin * string list) option =
        resolve plugins (stubWords ctx)

    // What can be checked before starting: 127 when the file has gone since it was listed, 126 when a script
    // plugin is given an argument that cannot be passed to it safely.
    let private precheck (env: PluginEnv) (p: DiscoveredPlugin) (args: string list) : Result<string * ProcessArgs, HandlerError> =
        if not (env.IsExecutable p.Path) then
            Error(failure 127 ("plugin '" + p.Name + "' was found at '" + p.Path + "' but is gone"))
        else
            launch env p args |> Result.mapError (fun m -> failure 126 ("cannot run plugin '" + p.Name + "': " + m))

    let private cannotStart (p: DiscoveredPlugin) (ex: exn) : HandlerError =
        failure 126 ("cannot run plugin '" + p.Name + "' (" + p.Path + "): " + ex.Message)

    // The handler of every stub. Sync: blocks in `Exec` with the host ignoring Ctrl+C meanwhile (the terminal sends
    // it to the plugin too, which decides for itself how to stop). Task: `ExecTask` when there is one; `running` keeps
    // the generic second-Ctrl+C exit from leaving the plugin behind.
    let handlerOf
        (env: PluginEnv)
        (io: RunIo)
        (o: PluginHostOptions)
        (root: App)
        (plugins: unit -> DiscoveredPlugin list)
        (isTask: bool)
        (running: bool ref)
        (wordsOf: Context -> string list)
        (notFound: string list -> HandlerError)
        : Handler =
        let prepare (ctx: Context) : Result<DiscoveredPlugin * string * ProcessArgs * (string * string) list, HandlerError> =
            match resolve (plugins ()) (wordsOf ctx) with
            | None -> Error(notFound (wordsOf ctx))
            | Some(p, args) ->
                // Running names alone are scanned; what the plugin said about itself is read from the index and
                // the cache, never by starting it.
                let p = if p.Description.IsSome then p else (match PluginIndex.known env o [ p ] with [ k ] -> k | _ -> p)
                let words, vars = withContract p (contract env io o root p) args
                match precheck env p words with
                | Error e -> Error e
                | Ok(program, pargs) -> Ok(p, program, pargs, vars)
        if isTask then
            TaskHandler(fun ctx ->
                task {
                    match prepare ctx with
                    | Error e -> return Error e
                    | Ok(p, program, args, vars) ->
                        running.Value <- true
                        try
                            try
                                let! code =
                                    match env.ExecTask with
                                    | Some start -> start program args vars
                                    | None -> Task.FromResult(env.Exec program args vars)
                                return Ok code
                            with ex ->
                                return Error(cannotStart p ex)
                        finally
                            running.Value <- false
                })
        else
            SyncHandler(fun ctx ->
                match prepare ctx with
                | Error e -> Error e
                | Ok(p, program, args, vars) ->
                    let unsubscribe = io.OnInterrupt ignore
                    try
                        try
                            Ok(env.Exec program args vars)
                        with ex ->
                            Error(cannotStart p ex)
                    finally
                        unsubscribe ())
