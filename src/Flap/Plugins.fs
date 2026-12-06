namespace Flap

open System
open System.Threading.Tasks
open Flexi.Json

/// Size and modification time of a file: the key of the describe cache (`PluginEnv.Stat`). What `Modified` counts
/// (ticks, Unix seconds) is up to the environment, as long as it changes when the file does.
type FileStamp = { Size: int64; Modified: int64 }

/// What a process is started with: separate arguments (the normal case, no shell in between) or one raw command
/// line, used verbatim (on Windows, for `cmd.exe` running a `.cmd` or `.bat` script, which reads it by its own rules).
type ProcessArgs =
    | Arguments of string list
    | RawCommandLine of string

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
      Exec: string -> ProcessArgs -> (string * string) list -> int
      /// The same without blocking, when the platform can.
      ExecTask: (string -> ProcessArgs -> (string * string) list -> Task<int>) option
      /// Run a program with these extra environment variables, stdin closed and a timeout; its stdout when it
      /// exits with 0, or why not (used for `--flap-describe` and dynamic completions).
      Capture: string -> ProcessArgs -> (string * string) list -> TimeSpan -> Result<string, string>
      /// The host's own path (`FLAP_PLUGIN_HOST_BIN`), so a plugin can call back; `None` when it is not known.
      HostBin: string option
      Os: Os }

#if !FABLE_COMPILER
/// The real `PluginEnv`, on .NET: the process environment, `System.IO` and `System.Diagnostics.Process`.
module PluginEnv =

    let private start (path: string) (args: ProcessArgs) (vars: (string * string) list) (redirect: bool) : System.Diagnostics.Process =
        let psi = System.Diagnostics.ProcessStartInfo(path)
        match args with
        | Arguments xs ->
            for a in xs do
                psi.ArgumentList.Add a
        | RawCommandLine line -> psi.Arguments <- line
        psi.UseShellExecute <- false
        if redirect then
            psi.RedirectStandardInput <- true
            psi.RedirectStandardOutput <- true
            psi.RedirectStandardError <- true
        for (k, v) in vars do
            psi.Environment.[k] <- v
        System.Diagnostics.Process.Start psi

    let private isExecutable (path: string) : bool =
        System.IO.File.Exists path
#if NET7_0_OR_GREATER
        && (System.OperatingSystem.IsWindows()
            || (System.IO.File.GetUnixFileMode path
                &&& (System.IO.UnixFileMode.UserExecute ||| System.IO.UnixFileMode.GroupExecute ||| System.IO.UnixFileMode.OtherExecute))
               <> enum 0)
#endif

    // The running program's own path; `dotnet app.dll` has none that a plugin could call back.
    let private hostBin () : string option =
#if NET6_0_OR_GREATER
        match System.Environment.ProcessPath with
        | null -> None
        | p when System.IO.Path.GetFileNameWithoutExtension p = "dotnet" -> None
        | p -> Some p
#else
        None
