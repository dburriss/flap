namespace Flap

open System
open Flexi.Json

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

/// Finding plugins on disk: the folders to look in, the file names that count, and what to start for a plugin.
/// Nothing here runs a plugin.
module internal PluginScan =

    let private sep (os: Os) = if os = Os.Windows then "\\" else "/"

    let join (os: Os) (parts: string list) : string =
        match parts with
        | [] -> ""
        | first :: rest -> rest |> List.fold (fun (acc: string) p -> acc.TrimEnd([| '/'; '\\' |]) + sep os + p) first

    let managedDirectory (env: PluginEnv) (o: PluginHostOptions) : string option =
        if o.NoManagedFolder then None
        else
            match o.ManagedFolder with
            | Some d -> Some d
            | None -> Dirs.dataDirWith env.Env env.Os o.App |> Option.map (fun d -> join env.Os [ d; "plugins" ])

    let indexPath (env: PluginEnv) (o: PluginHostOptions) : string option =
        managedDirectory env o |> Option.map (fun d -> join env.Os [ d; "index.json" ])

    let cachePath (env: PluginEnv) (o: PluginHostOptions) : string option =
        Dirs.cacheDirWith env.Env env.Os o.App |> Option.map (fun d -> join env.Os [ d; "plugins"; "describe.json" ])

    // ---------------------------------------------------------------- the index file (read here so `scan` can use it)

    let indexVersion = 1

    let prop (name: string) (props: (string * JsonValue) array) : JsonValue option =
        props |> Array.tryFind (fun (k, _) -> k = name) |> Option.map snd |> Option.filter (fun v -> v <> JsonValue.Null)

    let strProp name props = match prop name props with Some(JsonValue.String s) -> Some s | _ -> None
    let intProp name props = match prop name props with Some(JsonValue.Integer n) -> Some(int64 n) | _ -> None
    let listProp name props = match prop name props with Some(JsonValue.Array xs) -> List.ofArray xs | _ -> []
    let records (xs: JsonValue list) = xs |> List.choose (fun x -> match x with JsonValue.Record p -> Some p | _ -> None)

    /// The `plugins` records of `index.json`; empty when there is no index or it is not one this version reads.
    let indexRecords (env: PluginEnv) (o: PluginHostOptions) : (string * JsonValue) array list =
        match indexPath env o |> Option.bind env.ReadFile |> Option.bind (fun t -> JsonValue.TryParse t) with
        | Some(JsonValue.Record root) when intProp "indexVersion" root = Some(int64 indexVersion) -> records (listProp "plugins" root)
        | _ -> []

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
    let launch (env: PluginEnv) (p: DiscoveredPlugin) (args: string list) : Result<string * ProcessArgs, string> =
        if p.Script then
            scriptCommandLine p.Path args
            |> Result.map (fun line -> (env.Env "COMSPEC" |> Option.defaultValue "cmd.exe"), RawCommandLine line)
        else
            Ok(p.Path, Arguments args)

    // `[a-z0-9][a-z0-9_-]*`
    let validName (n: string) : bool =
        let ok (c: char) = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')
        n.Length > 0 && ok n.[0] && n |> Seq.forall (fun c -> ok c || c = '_' || c = '-')

    // The words of a name in multi-word mode: dashes separate words, `_` is a dash inside one.
    let wordsOf (o: PluginHostOptions) (name: string) : string list option =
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
            let isScript (path: string) =
                let lower = path.ToLowerInvariant()
                os = Os.Windows && (lower.EndsWith ".cmd" || lower.EndsWith ".bat")
            // What the index records for a managed plugin: its entry point may be anywhere. On Windows the
            // same file rules apply as for the conventional name: `.exe`, and `.cmd` / `.bat` only with scripts on.
            let indexed =
                match managedDirectory env o with
                | None -> []
                | Some _ ->
                    indexRecords env o
                    |> List.choose (fun p ->
                        match strProp "name" p, strProp "path" p with
                        | Some name, Some path when validName name -> Some(name, path)
                        | _ -> None)
            let allowed (path: string) =
                if os = Os.Windows then
                    let lower = path.ToLowerInvariant()
                    lower.EndsWith ".exe" || (o.WindowsScripts && isScript path)
                else
                    true
            let managed =
                match managedDirectory env o with
                | None -> []
                | Some dir ->
                    let names = (env.ListDir dir |> List.filter validName) @ (indexed |> List.map fst) |> List.distinct
                    names
                    |> List.choose (fun name ->
                        let recorded =
                            indexed
                            |> List.tryPick (fun (n, path) -> if n = name && allowed path && env.IsExecutable path then Some path else None)
                        match recorded with
                        | Some path -> found name path Managed (isScript path)
                        | None ->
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

    let notEnabled (env: PluginEnv) (o: PluginHostOptions) : string list =
        if env.Os <> Os.Windows || o.WindowsScripts then []
        else scan env { o with WindowsScripts = true } |> List.filter (fun p -> p.Script) |> List.map (fun p -> p.Path)
