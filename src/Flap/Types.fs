namespace Flap

open System.Threading
open System.Threading.Tasks
open Flap.Console

/// A shell that completion scripts can be generated for.
type Shell =
    | Bash
    | Zsh
    | Fish
    | PowerShell
    | Nushell
    | Elvish

/// How the built-in completion subcommand looks (`App.withCompletionCommand`).
type CompletionOptions =
    { /// The subcommand's name (default `completion`).
      Name: string
      /// Leave the subcommand out of help and completions (it still works).
      Hidden: bool
      /// The shells it accepts, in the order shown.
      Shells: Shell list
      /// Replaces the default description.
      About: string option }

module CompletionOptions =
    /// Name the subcommand (default `completion`).
    let named (name: string) (o: CompletionOptions) = { o with Name = name }
    /// Leave the subcommand out of help and completions; it still works.
    let hidden (o: CompletionOptions) = { o with Hidden = true }
    /// The shells it accepts, in the order shown.
    let shells (shells: Shell list) (o: CompletionOptions) = { o with Shells = shells }
    /// Replace the default description.
    let about (text: string) (o: CompletionOptions) = { o with About = Some text }

/// How a program presents itself as a plugin (`App.pluginWith`).
type PluginOptions =
    { /// The host this program is a plugin of (`app` for `app foo`).
      ForHost: string
      /// The oldest host contract version (`FLAP_PLUGIN_API`) the plugin works with, written to its describe
      /// output for the host to check.
      MinHostApi: int option
      /// Keep the plugin's own theme instead of the host's (`FLAP_PLUGIN_THEME`).
      OwnTheme: bool
      /// A plugin of any Flap host (`PluginOptions.anyHost`): it names no host, and trusts only a contract the host
      /// gave on the command line (`--flap-contract`), never inherited environment variables.
      AnyHost: bool }

module PluginOptions =
    /// The host the program is a plugin of: `PluginOptions.forHost "app"`.
    let forHost (host: string) (o: PluginOptions) = { o with ForHost = host }
    /// The oldest host contract version the plugin works with.
    let minHostApi (n: int) (o: PluginOptions) = { o with MinHostApi = Some n }
    /// Keep the plugin's own theme instead of taking the host's.
    let ownTheme (o: PluginOptions) = { o with OwnTheme = true }
    /// A plugin of any Flap host: its describe output says `"host": "*"`, and it takes the contract from the
    /// `--flap-contract` words a host puts before its arguments. Not together with `forHost`.
    let anyHost (o: PluginOptions) = { o with AnyHost = true }

/// The operating system families the standard directories differ for.
[<RequireQualifiedAccess>]
type Os =
    | Linux
    | MacOs
    | Windows

/// Size and modification time of a file: the key of the describe cache (`PluginEnv.Stat`). What `Modified` counts
/// (ticks, Unix seconds) is up to the environment, as long as it changes when the file does.
type FileStamp = { Size: int64; Modified: int64 }

/// What a process is started with: separate arguments (the normal case, no shell in between) or one raw command
/// line, used verbatim (on Windows, for `cmd.exe` running a `.cmd` or `.bat` script, which reads it by its own rules).
type ProcessArgs =
    | Arguments of string list
    | RawCommandLine of string

/// Every effect the host side of plugins needs, so tests pass a fake one and never touch the real PATH, the real
/// files or start a process. `PluginEnv.system` (the real one, .NET only) is in `Plugins.fs`.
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
      /// Create a folder and the folders above it; nothing happens when it exists. May raise.
      CreateDirectory: string -> unit
      /// `CopyFile source target`: copy a file over `target` (replacing it), creating its folder. May raise.
      CopyFile: string -> string -> unit
      /// Delete a folder and everything in it; nothing happens when it does not exist. May raise.
      DeleteDirectory: string -> unit
      /// Make a file executable (`chmod +x`); nothing to do where files are executable by their name (Windows). May raise.
      MakeExecutable: string -> unit
      /// Run a program with its stdio inherited and these extra environment variables; its exit code.
      Exec: string -> ProcessArgs -> (string * string) list -> int
      /// The same without blocking, when the platform can.
      ExecTask: (string -> ProcessArgs -> (string * string) list -> Task<int>) option
      /// Run a program with these extra environment variables, stdin closed and a timeout; its stdout when it
      /// exits with 0, or why not (used for `--flap-describe` and dynamic completions).
      Capture: string -> ProcessArgs -> (string * string) list -> System.TimeSpan -> Result<string, string>
      /// The host's own path (`FLAP_PLUGIN_HOST_BIN`), so a plugin can call back; `None` when it is not known.
      HostBin: string option
      Os: Os }

/// What an installer says a source stands for, before anything is fetched (`Installer.Plan`).
type InstallPlan =
    { /// The plugin name it proposes. The host strips its prefix (`app-foo` is `foo`), then checks it like any other
      /// name: `[a-z0-9][a-z0-9_-]*`, not a built-in command, not installed yet (unless `--force`). `--name` replaces it.
      Name: string
      /// The source to fetch and, when the fetch says nothing else, to record: the text typed, with whatever the
      /// installer fills in (a default feed, an absolute path).
      Source: string }

/// What an installer is asked to fetch (`Installer.Fetch`).
type FetchRequest =
    { /// What `Installer.Plan` gave as the source (or the source recorded for `upgrade`).
      Source: string
      /// `--pin`, or the reference recorded for `upgrade`. Only given to an installer with `SupportsPin`.
      Pin: string option
      /// The folder to put the plugin in: `<managed>/<name>`. It exists.
      Folder: string
      /// The file name to give it inside `Folder`: `app-<name>` (`app-<name>.exe` on Windows). An installer that
      /// lays out its own files may ignore it and report the entry point in `Fetched.Path`.
      FileName: string
      /// What the installer recorded in `Fetched.State` the last time (empty for a first install).
      State: (string * string) list
      /// The texts of the running command, for the installer's own error messages.
      Messages: Messages }

/// What an installer put in place.
type Fetched =
    { /// The file that runs (executable). Normally `Folder` joined with `FileName`, but it may be anywhere the
      /// installer keeps it: `scan` finds a managed plugin through the index.
      Path: string
      /// Where it came from, as `upgrade` will read it again: written to `index.json` (`IndexEntry.Source`).
      Source: string
      /// The version it installed (a release tag, a package version), when the installer knows it. What the plugin
      /// says in `--flap-describe` wins over it.
      Version: string option
      /// What the installer wants back for `upgrade` and `Remove` (a feed, a tool path): written to `index.json`
      /// and given back in `FetchRequest.State` and `InstalledPlugin.State`.
      State: (string * string) list }

module Fetched =
    /// The file that runs and where it came from; no version, no state. Add them with `withVersion` and `withState`.
    let create (path: string) (source: string) : Fetched = { Path = path; Source = source; Version = None; State = [] }
    /// Report the version that was installed.
    let withVersion (version: string) (f: Fetched) : Fetched = { f with Version = Some version }
    /// Keep this for `upgrade` and `Remove`.
    let withState (state: (string * string) list) (f: Fetched) : Fetched = { f with State = state }

/// An installed plugin as `index.json` records it, for `Installer.Remove`.
type InstalledPlugin =
    { /// The plugin name (the folder name).
      Name: string
      /// `<managed>/<name>`: deleted after `Remove` ran.
      Folder: string
      /// The file that runs.
      Path: string
      /// The source `Fetched.Source` recorded.
      Source: string
      /// What the installer reported, or the plugin described.
      Version: string option
      /// The reference it is pinned to.
      Pin: string option
      /// What the installer recorded in `Fetched.State`.
      State: (string * string) list }