#endif

    /// Run with stdio inherited and wait; the exit code (`128 + n` when a signal `n` ended it, as the shell reports).
    let private exec (path: string) (args: ProcessArgs) (vars: (string * string) list) : int =
        use p = start path args vars false
        p.WaitForExit()
        p.ExitCode

    let private execTask (path: string) (args: ProcessArgs) (vars: (string * string) list) : Task<int> =
        // `Process.WaitForExitAsync` is not in netstandard2.1: wait for the `Exited` event instead.
        let done' = TaskCompletionSource<int>()
        let p = start path args vars false
        p.EnableRaisingEvents <- true
        p.Exited.Add(fun _ ->
            let code = p.ExitCode
            p.Dispose()
            done'.TrySetResult code |> ignore)
        done'.Task

    // Stdin closed, stdout read, stderr drained (so a chatty plugin cannot block); killed after `timeout`.
    let private capture (path: string) (args: ProcessArgs) (vars: (string * string) list) (timeout: TimeSpan) : Result<string, string> =
        try
            use p = start path args vars true
            p.StandardInput.Close()
            let out = p.StandardOutput.ReadToEndAsync()
            let err = p.StandardError.ReadToEndAsync()
            if p.WaitForExit(int timeout.TotalMilliseconds) then
                p.WaitForExit()
                err.Wait()
                if p.ExitCode = 0 then Ok out.Result else Error("exited with code " + string p.ExitCode)
            else
                (try
#if NET5_0_OR_GREATER
                    p.Kill true
#else
                    p.Kill()
#endif
                 with _ -> ())
                Error("no answer within " + string (int timeout.TotalMilliseconds) + " ms")
        with ex ->
            Error ex.Message

    /// The real environment, files and processes. `Plugins.run` and `runTask` use it.
    let system () : PluginEnv =
        { Env =
            fun name ->
                match System.Environment.GetEnvironmentVariable name with
                | null -> None
                | v -> Some v
          ListDir =
            fun dir ->
                try
                    if System.IO.Directory.Exists dir then
                        System.IO.Directory.GetFileSystemEntries dir |> Array.map System.IO.Path.GetFileName |> List.ofArray
                    else
                        []
                with _ ->
                    []
          IsExecutable = isExecutable
          Stat =
            fun path ->
                try
                    let f = System.IO.FileInfo path
                    if f.Exists then Some { Size = f.Length; Modified = f.LastWriteTimeUtc.Ticks } else None
                with _ ->
                    None
          ReadFile =
            fun path ->
                try
                    if System.IO.File.Exists path then Some(System.IO.File.ReadAllText path) else None
                with _ ->
                    None
          WriteFile =
            fun path text ->
                match System.IO.Path.GetDirectoryName path with
                | null | "" -> ()
                | dir -> System.IO.Directory.CreateDirectory dir |> ignore
                System.IO.File.WriteAllText(path, text)
          Exec = exec
          ExecTask = Some execTask
          Capture = capture
          HostBin = hostBin ()
          Os = Dirs.currentOs () }
#endif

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

    // ---------------------------------------------------------------- Windows scripts

    let private unsafeChars = [ '"'; '%'; '!'; '^'; '&'; '|'; '<'; '>'; '\r'; '\n' ]

    let private charName (c: char) : string =
        match c with
        | '\r' -> "a carriage return"
        | '\n' -> "a newline"
        | c -> "'" + string c + "'"

    let private shown (text: string) : string = text.Replace("\r", "\\r").Replace("\n", "\\n")

    /// The arguments of `cmd.exe` that run a `.cmd` or `.bat` script with `args`: `/d /s /c "<script> <args>"`, the
    /// script and every argument in double quotes (`/d` skips the AutoRun command, `/s` makes the outer quotes
    /// predictable). `cmd.exe` reads a line by its own rules (`%VAR%`, `^`, `&`, `|`, `<`, `>`), not the ones an
    /// `.exe` follows, so an argument (or the script path) containing `"`, `%`, `!`, `^`, `&`, `|`, `<`, `>`, a
    /// carriage return or a newline is refused, never escaped: the `Error` names it and says why. An empty argument
    /// is `""`. Pure.
    let scriptCommandLine (script: string) (args: string list) : Result<string, string> =
        let bad (text: string) = text |> Seq.tryFind (fun c -> List.contains c unsafeChars)
        let quote (a: string) = "\"" + a + "\""
        match bad script with
        | Some c -> Error("the script path '" + shown script + "' contains " + charName c + " and cannot be run safely as a script plugin")
        | None ->
            let refused =
                args
                |> List.tryPick (fun a -> bad a |> Option.map (fun c -> "argument '" + shown a + "' cannot be passed safely to a script plugin (it contains " + charName c + ")"))
            match refused with
            | Some message -> Error message
            | None -> Ok("/d /s /c \"" + String.concat " " (quote script :: (args |> List.map quote)) + "\"")

    // What to start for a plugin and its arguments: the file itself, or `cmd.exe` for a script.
    let private launch (env: PluginEnv) (p: DiscoveredPlugin) (args: string list) : Result<string * ProcessArgs, string> =
        if p.Script then
            scriptCommandLine p.Path args
            |> Result.map (fun line -> (env.Env "COMSPEC" |> Option.defaultValue "cmd.exe"), RawCommandLine line)
        else
            Ok(p.Path, Arguments args)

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

    /// The `.cmd` and `.bat` plugin files `scan` skipped because `PluginHostOptions.windowsScripts` is off (what
    /// `app plugin list` reports as `found but not enabled: app-foo.cmd`). Empty on other systems, when scripts are
    /// on, and when the end user turned plugins off. Reads folders only; nothing is run.
    let notEnabled (env: PluginEnv) (o: PluginHostOptions) : string list =
        if env.Os <> Os.Windows || o.WindowsScripts then []
        else scan env { o with WindowsScripts = true } |> List.filter (fun p -> p.Script) |> List.map (fun p -> p.Path)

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
                            match launch env p [ "--flap-describe" ] with
                            | Ok(program, args) ->
                                match env.Capture program args [] o.DescribeTimeout with
                                | Ok text -> accept o text |> Option.map (fun _ -> text)
                                | Error _ -> None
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
    let private stubOf (heading: string) (handler: Handler option) (p: DiscoveredPlugin) : Command =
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

    let private attachWith (handlerFor: DiscoveredPlugin -> Handler option) (plugins: DiscoveredPlugin list) (c: Command) : Command =
        let options = c.HostPlugins
        let heading = options |> Option.map (fun o -> o.Heading) |> Option.defaultValue "Plugins:"
        let reserved = "help" :: (options |> Option.bind (fun o -> o.ManageCommand) |> Option.toList)
        plugins
        |> List.sortWith (fun a b -> String.CompareOrdinal(a.Name, b.Name))
        |> List.fold
            (fun (acc: Command) p ->
                if p.Words.Length = 1 && List.contains p.Words.Head reserved then acc
                else insert heading p.Words (stubOf heading (handlerFor p) p) acc)
            c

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
    let attach (plugins: DiscoveredPlugin list) (c: Command) : Command = attachWith (fun _ -> None) plugins c

    // ---------------------------------------------------------------- running a plugin

    // The environment contract for one run (`FLAP_PLUGIN_API/HOST/NAME/HOST_BIN`, the theme and the colour choice).
    let private contract (env: PluginEnv) (io: RunIo) (o: PluginHostOptions) (root: Command) (p: DiscoveredPlugin) : (string * string) list =
        [ "FLAP_PLUGIN_API", string PluginHost.version
          "FLAP_PLUGIN_HOST", o.App
          "FLAP_PLUGIN_NAME", p.Name ]
        @ (env.HostBin |> Option.map (fun b -> "FLAP_PLUGIN_HOST_BIN", b) |> Option.toList)
        @ Command.pluginDisplayVars io.Env root

    let private failure (code: int) (message: string) : HandlerError = { Message = message; Tip = None; Code = code }

    let private isPrefix (prefix: string list) (words: string list) : bool =
        prefix.Length <= words.Length && List.take prefix.Length words = prefix

    // The plugin to run and its arguments: the longest plugin whose words start the words typed (the path of the
    // stub and what followed it), so `app remote sync` runs `app-remote-sync` when it exists, not `app-remote`.
    let private target (plugins: DiscoveredPlugin list) (ctx: Context) : (DiscoveredPlugin * string list) option =
        let words = ctx.Path @ (ctx.External |> Option.map snd |> Option.defaultValue [])
        plugins
        |> List.filter (fun p -> isPrefix p.Words words)
        |> List.sortByDescending (fun p -> p.Words.Length)
        |> List.tryHead
        |> Option.map (fun p -> p, List.skip p.Words.Length words)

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
    let private handlerOf
        (env: PluginEnv)
        (io: RunIo)
        (o: PluginHostOptions)
        (root: Command)
        (plugins: DiscoveredPlugin list)
        (isTask: bool)
        (running: bool ref)
        : Handler =
        let prepare (ctx: Context) : Result<DiscoveredPlugin * string * ProcessArgs * (string * string) list, HandlerError> =
            match target plugins ctx with
            | None -> Error(failure 127 ("no plugin for '" + String.concat " " (ctx.Path @ (ctx.External |> Option.map snd |> Option.defaultValue [])) + "'"))
            | Some(p, args) ->
                match precheck env p args with
                | Error e -> Error e
                | Ok(program, pargs) -> Ok(p, program, pargs, contract env io o root p)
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

    // The command to run: the root as it is when the first word is a built-in command (nothing is scanned), else
    // with a stub per plugin found. Only help and completion output, which show the listing, ask the plugins to
    // describe themselves; running a plugin, and every error, need names alone.
    let private build (env: PluginEnv) (io: RunIo) (isTask: bool) (running: bool ref) (argv: string list) (root: Command) : Command =
        match root.HostPlugins with
        | None -> root
        | Some o when disabled env o -> root
        | Some o ->
            match Command.tryRunWithTty io.OutTty io.ErrTty io.Env argv root with
            | Ok inv when inv.Context.External.IsNone -> root
            | Error(DisplayVersion _) -> root
            | _ ->
                match scan env o with
                | [] -> root
                | scanned ->
                    let handlerFor (_: DiscoveredPlugin) = Some(handlerOf env io o root scanned isTask running)
                    let light = attachWith handlerFor scanned root
                    // Completing the first word lists the plugins with what they say about themselves, and completing
                    // inside a plugin falls back on its tree; completing inside a built-in command needs neither.
                    let completing =
                        (io.Env (Complete.envVarName root) |> Option.bind Complete.tryParseShell).IsSome
                        && (argv.Length <= 1
                            || (match Command.tryRunWithTty io.OutTty io.ErrTty io.Env (List.take (argv.Length - 1) argv) light with
                                | Ok inv -> inv.Context.External.IsSome
                                | _ -> false))
                    match Command.tryRunWithTty io.OutTty io.ErrTty io.Env argv light with
                    | Error(DisplayHelp _ | DisplayOutput _) -> attachWith handlerFor (describe env o scanned) root
                    | _ when completing -> attachWith handlerFor (describe env o scanned) root
                    | _ -> light

    // Dynamic completion: when the words before the one being completed end inside a plugin (`app foo --pro<TAB>`),
    // the plugin's own answer to `<NAME>_COMPLETE=<shell>`, which the host returns as it is. `None` (static
    // completions) when it is not a completion request, the words are not inside a plugin, the plugin did not
    // describe itself (only a plugin that speaks the protocol is asked: any other would just run), a script plugin
    // cannot be given the words safely, or it exits non-zero, prints nothing or is too slow.
    let private delegated (env: PluginEnv) (io: RunIo) (argv: string list) (root: Command) : string option =
        match root.HostPlugins with
        | Some o when not (disabled env o) && not argv.IsEmpty && (io.Env (Complete.envVarName root) |> Option.bind Complete.tryParseShell).IsSome ->
            let shell = (io.Env (Complete.envVarName root)).Value
            let prior = List.take (argv.Length - 1) argv
            let current = List.last argv
            match scan env o with
            | [] -> None
            | scanned ->
                let noop = Some(SyncHandler(fun _ -> Ok 0))
                let light = attachWith (fun _ -> noop) scanned root
                match Command.tryRunWithTty io.OutTty io.ErrTty io.Env prior light with
                | Ok inv when inv.Context.External.IsSome ->
                    match target scanned inv.Context with
                    | None -> None
                    | Some(p, args) ->
                        match describe env o [ p ] with
                        | [ { Description = Some info } as p ] ->
                            let variable = Complete.envVarName (Command.create info.Command.Name)
                            match launch env p (args @ [ current ]) with
                            | Error _ -> None
                            | Ok(program, pargs) ->
                                match env.Capture program pargs ((variable, shell) :: contract env io o root p) o.DescribeTimeout with
                                | Ok text when text.Trim() <> "" -> Some text
                                | _ -> None
                        | _ -> None
                | _ -> None
        | _ -> None

    // While a plugin runs the host must not leave before it: the second Ctrl+C is not allowed to exit.
    let private guardExit (running: bool ref) (io: RunIo) : RunIo =
        { io with Exit = fun code -> if not running.Value then io.Exit code }

    /// `Command.runWith` for a program that runs plugins (`Plugins.enable`): finds the plugins through `env`,
    /// attaches them and runs. A built-in first word reads nothing; an unknown one scans the folders. A plugin runs
    /// with its stdio inherited and the [environment contract](../explanation/plugins.md) set; its exit code is
    /// returned (126 when it cannot be started, 127 when it has gone, `128 + n` when signal `n` ended it). The host
    /// ignores Ctrl+C while a plugin runs. A command without `Plugins.enable` runs as `Command.runWith` would.
    let runWith (env: PluginEnv) (io: RunIo) (argv: string list) (cmd: Command) : int =
        match delegated env io argv cmd with
        | Some text ->
            io.Out text
            0
        | None ->
        let running = ref false
        let io = guardExit running io
        Command.runWith io argv (build env io false running argv cmd)

    /// `runWith` that waits for the plugin with `PluginEnv.ExecTask` instead of blocking (`Exec` when there is none),
    /// so a plugin is just another task handler. The host does not exit on Ctrl+C while the plugin runs.
    let runTaskWith (env: PluginEnv) (io: RunIo) (argv: string list) (cmd: Command) : Task<int> =
        match delegated env io argv cmd with
        | Some text ->
            io.Out text
            Task.FromResult 0
        | None ->
        let running = ref false
        let io = guardExit running io
        Command.runTaskWith io argv (build env io true running argv cmd)

    /// `runTaskWith` as an `Async`.
    let runAsyncWith (env: PluginEnv) (io: RunIo) (argv: string list) (cmd: Command) : Async<int> =
        async { return! runTaskWith env io argv cmd |> Async.AwaitTask }

#if !FABLE_COMPILER
    /// `Command.run` for a program that runs plugins: the process's arguments, files, terminals and processes
    /// (`PluginEnv.system ()`); return the exit code from `main`. .NET only.
    let run (argv: string list) (cmd: Command) : int =
        let hostEnv, outTty, errTty, cmd = Command.edge cmd
        let penv = PluginEnv.system ()
        match Command.expandEdge penv.ReadFile hostEnv argv cmd with
        | Error text ->
            System.Console.Error.Write text
            2
        | Ok argv -> runWith penv (Command.processIo hostEnv outTty errTty) argv cmd

    /// `Command.runTask` for a program that runs plugins (see `run` and `runTaskWith`). .NET only.
    let runTask (argv: string list) (cmd: Command) : Task<int> =
        let hostEnv, outTty, errTty, cmd = Command.edge cmd
        let penv = PluginEnv.system ()
        match Command.expandEdge penv.ReadFile hostEnv argv cmd with
        | Error text ->
            System.Console.Error.Write text
            Task.FromResult 2
        | Ok argv -> runTaskWith penv (Command.processIo hostEnv outTty errTty) argv cmd

    /// `runTask` as an `Async`. .NET only.
    let runAsync (argv: string list) (cmd: Command) : Async<int> =
        async { return! runTask argv cmd |> Async.AwaitTask }
#endif
