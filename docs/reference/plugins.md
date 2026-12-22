# Plugins reference

The pieces of the [plugin system](../explanation/plugins.md) built so far: what a plugin author uses, the building blocks of a host, and how a host finds, describes, attaches and runs plugins, and the `plugin` management subcommand with its installers (all through a `PluginEnv`, so it is pure and testable). Everything here is reflection-free, Native AOT and Fable compatible. For the reasoning see [Plugins](../explanation/plugins.md); for tasks, [write a plugin](../how-to/write-a-plugin.md) and [let your app run plugins](../how-to/run-plugins.md).

## The plugin author's side

```fsharp
App.plugin     : string -> App -> App                                  // App.plugin "app"
App.pluginWith : (PluginOptions -> PluginOptions) -> App -> App
App.pluginAnyHost : App -> App                                         // a plugin of any Flap host

PluginOptions.forHost    : string -> PluginOptions -> PluginOptions   // the host this is a plugin of
PluginOptions.anyHost    : PluginOptions -> PluginOptions             // a plugin of any host (not with forHost)
PluginOptions.minHostApi : int -> PluginOptions -> PluginOptions      // oldest host contract version it works with
PluginOptions.ownTheme   : PluginOptions -> PluginOptions             // keep the plugin's theme, not the host's
```

```fsharp
let cmd =
    Command.create "foo"                       // installed as app-foo
    |> Command.about "Deploy things"
    |> Command.version "0.3.1"
    |> Command.subcommand deploy
    |> App.ofCommand
    |> App.pluginWith (PluginOptions.forHost "app" >> PluginOptions.minHostApi 1)
```

`App.plugin` does three things. Call it on the app, after the tree is built.

1. **A hidden root flag `--flap-describe`.** It skips required args, required groups and a required subcommand, and `App.tryParse` returns `Error(DisplayOutput json)`; `App.parse` prints it and exits 0. The flag is made when the command is parsed, so args and subcommands added after `plugin` are in the description. Its spec never lists the flag.
2. **The host's name.** When the host started it (`FLAP_PLUGIN_HOST` is the declared host **and** `FLAP_PLUGIN_NAME` is the command's name, or the same contract came on the command line, see [the contract flag](#the-contract-flag)), usage, help, version and errors say `app foo`. Any other combination, or none, and the program behaves as a standalone one. A command that never calls `plugin` ignores the variables.
3. **The host's theme.** In that case the theme comes from `FLAP_PLUGIN_THEME`, a [named theme](themes.md) (an unknown name is ignored). The order is: the variable of `App.themeFromEnv` (the end user's choice), then `FLAP_PLUGIN_THEME`, then the plugin's own `App.theme`. `PluginOptions.ownTheme` skips the middle step. Colour follows `NO_COLOR` and `CLICOLOR_FORCE` like any Flap program.

### The describe envelope

```json
{
  "flapPlugin": 1,
  "host": "app",
  "name": "foo",
  "version": "0.3.1",
  "minHostApi": 1,
  "contractFlag": true,
  "command": { "specVersion": 1, "name": "foo", "args": [ ... ], "commands": [ ... ] }
}
```

