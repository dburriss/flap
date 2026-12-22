namespace Flap

open System
open Flexi.Json

/// The management subcommand (`app plugin list|describe|exec|install|upgrade|uninstall`): its definition, and its
/// handlers, which need a `PluginEnv`.
module internal PluginManage =

    open PluginScan
    open PluginIndex
    open PluginRun

    // The `plugin` subcommand as a definition only: its arguments, texts and subcommands. The handlers (which need a
    // `PluginEnv`) and the completion of plugin names are added when the program runs (`attachManagement`).
    let manageCommand (m: Messages) (name: string) : Command =
        let nameArg = Arg.create "name" |> Arg.positional 1 |> Arg.required |> Arg.valueName "NAME" |> Arg.help m.Plugin.NameHelp
        let flag id help = Arg.create id |> Arg.long id |> Arg.flag |> Arg.noEnv |> Arg.noConfig |> Arg.help help
        let sub (n: string) (about: string) = Command.create n |> Command.about about
        let list =
            sub "list" m.Plugin.ListAbout
            |> Command.arg (
                Arg.create "output"
                |> Arg.short 'o'
                |> Arg.long "output"
                |> Arg.valueName "FORMAT"
                |> Arg.possibleValues Output.names
                |> Arg.defaultValue "table"
                |> Arg.noEnv
                |> Arg.noConfig
                |> Arg.help m.Plugin.OutputHelp
            )
        let describe = sub "describe" m.Plugin.DescribeAbout |> Command.arg nameArg |> Command.arg (flag "refresh" m.Plugin.RefreshHelp)
        let exec =
            sub "exec" m.Plugin.ExecAbout
            |> Command.arg nameArg
            |> Command.arg (
                Arg.create "args"
                |> Arg.positional 2
                |> Arg.valueName "ARGS"
                |> Arg.numArgs 0 System.Int32.MaxValue
                |> Arg.trailingVarArg
                |> Arg.allowHyphenValues
                |> Arg.help m.Plugin.ExecArgsHelp
            )
        let install =
            sub "install" m.Plugin.InstallAbout
            |> Command.arg (Arg.create "source" |> Arg.positional 1 |> Arg.required |> Arg.valueName "SOURCE" |> Arg.help m.Plugin.SourceHelp)
            |> Command.arg (Arg.create "pin" |> Arg.long "pin" |> Arg.valueName "REF" |> Arg.noEnv |> Arg.noConfig |> Arg.help m.Plugin.PinHelp)
            |> Command.arg (Arg.create "name" |> Arg.long "name" |> Arg.valueName "NAME" |> Arg.noEnv |> Arg.noConfig |> Arg.help m.Plugin.InstallNameHelp)
            |> Command.arg (flag "force" m.Plugin.ForceHelp)
        let upgrade =
            sub "upgrade" m.Plugin.UpgradeAbout
            |> Command.arg (Arg.create "name" |> Arg.positional 1 |> Arg.valueName "NAME" |> Arg.conflictsWith "all" |> Arg.help m.Plugin.NameHelp)
            |> Command.arg (flag "all" m.Plugin.AllHelp)
        let remove = sub "uninstall" m.Plugin.RemoveAbout |> Command.alias "remove" |> Command.arg nameArg
        sub name m.Plugin.About
        |> Command.subcommandRequired
        |> Command.subcommand list
        |> Command.subcommand describe
        |> Command.subcommand exec
        |> Command.subcommand install
        |> Command.subcommand upgrade
        |> Command.subcommand remove

    type private ResultBuilder() =
        member _.Bind(r: Result<'a, 'e>, f: 'a -> Result<'b, 'e>) : Result<'b, 'e> = Result.bind f r
        member _.Return(x: 'a) : Result<'a, 'e> = Ok x
        member _.ReturnFrom(r: Result<'a, 'e>) : Result<'a, 'e> = r

    let private result = ResultBuilder()

    let private orFail (e: HandlerError) (x: 'a option) : Result<'a, HandlerError> =
        match x with
        | Some v -> Ok v
        | None -> Error e

    let private guard (ok: bool) (e: HandlerError) : Result<unit, HandlerError> = if ok then Ok() else Error e

    // The folder of an installed plugin is its name with the words joined by dashes (`remote-sync`) and a literal
    // dash written `_`.
    let private folderName (words: string list) : string =
        words |> List.map (fun w -> w.Replace('-', '_')) |> String.concat "-"

    // A plugin is named by what `list` shows (`remote sync`) or by its folder (`remote-sync`).
    let private isNamed (p: DiscoveredPlugin) (arg: string) : bool = p.Name = arg || folderName p.Words = arg

    let private entryNamed (arg: string) (e: IndexEntry) : bool = e.Name = arg || e.Name = arg.Replace(' ', '-')

    let private lastSegment (path: string) : string = path.Split([| '/'; '\\' |]) |> Array.last

    let private isScriptFile (env: PluginEnv) (path: string) : bool =
        let lower = path.ToLowerInvariant()
        env.Os = Os.Windows && (lower.EndsWith ".cmd" || lower.EndsWith ".bat")

    let private pretty (text: string) : string =
        match JsonValue.TryParse text with
        | Some v -> v.ToString true
        | None -> text

    // A plugin name the host accepts: without the prefix, valid, and splittable into words.
    let private acceptName (o: PluginHostOptions) (proposed: string) : string option =
        let name = if proposed.StartsWith(o.NamePrefix, StringComparison.Ordinal) then proposed.Substring o.NamePrefix.Length else proposed
        if validName name && (wordsOf o name).IsSome then Some name else None

    // Whether a built-in command is where a plugin of these words would be.
    let private builtinNamed (root: Command) (o: PluginHostOptions) (words: string list) : bool =
        let rec go (cmd: Command) (ws: string list) =
            match ws with
            | [] -> false
            | [ w ] -> cmd.Subcommands |> List.exists (named w)
            | w :: rest ->
                match cmd.Subcommands |> List.tryFind (named w) with
                | Some s -> go s rest
                | None -> false
        match words with
        | [ w ] -> w = "help" || Some w = o.ManageCommand || go root words
        | _ -> go root words

    // The file a managed plugin is installed as: `<prefix><name>`, with `.exe` on Windows (or the `.cmd` / `.bat` of a script).
    let private installedFileName (env: PluginEnv) (o: PluginHostOptions) (m: Messages) (name: string) (source: string) : Result<string, string> =
        let stem = o.NamePrefix + name
        if env.Os = Os.Windows then
            let lower = source.ToLowerInvariant()
            if lower.EndsWith ".cmd" || lower.EndsWith ".bat" then
                if o.WindowsScripts then Ok(stem + lower.Substring(lower.Length - 4)) else Error(m.Plugin.NotEnabled source)
            else
                Ok(stem + ".exe")
        else
            Ok stem

    let private managedOrFail (env: PluginEnv) (o: PluginHostOptions) (m: Messages) : Result<string, HandlerError> =
        managedDirectory env o |> orFail (failure 1 m.Plugin.ErrNoManaged)

    // Make the plugin's folder and let the installer fill it.
    let private fetchInto
        (env: PluginEnv)
        (o: PluginHostOptions)
        (m: Messages)
        (installer: Installer)
        (name: string)
        (fileName: string)
        (source: string)
        (pin: string option)
        (state: (string * string) list)
        : Result<Fetched, HandlerError> =
        match managedDirectory env o with
        | None -> Error(failure 1 m.Plugin.ErrNoManaged)
        | Some managed ->
            let folder = join env.Os [ managed; name ]
            try
                env.CreateDirectory folder
                match installer.Fetch env { Source = source; Pin = pin; Folder = folder; FileName = fileName; State = state; Messages = m } with
                | Ok f -> Ok f
                | Error reason -> Error(failure 1 (m.Plugin.ErrFetch source reason))
            with ex ->
                Error(failure 1 (m.Plugin.ErrFetch source ex.Message))

    // What was just put in place, described, as its index entry; and whether it described itself.
    let private entryFor
        (env: PluginEnv)
        (o: PluginHostOptions)
        (installer: Installer)
        (name: string)
        (fetched: Fetched)
        (pin: string option)
        : IndexEntry * bool =
        let words = defaultArg (wordsOf o name) [ name ]
        let p: DiscoveredPlugin =
            { Name = String.concat " " words
              Words = words
              Path = fetched.Path
              Source = Managed
              Shadowed = []
              Script = isScriptFile env fetched.Path
              Description = None }
        let text = ask env o p
        // What the plugin says about itself wins over what the installer reported.
        let version = text |> Option.bind (accept o) |> Option.bind (fun i -> i.Version) |> Option.orElse fetched.Version
        let entry: IndexEntry =
            { Name = name
              Path = fetched.Path
              Source = fetched.Source
              Version = version
              Pin = pin
              Describe = text
              Installer = Some installer.Id
              State = fetched.State }
        entry, text.IsSome

    // Add or replace an entry in `index.json`.
    let private putEntry (env: PluginEnv) (o: PluginHostOptions) (m: Messages) (entry: IndexEntry) : Result<unit, HandlerError> =
        let others = readIndex env o |> List.filter (fun e -> e.Name <> entry.Name)
        writeIndex env o ((others @ [ entry ]) |> List.sortWith (fun a b -> String.CompareOrdinal(a.Name, b.Name)))
        |> Result.mapError (fun reason -> failure 1 (m.Plugin.ErrIo reason))

    let private installerFor (o: PluginHostOptions) (source: string) : Installer option =
        o.Installers |> List.tryFind (fun i -> i.Recognises source)

    // The installer an index entry was installed with: the one with its recorded id; for an entry written before
    // ids existed, the one that recognises its source.
    let private installerOf (o: PluginHostOptions) (e: IndexEntry) : Installer option =
        match e.Installer with
        | Some id -> o.Installers |> List.tryFind (fun i -> i.Id = id)
        | None -> installerFor o e.Source

    /// What `install` does about a plugin that is already there.
    type Existing =
        | Refuse
        | Replace
        | Keep

    // Put a plugin in place and record it. `existing` says what an installed name means: an error (`Refuse`), a
    // fetch over it (`Replace`, `--force`), or the entry that is already in the index, returned as it is (`Keep`).
    let install
        (env: PluginEnv)
        (o: PluginHostOptions)
        (root: Command)
        (m: Messages)
        (source: string)
        (pin: string option)
        (nameOverride: string option)
        (existing: Existing)
        : Result<IndexEntry, HandlerError> =
        result {
            let! _ = managedOrFail env o m
            let! installer = installerFor o source |> orFail (failure 1 (m.Plugin.ErrNoInstaller source))
            do! guard (pin.IsNone || installer.SupportsPin) (failure 2 (m.Plugin.ErrNoPin installer.Name))
            let! plan = installer.Plan env source |> Result.mapError (fun reason -> failure 1 (m.Plugin.ErrFetch source reason))
            let! name =
                match nameOverride with
                | Some n -> acceptName o n |> orFail (failure 2 (m.Plugin.ErrBadName n))
                | None -> acceptName o plan.Name |> orFail (failure 2 (m.Plugin.ErrName source))
            do! guard (not (builtinNamed root o (defaultArg (wordsOf o name) [ name ]))) (failure 1 (m.Plugin.ErrBuiltin name))
            match existing, readIndex env o |> List.tryFind (fun e -> e.Name = name) with
            | Keep, Some entry -> return entry
            | _ ->
                let installed =
                    readIndex env o |> List.exists (fun e -> e.Name = name)
                    || scan env o |> List.exists (fun p -> p.Source = Managed && isNamed p name)
                do! guard (existing = Replace || not installed) (failure 1 (m.Plugin.ErrExists name))
                let! fileName = installedFileName env o m name plan.Source |> Result.mapError (failure 1)
                let! fetched = fetchInto env o m installer name fileName plan.Source pin []
                let entry, _ = entryFor env o installer name fetched pin
                do! putEntry env o m entry
                return entry
        }

    // Fetch an installed plugin again from the source its index entry records, keeping its pin. `Describe` of the
    // entry is `None` when the plugin did not describe itself.
    let private upgradeOne (env: PluginEnv) (o: PluginHostOptions) (m: Messages) (e: IndexEntry) : Result<IndexEntry, HandlerError> =
        result {
            do! guard (validName e.Name) (failure 1 (m.Plugin.ErrNotFound e.Name))
            do! guard (e.Source <> "") (failure 1 (m.Plugin.ErrNoSource e.Name))
            let! installer = installerOf o e |> orFail (failure 1 (m.Plugin.ErrNoInstaller e.Source))
            let pin = if installer.SupportsPin then e.Pin else None
            let! fetched = fetchInto env o m installer e.Name (lastSegment e.Path) e.Source pin e.State
            let entry, _ = entryFor env o installer e.Name fetched pin
            do! putEntry env o m entry
            return entry
        }

    // The index entry a name given by the user stands for: only a managed plugin can be upgraded.
    let private upgradeTarget (env: PluginEnv) (o: PluginHostOptions) (m: Messages) (arg: string) : Result<IndexEntry, HandlerError> =
        match readIndex env o |> List.tryFind (entryNamed arg) with
        | Some e -> Ok e
        | None ->
            if scan env o |> List.exists (fun p -> isNamed p arg) then Error(failure 1 (m.Plugin.ErrNotManaged arg))
            else Error(failure 1 (m.Plugin.ErrNotFound arg))

    // Upgrade each entry in turn; every one is tried, a failure does not stop the rest. `report` sees each result as
    // soon as it is known.
    let private upgradeEach
        (env: PluginEnv)
        (o: PluginHostOptions)
        (m: Messages)
        (report: string -> Result<IndexEntry, HandlerError> -> unit)
        (entries: IndexEntry list)
        : (string * Result<IndexEntry, HandlerError>) list =
        entries
        |> List.map (fun e ->
            let r = upgradeOne env o m e
            report e.Name r
            e.Name, r)

    /// `Plugins.upgrade`: one installed plugin, by name. Prints nothing.
    let upgradeNamed (env: PluginEnv) (o: PluginHostOptions) (m: Messages) (name: string) : Result<IndexEntry, HandlerError> =
        upgradeTarget env o m name |> Result.bind (upgradeOne env o m)

    /// `Plugins.upgradeAll`: every plugin in the index. Prints nothing.
    let upgradeAll (env: PluginEnv) (o: PluginHostOptions) (m: Messages) : (string * Result<IndexEntry, HandlerError>) list =
        upgradeEach env o m (fun _ _ -> ()) (readIndex env o)

    // Delete an installed plugin's folder and its index entry.
    let private remove (env: PluginEnv) (o: PluginHostOptions) (m: Messages) (arg: string) : Result<string, HandlerError> =
        result {
            let! managed = managedOrFail env o m
            let index = readIndex env o
            let scanned = scan env o
            let folder =
                match index |> List.tryFind (entryNamed arg), scanned |> List.tryFind (fun p -> p.Source = Managed && isNamed p arg) with
                | Some e, _ -> Some e.Name
                | None, Some p -> Some(folderName p.Words)
                | None, None -> None
            let! folder =
                match folder with
                | Some f when validName f -> Ok f
                | Some _ -> Error(failure 1 (m.Plugin.ErrNotFound arg))
                | None when scanned |> List.exists (fun p -> isNamed p arg) -> Error(failure 1 (m.Plugin.ErrNotManaged arg))
                | None -> Error(failure 1 (m.Plugin.ErrNotFound arg))
            // What the installer put elsewhere goes first: when it cannot undo it, nothing is deleted.
            let target = join env.Os [ managed; folder ]
            do!
                match index |> List.tryFind (fun e -> e.Name = folder) with
                | Some e ->
                    match installerOf o e |> Option.bind (fun i -> i.Remove) with
                    | Some hook ->
                        let installed: InstalledPlugin =
                            { Name = e.Name; Folder = target; Path = e.Path; Source = e.Source; Version = e.Version; Pin = e.Pin; State = e.State }
                        try
                            hook env installed |> Result.mapError (fun reason -> failure 1 (m.Plugin.ErrRemove e.Name reason))
                        with ex ->
                            Error(failure 1 (m.Plugin.ErrRemove e.Name ex.Message))
                    | None -> Ok()
                | None -> Ok()
            do!
                try
                    env.DeleteDirectory target
                    Ok()
                with ex ->
                    Error(failure 1 (m.Plugin.ErrIo ex.Message))
            do!
                writeIndex env o (index |> List.filter (fun e -> e.Name <> folder))
                |> Result.mapError (fun reason -> failure 1 (m.Plugin.ErrIo reason))
            return folder
        }

    // The stored describe envelope of a plugin: the index for a managed one, else the describe cache.
    let private storedEnvelope (env: PluginEnv) (o: PluginHostOptions) (p: DiscoveredPlugin) : string option =
        let fromIndex =
            match p.Source with
            | Managed -> readIndex env o |> List.tryFind (fun e -> e.Path = p.Path) |> Option.bind (fun e -> e.Describe)
            | _ -> None
        match fromIndex with
        | Some text -> Some text
        | None ->
            match env.Stat p.Path with
            | Some stamp -> readCache env o |> List.tryFind (fun c -> c.CPath = p.Path && c.CStamp = stamp) |> Option.bind (fun c -> c.CDescribe)
            | None -> None

    // Keep a new answer: in the index entry of a managed plugin, else in the describe cache.
    let private storeEnvelope (env: PluginEnv) (o: PluginHostOptions) (m: Messages) (p: DiscoveredPlugin) (text: string) : Result<unit, HandlerError> =
        let version = accept o text |> Option.bind (fun i -> i.Version)
        let index = readIndex env o
        match p.Source, index |> List.tryFind (fun e -> e.Path = p.Path) with
        | Managed, Some entry ->
            let entry = { entry with Describe = Some text; Version = version |> Option.orElse entry.Version }
            putEntry env o m entry
        | _ ->
            match env.Stat p.Path with
            | None -> Ok()
            | Some stamp ->
                let cache = readCache env o |> List.filter (fun c -> c.CPath <> p.Path)
                writeCache env o (cache @ [ { CPath = p.Path; CStamp = stamp; CDescribe = Some text } ])
                Ok()

    let private describeCommand (env: PluginEnv) (o: PluginHostOptions) (m: Messages) (ctx: Context) : Result<int, HandlerError> =
        let arg = Context.getString "name" ctx
        match scan env o |> List.tryFind (fun p -> isNamed p arg) with
        | None -> Error(failure 1 (m.Plugin.ErrNotFound arg))
        | Some p ->
            let noAnswer = failure 1 (m.Plugin.ErrNoAnswer p.Name)
            if Context.flag "refresh" ctx then
                match ask env o p with
                | None -> Error noAnswer
                | Some text ->
                    match storeEnvelope env o m p text with
                    | Error e -> Error e
                    | Ok() ->
                        ctx.Out(pretty text + "\n")
                        Ok 0
            else
                // Not described yet (a plugin that was not installed): `describe` asks once and caches the answer.
                let stored =
                    match storedEnvelope env o p with
                    | Some text -> Some text
                    | None ->
                        // Asked once and kept (a cache that cannot be written only costs a question next time).
                        let answer = ask env o p
                        answer |> Option.iter (fun text -> storeEnvelope env o m p text |> ignore)
                        answer
                match stored with
                | Some text ->
                    ctx.Out(pretty text + "\n")
                    Ok 0
                | None -> Error noAnswer

    let private sourceName (p: DiscoveredPlugin) : string =
        match p.Source with
        | Managed -> "managed"
        | Directory _ -> "directory"
        | OnPath -> "PATH"

    // One row per plugin; JSON and YAML keys stay English whatever the language of the headings.
    let private listTable (m: Messages) (index: IndexEntry list) (plugins: DiscoveredPlugin list) : Flap.Console.Table =
        let t =
            Flap.Console.Table.empty
            |> Flap.Console.Table.column m.Plugin.ColName
            |> Flap.Console.Table.column m.Plugin.ColVersion
            |> Flap.Console.Table.column m.Plugin.ColSource
            |> Flap.Console.Table.column m.Plugin.ColPath
            |> Flap.Console.Table.column m.Plugin.ColDescribes
            |> Flap.Console.Table.column m.Plugin.ColNotes
            |> Flap.Console.Table.key 0 "name"
            |> Flap.Console.Table.key 1 "version"
            |> Flap.Console.Table.key 2 "source"
            |> Flap.Console.Table.key 3 "path"
            |> Flap.Console.Table.key 4 "describes"
            |> Flap.Console.Table.key 5 "notes"
            |> Flap.Console.Table.wrapCol 3
        let orNull (s: string) : Flap.Console.Cell = if s = "" then { Text = ""; Value = Flap.Console.CellValue.Null } else Flap.Console.Cell.text s
        plugins
        |> List.fold
            (fun (acc: Flap.Console.Table) p ->
                let notes =
                    (if p.Script then [ "script" ] else [])
                    @ (if p.Shadowed.IsEmpty then [] else [ m.Plugin.NoteShadows p.Shadowed ])
                // The describe version wins; a managed plugin that does not describe itself falls back to the index.
                let indexVersion () =
                    match p.Source with
                    | Managed -> index |> List.tryFind (fun e -> e.Path = p.Path) |> Option.bind (fun e -> e.Version)
                    | _ -> None
                let version = p.Description |> Option.bind (fun i -> i.Version) |> Option.orElseWith indexVersion
                Flap.Console.Table.rowOf
                    [ Flap.Console.Cell.text p.Name
                      orNull (defaultArg version "")
                      Flap.Console.Cell.text (sourceName p)
                      Flap.Console.Cell.text p.Path
                      Flap.Console.Cell.bool p.Description.IsSome
                      |> Flap.Console.Cell.withDisplay (if p.Description.IsSome then m.Plugin.Yes else m.Plugin.No)
                      orNull (String.concat "; " notes) ]
                    acc)
            t

    let private listCommand (env: PluginEnv) (o: PluginHostOptions) (m: Messages) (width: int) (ctx: Context) : Result<int, HandlerError> =
        let format =
            match Context.tryString "output" ctx |> Option.map Output.format with
            | Some(Ok f) -> f
            | _ -> OutputFormat.Table
        let plugins = discoverWith env o
        for path in notEnabled env o do
            ctx.Err(m.Plugin.NotEnabled(lastSegment path) + "\n")
        if plugins.IsEmpty && format = OutputFormat.Table then
            ctx.Out(m.Plugin.NoneFound + "\n")
        else
            ctx.Out(Output.render format width (listTable m (readIndex env o) plugins) + "\n")
        Ok 0

    let private installCommand (env: PluginEnv) (o: PluginHostOptions) (root: App) (m: Messages) (ctx: Context) : Result<int, HandlerError> =
        let existing = if Context.flag "force" ctx then Replace else Refuse
        match install env o root.Command m (Context.getString "source" ctx) (Context.tryString "pin" ctx) (Context.tryString "name" ctx) existing with
        | Error e -> Error e
        | Ok entry ->
            ctx.Out(m.Plugin.Installed entry.Name entry.Source + "\n")
            if entry.Describe.IsNone then ctx.Err(m.Plugin.NoDescribe entry.Name + "\n")
            Ok 0

    let private upgradeCommand (env: PluginEnv) (o: PluginHostOptions) (m: Messages) (ctx: Context) : Result<int, HandlerError> =
        let targets =
            match Context.tryString "name" ctx with
            | Some arg -> upgradeTarget env o m arg |> Result.map List.singleton
            | None when Context.flag "all" ctx -> Ok(readIndex env o)
            | None -> Error(failure 2 m.Plugin.ErrUpgradeWhat)
        match targets with
        | Error e -> Error e
        | Ok [] ->
            ctx.Out(m.Plugin.NothingToUpgrade + "\n")
            Ok 0
        | Ok entries ->
            let report _ r =
                match r with
                | Ok(entry: IndexEntry) ->
                    ctx.Out(m.Plugin.Upgraded entry.Name + "\n")
                    if entry.Describe.IsNone then ctx.Err(m.Plugin.NoDescribe entry.Name + "\n")
                | Error _ -> ()
            // Every plugin is tried; the first problem is the one reported, after the others were upgraded.
            match upgradeEach env o m report entries |> List.choose (snd >> function Error err -> Some err | Ok _ -> None) with
            | [] -> Ok 0
            | [ err ] -> Error err
            | err :: rest ->
                for r in rest do
                    ctx.Err(m.LabelError + " " + r.Message + "\n")
                Error err

    let private removeCommand (env: PluginEnv) (o: PluginHostOptions) (m: Messages) (ctx: Context) : Result<int, HandlerError> =
        match remove env o m (Context.getString "name" ctx) with
        | Error e -> Error e
        | Ok name ->
            ctx.Out(m.Plugin.Removed name + "\n")
            Ok 0

    // Give the management subcommand its handlers and the completion of plugin names (both need the `PluginEnv`).
    let attachManagement (env: PluginEnv) (io: RunIo) (isTask: bool) (running: bool ref) (root: App) (app: App) : App =
        match app.Options.HostPlugins with
        | Some o when o.ManageCommand.IsSome ->
            let m = App.messagesOf app
            let width = defaultArg app.Look.HelpWidth 1000
            let sync f = Some(SyncHandler f)
            let names (managedOnly: bool) (word: string) : string list =
                let found =
                    scan env o
                    |> List.filter (fun p -> not managedOnly || p.Source = Managed)
                    |> List.map (fun p -> if managedOnly then folderName p.Words else p.Name)
                found |> List.filter (fun n -> n.StartsWith(word, StringComparison.Ordinal))
            let completing (managedOnly: bool) (sub: Command) : Command =
                { sub with Args = sub.Args |> List.map (fun a -> if a.Id = "name" then Arg.completerValues (names managedOnly) a else a) }
            let exec =
                handlerOf
                    env
                    io
                    o
                    root
                    (fun () -> scan env o)
                    isTask
                    running
                    (fun ctx -> Context.getString "name" ctx :: Context.getMany "args" ctx)
                    (fun words -> failure 127 (m.Plugin.ErrNotFound(List.head words)))
            let wire (sub: Command) : Command =
                match sub.Name with
                | "list" -> { sub with Handler = sync (listCommand env o m width) }
                | "describe" -> { completing false sub with Handler = sync (describeCommand env o m) }
                | "exec" -> { completing false sub with Handler = Some exec }
                | "install" -> { sub with Handler = sync (installCommand env o root m) }
                | "upgrade" -> { completing true sub with Handler = sync (upgradeCommand env o m) }
                | "uninstall" -> { completing true sub with Handler = sync (removeCommand env o m) }
                | _ -> sub
            let manage = o.ManageCommand.Value
            app
            |> App.map (fun cmd ->
                { cmd with
                    Subcommands =
                        cmd.Subcommands
                        |> List.map (fun s -> if s.Name = manage then { s with Subcommands = s.Subcommands |> List.map wire } else s) })
        | _ -> app
