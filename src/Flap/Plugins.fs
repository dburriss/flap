namespace Flap

open System
open System.Threading.Tasks
open Flexi.Json

/// Size and modification time of a file: the key of the describe cache (`PluginEnv.Stat`). What `Modified` counts
/// (ticks, Unix seconds) is up to the environment, as long as it changes when the file does.
type FileStamp = { Size: int64; Modified: int64 }

/// Every effect the host side of plugins needs, so tests pass a fake one and never touch the real PATH or start a
/// process. `PluginEnv.system` (the real one, .NET only) comes with running plugins.
type PluginEnv =
    { /// An environment variable.
      Env: string -> string option
      /// The names (not paths) of the entries of a folder; empty when it does not exist.
      ListDir: string -> string list
      /// Whether the file exists and can be run.
      IsExecutable: string -> bool
      /// Size and modification time of a file; `None` when it does not exist.
      Stat: string -> FileStamp option
      /// The text of a file; `None` when it cannot be read.
      ReadFile: string -> string option
      /// Write a file, creating its folder; may raise.
      WriteFile: string -> string -> unit
      /// Run a program with its stdio inherited and these extra environment variables; its exit code.
      Exec: string -> string list -> (string * string) list -> int
      /// The same without blocking, when the platform can.
      ExecTask: (string -> string list -> (string * string) list -> Task<int>) option
      /// Run a program with stdin closed and a timeout; its stdout, or why not (used for `--flap-describe`).
      Capture: string -> string list -> TimeSpan -> Result<string, string>
      Os: Os }

/// Where a plugin was found.
type PluginSource =
    /// In the managed folder (`<Dirs.dataDir app>/plugins/<name>/app-<name>`).
    | Managed
    /// In a folder named with `PluginHostOptions.directory`.
    | Directory of string
    /// On the PATH (`PluginHostOptions.searchPath`).
    | OnPath

/// A plugin found on disk.
type DiscoveredPlugin =
    { /// What the user types: `foo` for `app-foo`, `remote sync` for a multi-word `app-remote-sync`.
      Name: string
      /// The words of `Name`: `["foo"]`, `["remote"; "sync"]`.
      Words: string list
      /// The file that runs.
      Path: string
      Source: PluginSource
      /// The same name found later, in other places: not run.
      Shadowed: string list
      /// Whether it is a Windows `.cmd` or `.bat` file.
      Script: bool
      /// What `--flap-describe` said (or the index): `None` until described, or when it gave no valid answer.
      Description: PluginInfo option }