/// Where a plugin comes from, for `app plugin install` and `upgrade`: what a source stands for, how to fetch it into
/// a folder and how to undo that. `PluginHostOptions.installers` lists them, first recogniser wins for `install`;
/// `upgrade` and `remove` use the one whose `Id` the index recorded. All I/O goes through the `PluginEnv`, so an
/// installer is tested with a fake one. Build one with `Installer.create` and the `with...` functions, not as a
/// literal: fields are added over time, and the functions keep working. See `Installer.localFile`.
type Installer =
    { /// A stable identifier (`local-file`, `github`), recorded in the index: `upgrade` and `remove` find the installer
      /// by it, so never change it once plugins were installed. Unique within `PluginHostOptions.installers`.
      Id: string
      /// A short name for messages: `local file`.
      Name: string
      /// Whether this installer handles the source the user typed. Pure: look at the text only.
      Recognises: string -> bool
      /// Whether `--pin` means something to it. Without it `install --pin` is refused before `Fetch` runs.
      SupportsPin: bool
      /// What the source stands for: the plugin name and the source to record. Cheap, no network (it may look
      /// at the file system). An `Error` is the reason, shown after `cannot install '<source>':`. By default the
      /// name is the last path segment of the source, without `.exe`, `.cmd` or `.bat`.
      Plan: PluginEnv -> string -> Result<InstallPlan, string>
      /// Put the plugin in place and make it executable. An `Error` is the reason, shown after
      /// `cannot install '<source>':`.
      Fetch: PluginEnv -> FetchRequest -> Result<Fetched, string>
      /// Undo what `Fetch` did outside the plugin's folder (the host deletes the folder and the index entry itself,
      /// after this succeeded). `None`: nothing to undo. An `Error` is the reason: nothing is deleted then.
      Remove: (PluginEnv -> InstalledPlugin -> Result<unit, string>) option }

module Installer =

    let private join (os: Os) (dir: string) (file: string) : string =
        dir.TrimEnd([| '/'; '\\' |]) + (if os = Os.Windows then "\\" else "/") + file

    // The default `Plan`: the last path segment of the source without `.exe` / `.cmd` / `.bat`, the source as typed.
    let private planFromSource (_: PluginEnv) (source: string) : Result<InstallPlan, string> =
        let last = source.TrimEnd([| '/'; '\\' |]).Split([| '/'; '\\' |]) |> Array.last
        let lower = last.ToLowerInvariant()
        let name =
            match [ ".exe"; ".cmd"; ".bat" ] |> List.tryFind (fun e -> lower.EndsWith e) with
            | Some e -> last.Substring(0, last.Length - e.Length)
            | None -> last
        Ok { Name = name; Source = source }

    /// An installer from its id, its name for messages, what it recognises and how it fetches. It has no pin, plans
    /// the name from the last path segment of the source and has nothing to undo; change that with `withPin`,
    /// `withPlan` and `withUninstall`.
    let create
        (id: string)
        (name: string)
        (recognises: string -> bool)
        (fetch: PluginEnv -> FetchRequest -> Result<Fetched, string>)
        : Installer =
        { Id = id
          Name = name
          Recognises = recognises
          SupportsPin = false
          Plan = planFromSource
          Fetch = fetch
          Remove = None }

    /// `--pin` means something to this installer.
    let withPin (i: Installer) : Installer = { i with SupportsPin = true }

    /// Say what a source stands for instead of the last path segment rule.
    let withPlan (plan: PluginEnv -> string -> Result<InstallPlan, string>) (i: Installer) : Installer = { i with Plan = plan }

    /// Undo what the installer did outside the plugin's folder when the plugin is uninstalled.
    let withUninstall (uninstall: PluginEnv -> InstalledPlugin -> Result<unit, string>) (i: Installer) : Installer =
        { i with Remove = Some uninstall }

    /// Renamed `withUninstall`, to match `plugin install`. To be removed before 1.0.
    [<System.Obsolete("Use Installer.withUninstall. withRemove will be removed before 1.0.")>]
    let withRemove (remove: PluginEnv -> InstalledPlugin -> Result<unit, string>) (i: Installer) : Installer =
        withUninstall remove i

    /// The installer for a file on disk (id `local-file`): it copies the file the user names to
    /// `<folder>/<file name>`, makes it executable on Unix and records the source path (made absolute), so `upgrade`
    /// copies it again. It recognises any source that is not a URL (it does not contain `://`). `--pin` is
    /// meaningless for it, so it is refused.
    let localFile : Installer =
        create "local-file" "local file" (fun source -> not (source.Contains "://")) (fun env req ->
            match env.Stat req.Source with
            | None -> Error(req.Messages.Plugin.ErrNoFile req.Source)
            | Some _ ->
                let target = join env.Os req.Folder req.FileName
                try
                    env.CopyFile req.Source target
                    env.MakeExecutable target
#if FABLE_COMPILER
                    let source = req.Source
#else
                    let source = try System.IO.Path.GetFullPath req.Source with _ -> req.Source
#endif
                    Ok(Fetched.create target source)
                with ex ->
                    Error ex.Message)

/// How a host finds plugins (`Plugins.enable`), the other side of `PluginOptions`: see `PluginHostOptions.create`.
type PluginHostOptions =
    { /// The host's name: the app (`app` for `app foo`), also the `<app>` of the managed and cache folders.
      App: string
      /// What a plugin's file name starts with (default `app-`).
      NamePrefix: string
      /// Also look on the PATH (git and kubectl style).
      UsePath: bool
      /// Extra folders to look in, after the managed one, in this order.
      Folders: string list
      /// Where managed plugins live instead of `<Dirs.dataDir app>/plugins`.
      ManagedFolder: string option
      /// No managed folder at all: only the PATH and the named folders.
      NoManagedFolder: bool
      /// `app-remote-sync` is `app remote sync` (dashes separate words, `_` is a literal dash).
      MultiWord: bool
      /// On Windows also find `.cmd` and `.bat` files.
      WindowsScripts: bool
      /// The name of the management subcommand (default `plugin`); `None` leaves it out.
      ManageCommand: string option
      /// The management subcommand is hidden from help and completions but still works.
      HideManageCommand: bool
      /// An environment variable that turns plugins off for the end user.
      DisableVar: string option
      /// The help heading of plugin commands (default `Plugins:`; a trailing colon is optional, help adds one).
      Heading: string
      /// List plugins among the ordinary commands (`Commands:`), not under `Heading`.
      PluginsAsCommands: bool
      /// How long a plugin gets to answer `--flap-describe`.
      DescribeTimeout: System.TimeSpan
      /// Where `app plugin install` can get a plugin from, first recogniser wins (default `Installer.localFile`).
      Installers: Installer list
      /// Variables the host sets for plugins (see `PluginHostOptions.passEnv` and `passEnvTo`): the plugin name each
      /// rule is for (`None` = every plugin) and the rule, which gets the environment lookup.
      PassEnv: (string option * ((string -> string option) -> (string * string) list)) list }

