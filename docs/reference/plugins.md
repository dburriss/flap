# Plugins reference

The pieces of the [plugin system](../explanation/plugins.md) built so far: what a plugin author uses, the building blocks of a host, and how a host finds, describes and attaches plugins (all through a `PluginEnv`, so it is pure and testable). Everything here is reflection-free, Native AOT and Fable compatible. The `plugin` management subcommand and installers are not built yet.

## The plugin author's side

```fsharp
Command.plugin     : string -> Command -> Command                                  // Command.plugin "app"
Command.pluginWith : (PluginOptions -> PluginOptions) -> Command -> Command

PluginOptions.forHost    : string -> PluginOptions -> PluginOptions   // the host this is a plugin of
PluginOptions.minHostApi : int -> PluginOptions -> PluginOptions      // oldest host contract version it works with
PluginOptions.ownTheme   : PluginOptions -> PluginOptions             // keep the plugin's theme, not the host's
```

```fsharp
let cmd =
    Command.create "foo"                       // installed as app-foo
    |> Command.about "Deploy things"
    |> Command.version "0.3.1"
    |> Command.subcommand deploy
    |> Command.pluginWith (PluginOptions.forHost "app" >> PluginOptions.minHostApi 1)
```

`Command.plugin` does three things. Call it on the root command, after its name.

1. **A hidden root flag `--flap-describe`.** It skips required args, required groups and a required subcommand, and `Command.tryParse` returns `Error(DisplayOutput json)`; `Command.parse` prints it and exits 0. The flag is made when the command is parsed, so args and subcommands added after `plugin` are in the description. Its spec never lists the flag.
2. **The host's name.** When `FLAP_PLUGIN_HOST` is the declared host **and** `FLAP_PLUGIN_NAME` is the command's name, usage, help, version and errors say `app foo`. Any other combination, or none, and the program behaves as a standalone one. A command that never calls `plugin` ignores the variables.
3. **The host's theme.** In that case the theme comes from `FLAP_PLUGIN_THEME`, a [named theme](themes.md) (an unknown name is ignored). The order is: the variable of `Command.themeFromEnv` (the end user's choice), then `FLAP_PLUGIN_THEME`, then the plugin's own `Command.theme`. `PluginOptions.ownTheme` skips the middle step. Colour follows `NO_COLOR` and `CLICOLOR_FORCE` like any Flap program.

### The describe envelope

```json
{
  "flapPlugin": 1,
  "host": "app",
  "name": "foo",
  "version": "0.3.1",
  "minHostApi": 1,
  "command": { "specVersion": 1, "name": "foo", "args": [ ... ], "commands": [ ... ] }
}
```

`version` is `null` without `Command.version`; `minHostApi` is there only when set. `command` is what [`Docs.spec`](docs.md) prints (hidden items left out). A plugin not written with Flap can print the same JSON by hand.

### Errors raised by the app

`Command.error` and `Command.errorAt` have no environment, so their usage line says `foo`. In a plugin use `Command.errorWith env cmd msg` and `Command.errorAtWith env path root msg`, which say `app foo` when the host started it (parse errors and `Command.validate` errors already do). `--flap-describe` is reserved: `Command.check` reports an app arg that uses it.

## The environment contract

```fsharp
PluginHost.tryRead : string -> string -> (string -> string option) -> PluginHost option   // host, name, env
PluginHost.isFor   : string -> string -> (string -> string option) -> bool
PluginHost.version : int                                                                   // 1

type PluginHost = { Host: string; Name: string; HostBin: string option; Api: int }
```

`tryRead "app" "foo" env` reads `FLAP_PLUGIN_API`, `FLAP_PLUGIN_HOST`, `FLAP_PLUGIN_NAME` and `FLAP_PLUGIN_HOST_BIN` (`HostBin`, `None` when not set) for a handler that calls back into the host. It returns `None` unless `isFor` holds (the host and the name match, the same check `Command.plugin` makes) and `FLAP_PLUGIN_API` is a number. `env` is a variable lookup, as in `Command.tryParseWith`.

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
    |> Plugins.enable (PluginHostOptions.create "app")      // records the options

[<EntryPoint>]
let main argv = Plugins.run (List.ofArray argv) root        // discover, attach, run

// or in pieces:
let plugins = Plugins.discoverWith env options              // scan, then describe
let cmd = Plugins.attach plugins root                       // pure
```

### `PluginHostOptions`

`PluginHostOptions.create "app"` gives: prefix `app-`, the managed folder `<Dirs.dataDir app>/plugins`, no PATH, first word only, a management command called `plugin`, the heading `Plugins:` and a 2 second describe timeout. Change any of them with:

| Function | Effect |
|---|---|
| `prefix p` | File names start with `p` instead of `app-` |
| `searchPath` | Also look on the PATH, after the named folders |
| `directory dir` | Look in `dir` too, after the managed folder and earlier `directory` calls |
| `managedDirectory dir` | The managed folder is `dir`: it holds `<name>/<prefix><name>` and `index.json` |
| `noManagedDirectory` | The PATH and named folders only |
| `multiWord` | `app-remote-sync` is `app remote sync`; `_` is a literal dash (`app-foo_bar` is `app foo-bar`) |
| `windowsScripts` | On Windows also find `.cmd` and `.bat` (`DiscoveredPlugin.Script`) |
| `managementCommand name` / `noManagementCommand` | The management subcommand's name, or none (a plugin never takes this name) |
| `disableEnv name` | The end user turns plugins off by setting this variable to anything but empty, `0` or `false` |
| `heading h` | The help heading of plugin commands (a trailing colon is optional) |
| `describeTimeout t` | How long a plugin gets to answer `--flap-describe` |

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
      Exec: string -> ProcessArgs -> (string * string) list -> int
      ExecTask: (string -> ProcessArgs -> (string * string) list -> Task<int>) option
      Capture: string -> ProcessArgs -> (string * string) list -> TimeSpan -> Result<string, string>   // extra variables, stdin closed, a timeout
      HostBin: string option                      // the host's own path: FLAP_PLUGIN_HOST_BIN
      Os: Os }
```

