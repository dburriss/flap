namespace Flap

open System
open System.Threading.Tasks

module Plugins =

    /// Record that this program runs plugins found by `options` (pure). `Plugins.scan`, `describe` and `attach`
    /// read the same options. It also adds the management subcommand (`plugin` by default, see
    /// `PluginHostOptions.managementCommand`): `list`, `describe`, `exec`, `install`, `upgrade` and `remove`,
    /// documented, completed and checked like any other subcommand. Its texts come from `App.messages`, so set
    /// that first. The subcommand does its work when the program runs through `Plugins.run` or its variants, which
    /// give it a `PluginEnv`. A second call replaces what the first added.
    let enable (options: PluginHostOptions) (app: App) : App =
        let previous = app.Options.HostPlugins |> Option.bind (fun o -> o.ManageCommand)
        let kept = app.Command.Subcommands |> List.filter (fun s -> Some s.Name <> previous)
        let app = { app with Options = { app.Options with HostPlugins = Some options } }
        match options.ManageCommand with
        | None -> app |> App.map (fun c -> { c with Subcommands = kept })
        | Some name ->
            let others = kept |> List.filter (fun s -> s.Name <> name)
            let manage = PluginManage.manageCommand (App.messagesOf app) name
            let manage = if options.HideManageCommand then Command.hidden manage else manage
            app |> App.map (fun c -> { c with Subcommands = others @ [ manage ] })

    /// The managed folder: `PluginHostOptions.managedDirectory`, else `<Dirs.dataDirWith app>/plugins`; `None` with
    /// `noManagedDirectory` or without a home directory.
    let managedDirectory (env: PluginEnv) (o: PluginHostOptions) : string option = PluginScan.managedDirectory env o

    /// Where the index of managed plugins is: `index.json` in the managed folder.
    let indexPath (env: PluginEnv) (o: PluginHostOptions) : string option = PluginScan.indexPath env o

    /// Where the describe answers of plugins that were not installed are cached: `<Dirs.cacheDirWith app>/plugins/describe.json`.
    let cachePath (env: PluginEnv) (o: PluginHostOptions) : string option = PluginScan.cachePath env o

    /// Whether the end user turned plugins off (`PluginHostOptions.disableEnv`): the variable is set to something
    /// other than empty, `0` or `false`.
    let disabled (env: PluginEnv) (o: PluginHostOptions) : bool = PluginScan.disabled env o

    /// The arguments of `cmd.exe` that run a `.cmd` or `.bat` script with `args`: `/d /s /c "<script> <args>"`, the
    /// script and every argument in double quotes (`/d` skips the AutoRun command, `/s` makes the outer quotes
    /// predictable). `cmd.exe` reads a line by its own rules (`%VAR%`, `^`, `&`, `|`, `<`, `>`), not the ones an
    /// `.exe` follows, so an argument (or the script path) containing `"`, `%`, `!`, `^`, `&`, `|`, `<`, `>`, a
    /// carriage return or a newline is refused, never escaped: the `Error` names it and says why. An empty argument
    /// is `""`. Pure.
    let scriptCommandLine (script: string) (args: string list) : Result<string, string> = PluginScan.scriptCommandLine script args

    /// Find plugins by name and path, without describing them (nothing is run). Folders are searched in order:
    /// the managed one (`<name>/<prefix><name>`, or the `path` an index entry records), the named ones, then the PATH when asked for. The first file
    /// found for a name wins; later ones are in `Shadowed`. A name must look like `[a-z0-9][a-z0-9_-]*` and the file
    /// must be executable. Sorted by name. Nothing is found when the end user turned plugins off.
    let scan (env: PluginEnv) (o: PluginHostOptions) : DiscoveredPlugin list = PluginScan.scan env o

    /// The `.cmd` and `.bat` plugin files `scan` skipped because `PluginHostOptions.windowsScripts` is off (what
    /// `app plugin list` reports as `found but not enabled: app-foo.cmd`). Empty on other systems, when scripts are
    /// on, and when the end user turned plugins off. Reads folders only; nothing is run.
    let notEnabled (env: PluginEnv) (o: PluginHostOptions) : string list = PluginScan.notEnabled env o

    /// A managed plugin as `index.json` records it (written when it is installed or upgraded).
    type IndexEntry = PluginIndex.IndexEntry

    /// The managed plugins `index.json` records. Empty when there is no index, it cannot be read or parsed, or it
    /// has a version this Flap does not know.
    let readIndex (env: PluginEnv) (o: PluginHostOptions) : IndexEntry list = PluginIndex.readIndex env o

    /// Write `index.json` (the whole list), through `PluginEnv.WriteFile`. An `Error` says why it could not.
    let writeIndex (env: PluginEnv) (o: PluginHostOptions) (entries: IndexEntry list) : Result<unit, string> =
        PluginIndex.writeIndex env o entries

    /// Fill in `Description`: from the index for a managed plugin it records, else from the describe cache (a
    /// file with the same path, size and modification time), else by running `<plugin> --flap-describe` through
    /// `PluginEnv.Capture` with `PluginHostOptions.describeTimeout` and caching the answer. An answer that is not a
    /// valid envelope for this host (not JSON, an unknown `flapPlugin`, another host, a timeout) leaves `Description`
    /// as `None`: the plugin is still listed by name and still runs. That outcome is cached too, so a program that
    /// cannot describe itself is not started again until the file changes.
    let describe (env: PluginEnv) (o: PluginHostOptions) (plugins: DiscoveredPlugin list) : DiscoveredPlugin list =
        PluginIndex.describe env o plugins

    /// `scan` then `describe`: every plugin the host can find, with what each says about itself.
    let discoverWith (env: PluginEnv) (o: PluginHostOptions) : DiscoveredPlugin list = PluginIndex.discoverWith env o

    /// What `plugin install` takes besides the source: `--pin`, `--name` and `--force`.
    type InstallOptions =
        { /// The reference to install (a tag), for an installer that supports pins. A local file has none.
          Pin: string option
          /// The plugin name, instead of the one the source stands for.
          Name: string option
          /// Fetch over a plugin of that name that is already installed, instead of failing.
          Force: bool }

    /// No pin, the name the source stands for, no force.
    let installDefaults: InstallOptions = { Pin = None; Name = None; Force = false }

    /// Install a plugin, as `app plugin install <source>` does, but from code and without printing: the first
    /// installer in `PluginHostOptions.installers` that recognises the source fetches it, the plugin describes
    /// itself and the index records it. Returns the new entry (`Describe` is `None` when the plugin did not
    /// describe itself, which is not a failure). An `Error` says why: no managed folder, no installer for the
    /// source, `Pin` for an installer without pins (`Code` 2), a bad name (2), a name a built-in command of
    /// `app` already has, a name already installed without `Force`, or a failed fetch. The `App` is only used to
    /// look for that collision; `Messages` gives the error texts.
    let install (env: PluginEnv) (o: PluginHostOptions) (app: App) (m: Messages) (source: string) (options: InstallOptions) : Result<IndexEntry, HandlerError> =
        PluginManage.install env o app.Command m source options.Pin options.Name (if options.Force then PluginManage.Replace else PluginManage.Refuse)

    /// `install` unless the plugin is installed already: then the entry the index has is returned and nothing is
    /// fetched, whatever its version, so it is cheap to call on every start. The name is the one `options.Name`
    /// gives, else the one the source stands for. Use `upgrade` to bring an installed plugin up to date. `Force`
    /// has no effect here. A plugin of that name in the managed folder that the index does not record (copied by
    /// hand) is refused, as `install` refuses it.
    let ensure (env: PluginEnv) (o: PluginHostOptions) (app: App) (m: Messages) (source: string) (options: InstallOptions) : Result<IndexEntry, HandlerError> =
        PluginManage.install env o app.Command m source options.Pin options.Name PluginManage.Keep

    /// Fetch one managed plugin again, as `app plugin upgrade <name>` does, but from code and without printing:
    /// the installer that put it there is called with the source, pin and state its index entry records, the plugin
    /// describes itself again and the entry is rewritten. Returns the new entry (`Describe` is `None` when the
    /// plugin did not describe itself). An `Error` says why it could not be upgraded: no managed plugin of that
    /// name, no recorded source, the installer is no longer configured, or the fetch failed (`Code` is 1). Use it
    /// from a handler of your own, to upgrade a plugin on first run for example; `Plugins.readIndex` says what is
    /// installed. `Messages` gives the texts of the errors (the ones you gave `App.messages`, or `Messages.english`). Needs the same
    /// `PluginHostOptions` the program runs with, so its installers are known.
    let upgrade (env: PluginEnv) (o: PluginHostOptions) (m: Messages) (name: string) : Result<IndexEntry, HandlerError> =
        PluginManage.upgradeNamed env o m name

    /// `upgrade` for every plugin in the index, as `app plugin upgrade --all` does, without printing. Each one is
    /// tried: a failure is its own `Error` and does not stop the rest. Results are `(name, result)`, in index
    /// order; empty when nothing is installed.
    let upgradeAll (env: PluginEnv) (o: PluginHostOptions) (m: Messages) : (string * Result<IndexEntry, HandlerError>) list =
        PluginManage.upgradeAll env o m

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
    let attach (plugins: DiscoveredPlugin list) (app: App) : App = PluginRun.attachWith (fun _ -> None) plugins app

    // What the host's own look-ahead parses with: the environment of the run, nothing else.
    let private parseInputOf (io: RunIo) : ParseInput = ParseInput.defaults |> ParseInput.withEnv io.Env

    // The command to run: the root as it is when the first word is a built-in command (nothing is scanned), else
    // with a stub per plugin found. Only help and completion output, which show the listing, ask the plugins to
    // describe themselves; running a plugin, and every error, need names alone.
    let private build (env: PluginEnv) (io: RunIo) (isTask: bool) (running: bool ref) (argv: string list) (root: App) : App =
        match root.Options.HostPlugins with
        | None -> root
        | Some o when disabled env o -> root
        | Some o ->
            match App.tryRunIn (parseInputOf io) argv root with
            | Ok inv when inv.Context.External.IsNone -> root
            | Error(DisplayVersion _) -> root
            | _ ->
                match scan env o with
                | [] -> root
                | scanned ->
                    let notFound (words: string list) = PluginRun.failure 127 ("no plugin for '" + String.concat " " words + "'")
                    let handlerFor (_: DiscoveredPlugin) = Some(PluginRun.handlerOf env io o root (fun () -> scanned) isTask running PluginRun.stubWords notFound)
                    let light = PluginRun.attachWith handlerFor scanned root
                    // Completing the first word lists the plugins with what they say about themselves, and completing
                    // inside a plugin falls back on its tree; completing inside a built-in command needs neither.
                    let completing =
                        (io.Env (Complete.envVarName root.Command) |> Option.bind Complete.tryParseShell).IsSome
                        && (argv.Length <= 1
                            || (match App.tryRunIn (parseInputOf io) (List.take (argv.Length - 1) argv) light with
                                | Ok inv -> inv.Context.External.IsSome
                                | _ -> false))
                    match App.tryRunIn (parseInputOf io) argv light with
                    | Error(DisplayHelp _ | DisplayOutput _) -> PluginRun.attachWith handlerFor (describe env o scanned) root
                    | _ when completing -> PluginRun.attachWith handlerFor (describe env o scanned) root
                    | _ -> light

    // Dynamic completion: when the words before the one being completed end inside a plugin (`app foo --pro<TAB>`),
    // the plugin's own answer to `<NAME>_COMPLETE=<shell>`, which the host returns as it is. `None` (static
    // completions) when it is not a completion request, the words are not inside a plugin, the plugin did not
    // describe itself (only a plugin that speaks the protocol is asked: any other would just run), a script plugin
    // cannot be given the words safely, or it exits non-zero, prints nothing or is too slow.
    let private delegated (env: PluginEnv) (io: RunIo) (argv: string list) (root: App) : string option =
        match root.Options.HostPlugins with
        | Some o when not (disabled env o) && not argv.IsEmpty && (io.Env (Complete.envVarName root.Command) |> Option.bind Complete.tryParseShell).IsSome ->
            let shell = (io.Env (Complete.envVarName root.Command)).Value
            let prior = List.take (argv.Length - 1) argv
            let current = List.last argv
            match scan env o with
            | [] -> None
            | scanned ->
                let noop = Some(SyncHandler(fun _ -> Ok 0))
                let light = PluginRun.attachWith (fun _ -> noop) scanned root
                match App.tryRunIn (parseInputOf io) prior light with
                | Ok inv when inv.Context.External.IsSome ->
                    match PluginRun.target scanned inv.Context with
                    | None -> None
                    | Some(p, args) ->
                        match describe env o [ p ] with
                        | [ { Description = Some info } as p ] ->
                            let variable = Complete.envVarName (Command.create info.Command.Name)
                            let words, vars = PluginRun.withContract p (PluginRun.contract env io o root p) (args @ [ current ])
                            match PluginScan.launch env p words with
                            | Error _ -> None
                            | Ok(program, pargs) ->
                                match env.Capture program pargs ((variable, shell) :: vars) o.DescribeTimeout with
                                | Ok text when text.Trim() <> "" -> Some text
                                | _ -> None
                        | _ -> None
                | _ -> None
        | _ -> None

    // While a plugin runs the host must not leave before it: the second Ctrl+C is not allowed to exit.
    let private guardExit (running: bool ref) (io: RunIo) : RunIo =
        { io with Exit = fun code -> if not running.Value then io.Exit code }

    // `@file` words of the input are expanded before the host decides which plugin to run (a plugin gets the
    // expanded words, as it would from a shell), unless a completion request is being answered.
    let private withExpandedWords (io: RunIo) (input: ParseInput) (argv: string list) (app: App) (k: ParseInput -> string list -> 'r) (failed: int -> 'r) : 'r =
        match input.ReadFile with
        | None -> k input argv
        | Some read ->
            match App.expandEdge read io argv app with
            | Ok words -> k { input with ReadFile = None } words
            | Error text ->
                io.Err text
                failed 2

    /// `App.runIn` for a program that runs plugins (`Plugins.enable`): finds the plugins through `env`,
    /// attaches them and runs. A built-in first word reads nothing; an unknown one scans the folders. A plugin runs
    /// with its stdio inherited and the [environment PluginRun.contract](../explanation/plugins.md) set; its exit code is
    /// returned (126 when it cannot be started, 127 when it has gone, `128 + n` when signal `n` ended it). The host
    /// ignores Ctrl+C while a plugin runs. A program without `Plugins.enable` runs as `App.runIn` would. The
    /// `ParseInput` is the host's own: config values, a reader for `@file` words and config problems.
    let runIn (env: PluginEnv) (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : int =
        withExpandedWords io input argv app (fun input argv ->
            match delegated env io argv app with
            | Some text ->
                io.Out text
                0
            | None ->
            let running = ref false
            let io = guardExit running io
            App.runIn io input argv (build env io false running argv app |> PluginManage.attachManagement env io false running app)) id

    /// `runIn` that waits for the plugin with `PluginEnv.ExecTask` instead of blocking (`Exec` when there is none),
    /// so a plugin is just another task handler. The host does not exit on Ctrl+C while the plugin runs.
    let runTaskIn (env: PluginEnv) (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : Task<int> =
        withExpandedWords io input argv app (fun input argv ->
            match delegated env io argv app with
            | Some text ->
                io.Out text
                Task.FromResult 0
            | None ->
            let running = ref false
            let io = guardExit running io
            App.runTaskIn io input argv (build env io true running argv app |> PluginManage.attachManagement env io true running app)) Task.FromResult

    /// `runTaskIn` as an `Async`.
    let runAsyncIn (env: PluginEnv) (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : Async<int> =
        async { return! runTaskIn env io input argv app |> Async.AwaitTask }

    /// `runIn` with `ParseInput.defaults`.
    let runWith (env: PluginEnv) (io: RunIo) (argv: string list) (app: App) : int = runIn env io ParseInput.defaults argv app

    /// `runTaskIn` with `ParseInput.defaults`.
    let runTaskWith (env: PluginEnv) (io: RunIo) (argv: string list) (app: App) : Task<int> = runTaskIn env io ParseInput.defaults argv app

    /// `runAsyncIn` with `ParseInput.defaults`.
    let runAsyncWith (env: PluginEnv) (io: RunIo) (argv: string list) (app: App) : Async<int> = runAsyncIn env io ParseInput.defaults argv app

#if !FABLE_COMPILER
    /// `App.run` for a program that runs plugins: the process's arguments, files, terminals and processes
    /// (`PluginEnv.system ()`); return the exit code from `main`. .NET only.
    let run (argv: string list) (app: App) : int =
        let hostEnv, outTty, errTty, app = App.edge app
        let penv = PluginEnv.system ()
        runIn penv (App.processIo hostEnv outTty errTty) (ParseInput.defaults |> ParseInput.withResponseFiles penv.ReadFile) argv app

    /// `App.runTask` for a program that runs plugins (see `run` and `runTaskIn`). .NET only.
    let runTask (argv: string list) (app: App) : Task<int> =
        let hostEnv, outTty, errTty, app = App.edge app
        let penv = PluginEnv.system ()
        runTaskIn penv (App.processIo hostEnv outTty errTty) (ParseInput.defaults |> ParseInput.withResponseFiles penv.ReadFile) argv app

    /// `runTask` as an `Async`. .NET only.
    let runAsync (argv: string list) (app: App) : Async<int> =
        async { return! runTask argv app |> Async.AwaitTask }
#endif