module PluginHostOptions =
    /// The defaults for host `app`: prefix `app-`, the managed folder `<Dirs.dataDir app>/plugins`, no PATH,
    /// first word only, a management subcommand called `plugin`, heading `Plugins:`, a 2 second describe timeout.
    let create (app: string) : PluginHostOptions =
        { App = app
          NamePrefix = app + "-"
          UsePath = false
          Folders = []
          ManagedFolder = None
          NoManagedFolder = false
          MultiWord = false
          WindowsScripts = false
          ManageCommand = Some "plugin"
          HideManageCommand = false
          DisableVar = None
          Heading = "Plugins:"
          PluginsAsCommands = false
          DescribeTimeout = System.TimeSpan.FromSeconds 2.
          Installers = [ Installer.localFile ]
          PassEnv = [] }
    /// What a plugin's file name starts with (default `app-`).
    let prefix (p: string) (o: PluginHostOptions) = { o with NamePrefix = p }
    /// Also look on the PATH, after the managed and named folders.
    let searchPath (o: PluginHostOptions) = { o with UsePath = true }
    /// Look in this folder too, after the managed one and earlier `directory` calls.
    let directory (dir: string) (o: PluginHostOptions) = { o with Folders = o.Folders @ [ dir ] }
    /// Move the managed folder (the one holding `<name>/<prefix><name>` and `index.json`).
    let managedDirectory (dir: string) (o: PluginHostOptions) = { o with ManagedFolder = Some dir; NoManagedFolder = false }
    /// No managed folder: the PATH and named folders only.
    let noManagedDirectory (o: PluginHostOptions) = { o with NoManagedFolder = true; ManagedFolder = None }
    /// `app-remote-sync` is `app remote sync`; `_` stands for a literal dash (`app-foo_bar` is `app foo-bar`).
    let multiWord (o: PluginHostOptions) = { o with MultiWord = true }
    /// On Windows also find `.cmd` and `.bat` files (see the plugins design for the quoting rules).
    let windowsScripts (o: PluginHostOptions) = { o with WindowsScripts = true }
    /// Name the management subcommand (default `plugin`).
    let managementCommand (name: string) (o: PluginHostOptions) = { o with ManageCommand = Some name }
    /// No management subcommand: `app plugin ...` is an unknown command, while plugins are still found and run.
    let noManagementCommand (o: PluginHostOptions) = { o with ManageCommand = None }
    /// Keep the management subcommand working but leave it out of help and completions (no effect with `noManagementCommand`).
    let hideManagementCommand (o: PluginHostOptions) = { o with HideManageCommand = true }
    /// List plugins with the ordinary commands (`Commands:`) instead of under their own heading; wins over `heading`.
    let asCommands (o: PluginHostOptions) = { o with PluginsAsCommands = true }
    /// The end user can turn plugins off by setting this environment variable (to anything but empty, `0` or `false`).
    let disableEnv (name: string) (o: PluginHostOptions) = { o with DisableVar = Some name }
    /// The help heading of plugin commands (default `Plugins:`).
    let heading (h: string) (o: PluginHostOptions) = { o with Heading = h }
    /// How long a plugin gets to answer `--flap-describe` (default 2 seconds).
    let describeTimeout (t: System.TimeSpan) (o: PluginHostOptions) = { o with DescribeTimeout = t }
    /// Where `app plugin install` gets plugins from, replacing the default `[ Installer.localFile ]`. Installers
    /// are tried in order and the first whose `Recognises` accepts the source is used.
    let installers (xs: Installer list) (o: PluginHostOptions) = { o with Installers = xs }
    /// Set these variables for every plugin that is started. The rule gets the environment lookup (so values can
    /// come from existing variables) and runs only when a plugin is launched, not for help, completion or describe.
    /// Rules apply in the order added, later ones winning; `FLAP_PLUGIN_*` names are ignored.
    let passEnv (rule: (string -> string option) -> (string * string) list) (o: PluginHostOptions) =
        { o with PassEnv = o.PassEnv @ [ None, rule ] }
    /// Like `passEnv`, for the plugin of this name only (`foo` for `app-foo`, `remote sync` for `app-remote-sync`).
    let passEnvTo (plugin: string) (rule: (string -> string option) -> (string * string) list) (o: PluginHostOptions) =
        { o with PassEnv = o.PassEnv @ [ Some plugin, rule ] }

/// What a host tells a plugin about itself through the environment (the plugin contract, version 1): read it with
/// `PluginHost.tryRead`.
type PluginHost =
    { /// The host's name (`FLAP_PLUGIN_HOST`), `app` for `app foo`.
      Host: string
      /// The plugin name the host resolved (`FLAP_PLUGIN_NAME`), `foo`.
      Name: string
      /// The host's own path (`FLAP_PLUGIN_HOST_BIN`), so the plugin can call back; `None` when not set.
      HostBin: string option
      /// The contract version (`FLAP_PLUGIN_API`).
      Api: int }

module PluginHost =
    /// The contract version this Flap writes in a plugin's describe output (`flapPlugin`) and reads back.
    let version : int = 1

    /// The id and long name of the hidden root flag that makes a plugin describe itself (`--flap-describe`).
    let describeFlag : string = "flap-describe"

    /// The id and long name of the pre-parse flag a host puts before a plugin's arguments to give it the contract
    /// (`--flap-contract key=value`, repeated). Keys: `api`, `host`, `name`, `host-bin`, `theme`.
    let contractFlag : string = "flap-contract"

    // The contract keys of the flag and the `FLAP_PLUGIN_*` variable each stands for.
    let private contractKeys : (string * string) list =
        [ "api", "FLAP_PLUGIN_API"
          "host", "FLAP_PLUGIN_HOST"
          "name", "FLAP_PLUGIN_NAME"
          "host-bin", "FLAP_PLUGIN_HOST_BIN"
          "theme", "FLAP_PLUGIN_THEME" ]

    // Set by `peel` (never by the real environment) when the contract came on the command line.
    let internal viaFlagVar : string = "FLAP_PLUGIN_VIA_FLAG"

    /// The `--flap-contract key=value` words for the `FLAP_PLUGIN_*` variables in `vars` (others are skipped), in
    /// order. What a host puts before a plugin's arguments.
    let contractArgs (vars: (string * string) list) : string list =
        vars
        |> List.collect (fun (var, value) ->
            match contractKeys |> List.tryFind (fun (_, v) -> v = var) with
            | Some(key, _) -> [ "--" + contractFlag; key + "=" + value ]
            | None -> [])

    /// Takes the leading run of `--flap-contract key=value` pairs off `argv` (a key and value are split at the
    /// first `=`; the run ends at the first other word; unknown keys are ignored). Returns the remaining words and
    /// an environment lookup to use from then on. With the flag present, the `FLAP_PLUGIN_*` names are answered
    /// from the flag only (the process's own variables of that name are not seen); without it the lookup is `env`
    /// as it was, except that nothing in `env` can claim the contract came on the command line. Pure.
    let peel (argv: string list) (env: string -> string option) : string list * (string -> string option) =
        let flag = "--" + contractFlag
        let rec take (acc: (string * string) list) (words: string list) =
            match words with
            | w :: kv :: rest when w = flag && kv.IndexOf '=' > 0 ->
                let i = kv.IndexOf '='
                take ((kv.Substring(0, i), kv.Substring(i + 1)) :: acc) rest
            | _ -> acc, words
        match take [] argv with
        | [], _ -> argv, (fun name -> if name = viaFlagVar then None else env name)
        | pairs, rest ->
            // `pairs` is last first, so the first match is the last occurrence.
            let given (var: string) =
                contractKeys
                |> List.tryFind (fun (_, v) -> v = var)
                |> Option.bind (fun (key, _) -> pairs |> List.tryFind (fun (k, _) -> k = key) |> Option.map snd)
            rest,
            (fun name ->
                if name = viaFlagVar then Some "1"
                elif name.StartsWith "FLAP_PLUGIN_" then given name
                else env name)

    /// Whether the contract in `env` came on the command line (`peel` saw `--flap-contract`).
    let internal viaFlag (env: string -> string option) : bool = env viaFlagVar = Some "1"

    /// Whether the environment says this program was started as plugin `name` of host `host`:
    /// `FLAP_PLUGIN_HOST` equals `host` **and** `FLAP_PLUGIN_NAME` equals `name`. A variable meant for another
    /// program (a different host, or a plugin further down) is ignored, so such a program behaves as a
    /// standalone one. `App.plugin` applies exactly this check.
    let isFor (host: string) (name: string) (env: string -> string option) : bool =
        env "FLAP_PLUGIN_HOST" = Some host && env "FLAP_PLUGIN_NAME" = Some name

    let private readApi (env: string -> string option) : int option =
        env "FLAP_PLUGIN_API" |> Option.bind (fun v -> match System.Int32.TryParse v with | true, n -> Some n | _ -> None)

    /// The host's contract for plugin `name` of host `host`, from the environment (`env` is a variable lookup,
    /// as in `Command.tryParseWith`). `None` unless `isFor host name env` holds and `FLAP_PLUGIN_API` is a
    /// number. A handler that must call back into the host reads `HostBin`.
    let tryRead (host: string) (name: string) (env: string -> string option) : PluginHost option =
        if isFor host name env then
            match readApi env with
            | Some api -> Some { Host = host; Name = name; HostBin = env "FLAP_PLUGIN_HOST_BIN"; Api = api }
            | None -> None
        else
            None

    /// Like `tryRead` for a plugin of any host: the host is whatever `FLAP_PLUGIN_HOST` says. Only a contract that
    /// came on the command line counts (`env` is the lookup `peel` returns); inherited variables are ignored.
    let tryReadAny (name: string) (env: string -> string option) : PluginHost option =
        if viaFlag env && env "FLAP_PLUGIN_NAME" = Some name then
            match env "FLAP_PLUGIN_HOST", readApi env with
            | Some host, Some api -> Some { Host = host; Name = name; HostBin = env "FLAP_PLUGIN_HOST_BIN"; Api = api }
            | _ -> None
        else
            None