`ProcessArgs` is `Arguments of string list` (separate arguments, no shell in between) or `RawCommandLine of string` (one command line used verbatim, only for `cmd.exe` running a script). `Exec` runs a program with its stdio inherited and the extra variables, and returns its exit code; `ExecTask` does the same without blocking; `Capture` returns the stdout of a program that exits with 0. `Os` is the `Dirs` type (`Linux`, `MacOs`, `Windows`). `PluginEnv.system ()` is the real one on .NET (`System.IO` and `System.Diagnostics.Process`; not under Fable): `Capture` closes stdin, drains stderr and kills the process after the timeout, and `HostBin` is the running program's path (none under `dotnet app.dll`). A Fable app on Node builds its own from `child_process` and `fs`.

### Finding and describing

```fsharp
Plugins.scan         : PluginEnv -> PluginHostOptions -> DiscoveredPlugin list   // names and paths, nothing is run
Plugins.describe     : PluginEnv -> PluginHostOptions -> DiscoveredPlugin list -> DiscoveredPlugin list
Plugins.discoverWith : PluginEnv -> PluginHostOptions -> DiscoveredPlugin list   // scan, then describe
```

`scan` searches the managed folder (`<name>/<prefix><name>`), then the named folders, then the PATH when asked for. The first file for a name wins; later ones are in `Shadowed`. A name must look like `[a-z0-9][a-z0-9_-]*` and the file must be executable (on Windows `.exe`, plus `.cmd` and `.bat` with `windowsScripts`). The result is sorted by name, and empty when the end user turned plugins off.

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

`index.json` is in the managed folder: `{ "indexVersion": 1, "plugins": [ { "name", "path", "source", "version", "pin", "describe": <the envelope> } ] }`. A missing or broken file, or an `indexVersion` this Flap does not know, reads as empty. The index is written when a plugin is installed (not built yet), so help and completions never start a managed plugin.

### Attaching

`Plugins.attach plugins command` adds each plugin as a [passthrough](#passthrough) stub under the heading, carrying its described tree (aliases dropped: plugins are looked up by file name) or only its name when it did not describe itself. So help, man pages, Markdown, the spec, static completions and `Command.check` treat it like a built-in command, and `app foo deploy prod` gives `Matches.externalArgs` `["deploy"; "prod"]`.

- A command with the same name or alias always wins: a plugin never shadows a built-in, nor takes `help` or the management command's name.
- An unknown word is an `UnknownSubcommand` error whose did-you-mean tip draws from built-ins and plugins together.
- With `multiWord`, `app-remote-sync` becomes `sync` under `remote`: under the built-in `remote`, or under a new group of that name. A plugin named `remote` takes every word after it, so while both `app-remote` and `app-remote-sync` exist the parser sends `app remote sync` to `app-remote`.

### Running

```fsharp
Plugins.run      : string list -> Command -> int              // the process's args, files and terminals (.NET)
Plugins.runTask  : string list -> Command -> Task<int>        // the same, waiting on ExecTask
Plugins.runAsync : string list -> Command -> Async<int>
Plugins.runWith      : PluginEnv -> RunIo -> string list -> Command -> int          // all I/O passed in (also Fable)
Plugins.runTaskWith  : PluginEnv -> RunIo -> string list -> Command -> Task<int>
Plugins.runAsyncWith : PluginEnv -> RunIo -> string list -> Command -> Async<int>
```

They are `Command.run`, `runTask`, `runAsync` and the `...With` forms for a command that called `Plugins.enable`; a command that did not runs exactly as `Command.run` would.

- **Laziness.** If the words parse as a built-in command, nothing is read or scanned. Otherwise the folders are scanned (names only) and a stub is attached for each plugin. Only help and completion output, which list plugins, ask them to describe themselves (through the index and cache first); running a plugin and every error need names alone. Plugins the end user turned off with `disableEnv` are never looked at.
- **Starting it.** The plugin gets the words after its name (the host's own args before the name are not forwarded), its stdio, and the environment it already had plus the [contract](#the-environment-contract): `FLAP_PLUGIN_API`, `FLAP_PLUGIN_HOST`, `FLAP_PLUGIN_NAME` (the words joined by spaces for a multi-word plugin), `FLAP_PLUGIN_HOST_BIN` when `HostBin` is known, `FLAP_PLUGIN_THEME` when the host's theme is a named one, and the colour choice when the host overrides the environment: `NO_COLOR=1` for `Command.colour Never`, `CLICOLOR_FORCE=1` (and an empty `NO_COLOR`) for `Always`. With `Auto` nothing is set: the plugin inherits the same terminal and environment and decides alike.
- **Multi-word.** The longest plugin whose words start what was typed runs, so `app remote sync --all` runs `app-remote-sync --all` while `app remote other` runs `app-remote other`.
- **Exit codes.** The plugin's own code is returned. 127: the file was listed but has gone. 126: it cannot be started (permissions, a bad interpreter) or is a Windows script that was given an argument it cannot safely be passed (see [Windows scripts](#windows-scripts)); the error goes to stderr. A plugin ended by signal `n` gives `128 + n` (what .NET reports on Unix).
- **Ctrl+C.** The terminal sends it to the plugin as well. The host does not exit while a plugin runs: `run` subscribes to the interrupt and ignores it, and `runTask` and `runAsync` ignore the first press (`ctx.Cancel` is not used) and do not exit on the second, so the plugin stops itself and the host returns its code.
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