module Plugins =

    /// Record that this program runs plugins found by `options` (pure). `Plugins.scan`, `describe` and `attach`
    /// read the same options.
    let enable (options: PluginHostOptions) (c: Command) : Command = { c with HostPlugins = Some options }

    let private sep (os: Os) = if os = Os.Windows then "\\" else "/"

    let private join (os: Os) (parts: string list) : string =
        match parts with
        | [] -> ""
        | first :: rest -> rest |> List.fold (fun (acc: string) p -> acc.TrimEnd([| '/'; '\\' |]) + sep os + p) first

    /// The managed folder: `PluginHostOptions.managedDirectory`, else `<Dirs.dataDirWith app>/plugins`; `None` with
    /// `noManagedDirectory` or without a home directory.
    let managedDirectory (env: PluginEnv) (o: PluginHostOptions) : string option =
        if o.NoManagedFolder then None
        else
            match o.ManagedFolder with
            | Some d -> Some d
            | None -> Dirs.dataDirWith env.Env env.Os o.App |> Option.map (fun d -> join env.Os [ d; "plugins" ])

    /// Where the index of managed plugins is: `index.json` in the managed folder.
    let indexPath (env: PluginEnv) (o: PluginHostOptions) : string option =
        managedDirectory env o |> Option.map (fun d -> join env.Os [ d; "index.json" ])

    /// Where the describe answers of plugins that were not installed are cached: `<Dirs.cacheDirWith app>/plugins/describe.json`.
    let cachePath (env: PluginEnv) (o: PluginHostOptions) : string option =
        Dirs.cacheDirWith env.Env env.Os o.App |> Option.map (fun d -> join env.Os [ d; "plugins"; "describe.json" ])

    /// Whether the end user turned plugins off (`PluginHostOptions.disableEnv`): the variable is set to something
    /// other than empty, `0` or `false`.
    let disabled (env: PluginEnv) (o: PluginHostOptions) : bool =
        match o.DisableVar |> Option.bind env.Env with
        | Some v ->
            let v = v.Trim().ToLowerInvariant()
            not (v = "" || v = "0" || v = "false")
        | None -> false

    // `[a-z0-9][a-z0-9_-]*`
    let private validName (n: string) : bool =
        let ok (c: char) = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')
        n.Length > 0 && ok n.[0] && n |> Seq.forall (fun c -> ok c || c = '_' || c = '-')

    // The words of a name in multi-word mode: dashes separate words, `_` is a dash inside one.
    let private wordsOf (o: PluginHostOptions) (name: string) : string list option =
        if not o.MultiWord then Some [ name ]
        else
            let words = name.Split('-') |> List.ofArray
            if words |> List.forall (fun w -> w <> "") then Some(words |> List.map (fun w -> w.Replace('_', '-'))) else None

    // The name a file stands for, and whether it is a script: the file name without the prefix and, on Windows,
    // without `.exe` (and `.cmd` / `.bat` when scripts are on). `None` when it is not a plugin file name.
    let private nameOfFile (os: Os) (o: PluginHostOptions) (file: string) : (string * bool) option =
        let lower = file.ToLowerInvariant()
        let stem, script =
            if os = Os.Windows then
                if lower.EndsWith ".exe" then Some(file.Substring(0, file.Length - 4)), false
                elif o.WindowsScripts && (lower.EndsWith ".cmd" || lower.EndsWith ".bat") then Some(file.Substring(0, file.Length - 4)), true
                else None, false
            else Some file, false
        match stem with
        | Some s when s.StartsWith(o.NamePrefix, StringComparison.Ordinal) && s.Length > o.NamePrefix.Length ->
            let n = s.Substring o.NamePrefix.Length
            if validName n then Some(n, script) else None
        | _ -> None

    // The candidate file names of a managed plugin folder, in the order tried.
    let private managedFiles (os: Os) (o: PluginHostOptions) (name: string) : (string * bool) list =
        let stem = o.NamePrefix + name
        if os = Os.Windows then
            (stem + ".exe", false) :: (if o.WindowsScripts then [ stem + ".cmd", true; stem + ".bat", true ] else [])
        else
            [ stem, false ]

    let private pathDirs (env: PluginEnv) : string list =
        match env.Env "PATH" with
        | Some p -> p.Split(if env.Os = Os.Windows then ';' else ':') |> Array.filter (fun d -> d.Trim() <> "") |> List.ofArray
        | None -> []

    /// Find plugins by name and path, without describing them (nothing is run). Folders are searched in order:
    /// the managed one (`<name>/<prefix><name>`), the named ones, then the PATH when asked for. The first file
    /// found for a name wins; later ones are in `Shadowed`. A name must look like `[a-z0-9][a-z0-9_-]*` and the file
    /// must be executable. Sorted by name. Nothing is found when the end user turned plugins off.
    let scan (env: PluginEnv) (o: PluginHostOptions) : DiscoveredPlugin list =
        if disabled env o then []
        else
            let os = env.Os
            let found (name: string) (path: string) (source: PluginSource) (script: bool) : DiscoveredPlugin option =
                wordsOf o name
                |> Option.map (fun words ->
                    { Name = String.concat " " words
                      Words = words
                      Path = path
                      Source = source
                      Shadowed = []
                      Script = script
                      Description = None })
            let managed =
                match managedDirectory env o with
                | None -> []
                | Some dir ->
                    env.ListDir dir
                    |> List.filter validName
                    |> List.choose (fun name ->
                        managedFiles os o name
                        |> List.tryPick (fun (file, script) ->
                            let path = join os [ dir; name; file ]
                            if env.IsExecutable path then found name path Managed script else None))
            let inFolder (source: PluginSource) (dir: string) =
                env.ListDir dir
                |> List.sort
                |> List.choose (fun file ->
                    nameOfFile os o file
                    |> Option.bind (fun (name, script) ->
                        let path = join os [ dir; file ]
                        if env.IsExecutable path then found name path source script else None))
            let all =
                managed
                @ (o.Folders |> List.collect (fun d -> inFolder (Directory d) d))
                @ (if o.UsePath then pathDirs env |> List.collect (fun d -> inFolder OnPath d) else [])
            all
            |> List.fold
                (fun (acc: DiscoveredPlugin list) p ->
                    match acc |> List.tryFind (fun q -> q.Name = p.Name) with
                    | Some q -> acc |> List.map (fun x -> if x.Name = q.Name then { x with Shadowed = x.Shadowed @ [ p.Path ] } else x)
                    | None -> acc @ [ p ])
                []
            |> List.sortWith (fun a b -> String.CompareOrdinal(a.Name, b.Name))

    // ---------------------------------------------------------------- the index and the describe cache

    /// A managed plugin as `index.json` records it (written when it is installed or upgraded).
    type IndexEntry =
        { /// The plugin name.
          Name: string
          /// The file that runs.
          Path: string
          /// Where it came from (the installer's own text: a path, a URL).
          Source: string
          Version: string option
          /// The reference it is pinned to (`--pin`), when it is.
          Pin: string option
          /// What `--flap-describe` printed when it was installed: the envelope text.
          Describe: string option }

    let private indexVersion = 1
    let private cacheVersion = 1

    let private prop (name: string) (props: (string * JsonValue) array) : JsonValue option =
        props |> Array.tryFind (fun (k, _) -> k = name) |> Option.map snd |> Option.filter (fun v -> v <> JsonValue.Null)

    let private strProp name props = match prop name props with Some(JsonValue.String s) -> Some s | _ -> None
    let private intProp name props = match prop name props with Some(JsonValue.Integer n) -> Some(int64 n) | _ -> None
    let private listProp name props = match prop name props with Some(JsonValue.Array xs) -> List.ofArray xs | _ -> []
    let private records (xs: JsonValue list) = xs |> List.choose (fun x -> match x with JsonValue.Record p -> Some p | _ -> None)
    let private strOpt (s: string option) = match s with Some s -> JsonValue.String s | None -> JsonValue.Null

    // A describe answer embedded as JSON (or null when it is not JSON), and back to text.
    let private embed (text: string option) : JsonValue =
        match text |> Option.bind (fun t -> JsonValue.TryParse t) with
        | Some v -> v
        | None -> JsonValue.Null
    let private unembed (props: (string * JsonValue) array) : string option =
        prop "describe" props |> Option.map (fun v -> v.ToString false)

    /// The managed plugins `index.json` records. Empty when there is no index, it cannot be read or parsed, or it
    /// has a version this Flap does not know.
    let readIndex (env: PluginEnv) (o: PluginHostOptions) : IndexEntry list =
        match indexPath env o |> Option.bind env.ReadFile |> Option.bind (fun t -> JsonValue.TryParse t) with
        | Some(JsonValue.Record root) when intProp "indexVersion" root = Some(int64 indexVersion) ->
            records (listProp "plugins" root)
            |> List.choose (fun p ->
                match strProp "name" p, strProp "path" p with
                | Some name, Some path ->
                    Some
                        { Name = name
                          Path = path
                          Source = defaultArg (strProp "source" p) ""
                          Version = strProp "version" p
                          Pin = strProp "pin" p
                          Describe = unembed p }
                | _ -> None)
        | _ -> []

    /// Write `index.json` (the whole list), through `PluginEnv.WriteFile`. An `Error` says why it could not.
    let writeIndex (env: PluginEnv) (o: PluginHostOptions) (entries: IndexEntry list) : Result<unit, string> =
        match indexPath env o with
        | None -> Error "there is no managed plugin folder"
        | Some path ->
            let entry (e: IndexEntry) =
                JsonValue.Record
                    [| "name", JsonValue.String e.Name
                       "path", JsonValue.String e.Path
                       "source", JsonValue.String e.Source
                       "version", strOpt e.Version
                       "pin", strOpt e.Pin
                       "describe", embed e.Describe |]
            let doc =
                JsonValue.Record
                    [| "indexVersion", JsonValue.Integer(int64 indexVersion)
                       "plugins", JsonValue.Array(entries |> List.map entry |> Array.ofList) |]
            try
                env.WriteFile path (doc.ToString true + "\n")
                Ok()
            with e ->
                Error(e.Message)

    // One cache line: a file as it was when it was described, and what it answered (None: no valid answer).
    type private CacheEntry = { CPath: string; CStamp: FileStamp; CDescribe: string option }

    let private readCache (env: PluginEnv) (o: PluginHostOptions) : CacheEntry list =
        match cachePath env o |> Option.bind env.ReadFile |> Option.bind (fun t -> JsonValue.TryParse t) with
        | Some(JsonValue.Record root) when intProp "cacheVersion" root = Some(int64 cacheVersion) ->
            records (listProp "entries" root)
            |> List.choose (fun p ->
                match strProp "path" p, intProp "size" p, intProp "modified" p with
                | Some path, Some size, Some modified ->
                    Some { CPath = path; CStamp = { Size = size; Modified = modified }; CDescribe = unembed p }
                | _ -> None)
        | _ -> []

    // Best effort: a cache that cannot be written only costs a describe next time.
    let private writeCache (env: PluginEnv) (o: PluginHostOptions) (entries: CacheEntry list) : unit =
        match cachePath env o with
        | None -> ()
        | Some path ->
            let entry (e: CacheEntry) =
                JsonValue.Record
                    [| "path", JsonValue.String e.CPath
                       "size", JsonValue.Integer e.CStamp.Size
                       "modified", JsonValue.Integer e.CStamp.Modified
                       "describe", embed e.CDescribe |]
            let doc =
                JsonValue.Record
                    [| "cacheVersion", JsonValue.Integer(int64 cacheVersion)
                       "entries", JsonValue.Array(entries |> List.map entry |> Array.ofList) |]
            try env.WriteFile path (doc.ToString true + "\n") with _ -> ()

    // A describe answer is used only when it is a valid envelope written for this host.
    let private accept (o: PluginHostOptions) (text: string) : PluginInfo option =
        match Plugin.ofEnvelope text with
        | Ok info when info.Host = o.App -> Some info
        | _ -> None

    /// Fill in `Description`: from the index for a managed plugin it records, else from the describe cache (a
    /// file with the same path, size and modification time), else by running `<plugin> --flap-describe` through
    /// `PluginEnv.Capture` with `PluginHostOptions.describeTimeout` and caching the answer. An answer that is not a
    /// valid envelope for this host (not JSON, an unknown `flapPlugin`, another host, a timeout) leaves `Description`
    /// as `None`: the plugin is still listed by name and still runs. That outcome is cached too, so a program that
    /// cannot describe itself is not started again until the file changes.
    let describe (env: PluginEnv) (o: PluginHostOptions) (plugins: DiscoveredPlugin list) : DiscoveredPlugin list =
        let index = readIndex env o
        let cache = readCache env o
        let fresh = System.Collections.Generic.List<CacheEntry>()
        let one (p: DiscoveredPlugin) : DiscoveredPlugin =
            let fromIndex =
                match p.Source with
                | Managed -> index |> List.tryFind (fun (e: IndexEntry) -> e.Path = p.Path && e.Describe.IsSome)
                | _ -> None
            match fromIndex with
            | Some e -> { p with Description = accept o e.Describe.Value }
            | None ->
                match env.Stat p.Path with
                | None -> p
                | Some stamp ->
                    match cache |> List.tryFind (fun c -> c.CPath = p.Path && c.CStamp = stamp) with
                    | Some c -> { p with Description = c.CDescribe |> Option.bind (accept o) }
                    | None ->
                        let answer =
                            match env.Capture p.Path [ "--flap-describe" ] o.DescribeTimeout with
                            | Ok text -> accept o text |> Option.map (fun _ -> text)
                            | Error _ -> None
                        fresh.Add { CPath = p.Path; CStamp = stamp; CDescribe = answer }
                        { p with Description = answer |> Option.bind (accept o) }
        let described = plugins |> List.map one
        if fresh.Count > 0 then
            let replaced = fresh |> Seq.map (fun c -> c.CPath) |> Set.ofSeq
            writeCache env o ((cache |> List.filter (fun c -> not (replaced.Contains c.CPath))) @ List.ofSeq fresh)
        described

    /// `scan` then `describe`: every plugin the host can find, with what each says about itself.
    let discoverWith (env: PluginEnv) (o: PluginHostOptions) : DiscoveredPlugin list = scan env o |> describe env o

    // ---------------------------------------------------------------- attaching plugins to a command

    // The stub a plugin becomes: its described tree (or just its name) as a passthrough, under the plugins
    // heading. The host looks plugins up by file name, so the aliases a plugin describes are dropped.
    let private stubOf (heading: string) (p: DiscoveredPlugin) : Command =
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
            CommandHelpHeading = Some(heading.TrimEnd ':') }

    let private named (word: string) (c: Command) = List.contains word (Help.commandNames c)

    // Put `stub` at `words` under `cmd`. A command already there wins (a plugin never replaces a built-in
    // one), and so does a passthrough on the way (it takes every word after its name).
    let rec private insert (heading: string) (words: string list) (stub: Command) (cmd: Command) : Command =
        match words with
        | [] -> cmd
        | [ w ] -> if cmd.Subcommands |> List.exists (named w) then cmd else { cmd with Subcommands = cmd.Subcommands @ [ stub ] }
        | w :: rest ->
            match cmd.Subcommands |> List.tryFind (named w) with
            | Some s when s.Passthrough -> cmd
            | Some s ->
                { cmd with Subcommands = cmd.Subcommands |> List.map (fun x -> if obj.ReferenceEquals(x, s) then insert heading rest stub s else x) }
            | None ->
                let group = { Command.create w with SubcommandRequired = true; CommandHelpHeading = Some(heading.TrimEnd ':') }
                { cmd with Subcommands = cmd.Subcommands @ [ insert heading rest stub group ] }

    /// Add the plugins to the command as subcommands (pure). Each becomes a `Command.passthrough` stub carrying what
    /// it described (or just its name), listed under the heading of `PluginHostOptions.heading` (`Plugins:`), so help,
    /// man pages, Markdown, the JSON spec, static completions and `Command.check` treat it like a built-in command.
    /// Its words are forwarded untouched, as `Matches.externalArgs` and `Context.External`.
    ///
    /// - A command with the same name or alias always wins, so a plugin never shadows a built-in command; neither
    ///   does it take `help` or the management command's name.
    /// - An unknown word is still an `UnknownSubcommand` error, and its did-you-mean tip now draws from built-in
    ///   commands and plugins together.
    /// - With `PluginHostOptions.multiWord`, `app-remote-sync` becomes `sync` under `remote`: under the built-in
    ///   `remote` if there is one, else under a new group of that name. A plugin named `remote` takes every word
    ///   after it, so the parser sends `app remote sync` to `app-remote` while both exist.
    let attach (plugins: DiscoveredPlugin list) (c: Command) : Command =
        let options = c.HostPlugins
        let heading = options |> Option.map (fun o -> o.Heading) |> Option.defaultValue "Plugins:"
        let reserved = "help" :: (options |> Option.bind (fun o -> o.ManageCommand) |> Option.toList)
        plugins
        |> List.sortWith (fun a b -> String.CompareOrdinal(a.Name, b.Name))
        |> List.fold
            (fun (acc: Command) p ->
                if p.Words.Length = 1 && List.contains p.Words.Head reserved then acc
                else insert heading p.Words (stubOf heading p) acc)
            c