/// What an argument does when it is seen on the command line.
type ArgAction =
    | Set
    | Append
    | SetTrue
    | SetFalse
    | Count
    | Help
    | Version

/// Where a value came from. Precedence, highest first: `CommandLine`, `EnvVar`, `Config`, `DefaultValue`.
type ValueSource =
    | DefaultValue
    /// A config source (`Config`): the origin it was loaded from, such as a file path.
    | Config of origin: string
    | EnvVar
    | CommandLine

/// What to do with config keys that match no arg (`App.configUnknownKeys`).
[<RequireQualifiedAccess>]
type UnknownConfigKeys =
    /// Skip them (the default).
    | Ignore
    /// Parsing succeeds; `Command.parseIn` and `parseWithConfigFiles` print a warning for each.
    | Warn
    /// `Command.tryParseIn` with a config fails with an error naming the key and where it came from.
    | Reject

/// What kind of value an argument takes, used by shell completions.
type ValueHint =
    /// Any filesystem path (file or directory).
    | AnyPath
    /// A file path.
    | FilePath
    /// A directory path.
    | DirPath
    /// A file path with one of these extensions, given without the dot (`FileWithExt [ "json"; "yaml" ]`).
    /// Directories are still offered so the user can navigate. Shells that cannot filter by extension (Nushell)
    /// offer every file.
    | FileWithExt of string list
    /// Anything else: no path completion.
    | Other

/// How a shell should treat the candidates of an argument (cobra's `ShellCompDirective`). Set with `Arg.directive`
/// (or `Arg.noSpace`, `Arg.noFileFallback`, `Arg.keepOrder`). A shell that cannot do something ignores it; see the
/// completions reference for what each shell honours.
type Directive =
    { /// Don't add a space after the completed value (for `host:` or `key=` style values).
      NoSpace: bool
      /// When there are no candidates, don't fall back to completing file names.
      NoFileFallback: bool
      /// Show the candidates in the order given instead of sorting them.
      KeepOrder: bool }

module Directive =
    /// No directives: the shell's defaults.
    let none : Directive = { NoSpace = false; NoFileFallback = false; KeepOrder = false }

/// A completion suggestion returned by an argument's completer.
type Candidate =
    { /// The text inserted when the candidate is chosen.
      Value: string
      /// Optional description shown next to the candidate by shells that support it.
      Help: string option }

/// Why something is deprecated: a message, and what to use instead (see `Arg.deprecated`, `Command.deprecated`,
/// `PossibleValue.deprecated`). A deprecated item is still accepted.
type Deprecation =
    { Message: string
      Replacement: string option }

/// What was used.
type DeprecationKind =
    | DeprecatedArg
    | DeprecatedAlias
    | DeprecatedValue
    | DeprecatedSubcommand

/// A deprecated arg, alias, value or subcommand that the command line used. Parsing still succeeds: the warnings
/// come with the `Matches` (`Matches.warnings`) and `Command.parse` / `run` print them to stderr.
type Warning =
    { Kind: DeprecationKind
      /// What was used, with its kind: `argument '--old'`, `value 'json' of '--format'`, `subcommand 'app old'`.
      Subject: string
      Deprecation: Deprecation }

/// One appearance of an option (or the run of values of a positional) on the command line.
type Occurrence =
    { /// Index in the argument list (as parsed, after `@file` expansion) of the option word, or of the first value
      /// of a positional.
      Position: int
      /// The values of this appearance, after splitting by `Arg.valueDelimiter`.
      Values: string list
      /// The index of the word each value came from (one per value; values split from one word share it).
      Indices: int list }

/// The result of a successful parse.
type Matches =
    { CommandName: string
      Values: Map<string, string list>
      /// What was typed, per arg id, in command line order: see `Matches.occurrences`. Only values given on the
      /// command line (not environment, config or default values).
      Occurrences: Map<string, Occurrence list>
      Sources: Map<string, ValueSource>
      Sub: (string * Matches) option
      /// The words of an external subcommand (`Command.allowExternalSubcommands`) or a passthrough
      /// (`Command.passthrough`), untouched, in order; empty for any other command (see `Matches.externalArgs`).
      /// Kept apart from `Values`, which only ever holds the values of declared args.
      External: string list
      /// Deprecated items the command line (or the environment) used, in the order they appeared, for this
      /// command and everything below it (see `Matches.warnings`).
      Warnings: Warning list }

/// What a completer sees when it is asked for candidates (`Arg.completerWith`).
type CompletionContext =
    { /// A best-effort parse of the words before the one being completed, for the root command (follow `Sub`
      /// down to the command being completed, or use `CompletionContext.local`). Mistakes in those words
      /// (unknown or invalid args, a missing value, missing required args) never fail it: such words are
      /// skipped and everything else is kept. Env values and defaults are included.
      Matches: Matches
      /// The word being completed: `""` after a space, and for `--opt=par` just `par`.
      Word: string
      /// The id of the arg whose value is being completed.
      ArgId: string
      /// The subcommand names from the root to the command being completed (`["remote"; "add"]`).
      Path: string list }

/// One value an option or positional accepts, with an optional description, aliases and a hidden flag.
/// Build it with `PossibleValue.create` and the setters, then add it with `Arg.possibleValue`. It is not
/// generic: turning the string into a typed value stays the parser's job (`Value.oneOf`, `Arg.typed`).
type PossibleValue =
    internal
        { PvName: string
          PvAliases: string list
          PvHelp: string option
          PvHidden: bool
          PvDeprecated: Deprecation option }

    /// The canonical value: what is stored in `Matches`, shown in help and offered by completions.
    member pv.Name = pv.PvName
    /// Other spellings accepted when parsing (not shown in help or completions).
    member pv.Aliases = pv.PvAliases
    /// The description shown by `--help` and by shells that show completion descriptions.
    member pv.Help = pv.PvHelp
    /// Accepted when parsing, but left out of help, error lists, completions and suggestions.
    member pv.Hidden = pv.PvHidden
    /// Still accepted, but using it produces a warning (`PossibleValue.deprecated`).
    member pv.Deprecated = pv.PvDeprecated