`version` is `null` without `Command.version`; `minHostApi` is there only when set. `host` is `"*"` for `App.pluginAnyHost`, and a host accepts that as its own. `contractFlag` is `true` when the plugin reads the contract from the `--flap-contract` words ([below](#the-contract-flag)); every `App.plugin` program says so, and absent means it does not. `command` is what [`Docs.spec`](docs.md) prints (hidden items left out). A plugin not written with Flap can print the same JSON by hand.

### Errors raised by the app

`Command.error` and `Command.errorAt` have no environment, so their usage line says `foo`. In a plugin use `App.errorWith env app msg` and `App.errorAtWith env path app msg`, which say `app foo` when the host started it (parse errors and `Command.validate` errors already do). `--flap-describe` is reserved: `App.check` reports an app arg that uses it.

## The environment contract

```fsharp
PluginHost.tryRead : string -> string -> (string -> string option) -> PluginHost option   // host, name, env
PluginHost.isFor   : string -> string -> (string -> string option) -> bool
PluginHost.version : int                                                                   // 1

type PluginHost = { Host: string; Name: string; HostBin: string option; Api: int }
```

`tryRead "app" "foo" env` reads `FLAP_PLUGIN_API`, `FLAP_PLUGIN_HOST`, `FLAP_PLUGIN_NAME` and `FLAP_PLUGIN_HOST_BIN` (`HostBin`, `None` when not set) for a handler that calls back into the host. It returns `None` unless `isFor` holds (the host and the name match, the same check `App.plugin` makes) and `FLAP_PLUGIN_API` is a number. `env` is a variable lookup, as in `Command.tryParseWith`.

### The contract flag

```fsharp
PluginHost.peel        : string list -> (string -> string option) -> string list * (string -> string option)   // argv, env -> words left, env to use
PluginHost.contractArgs : (string * string) list -> string list     // FLAP_PLUGIN_* variables -> `--flap-contract` words
PluginHost.tryReadAny  : string -> (string -> string option) -> PluginHost option   // name, env (from peel)
Context.pluginHost     : Context -> PluginHost option               // in a handler
```

A host starts a plugin that said `contractFlag` as `app-foo --flap-contract api=1 --flap-contract host=app --flap-contract name=foo --flap-contract host-bin=/usr/bin/app --flap-contract theme=winter deploy prod`: one `key=value` per flag (split at the first `=`, so values need no encoding). Keys are `api`, `host`, `name`, `host-bin` and `theme`, the same data as the `FLAP_PLUGIN_*` variables, which are not set for that plugin.

`peel` takes the leading run of those pairs off `argv` (the run ends at the first other word; unknown keys are ignored; the last of a repeated key wins) and returns the words left and an environment lookup to use from then on. With the flag, the `FLAP_PLUGIN_*` names are answered from it only; without it, `env` is as it was. `App.parse`, `App.run` and the `tryParse*` functions apply it first, so a Flap plugin does nothing; the flag is not an `Arg` and is not in help, docs, the spec or completions. It is not a security boundary: a user can type it as easily as set a variable.

`tryReadAny "foo" env` is `tryRead` for a plugin of any host: the host is whatever the contract says, and only a contract that came on the command line counts. A plugin with a declared host (`App.plugin "app"`) accepts the flag when `host` is that host and `name` is its own name, and otherwise still reads the variables.

The host passes the flag only to a plugin whose index entry or describe cache entry has `"contractFlag": true`. Running a plugin never starts it just to ask, so a plugin that is not on record yet (not listed, completed or installed through the host since it last changed) gets the variables, and an any-host plugin then runs as a standalone program until it is. Scripts (`.cmd`, `.bat`) always get the variables: they cannot be given arbitrary words safely. Colour (`NO_COLOR`, `CLICOLOR_FORCE`) and `passEnv` variables stay in the environment either way.

## Passthrough

```fsharp
Command.passthrough : Command -> Command
```

A subcommand that help, man pages, docs, the spec and completions describe in full, but whose following words the parser forwards untouched: `app foo deploy prod --help` gives `Matches.externalArgs` of `foo`'s matches `[ "deploy"; "prod"; "--help" ]`, and with [handlers](../how-to/handlers-and-dispatch.md) `Context.External` is `Some("foo", [ ... ])` and `Context.Path` is `["foo"]`.

- The parent's global args do not apply inside it: `Command.check` does not compare its flags with them (a clash is not an error), and its help and completions list only its own args.
- Args before its name still belong to the parent (`app -v foo ...`).
- Its own required args are not enforced. `app foo --help` is forwarded, so the program behind it prints its own help; `app help foo` shows the described one.

## Reading a description

```fsharp
Plugin.ofSpec     : string -> Result<Command, string>
Plugin.ofEnvelope : string -> Result<PluginInfo, string>

type PluginInfo = { Host: string; Name: string; Version: string option; MinHostApi: int option; Command: Command }
```

`ofSpec` is the inverse of `Docs.spec`: it takes a spec, or the plugin envelope around one, and returns the `Command`, so `Docs.spec o cmd |> Plugin.ofSpec |> Result.map (Docs.spec o)` is the same text. `ofEnvelope` also returns what the envelope says about the plugin. Both use `Flexi.Json`.

- Only what the spec carries is rebuilt: names, aliases, help texts, args (kinds, actions, values, defaults, env, possible values, hints, relationships), groups, examples and subcommands. Handlers, validators, completers and themes are not in a spec.
- The help and version flags are on or off as the spec lists them.
- Unknown fields are ignored. An unknown `specVersion` or `flapPlugin` is an `Error`, and so is malformed JSON or a field of the wrong type; the message names the field (`command.args[0].action: unknown action 'x'`).

## `DisplayOutput`

`ParseError.DisplayOutput text` is the general "print this and exit 0" case, next to `DisplayHelp` and `DisplayVersion`. The built-in `completion` command and `--flap-describe` return it; `ParseError.exitCode` is 0 and `ParseError.render` returns the text.

## The host's side

```fsharp
let root =
    Command.create "app"
    |> Command.subcommand remote
    |> App.ofCommand
    |> Plugins.enable (PluginHostOptions.create "app")      // records the options

[<EntryPoint>]
let main argv = Plugins.run (List.ofArray argv) root        // discover, attach, run

// or in pieces:
let plugins = Plugins.discoverWith env options              // scan, then describe
let cmd = Plugins.attach plugins root                       // pure
```

### `PluginHostOptions`

`PluginHostOptions.create "app"` gives: prefix `app-`, the managed folder `<Dirs.dataDir app>/plugins`, no PATH, first word only, a management command called `plugin`, the heading `Plugins:`, a 2 second describe timeout and the installers `[ Installer.localFile ]`. Change any of them with:

| Function | Effect |
|---|---|
| `prefix p` | File names start with `p` instead of `app-` |
| `searchPath` | Also look on the PATH, after the named folders |
| `directory dir` | Look in `dir` too, after the managed folder and earlier `directory` calls |
| `managedDirectory dir` | The managed folder is `dir`: it holds `<name>/<prefix><name>` and `index.json` |
| `noManagedDirectory` | The PATH and named folders only |
| `multiWord` | `app-remote-sync` is `app remote sync`; `_` is a literal dash (`app-foo_bar` is `app foo-bar`) |
| `windowsScripts` | On Windows also find `.cmd` and `.bat` (`DiscoveredPlugin.Script`) |
| `managementCommand name` / `noManagementCommand` | The management subcommand's name, or none (a plugin never takes this name). With none, `app plugin ...` is an unknown command while plugins still attach and run |
| `hideManagementCommand` | Keep the management subcommand working but leave it out of help and completions (no effect with `noManagementCommand`) |
| `disableEnv name` | The end user turns plugins off by setting this variable to anything but empty, `0` or `false` |
| `passEnv rule` / `passEnvTo plugin rule` | Variables the host sets for every plugin, or for the plugin of that name. `rule` is `(string -> string option) -> (string * string) list`: it gets the environment lookup and runs only when a plugin is launched (not for help, completion or describe). Rules apply in order, later ones win, and `FLAP_PLUGIN_*` names are ignored |
| `heading h` | The help heading of plugin commands (a trailing colon is optional) |
| `asCommands` | List plugins with the ordinary commands (`Commands:`) instead of under a heading; wins over `heading`. Also applies to the groups `multiWord` creates |
| `describeTimeout t` | How long a plugin gets to answer `--flap-describe` |
| `installers xs` | Where `plugin install` gets plugins from, tried in order (default `[ Installer.localFile ]`); see [Installers](#installers) |

### `PluginEnv`

Every effect is a field, so a test passes a fake and never touches the real PATH or starts a process:

```fsharp
type PluginEnv =
    { Env: string -> string option
      ListDir: string -> string list              // entry names, empty when the folder does not exist
      IsExecutable: string -> bool
      Stat: string -> FileStamp option            // size and modification time: the describe cache key
      ReadFile: string -> string option
      WriteFile: string -> string -> unit         // creates the folder; may raise
      CreateDirectory: string -> unit             // and the folders above it; nothing when it exists; may raise
      CopyFile: string -> string -> unit          // source, target: replaces the target, creates its folder; may raise
      DeleteDirectory: string -> unit             // recursive; nothing when it does not exist; may raise
      MakeExecutable: string -> unit              // chmod +x; nothing to do on Windows; may raise
      Exec: string -> ProcessArgs -> (string * string) list -> int
      ExecTask: (string -> ProcessArgs -> (string * string) list -> Task<int>) option
      Capture: string -> ProcessArgs -> (string * string) list -> TimeSpan -> Result<string, string>   // extra variables, stdin closed, a timeout
      HostBin: string option                      // the host's own path: FLAP_PLUGIN_HOST_BIN
      Os: Os }
```

`ProcessArgs` is `Arguments of string list` (separate arguments, no shell in between) or `RawCommandLine of string` (one command line used verbatim, only for `cmd.exe` running a script). `Exec` runs a program with its stdio inherited and the extra variables, and returns its exit code; `ExecTask` does the same without blocking; `Capture` returns the stdout of a program that exits with 0. `Os` is the `Dirs` type (`Linux`, `MacOs`, `Windows`). `CreateDirectory`, `CopyFile`, `DeleteDirectory` and `MakeExecutable` are what `plugin install`, `upgrade` and `uninstall` need; the four fields after `WriteFile` were added with them, so a `PluginEnv` built by hand needs them. `PluginEnv.system ()` is the real one on .NET (`System.IO` and `System.Diagnostics.Process`; not under Fable): `Capture` closes stdin, drains stderr and kills the process after the timeout, and `HostBin` is the running program's path (none under `dotnet app.dll`). A Fable app on Node builds its own from `child_process` and `fs`.

### Finding and describing

```fsharp
Plugins.scan         : PluginEnv -> PluginHostOptions -> DiscoveredPlugin list   // names and paths, nothing is run
Plugins.describe     : PluginEnv -> PluginHostOptions -> DiscoveredPlugin list -> DiscoveredPlugin list
Plugins.discoverWith : PluginEnv -> PluginHostOptions -> DiscoveredPlugin list   // scan, then describe
```

`scan` searches the managed folder, then the named folders, then the PATH when asked for. In the managed folder a plugin is either `<name>/<prefix><name>` (the convention) or the `path` an `index.json` entry records, so an installer may keep the entry point anywhere; the index wins when its file is executable, else the convention is tried. An entry whose file is gone is not listed. On Windows an indexed file is accepted by the same rules as a conventional one: `.exe`, and `.cmd` / `.bat` only with `windowsScripts`. The first file for a name wins; later ones are in `Shadowed`. A name must look like `[a-z0-9][a-z0-9_-]*` and the file must be executable (on Windows `.exe`, plus `.cmd` and `.bat` with `windowsScripts`). The result is sorted by name, and empty when the end user turned plugins off.

`describe` fills `Description` (a `PluginInfo`):

1. from `index.json` for a managed plugin it records;
2. else from the describe cache, `<Dirs.cacheDir app>/plugins/describe.json`, when the file has the same path, size and modification time;
3. else by running `<plugin> --flap-describe` through `Capture` and caching the answer.

An answer that is not a valid envelope written for this host (not JSON, an unknown `flapPlugin`, another host, a timeout, a failure) leaves `Description` as `None`: the plugin is still listed by name and still runs. That outcome is cached too, so a program that cannot describe itself is not started again until the file changes. A cache that cannot be written is ignored.

The lazy paths (nothing read for a built-in command, scanning only for an unknown first word) use `scan` and `describe` separately; `discoverWith` is the eager form.

### The index

```fsharp
Plugins.readIndex  : PluginEnv -> PluginHostOptions -> IndexEntry list
Plugins.writeIndex : PluginEnv -> PluginHostOptions -> IndexEntry list -> Result<unit, string>
```

`index.json` is in the managed folder: `{ "indexVersion": 1, "plugins": [ { "name", "path", "source", "version", "pin", "installer", "state": { <string>: <string> }, "describe": <the envelope> } ] }`. `installer` (the `Installer.Id`) and `state` are optional: an index written before they existed is read as is, and its entries upgrade through `Recognises` on `source`. A missing or broken file, or an `indexVersion` this Flap does not know, reads as empty. The index is written by `plugin install` and `upgrade` and updated by `plugin describe --refresh`, so help and completions never start a managed plugin. A plugin copied into the managed folder by hand has no entry; it is described like any other (cache first).

### Installing and upgrading from code

```fsharp
type InstallOptions = { Pin: string option; Name: string option; Force: bool }
Plugins.installDefaults : InstallOptions
Plugins.install    : PluginEnv -> PluginHostOptions -> App -> Messages -> source: string -> InstallOptions -> Result<IndexEntry, HandlerError>
Plugins.ensure     : PluginEnv -> PluginHostOptions -> App -> Messages -> source: string -> InstallOptions -> Result<IndexEntry, HandlerError>
Plugins.upgrade    : PluginEnv -> PluginHostOptions -> Messages -> name: string -> Result<IndexEntry, HandlerError>
Plugins.upgradeAll : PluginEnv -> PluginHostOptions -> Messages -> (string * Result<IndexEntry, HandlerError>) list
```

`install` is `plugin install <source> [--pin] [--name] [--force]` without printing: the first installer that recognises the source fetches it, the plugin describes itself and the index records it. An `Error` says why: no managed folder, no installer for the source, a `Pin` for an installer without pins (`Code` 2), a bad name (2), a name a built-in command of the `App` already has, a name already installed without `Force`, or a failed fetch. The `App` is only used for that collision check. `ensure` is `install` unless the name is in the index already: then that entry is returned, nothing is fetched and `Force` is ignored. A plugin copied into the managed folder by hand, with no index entry, is refused by both.

`upgrade` and `upgradeAll` are what `plugin upgrade <name>` and `plugin upgrade --all` do, without printing. The recorded installer is called again with the `Source`, pin and `State` of the index entry, the plugin describes itself and the entry is rewritten; the result is the new entry, whose `Describe` is `None` when the plugin did not describe itself. An `Error` (`Code` 1) says why: no managed plugin of that name (a plugin found elsewhere is not managed), no recorded source, an installer that is no longer in `PluginHostOptions.installers`, or a failed fetch. `upgradeAll` tries every entry of the index and returns `(name, result)` in index order; one failure does not stop the others, and the list is empty when nothing is installed. `Messages` gives the texts of the errors: the ones you gave `App.messages`, or `Messages.english`. Pass the same `PluginHostOptions` the program runs with. The built-in subcommand uses these functions.

### Attaching

`Plugins.attach plugins app` adds each plugin as a [passthrough](#passthrough) stub under the heading, carrying its described tree (aliases dropped: plugins are looked up by file name) or only its name when it did not describe itself. So help, man pages, Markdown, the spec, static completions and `Command.check` treat it like a built-in command, and `app foo deploy prod` gives `Matches.externalArgs` `["deploy"; "prod"]`.

- A command with the same name or alias always wins: a plugin never shadows a built-in, nor takes `help` or the management command's name.
- An unknown word is an `UnknownSubcommand` error whose did-you-mean tip draws from built-ins and plugins together.
- With `multiWord`, `app-remote-sync` becomes `sync` under `remote`: under the built-in `remote`, or under a new group of that name. A plugin named `remote` takes every word after it, so while both `app-remote` and `app-remote-sync` exist the parser sends `app remote sync` to `app-remote`.

### Running

```fsharp
Plugins.run      : string list -> App -> int              // the process's args, files and terminals (.NET)
Plugins.runTask  : string list -> App -> Task<int>        // the same, waiting on ExecTask
Plugins.runAsync : string list -> App -> Async<int>
Plugins.runWith      : PluginEnv -> RunIo -> string list -> App -> int          // all I/O passed in (also Fable)
Plugins.runTaskWith  : PluginEnv -> RunIo -> string list -> App -> Task<int>
Plugins.runAsyncWith : PluginEnv -> RunIo -> string list -> App -> Async<int>
```

They are `App.run`, `runTask`, `runAsync` and the `...With` forms for an app that called `Plugins.enable`; an app that did not runs exactly as `App.run` would.

- **Laziness.** If the words parse as a built-in command, nothing is read or scanned. Otherwise the folders are scanned (names only) and a stub is attached for each plugin. Only help and completion output, which list plugins, ask them to describe themselves (through the index and cache first); running a plugin and every error need names alone. Plugins the end user turned off with `disableEnv` are never looked at.
- **Starting it.** The plugin gets the words after its name (the host's own args before the name are not forwarded), its stdio, and the environment it already had plus the [contract](#the-environment-contract) (for a plugin that said `contractFlag`, as [`--flap-contract` words](#the-contract-flag) before its arguments instead of variables): `FLAP_PLUGIN_API`, `FLAP_PLUGIN_HOST`, `FLAP_PLUGIN_NAME` (the words joined by spaces for a multi-word plugin), `FLAP_PLUGIN_HOST_BIN` when `HostBin` is known, `FLAP_PLUGIN_THEME` when the host's theme is a named one, and the colour choice when the host overrides the environment: `NO_COLOR=1` for `App.colour Never`, `CLICOLOR_FORCE=1` (and an empty `NO_COLOR`) for `Always`. With `Auto` nothing is set: the plugin inherits the same terminal and environment and decides alike. The variables from `passEnv` and `passEnvTo` follow.
- **Multi-word.** The longest plugin whose words start what was typed runs, so `app remote sync --all` runs `app-remote-sync --all` while `app remote other` runs `app-remote other`.
- **Exit codes.** The plugin's own code is returned. 127: the file was listed but has gone. 126: it cannot be started (permissions, a bad interpreter) or is a Windows script that was given an argument it cannot safely be passed (see [Windows scripts](#windows-scripts)); the error goes to stderr. A plugin ended by signal `n` gives `128 + n` (what .NET reports on Unix).
- **Ctrl+C.** The terminal sends it to the plugin as well. The host does not exit while a plugin runs: `run` subscribes to the interrupt and ignores it, and `runTask` and `runAsync` ignore the first press (`ctx.Cancel` is not used) and do not exit on the second, so the plugin stops itself and the host returns its code.
- **SIGTERM.** Forwarded: while a plugin runs, `kill <host pid>` sends SIGTERM to the plugin instead of ending the host. The host keeps waiting and returns the plugin's code (`143` when SIGTERM ended it), so a plugin that handles the signal, as a TUI program should to restore the terminal, stops cleanly. There is no timeout and no SIGKILL: a plugin that ignores SIGTERM keeps the host waiting until it is killed. A plugin that runs the host again forwards the signal down the chain, since each host signals only its own child. SIGINT is not forwarded (the terminal already delivers Ctrl+C to both), nor SIGHUP (the kernel signals the process group). Unix on .NET 6 or later only: on Windows and in the `netstandard2.1` build the host does not forward, and `PluginEnv` implementations of your own decide for themselves.
- **Waiting.** `run` always uses `Exec`. `runTask` and `runAsync` use `ExecTask`, or `Exec` when it is `None`.

### Dynamic completions

When `APP_COMPLETE=<shell>` asks for completions (the protocol of the generated completion scripts) and the words before the one being completed end inside a plugin (`app foo --pro<TAB>`, `app remote sync --f<TAB>`, or a plugin under a built-in command), the host runs the plugin through `Capture` with `FOO_COMPLETE=<shell>`, the [contract](#the-environment-contract) and the words after the plugin's name, the word being completed last, and prints its answer unchanged. `FOO_COMPLETE` is the variable the plugin's own completion script would use: the name of the root command in the plugin's description (`Complete.envVarName`), so a plugin described as `deploy-tool` gets `DEPLOY_TOOL_COMPLETE`. This works with `run`, `runTask` and `runAsync` alike.

The plugin is asked only when it described itself (a program that is not a Flap plugin would ignore the variable and just run). It falls back to the static completions of its description, and prints nothing to the shell, when it exits with a non-zero code, prints only white space, takes longer than `describeTimeout` (it is killed; stdin is closed), or is a script plugin and a word cannot be passed safely. Completing the plugin's own name, or words inside a built-in command, never starts a plugin.

### Windows scripts

On Windows only `app-<name>.exe` is a plugin (`PATHEXT` is not followed). `PluginHostOptions.windowsScripts` also finds `.cmd` and `.bat`, mainly for npm's wrappers. `DiscoveredPlugin.Script` is true for those.

- A script runs as `cmd.exe /d /s /c "<script> <args>"` (`cmd.exe` is `COMSPEC` or `cmd.exe`), every argument in double quotes: `Plugins.scriptCommandLine script args` builds the arguments of `cmd.exe` (a pure function).
- An argument, or the script path, containing `"` `%` `!` `^` `&` `|` `<` `>`, a carriage return or a newline is **refused, not escaped**: `Error` names the argument. The plugin is not started; running gives `error: cannot run plugin 'foo': argument 'a&calc' cannot be passed safely to a script plugin (it contains '&')` and exit code 126. An empty argument is `""`.
- `--flap-describe` is built by the host, so script plugins are described, listed and completed like any other.
- An `.exe` plugin always starts directly with separate arguments, whatever they contain.
- `Plugins.notEnabled env options` lists the `.cmd` and `.bat` plugin files that `scan` skipped because `windowsScripts` is off (empty off Windows), so a listing can say `found but not enabled: app-foo.cmd`.

## The management subcommand

`Plugins.enable` adds it (`plugin` by default; `PluginHostOptions.managementCommand name` renames it, `noManagementCommand` leaves it out). It is an ordinary subcommand: `App.check`, help, man pages, docs, the spec and static completions see it. Its handlers need a `PluginEnv`, so it works when the program runs through `Plugins.run` and its variants; with plain `Command.run` it parses but has nothing to run. Its texts come from `App.messages` (set that before `Plugins.enable`) and are in [`Messages`](messages.md#the-plugin-management-subcommand).

| Command | What it does |
|---|---|
| `plugin list [-o, --output FORMAT]` | One row per plugin found: name, version, source (`managed`, `directory`, `PATH`), path, whether it describes itself, notes (`script`, `shadows <paths>`). `FORMAT` is any [`Output`](api.md) format, default `table`; the JSON and YAML keys are `name`, `version`, `source`, `path`, `describes`, `notes`. Prints `No plugins found.` for an empty table. Windows scripts skipped because `windowsScripts` is off go to stderr as `found but not enabled: app-foo.cmd`. |
| `plugin describe <name> [--refresh]` | The describe envelope, pretty-printed: from the index (managed) or the describe cache, asking the plugin once when neither has it. `--refresh` asks again and keeps the answer. Exit 1 when the plugin does not exist or gives no valid answer. |
| `plugin exec <name> [args...]` | Run a plugin even when a built-in command has its name: the same run path as a normal plugin (contract, 126 and 127, script quoting, Ctrl+C). Everything after the name is passed on untouched. With `multiWord` the longest matching plugin runs. Exit 127 when there is none. |
| `plugin install <source> [--pin <ref>] [--name <name>] [--force]` | Fetch a plugin into `<managed>/<name>`, describe it and write the index. |
| `plugin upgrade [<name> \| --all]` | Fetch again, with the installer the index recorded, from the recorded source, pin and state; describe, update the entry. `<name>` and `--all` conflict; one is needed (exit 2). `--all` goes on after a failure, reports it and exits 1. |
| `plugin uninstall <name>` (alias `remove`) | Run the installer's `Remove` hook (when it has one), then delete the plugin's folder and index entry. A hook that fails stops the removal: nothing is deleted. |

A name is what `list` shows (`remote sync`) or the plugin's folder (`remote-sync`). Plugin names are completed for `describe` and `exec` (every plugin) and for `upgrade` and `uninstall` (installed ones).

`install`, `upgrade` and `uninstall` work only on the managed folder (exit 1 with `there is no folder for installed plugins` under `noManagedDirectory`) and never touch a plugin found on the PATH or in a named folder (`plugin 'x' was not installed with this command`). `install`:

1. picks the first installer whose `Recognises` accepts the source (`do not know how to install '...'` when none does);
2. refuses `--pin` when the installer does not support one (exit 2);
3. asks the installer's `Plan` what the source stands for (`cannot install '<source>': <reason>` on an `Error`) and takes the name from it, without the prefix, or the name given with `--name`; it must match `[a-z0-9][a-z0-9_-]*` (exit 2 otherwise);
4. refuses a name a built-in command (or `help`, or the management command) already has, since `app foo` would never reach the plugin; with `multiWord` a plugin may sit under a built-in group but not replace one of its subcommands;
5. refuses a name already installed unless `--force`;
6. creates `<managed>/<name>` and lets the installer fill it, with the `Source` the plan gave (`cannot install '<source>': <reason>` when it fails);
7. runs `<plugin> --flap-describe` (stdin closed, `describeTimeout`) and writes the index entry: name, the path the installer reported, source, version (what the plugin describes, else what the installer reported), pin, installer id, state and the envelope. A plugin that gives no valid answer is installed anyway, with a warning on stderr.

On Windows the file an installer is asked to write is `app-<name>.exe`; a `.cmd` or `.bat` source keeps its extension and is accepted only with `windowsScripts`. Exit codes: 0 on success, 1 for a failure, 2 for a usage problem.

## Installers

```fsharp
type Installer =
    { Id: string                      // stable, recorded in the index; unique in `installers`
      Name: string
      Recognises: string -> bool
      SupportsPin: bool
      Plan: PluginEnv -> string -> Result<InstallPlan, string>
      Fetch: PluginEnv -> FetchRequest -> Result<Fetched, string>
      Remove: (PluginEnv -> InstalledPlugin -> Result<unit, string>) option }

type InstallPlan = { Name: string; Source: string }
type FetchRequest =
    { Source: string; Pin: string option; Folder: string; FileName: string; State: (string * string) list; Messages: Messages }
type Fetched = { Path: string; Source: string; Version: string option; State: (string * string) list }
type InstalledPlugin =
    { Name: string; Folder: string; Path: string; Source: string; Version: string option; Pin: string option; State: (string * string) list }

Installer.create     : id: string -> name: string -> recognises: (string -> bool) -> fetch: (PluginEnv -> FetchRequest -> Result<Fetched, string>) -> Installer
Installer.withPin    : Installer -> Installer
Installer.withPlan   : (PluginEnv -> string -> Result<InstallPlan, string>) -> Installer -> Installer
Installer.withUninstall : (PluginEnv -> InstalledPlugin -> Result<unit, string>) -> Installer -> Installer
Installer.localFile  : Installer
Fetched.create       : path: string -> source: string -> Fetched
Fetched.withVersion  : string -> Fetched -> Fetched
Fetched.withState    : (string * string) list -> Fetched -> Fetched
PluginHostOptions.installers : Installer list -> PluginHostOptions -> PluginHostOptions
```

Build an installer with `Installer.create` and the `with...` functions, not as a record literal: fields are added over time and the functions keep working. `Plugins.enable` plus `App.check` report an installer with an empty id and two with the same id.

An installer says whether it recognises a source (pure, from the text alone), what the source stands for and how to fetch it.

- **`Plan`** is cheap and starts nothing slow (no network): it returns the plugin `Name` it proposes and the `Source` to fetch and record (a default feed filled in, say). The host strips its prefix from the name (`app-foo` is `foo`), then checks it like any name: `[a-z0-9][a-z0-9_-]*`, not a built-in command, not installed yet (unless `--force`). `--name <name>` replaces the planned name (and is the way out of a collision), but `Plan` still runs, for its `Source`. Without `withPlan` the name is the last path segment of the source without `.exe`, `.cmd` and `.bat`. `Plan` does not see `--pin`.
- **`Fetch`** gets the `PluginEnv` (all its I/O goes through it, so a test passes a fake) and a request: the `Source` (from `Plan`, or the one recorded for `upgrade`), the `Pin` (only when `SupportsPin`), the `Folder` `<managed>/<name>`, which exists, the `FileName` to give the file inside it (a suggestion for an installer that lays out its own files), the `State` it recorded last time and the `Messages` of the running command for its own errors. It returns the `Path` of the executable that now runs, which may be outside `Folder` (`scan` finds it through the index), the `Source` to record, the `Version` it installed and the `State` it wants back. An `Error` is the reason, shown as `cannot install '<source>': <reason>`; an exception is reported the same way. The installer makes the file executable (`env.MakeExecutable`).
- **`Remove`** undoes what `Fetch` put outside the plugin's `Folder`. It runs before the host deletes the folder and the index entry; an `Error` (or exception) is reported as `cannot remove '<name>': <reason>` and nothing is deleted, so the plugin can be removed again later.
- **`upgrade` and `uninstall` find the installer by `Id`**, the one the index recorded. An entry written before ids existed uses the first installer whose `Recognises` accepts its source. An id that is no longer in `installers` cannot upgrade (`do not know how to install '<source>'`); `remove` then only deletes the folder and the entry.

`Installer.localFile` (id `local-file`) recognises any source without `://`, copies the file with `env.CopyFile`, makes it executable and records the **absolute** path of the source, so `upgrade` works from any folder. `SupportsPin` is false: `install --pin` is an error (`installing from a local file cannot be pinned`). Installers that download live in the [`Flap.Plugins.Dotnet`](#github-releases-flapplugindotnet) package; write your own for anything else, an internal store for example:

```fsharp
let store: Installer =
    Installer.create "store" "store" (fun s -> s.StartsWith "store:") (fun env req ->
        (* download req.Source at req.Pin to req.Folder/req.FileName *)
        Ok(Fetched.create (req.Folder + "/" + req.FileName) req.Source))
    |> Installer.withPin

Plugins.enable (PluginHostOptions.create "app" |> PluginHostOptions.installers [ store; Installer.localFile ])
```

### GitHub releases (`Flap.Plugins.Dotnet`)

The separate .NET-only package `Flap.Plugins.Dotnet` (it downloads and unpacks, which `Flap` itself does not) has an installer for GitHub releases:

```fsharp
open Flap.Plugins.Dotnet

type GitHub.Options =
    { ApiBase: string                                              // "https://api.github.com"; GitHub Enterprise: "https://host/api/v3"
      Arch: System.Runtime.InteropServices.Architecture            // picks the asset
      Get: string -> (string * string) list -> Result<byte[], string>   // url and headers; may block
      WriteBytes: string -> byte[] -> unit }

GitHub.defaults                  : GitHub.Options                  // the real GitHub, this machine's CPU, files on disk
GitHub.installer                 : GitHub.Options -> Installer
GitHub.github                    : Installer                       // GitHub.installer GitHub.defaults

Plugins.enable (PluginHostOptions.create "app" |> PluginHostOptions.installers [ GitHub.github; Installer.localFile ])
```

- **Source:** `gh:owner/repo[#plugin]`, id `github`; the plugin name is the repo name without the `app-` prefix (`gh:acme/app-foo` is `foo`), or the `#plugin` part when there is one (`gh:acme/tools#foo` is `foo`, found in the release as `app-foo`; `--name` still overrides both). The `#plugin` stays in the recorded source, so `upgrade` reads the same plugin again. One release can hold several plugins, each installed with its own `#plugin`, and the index records the release tag as the version when the plugin does not describe one. List it before `Installer.localFile`, which recognises any source without `://`.
- **Release:** the latest, or with `--pin TAG` the release tagged `TAG`. `SupportsPin` is true and `upgrade` reads the release again with the pin recorded in the index; the recorded source is `gh:owner/repo`.
- **Asset:** the one whose name has the host's OS (`linux`, `osx` / `macos` / `darwin`, `win` / `windows`) and CPU (`x64` / `amd64` / `x86_64`, `arm64` / `aarch64`, `x86`) in it, as separate words (`-`, `_` and `.` split them). Checksums, signatures, `.deb`, `.msi` and the like are ignored. When several match, the one whose name contains the plugin's file name wins; otherwise or when none match, `install` fails and lists the assets.
- **Unpacking:** a plain file is the plugin; a `.zip` or `.tar.gz` gives the file named `app-<name>` (`.exe` ignored), or the only file in it.
- **Token:** `GITHUB_TOKEN` (or `GH_TOKEN`) is sent as a bearer token, for private repositories and the rate limit.
- `Get` and `WriteBytes` are there for tests: pass fake ones and no request is made.

### GitHub releases with the `gh` CLI (`Flap.Plugins.Dotnet`)

The same package has a second installer for the same releases that has the [`gh` CLI](https://cli.github.com) do the talking instead of `HttpClient`, so `gh`'s login, host and rate limit apply:

```fsharp
type GitHubCli.Ran = { ExitCode: int; Stdout: string; Stderr: string }

type GitHubCli.Options =
    { Gh: string                                                   // "gh"; or the full path of one
      Arch: System.Runtime.InteropServices.Architecture            // picks the asset
      Run: string -> string list -> Result<GitHubCli.Ran, string>  // program and separate arguments; Error: cannot start; may block
      WriteBytes: string -> byte[] -> unit }

GitHubCli.defaults               : GitHubCli.Options               // the `gh` on the PATH, this machine's CPU, files on disk
GitHubCli.installer              : GitHubCli.Options -> Installer
GitHubCli.gh                     : Installer                       // GitHubCli.installer GitHubCli.defaults
```

- **Source:** `ghcli:owner/repo[#plugin]`, id `gh`; `#plugin` works as for `gh:`. It is not `gh:`, which is `GitHub.github`'s: an install uses the first installer that recognises the source and `upgrade` finds the installer by id, so two installers on one prefix could not both be listed. With a different prefix a host lists both and the user picks per install. The owner, the repository and the `--pin` tag must not start with `-` or hold whitespace.
- **Release and asset:** `gh release view [TAG] --repo owner/repo --json tagName,assets` (the latest without `--pin`), then `gh release download TAG --repo owner/repo --pattern <asset> --dir <temp folder> --clobber`. The asset is chosen, unpacked and installed exactly as for `GitHub.github` (see above), the tag is the version, and the temp folder is removed afterwards, also on failure.
- **Auth:** `gh`'s. `GITHUB_TOKEN` and `GH_TOKEN` are not read or sent by the installer (`gh` reads them itself), and `GH_HOST` points `gh` at GitHub Enterprise.
- **Errors:** `the gh CLI is needed: https://cli.github.com` when `gh` cannot be started; otherwise `'gh release view' failed with exit code N: <what gh said on stderr>`, which is how a missing login (`gh auth login`) shows.
- `Run` and `WriteBytes` are there for tests: pass fake ones and no process is started. `Run` is not `PluginEnv.Capture` because that does not keep stderr.

### NuGet tools (`Flap.Plugins.Dotnet`)

The same package has an installer for a plugin that is a [.NET tool](https://learn.microsoft.com/dotnet/core/tools/global-tools) on NuGet. It runs the `dotnet` CLI, so the .NET SDK must be installed on the user's machine:

```fsharp
type NuGet.Options =
    { Dotnet: string          // "dotnet"; or the full path of one
      DefaultFeed: string }   // "https://api.nuget.org/v3/index.json"

NuGet.defaults                   : NuGet.Options                   // `dotnet` on the PATH and nuget.org
NuGet.installer                  : NuGet.Options -> Installer
NuGet.nuget                      : Installer                       // NuGet.installer NuGet.defaults

Plugins.enable (PluginHostOptions.create "app" |> PluginHostOptions.installers [ NuGet.nuget; Installer.localFile ])
```

- **Source:** `nuget:<PackageId>` or `nuget:<PackageId>@<feed>`, id `nuget`, `SupportsPin` true (the pin is the package version). The plugin name is the package id in lower case with `.` as `-` (`nuget:Acme.Tool` is `acme-tool`; `--name` overrides it). The recorded source always names the feed: `nuget:Acme.Tool@https://api.nuget.org/v3/index.json`. An id or feed that is empty, has whitespace or starts with `-` (as does a pin) is refused, so what the user types is never read as an option of `dotnet`.
- **Install and `upgrade`:** `dotnet tool update --tool-path <folder> <id> [--version <pin>] [--add-source <feed>]`, run through `PluginEnv.Exec` without a shell. `dotnet`'s own output is shown (a restore can take a while, and it says why it failed); a failure is reported with its exit code. `--add-source` is left out for the default feed, so the user's own `nuget.config` sources apply as usual. `upgrade` runs the same again with the recorded source and pin; an unpinned tool goes to the latest version, and a pin lower than the installed version is refused by `dotnet`.
- **The plugin** is the shim `dotnet` puts in the folder, named after the tool's command, which is not always the package id. The installer reads it from `dotnet tool list --tool-path <folder>` (through `PluginEnv.Capture`), which also gives the installed version, recorded as the plugin's version when it does not describe one. A tool with several commands runs as the one named like the package, else the first listed. On Windows the shim is an `.exe`.
- **State:** `feed`, `package` and `command`, in `index.json`.
- **`remove`:** `dotnet tool uninstall --tool-path <folder> <id>`, then the host deletes the folder. If it fails nothing is deleted.
- **No `dotnet`:** `could not run 'dotnet': ... (is the .NET SDK installed and on the PATH?)`.
- `Dotnet` and `DefaultFeed` are there for tests (and for a `dotnet` that is not on the PATH): with a fake `PluginEnv` no process starts.
