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