/// Builder functions for `PossibleValue`, designed for piping.
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module PossibleValue =
    /// A value with the given canonical name.
    let create (name: string) : PossibleValue =
        { PvName = name; PvAliases = []; PvHelp = None; PvHidden = false; PvDeprecated = None }

    /// Describe the value (shown by `--help` and in shell completions).
    let help (h: string) (pv: PossibleValue) = { pv with PvHelp = Some h }

    /// Also accept `a` for this value. Can be repeated. The canonical name is what gets stored.
    let alias (a: string) (pv: PossibleValue) = { pv with PvAliases = pv.PvAliases @ [ a ] }

    /// Also accept each of `xs` for this value.
    let aliases (xs: string list) (pv: PossibleValue) = { pv with PvAliases = pv.PvAliases @ xs }

    /// Accept the value, but leave it out of help, the "expected one of" list, completions and suggestions.
    let hidden (pv: PossibleValue) = { pv with PvHidden = true }

    /// Still accept the value, but warn when it is used: `message` says why. Help marks it `(deprecated)`.
    let deprecated (message: string) (pv: PossibleValue) =
        { pv with PvDeprecated = Some { Message = message; Replacement = None } }

    /// Like `deprecated`, naming the value to use instead.
    let deprecatedWith (message: string) (replacement: string) (pv: PossibleValue) =
        { pv with PvDeprecated = Some { Message = message; Replacement = Some replacement } }

/// A command line argument definition (flag, option or positional).
type Arg =
    { Id: string
      Short: char option
      Long: string option
      /// Extra long names (`--color` for `--colour`) that help and completions show (`Arg.alias`).
      Aliases: string list
      /// Extra long names that are accepted but left out of help, docs and completions (`Arg.hiddenAlias`).
      HiddenAliases: string list
      /// Extra short names that are accepted but left out of help, docs and completions (`Arg.shortAlias`).
      ShortAliases: char list
      /// Extra short names that help and completions show (`Arg.visibleShortAlias`).
      VisibleShortAliases: char list
      HelpText: string option
      /// Longer help shown by `--help` only (`-h` shows `HelpText`, or the first paragraph of this).
      LongHelp: string option
      ValueName: string option
      Action: ArgAction
      Required: bool
      Default: string option
      /// A default computed each time it is needed, at parse time and for help (`Arg.defaultWith`). Used when
      /// `Default` is `None`; `Command.check` rejects an arg that has both.
      DefaultFactory: (unit -> string) option
      Env: string option
      /// The arg gets no automatic environment variable from `App.envPrefix` (`Arg.noEnv`).
      NoEnv: bool
      /// Leave `[config: ..]` out of help (`Arg.hideConfigKey`).
      HideConfigKey: bool
      /// The config key, relative to the command's section (`Arg.configKey`). `None` = the long name, or the id.
      ConfigKey: string option
      /// The arg is never read from config (`Arg.noConfig`).
      NoConfig: bool
      Index: int option
      MinValues: int
      MaxValues: int
      Delimiter: char option
      PossibleValues: PossibleValue list
      /// Possible values (names and aliases) match regardless of case; the canonical name is stored.
      IgnoreCase: bool
      /// Leave `[possible values: ..]` (and the `--help` list) out of help.
      HidePossibleValues: bool
      /// Leave `[default: ..]` out of help.
      HideDefaultValue: bool
      /// Leave `[env: ..]` out of help.
      HideEnv: bool
      /// Checks that a value converts to the arg's type (set by `Arg.parser` / `Arg.typed`).
      ValueParser: (string -> Result<unit, string>) option
      Validator: (string -> Result<unit, string>) option
      /// Hidden from help and completions.
      Hidden: bool
      /// Still accepted, but using it warns (`Arg.deprecated`); help marks it `[deprecated]`.
      Deprecated: Deprecation option
      /// Long aliases that warn when used (`Arg.deprecatedAlias`); they are also in `Aliases`.
      DeprecatedAliases: (string * Deprecation) list
      /// Left out of `-h` (still in `--help`).
      HideShortHelp: bool
      /// Left out of `--help` (still in `-h`).
      HideLongHelp: bool
      Global: bool
      Requires: string list
      ConflictsWith: string list
      RequiredUnless: string list
      /// Required when these args have these values: any one group matching is enough, and a group matches
      /// when all its `(id, value)` pairs do (`Arg.requiredIfEq`, `requiredIfEqAny`, `requiredIfEqAll`).
      RequiredIfEq: (string * string) list list
      /// Required unless all of these args (or groups) are present (`Arg.requiredUnlessAll`).
      RequiredUnlessAll: string list
      /// `(value, id)`: when this arg has `value`, arg or group `id` must be present too (`Arg.requiresIf`).
      RequiresIf: (string * string) list
      /// Must be used on its own: no other arg (except globals) and no subcommand on the command line
      /// (`Arg.exclusive`).
      Exclusive: bool
      /// The arg's value can be `-`, meaning standard input (set by `Arg.readsStdin`, or by a parser that
      /// reads it such as `Value.Described.fileOrStdin`). `Command.check` reports two such args.
      ReadsStdin: bool
      /// `(id, value, default)`: the default taken when arg `id` has `value` (or is present, when `value` is
      /// `None`). The first match wins over `Default` (`Arg.defaultValueIf`).
      DefaultIf: (string * string option * string) list
      Group: string list
      AllowHyphenValues: bool
      TrailingVarArg: bool
      /// A `SetTrue` flag with a long name also accepts `--no-<long>`, which sets it to false.
      Negatable: bool
      /// Ids of args (or groups) this arg overrides when it is given: the later one wins instead of conflicting.
      OverridesWith: string list
      /// The value taken when the option is given without one (`--color` = `always`).
      DefaultMissing: string option
      /// The option takes its value only as `--opt=value` (or `-o=value`), never as the next word.
      RequireEquals: bool
      HelpHeading: string option
      /// Where the arg is listed among the args under its heading: lower first, ties in the order they were added
      /// (`Arg.displayOrder`). Default 0.
      DisplayOrder: int
      ValueHint: ValueHint option
      /// How shells treat this arg's candidates (`Arg.directive`).
      Directive: Directive
      /// Computes completion candidates at runtime from the words typed so far (`Arg.completerWith`).
      Completer: (CompletionContext -> Candidate list) option }

/// A typed handle to an argument, made by `Arg.typed`. Add it to a command with `Command.argKey` and read
/// its value with `Matches.get` / `tryGet` / `getAll`, without string ids.
type ArgKey<'T> =
    { /// The argument, with its parser set.
      Arg: Arg
      /// Converts a raw value to `'T`.
      Parse: string -> Result<'T, string> }

/// Where an input comes from: standard input (the value `-`) or a path. Made by `Value.fileOrStdin`; the parser
/// never reads it. Open it at the edge of the program with `Input.openRead` / `Input.readAllText` (.NET only).
[<RequireQualifiedAccess>]
type Input =
    /// The value was `-`.
    | Stdin
    /// A file path, as typed.
    | Path of string

/// A value parser with what to show for an arg that uses it: a value name and a completion hint, applied
/// by `Arg.parserWith` / `Arg.typedWith` only when the arg has set none of its own. Build one with
/// `Value.describe`; `Value.Described` has the built-in ones (`Value.Described.duration`, ...).
type ValueParser<'T> =
    { /// Converts a raw value to `'T`; the error is the reason only (`must be positive`).
      Run: string -> Result<'T, string>
      /// The value name used in help (`DURATION` shows as `<DURATION>`) when the arg has none.
      DefaultName: string option
      /// The completion hint used when the arg has none.
      DefaultHint: ValueHint option
      /// Whether a value can mean standard input (`-`); sets `Arg.ReadsStdin`.
      ReadsStdin: bool }

/// A named set of arguments.
type ArgGroup =
    { GroupId: string
      Members: string list
      GroupRequired: bool
      Multiple: bool }

/// When help and error output is coloured.
[<RequireQualifiedAccess>]
type ColourChoice =
    /// Colour when the stream is a terminal, `NO_COLOR` is not set and `TERM` is not `dumb`.
    | Auto
    /// Always colour, even when piped or `NO_COLOR` is set.
    | Always
    /// Never colour.
    | Never

/// Whether to colour help/version output (stdout) and error output (stderr), and the theme each is drawn
/// in (already converted to what that stream's terminal can show; `Theme.plain` when it is not coloured).
type Colours =
    { Out: bool
      Err: bool
      OutTheme: Theme
      ErrTheme: Theme }

module Colours =
    /// No colour on either stream.
    let none : Colours =
        { Out = false
          Err = false
          OutTheme = Theme.plain
          ErrTheme = Theme.plain }

/// A piece of an argument's label, so a renderer can style the parts: `-n, --name <NAME>` is the name `-n`,
/// the text `, `, the name `--name`, the text ` ` and the value `<NAME>`.
[<RequireQualifiedAccess>]
type LabelPart =
    /// Punctuation and spacing.
    | Text of string
    /// A flag or option name such as `--name`.
    | Name of string
    /// A value placeholder such as `<NAME>`.
    | Value of string

module LabelPart =
    /// The text of one part.
    let text (p: LabelPart) : string =
        match p with
        | LabelPart.Text t
        | LabelPart.Name t
        | LabelPart.Value t -> t

    /// The plain text of a label.
    let plain (parts: LabelPart list) : string = parts |> List.map text |> String.concat ""

/// One argument as a help page shows it.
type HelpArg =
    { /// The definition (for anything not copied below, such as `ValueHint` or `HelpHeading`).
      Arg: Arg
      /// How the arg is written: `-n, --name <NAME>`, `<FILE>...`. Without the padding help adds when an option
      /// has no short name.
      Label: LabelPart list
      /// The built-in `-h` / `-V`, added by Flap.
      Builtin: bool
      /// A global arg of a parent command.
      Inherited: bool
      /// Hidden from this variant of help (only listed when the page was built with `IncludeHidden`).
      Hidden: bool
      /// The help text, split into paragraphs: the long text for `--help`, the short text for `-h`
      /// (a single paragraph).
      Paragraphs: string list
      /// `[default: ..]`, unless the arg hides it.
      Default: string option
      /// `[default missing: ..]`.
      DefaultMissing: string option
      /// `[env: ..]`, unless the arg hides it.
      Env: string option
      /// `[config: ..]`: the config key (`server.port`), only with `Command.showConfigKeys` and unless the arg hides it.
      Config: string option
      /// The possible values to show (none when the arg hides them).
      PossibleValues: PossibleValue list }

    member a.Id = a.Arg.Id
    member a.Positional = a.Arg.Index.IsSome
    member a.Required = a.Arg.Required

/// A subcommand as a help page lists it.
type HelpCommand =
    { Name: string
      Aliases: string list
      About: string option
      /// Listed only when the page was built with `IncludeHidden`.
      Hidden: bool
      /// The `help` subcommand Flap adds.
      Builtin: bool
      /// Runs when no subcommand is named (`Command.defaultSubcommand`).
      Default: bool
      /// Marked `[deprecated]` (`Command.deprecated`).
      Deprecated: Deprecation option }

/// A heading and the entries listed under it.
type HelpGroup<'T> = { Heading: string; Items: 'T list }

/// The usage line: the command path, then the pieces after it (`--name <NAME>`, `[OPTIONS]`, `[COMMAND]`).
type HelpUsage =
    { Command: string
      Parts: string list }

    /// The line without `Usage: `, on one line.
    member u.Text = String.concat " " (u.Command :: u.Parts)

/// What help shows for one command, as data: the texts, the usage line and the entries under each heading,
/// with hidden items already left out. Wrapping, colours and layout belong to the renderer.
type HelpPage =
    { /// The command path: `app remote add`.
      Path: string
      /// The `--help` variant (long texts); false for `-h`.
      Long: bool
      Before: string option
      About: string option
      Usage: HelpUsage
      /// `Commands` first (with the built-in `help`), then the commands with a help heading.
      Commands: HelpGroup<HelpCommand> list
      /// `Arguments`, `Options` (own args, inherited globals, `-h` / `-V`), then each custom heading.
      Args: HelpGroup<HelpArg> list
      /// Empty for `-h`.
      Examples: (string * string) list
      After: string option }

/// What a help renderer is given besides the page: the theme to draw in (already converted to what the
/// terminal can show; `Theme.plain` for plain text) and the width to wrap to (`None` = do not wrap).
type HelpContext =
    { Theme: Theme
      Width: int option
      /// The text to draw labels and notes with (`App.messages`; `Messages.english` by default).
      Messages: Messages }

/// Draws a `HelpPage` as text (see `App.helpRenderer`). Pure: no I/O.
type HelpRenderer = HelpContext -> HelpPage -> string

/// Why a handler failed (see `Command.handlerResult`). Printed as `error:` (and `tip:`) in the theme, without a
/// usage block: it is a runtime failure, not a usage error. The process exits with `Code` (default 1).
type HandlerError =
    { Message: string
      Tip: string option
      Code: int }

/// A command (or subcommand) definition.
/// How `@file` response files are read (`App.responseFiles`).
type ResponseFileOptions =
    { /// The word prefix that names a file, such as `@`. `@@x` is the literal `@x`.
      Prefix: string
      /// How many response files may be nested (a file that names a file). Default 8.
      MaxDepth: int }

type Command =
    { Name: string
      VersionText: string option
      /// Shown by `--version` instead of `VersionText` (`-V` keeps showing `VersionText`).
      LongVersion: string option
      /// Subcommands without a version of their own accept `-V` / `--version` and print this one.
      PropagateVersion: bool
      About: string option
      LongAbout: string option
      BeforeHelp: string option
      AfterHelp: string option
      /// Example command lines with a description, listed under `Examples:` in `--help`.
      Examples: (string * string) list
      /// Checks across several arguments, run after a successful parse (see `Command.validate`).
      Validators: (Matches -> Result<unit, string>) list
      Author: string option
      Args: Arg list
      Subcommands: Command list
      Groups: ArgGroup list
      /// Other names that help and completions show (`Command.alias`).
      CommandAliases: string list
      /// Other names that are accepted but left out of help, docs and completions (`Command.hiddenAlias`).
      HiddenCommandAliases: string list
      SubcommandRequired: bool
      /// When a subcommand is given, this command's required args and required groups are not enforced.
      SubcommandNegatesRequired: bool
      ArgRequiredElseHelp: bool
      AllowExternalSubcommands: bool
      /// A subcommand that help, docs and completions describe in full, but whose following words the parser
      /// forwards untouched (`Command.passthrough`); `Matches.externalArgs` and `Context.External` carry them.
      Passthrough: bool
      /// The subcommand that runs when none is named (`Command.defaultSubcommand`).
      DefaultSubcommand: string option
      /// Still accepted, but naming it warns (`Command.deprecated`); help marks it `[deprecated]`.
      Deprecated: Deprecation option
      /// Aliases that warn when used (`Command.deprecatedAlias`); they are also in `CommandAliases`.
      DeprecatedAliases: (string * Deprecation) list
      HelpFlag: bool
      VersionFlag: bool
      HiddenCommand: bool
      /// Where the command is listed among its parent's commands under its heading: lower first, ties in the
      /// order they were added (`Command.displayOrder`). Default 0.
      DisplayOrder: int
      /// List args and subcommands alphabetically within each heading, in this command and its subcommands
      /// (`Command.sortHelp`).
      SortHelp: bool
      /// `-?` and `/?` also show short help (`Command.windowsHelp`).
      WindowsHelp: bool
      /// A long option may be shortened to any unambiguous prefix (`Command.inferLongArgs`). This command only.
      InferLongArgs: bool
      /// A subcommand may be named by any unambiguous prefix (`Command.inferSubcommands`). This command only.
      InferSubcommands: bool
      /// Options are read only before the first positional; everything after it is a positional value
      /// (`Command.stopAtFirstPositional`). This command only.
      StopAtFirstPositional: bool
      /// No built-in `help` subcommand on this command (`Command.disableHelpSubcommand`).
      DisableHelpSubcommand: bool
      /// Args of this command cannot be combined with a subcommand (`Command.argsConflictWithSubcommands`).
      ArgsConflictWithSubcommands: bool
      /// A subcommand name ends the values of a multi-value option (`Command.subcommandPrecedenceOverArg`).
      SubcommandPrecedenceOverArg: bool
      /// Heading under which this command is listed in its parent's help (help only; `None` = `Commands:`).
      CommandHelpHeading: string option
      /// Help shows `[config: key]` for each arg that can be read from config, in this command and its
      /// subcommands (`Command.showConfigKeys`).
      ShowConfigKeys: bool
      /// What runs when this is the deepest command matched (`Command.handler` and friends); only `Command.run`
      /// and its variants read it, parsing never does.
      Handler: Handler option
      /// Code that wraps the handler (`Command.middleware`, `before`, `after`), outermost first.
      Middleware: Middleware list }

/// What a handler receives: the matches of the deepest command, its parents, and the I/O of the run.
and Context =
    { /// The matches of the deepest matched command.
      Leaf: Matches
      /// `Leaf` first, then its parents, the root last. `Context.get` and friends search it in this order, so
      /// a global arg is found whichever command defines it.
      Chain: Matches list
      /// The subcommand names from the root: `["remote"; "add"]`, empty for the root.
      Path: string list
      /// The definition of the deepest matched command.
      Command: Command
      /// For a command with `allowExternalSubcommands`: the name and tokens of the external subcommand.
      External: (string * string list) option
      /// Cancelled by the first Ctrl+C while a `Task` or `Async` handler runs (`Command.runTask`, `runAsync`);
      /// never cancelled for a handler that returns an exit code directly.
      Cancel: CancellationToken
      /// Write to stdout (no newline is added).
      Out: string -> unit
      /// Write to stderr (no newline is added).
      Err: string -> unit
      /// The theme of the run as stdout can show it: the app's theme (`--theme`, `App.themeFromEnv`) already
      /// downgraded to stdout's colour level, `Theme.plain` when stdout is not coloured. What a handler that draws
      /// on stdout (a table, a full-screen UI) uses so it looks like help and errors do.
      Theme: Flap.Console.Theme
      /// How the components of a full-screen UI draw: stdout's colour level (`NoColour` when it is not coloured),
      /// `Theme` (the same value), and the glyph set the terminal can show (`Capability.glyphSet`: Unicode unless
      /// the locale, `TERM` or Windows say ASCII). The glyphs follow the environment, not a flag of yours: set
      /// `Glyphs` from your own `--ascii` with `{ ctx.Look with Glyphs = GlyphSet.Ascii }`.
      Look: Flap.Console.Look
      /// The contract the host gave when it started this program as a plugin (`Context.pluginHost`); `None` for a
      /// standalone program.
      PluginHost: PluginHost option }

/// A handler: returns an exit code, or a `Task` of one. Either can fail with a `HandlerError`.
and Handler =
    | SyncHandler of (Context -> Result<int, HandlerError>)
    | TaskHandler of (Context -> Task<Result<int, HandlerError>>)

/// Code that runs around a handler (see `Command.middleware`). `Persistent` ones also wrap the handlers of every
/// subcommand below the command they were added to.
and Middleware =
    { Persistent: bool
      Kind: MiddlewareKind }

and MiddlewareKind =
    /// Gets the context and `next`; calling `next` runs what is inside, not calling it short-circuits.
    | SyncMiddleware of (Context -> (Context -> int) -> int)
    | TaskMiddleware of (Context -> (Context -> Task<int>) -> Task<int>)
    /// `before` runs first (an `Error` stops the run, like a handler error); `after` gets the exit code and returns one.
    | Hooks of before: (Context -> Result<unit, HandlerError>) option * after: (Context -> int -> int) option

/// The handler `Command.tryRun` picked for a command line, not yet run: what a test can look at without any I/O.
/// `Context.Out` and `Context.Err` do nothing until `Command.runWith` fills them in.
type Invocation =
    { Context: Context
      /// `None` when the deepest matched command has no handler.
      Handler: Handler option
      /// The middleware that wraps it, outermost first: the persistent middleware of the commands from the root down,
      /// then all of the deepest command's own.
      Middleware: Middleware list }

/// The edges of a run: where output goes and what the environment says. `Command.run` fills it from the process;
/// tests build their own.
type RunIo =
    { Env: string -> string option
      /// Write to stdout (no newline is added).
      Out: string -> unit
      /// Write to stderr (no newline is added).
      Err: string -> unit
      OutTty: bool
      ErrTty: bool
      /// Subscribe to Ctrl+C (SIGINT): `OnInterrupt f` calls `f` for each press and returns the function that
      /// unsubscribes. Used only while a `Task` or `Async` handler runs. Tests call `f` themselves.
      OnInterrupt: (unit -> unit) -> (unit -> unit)
      /// Leave the process at once with this code; used for the second Ctrl+C.
      Exit: int -> unit }

/// What usage rendering needs, as data: the usage line (the command path and the pieces after it, with the
/// inherited global args already in). Built when an error is raised, never on a successful parse;
/// `ParseError.renderMessages` draws it in a theme, wrapped to the width of the `HelpContext`.
type ErrorUsage = { Usage: HelpUsage }

/// Help that was asked for, as data: the page. `ParseError.renderUsing` draws it (with the app's `HelpRenderer` if
/// there is one, otherwise the built-in layout) in a theme, wrapped to the width of the `HelpContext`.
///
/// A page holds args, which hold functions, so equality is by what was asked for: two requests are equal when they
/// name the same command path and the same `-h` / `--help` variant. That keeps `ParseError` comparable with `=`
/// (it has no ordering).
[<CustomEquality; NoComparison>]
type HelpRequest =
    { Page: HelpPage }

    override a.Equals(other: obj) =
        match other with
        | :? HelpRequest as b -> a.Page.Path = b.Page.Path && a.Page.Long = b.Page.Long
        | _ -> false

    override a.GetHashCode() = hash (a.Page.Path, a.Page.Long)

/// Why parsing did not produce matches. It is data: nothing in it is coloured or themed. Draw it with
/// `ParseError.render*` (or `Command.parse`, which also picks the theme from the terminal and environment).
type ParseError =
    /// Help was asked for (`-h`, `--help`, `help <sub>`): the page, drawn when rendered.
    | DisplayHelp of request: HelpRequest
    | DisplayVersion of text: string
    /// Text to print and then exit with code 0, like help and version: the built-in `completion` subcommand's
    /// script or install instructions, and a plugin's `--flap-describe` answer.
    | DisplayOutput of text: string
    | MissingRequired of args: string list * usage: ErrorUsage
    /// `tip` is a second line of advice, such as `to pass '-x' as a value, use '-- -x'` for an unknown short flag.
    | UnknownArgument of arg: string * suggestion: string option * tip: string option * usage: ErrorUsage
    /// An abbreviated long option (`Command.inferLongArgs`) that matches more than one option: `candidates` are
    /// the full spellings, `--verbose` and `--version`.
    | AmbiguousArgument of arg: string * candidates: string list * usage: ErrorUsage
    /// An abbreviated subcommand (`Command.inferSubcommands`) that matches more than one: `candidates` are their
    /// names.
    | AmbiguousSubcommand of name: string * candidates: string list * usage: ErrorUsage
    /// A response file (`App.responseFiles`) that could not be used: `path` is as written after the prefix,
    /// `reason` says why (cannot be read, includes itself, nested too deeply).
    | ResponseFileError of path: string * reason: string * usage: ErrorUsage
    | UnknownSubcommand of name: string * suggestion: string option * usage: ErrorUsage
    | MissingValue of arg: string * usage: ErrorUsage
    | InvalidValue of arg: string * value: string * reason: string * suggestion: string option * usage: ErrorUsage
    | TooManyValues of arg: string * value: string * usage: ErrorUsage
    | TooFewValues of arg: string * usage: ErrorUsage
    | RequiresEquals of arg: string * suggestion: string * usage: ErrorUsage
    | ArgumentConflict of arg: string * other: string * usage: ErrorUsage
    | MissingRequiredBy of arg: string * required: string * usage: ErrorUsage
    /// A conditionally required arg is missing; `reason` says why, e.g. `required when '--mode' is 'remote'`.
    | MissingRequiredIf of arg: string * reason: string * usage: ErrorUsage
    | MissingSubcommand of usage: ErrorUsage
    /// An `Arg.exclusive` arg was used together with another arg or a subcommand.
    | ExclusiveConflict of arg: string * usage: ErrorUsage
    | GroupConflict of group: string * usage: ErrorUsage
    | GroupRequired of group: string * usage: ErrorUsage
    | DefinitionError of string
    /// An error raised by the app (`Command.error`) or by a `Command.validate` validator.
    | Custom of message: string * tip: string option * usage: ErrorUsage

/// How the program as a whole behaves: settings only the root has, fixed by the author. Part of an `App`; a
/// subcommand cannot carry them. Set them with the `App` functions (`App.envPrefix`, `App.responseFiles`, ...).
type AppOptions =
    { /// Every option gets an environment variable named from this prefix (`App.envPrefix`).
      EnvPrefix: string option
      /// What to do with config keys that match no arg (`App.configUnknownKeys`).
      ConfigUnknown: UnknownConfigKeys
      /// `@file` response files (`App.responseFiles`). `None` = off.
      ResponseFiles: ResponseFileOptions option
      /// Busybox style: the program name picks the subcommand (`App.multicall`).
      Multicall: bool
      /// The built-in completion subcommand, if `App.withCompletionCommand` added one.
      Completion: CompletionOptions option
      /// Set by `App.plugin`: the program is a plugin of `ForHost`.
      Plugin: PluginOptions option
      /// Set by `Plugins.enable`: this program runs plugins.
      HostPlugins: PluginHostOptions option
      /// The text of help, errors and warnings. `None` = `Messages.english` (`App.messages`). It is an option
      /// of the app, not of its look, because the parser words some of its errors with it.
      Messages: Messages option }

/// How the program is drawn: colour, theme, width and the help layout. Part of an `App`. Unlike `AppOptions` it
/// can be changed for a single run, as a test or the terminal's width does (`App.withLook`); parsing never reads
/// it, so `tryParse` gives the same `Matches` and `ParseError` whatever the look.
type Look =
    { /// The colours of help, usage and errors (`App.theme`).
      Theme: Theme
      /// The environment variable the end user can name a theme in (`App.themeFromEnv`); it wins over `Theme`.
      ThemeEnv: string option
      /// The id of an option whose value names a theme (`App.themeFlag`); it wins over `ThemeEnv` and `Theme`.
      ThemeFlag: string option
      /// When help and errors are coloured (`App.colour`).
      Colour: ColourChoice
      /// Wrap help to this many columns (`App.helpWidth`; `None` = no wrapping, unless `App.parse` detects a
      /// terminal).
      HelpWidth: int option
      /// Draws help for `-h`, `--help` and `help <sub>`. `None` = the built-in layout (`App.helpRenderer`).
      HelpRenderer: HelpRenderer option }

/// A program: its command tree and the settings only the root has. `App.ofCommand` lifts a `Command`; the `App`
/// functions set `Options` and `Look`, and parse and run it. Settings that make no sense on a subcommand live
/// here, so a subcommand cannot carry them.
type App =
    { Command: Command
      Options: AppOptions
      Look: Look }

module ArgGroup =
    /// All groups of a command, including those implied by `Arg.group`.
    let all (c: Command) : ArgGroup list =
        let implied =
            c.Args |> List.collect (fun a -> a.Group |> List.map (fun g -> g, a.Id))
        let ids =
            (c.Groups |> List.map (fun g -> g.GroupId)) @ (implied |> List.map fst) |> List.distinct
        ids
        |> List.map (fun id ->
            let declared = c.Groups |> List.tryFind (fun g -> g.GroupId = id)
            let extra = implied |> List.filter (fun (g, _) -> g = id) |> List.map snd
            match declared with
            | Some g -> { g with Members = (g.Members @ extra) |> List.distinct }
            | None -> { GroupId = id; Members = extra; GroupRequired = false; Multiple = false })

module CompletionContext =
    let rec private chain (m: Matches) : Matches list =
        m :: (match m.Sub with Some(_, s) -> chain s | None -> [])

    /// The `Matches` of the command being completed (the deepest one the words reached).
    let local (ctx: CompletionContext) : Matches = chain ctx.Matches |> List.last

    /// The values of arg `id`, looked up from the command being completed outwards, so a global arg given
    /// before a subcommand is found too. Empty when the arg was not given (and has no env value or default).
    let values (id: string) (ctx: CompletionContext) : string list =
        chain ctx.Matches
        |> List.rev
        |> List.tryPick (fun m -> Map.tryFind id m.Values)
        |> Option.defaultValue []

    /// The first value of arg `id` (see `values`).
    let tryString (id: string) (ctx: CompletionContext) : string option = values id ctx |> List.tryHead

    /// Whether a flag was given (see `values`).
    let flag (id: string) (ctx: CompletionContext) : bool = tryString id ctx = Some "true"

/// The record literals behind `Command.create` and `App.ofCommand`, shared by the files that build commands before
/// `Command` is defined.
module internal Defaults =
    let command (name: string) : Command =
        { Name = name
          VersionText = None
          LongVersion = None
          PropagateVersion = false
          About = None
          LongAbout = None
          BeforeHelp = None
          AfterHelp = None
          Examples = []
          Validators = []
          Author = None
          Args = []
          Subcommands = []
          Groups = []
          CommandAliases = []
          HiddenCommandAliases = []
          SubcommandRequired = false
          SubcommandNegatesRequired = false
          ArgRequiredElseHelp = false
          AllowExternalSubcommands = false
          Passthrough = false
          DefaultSubcommand = None
          Deprecated = None
          DeprecatedAliases = []
          HelpFlag = true
          VersionFlag = true
          HiddenCommand = false
          DisplayOrder = 0
          SortHelp = false
          WindowsHelp = false
          InferLongArgs = false
          InferSubcommands = false
          StopAtFirstPositional = false
          DisableHelpSubcommand = false
          ArgsConflictWithSubcommands = false
          SubcommandPrecedenceOverArg = false
          CommandHelpHeading = None
          ShowConfigKeys = false
          Handler = None
          Middleware = [] }

    let options: AppOptions =
        { EnvPrefix = None
          ConfigUnknown = UnknownConfigKeys.Ignore
          ResponseFiles = None
          Multicall = false
          Completion = None
          Plugin = None
          HostPlugins = None
          Messages = None }

    let look: Look =
        { Theme = Flap.Console.Theme.defaultTheme
          ThemeEnv = None
          ThemeFlag = None
          Colour = ColourChoice.Auto
          HelpWidth = None
          HelpRenderer = None }

    let app (cmd: Command) : App = { Command = cmd; Options = options; Look = look }

    /// The messages an app words its output with: its own, or the English ones.
    let messagesOf (o: AppOptions) : Messages = defaultArg o.Messages Messages.english
