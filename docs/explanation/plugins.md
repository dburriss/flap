# Plugins: `app foo` runs `app-foo`

*This page explains how the plugin system works and why it is built this way. All of it is built: the pure core (`DisplayOutput`, `App.plugin` / `pluginWith`, `PluginHost.tryRead`, `Command.passthrough`, `Plugin.ofSpec` / `ofEnvelope`), the host's discovery, running, completions and Windows scripts (`PluginEnv`, `PluginHostOptions`, `Plugins.enable`, `scan`, `describe`, `attach`, `run`), and the `plugin` management subcommand with installers. Installers that download live in the separate `Flap.Plugins.Dotnet` package (GitHub releases today, see [Managing plugins](#managing-plugins)). For the API see the [plugins reference](../reference/plugins.md); for tasks see [write a plugin](../how-to/write-a-plugin.md) and [let your app run plugins](../how-to/run-plugins.md).* Flap lets `app foo` run a separate executable named `app-foo`, the way `git foo` runs `git-foo` and `kubectl foo` runs `kubectl-foo`, and shows those plugins in help, docs and shell completions. It covers both sides: the **plugin author**, who exposes a CLI as a plugin, and the **CLI author**, who lets their app run plugins.

## Decisions

- **Plugins are found in a folder the app manages by default, like `gh` extensions.** `app plugin install` puts a plugin there. Searching the PATH (git/kubectl style) and other folders is opt-in.
- **Only the first word selects a plugin by default, as in git.** `app foo deploy prod` runs `app-foo deploy prod`, and the plugin owns everything after its name, nested subcommands included. kubectl-style multi-word file names (`app-remote-sync` for `app remote sync`) are an opt-in on the host side.
- **Plugins run out of process.** AOT cannot load assemblies at run time; a separate process can be written in any language, and its crashes and dependency versions stay out of the host.
- **A plugin describes itself on a well-known hidden flag, `--flap-describe`**, with a JSON envelope around `Docs.spec`. The host turns that into a stub command, so help, man pages, Markdown, the JSON spec, static completions and `Command.check` treat plugins like built-in commands.
- **Most of it lives in `Flap` and stays pure.** The plugin side has no I/O at all. The host side takes all its I/O through a `PluginEnv` record. Only the real implementation of that record is .NET-only, behind `#if !FABLE_COMPILER`, in the same way as the file-system and config-file helpers. A Fable app on Node can supply its own `PluginEnv`.

## The part that exists

Flap already does part of the parsing. `Command.allowExternalSubcommands` accepts a subcommand name nobody declared and passes the rest of the command line along verbatim (`Matches.externalArgs`; with [handlers](../how-to/handlers-and-dispatch.md), `ctx.External`). A declared subcommand always wins over an external one, so a plugin can never shadow a built-in command. `Docs.spec` already prints the whole command tree as versioned JSON, and the `<NAME>_COMPLETE` protocol already lets a Flap app answer dynamic completions.

## The plugin author's side

```fsharp
let cmd =
    Command.create "foo"                 // installed as app-foo
    |> Command.about "Deploy things"
    |> Command.version "0.3.1"
    |> Command.subcommand deploy
    |> App.ofCommand
    |> App.plugin "app"
    // or: App.pluginWith (PluginOptions.forHost "app" >> PluginOptions.minHostApi 1)
```

`App.plugin "app"` is pure and works under Fable, so a plugin can be a .NET, Native AOT, Node or Python program. It does three things:

1. **Adds a hidden root flag `--flap-describe`.** Like the built-in completion command, it skips the root's required args and returns the text from `tryParse` as `Error(DisplayOutput text)` (exit code 0) for `parse` to print. `DisplayOutput` is a new, general `ParseError` case for "print this text and exit 0"; the completion command moves to it too (it replaces `DisplayCompletion`), so later built-ins that print text need no case of their own. The text is the plugin's envelope:

   ```json
   {
     "flapPlugin": 1,
     "host": "app",
     "name": "foo",
     "version": "0.3.1",
     "command": { "specVersion": 1, "name": "foo", "about": "Deploy things", "args": [ ... ], "commands": [ ... ] }
   }
   ```

   `command` is exactly what `Docs.spec` prints. With `PluginOptions.minHostApi n` the envelope also has `"minHostApi": n`, for the host to check; the plugin itself never refuses to run. A plugin not written with Flap can print the same JSON by hand.

2. **Uses the host's name when the host started it.** When `FLAP_PLUGIN_HOST=app` and `FLAP_PLUGIN_NAME=foo` are set (see [who the variables are for](#who-the-variables-are-for)), usage, help and errors say `app foo` instead of `app-foo`. The environment is already an input to parsing, so this stays pure. Without the variables the plugin works as a normal program.

3. **Takes the host's colour choice and theme** from `NO_COLOR` / `CLICOLOR_FORCE` and `FLAP_PLUGIN_THEME`, so its output matches the host's. `PluginOptions.ownTheme` keeps the plugin's own theme instead. A theme variable the end user set with `App.themeFromEnv` still wins over the host's.

A handler that needs to call back into the host reads the contract with:

```fsharp
PluginHost.tryRead : string -> string -> (string -> string option) -> PluginHost option   // host, name, env -> { Host; Name; HostBin; Api }
```

It takes the host and the plugin name it expects and applies the same check as `App.plugin`, so it returns `None` when the variables were meant for another program.

### Why a flag, and not a hidden subcommand or an environment variable

The host sends `--flap-describe` to every plugin it finds, including ones not written with Flap. Most programs reject an unknown flag, so asking a program that cannot describe itself is harmless. A word such as `__describe` could be read as a positional value (`app-foo __describe` would deploy something called `__describe`), and a program that ignores an environment variable would simply run its default action.

### The environment contract

When the host runs a plugin, it sets these variables. They have fixed names, not names prefixed per app, so a plugin written in any language has one documented contract:

| Variable | Value |
|---|---|
| `FLAP_PLUGIN_API` | The contract version, `1` |
| `FLAP_PLUGIN_HOST` | The host's name, `app` |
| `FLAP_PLUGIN_NAME` | The plugin name the host resolved, `foo` (with `multiWord`, the words joined by spaces: `remote sync`) |
| `FLAP_PLUGIN_HOST_BIN` | The host's own path, so the plugin can call back |
| `FLAP_PLUGIN_THEME` | The name of the host's theme, when it is a named theme |
| `NO_COLOR` / `CLICOLOR_FORCE` | The host's colour decision |

A plugin never receives secrets the host holds, only the environment it already had plus these variables.

These are not settings a user or a machine sets. The host puts them only in the environment of the plugin process it starts, for that one run, so several Flap CLIs on one machine never share them; each app's own configuration keeps its app-prefixed names (`APP_THEME`, `APP_NO_PLUGINS`, the `envPrefix` variables).

A custom theme that is not one of the named themes cannot be passed by name; the host leaves `FLAP_PLUGIN_THEME` unset and the plugin uses its own theme.

### The contract on the command line

Variables have a drawback: a child process inherits them, so they reach more than the plugin they were set for (next section). Command-line arguments are not inherited. A Flap plugin therefore also says `"contractFlag": true` in its describe output, and a host that knows this starts it as `app-foo --flap-contract host=app --flap-contract name=foo ... deploy prod` with no `FLAP_PLUGIN_*` variables at all. The plugin takes the leading `--flap-contract key=value` pairs off its words before it parses anything (the same way it reads `--theme`, so errors know the program name), and nothing downstream changes.

This is what makes a plugin of any host possible. `App.pluginAnyHost` names no host: with a contract that came on the command line there is nothing to guard, because the host that started the plugin put it there. Without it, an any-host plugin never trusts the environment, since inherited variables are exactly what a declared host exists to filter out. The describe output says `"host": "*"` and every host accepts it.

The variables stay as the fallback, so nothing that exists breaks: a plugin written before `contractFlag`, a hand-written one, a program the host has not described yet (running a plugin never starts it only to ask what it is) and a Windows script plugin (its arguments are quoted for `cmd.exe`, which refuses several characters) all get the variables as before. The colour variables stay in the environment either way; they are the standard `NO_COLOR` and `CLICOLOR_FORCE` and are meant to be inherited.

### Who the variables are for

A child process inherits its parent's environment, so the variables reach more than the plugin they were set for: a program the plugin starts, the host itself when the plugin calls back through `FLAP_PLUGIN_HOST_BIN`, and the plugins of a plugin that is a host too. To keep a stray variable from changing a program it was not meant for:

- `App.plugin "app"` applies the contract only when `FLAP_PLUGIN_HOST` equals the host it declares (`app`) **and** `FLAP_PLUGIN_NAME` equals its own name. Otherwise it behaves as a standalone program.
- A CLI that never calls `App.plugin` ignores the variables completely. That covers the host started again by its own plugin and any unrelated Flap tool further down.
- A plugin that is also a host (it enables plugins of its own) sets the variables again for its children, so each level sees only its direct parent.

For a plugin that takes the flag, none of this applies: no variable is set, so nothing is inherited and nothing needs filtering.

Prefixing the variables with the host's name (`APP_PLUGIN_HOST`, as git does with `GIT_*`) was considered. It avoids collisions between different hosts, but not a plugin calling back into its host or a plugin that is a host, and a plugin not written with Flap would have to build the names from the host's name. Fixed names with this check do both.

## The CLI author's side

```fsharp
let root =
    Command.create "app"
    |> Command.subcommand remote
    |> App.ofCommand
    |> Plugins.enable (PluginHostOptions.create "app")   // pure: records the options, adds the `plugin` subcommand

[<EntryPoint>]
let main argv = Plugins.run argv root               // discover, attach, App.run
```

The defaults are prefix `app-`, the managed folder `<Dirs.dataDir app>/plugins`, no PATH, first word only, and a management subcommand called `plugin`. Each can be changed:

```fsharp
PluginHostOptions.create "app"
|> PluginHostOptions.prefix "app-"
|> PluginHostOptions.searchPath                      // also look on the PATH (git/kubectl style)
|> PluginHostOptions.directory "/opt/app/plugins"    // extra folders, searched after the managed one
|> PluginHostOptions.managedDirectory "/srv/app"     // move the managed folder
|> PluginHostOptions.noManagedDirectory              // PATH and named folders only
|> PluginHostOptions.multiWord                       // app-remote-sync is `app remote sync`
|> PluginHostOptions.windowsScripts                  // also .cmd and .bat on Windows (see below)
|> PluginHostOptions.managementCommand "extension"   // default "plugin"
|> PluginHostOptions.noManagementCommand
|> PluginHostOptions.disableEnv "APP_NO_PLUGINS"     // the end user can turn plugins off
|> PluginHostOptions.heading "Plugins:"              // help heading for plugin commands
|> PluginHostOptions.describeTimeout (TimeSpan.FromSeconds 2.)
|> PluginHostOptions.installers [ Installer.localFile ]
```

The work is split the way `tryParse` and `parse` are:

```fsharp
Plugins.scan         : PluginEnv -> PluginHostOptions -> DiscoveredPlugin list   // names and paths only: the lazy path
Plugins.describe     : PluginEnv -> PluginHostOptions -> DiscoveredPlugin list -> DiscoveredPlugin list
Plugins.discoverWith : PluginEnv -> PluginHostOptions -> DiscoveredPlugin list   // scan, then describe; all I/O through PluginEnv
Plugins.attach       : DiscoveredPlugin list -> App -> App           // pure
Plugins.run / runWith                                                        // discover + attach + run, waits synchronously
Plugins.runTask / runAsync                                                   // the same, waiting on a Task / Async
```

`PluginEnv` holds every effect, so tests pass a fake one and never touch the real PATH or start a process:

```fsharp
type PluginEnv =
    { Env: string -> string option
      ListDir: string -> string list
      IsExecutable: string -> bool
      Stat: string -> FileStamp option                                      // size and mtime: the describe cache key
      ReadFile: string -> string option
      WriteFile: string -> string -> unit
      CreateDirectory: string -> unit                                       // for install
      CopyFile: string -> string -> unit                                    // source, target: replaces the target
      DeleteDirectory: string -> unit                                       // for remove: recursive, no error when missing
      MakeExecutable: string -> unit                                        // chmod +x; nothing to do on Windows
      Exec: string -> string list -> (string * string) list -> int          // inherit stdio, return exit code
      ExecTask: (string -> string list -> (string * string) list -> Task<int>) option   // the same, without blocking
      Capture: string -> string list -> TimeSpan -> Result<string, string>  // for --flap-describe
      HostBin: string option                                                // FLAP_PLUGIN_HOST_BIN
      Os: Os }
```

`PluginEnv.system ()` is the real one on .NET (`System.Diagnostics.Process`, `System.IO`), behind `#if !FABLE_COMPILER`; `Plugins.run` uses it. A Fable app on Node can build its own from `child_process.spawnSync(..., { stdio: "inherit" })` and `fs`, and Fable's Python target can do the same with `subprocess`. In a browser there is no `PluginEnv` to give, and so there are no plugins.

### Waiting without blocking

`Exec` blocks until the plugin exits. That is fine for a .NET process, but on Node it blocks the event loop: timers, open sockets and any other work the host has started stop until the plugin is done. `ExecTask` runs the plugin and returns a `Task<int>` that completes with its exit code (on Node, `child_process.spawn(..., { stdio: "inherit" })` resolved on the `exit` event).

- `Plugins.runTask` and `Plugins.runAsync` run the plugin through `ExecTask`, so a plugin is just another task handler (see [handlers](../how-to/handlers-and-dispatch.md)) and middleware with `TaskMiddleware` wraps it like any other. When `ExecTask` is `None` they fall back to `Exec`.
- `Plugins.run` always uses `Exec`.
- `PluginEnv.system ()` fills both, with `Process.WaitForExitAsync` behind `ExecTask`.
- Ctrl+C is not used to stop the plugin. The plugin receives the same signal from the terminal and decides for itself how to stop. The host does not kill it and does not exit before it, on any entry point (`run` ignores the interrupt; the task forms ignore both presses and `ctx.Cancel` is not used); it keeps waiting and returns the plugin's exit code (`128 + 2` if the signal ended it).
- SIGTERM is the opposite case, so it is forwarded. Ctrl+C reaches the plugin through the terminal's process group, but `kill <host pid>` reaches only the host, which would die and leave the plugin running with the terminal in whatever state it set. The host sends SIGTERM to its one child (libc `kill`; `Process.Kill` is SIGKILL, which would stop the plugin restoring the terminal), keeps waiting and returns its code (`143`). It does not escalate to SIGKILL after a grace period: that is the plugin's decision, and a wait without a limit is what the host does already. SIGINT is not forwarded (it would arrive twice) and SIGHUP does not need to be.
- Describe (`Capture`) stays synchronous: it runs only during help, completions and `plugin` commands, with a short timeout.

## Two new core pieces

Two pure pieces are needed in `Flap`. Both are useful outside plugins.

- **`Command.passthrough`: a subcommand that is described but not parsed.** Help, docs and completions see its full definition, but the parser forwards every word after its name, untouched, to `ctx.External`. The host's global args do not apply inside it, so `Command.check` does not compare its flags with the host's globals: a flag that clashes is not an error, and help shows the plugin's own flags. Each plugin becomes such a stub. Without it, a declared stub would either reject the plugin's own arguments or validate them with rules that may differ from the plugin's. `app foo --help` is forwarded too, so the plugin prints its own help, and it already says `app foo`.
- **`Plugin.ofSpec : string -> Result<Command, string>`: the inverse of `Docs.spec`.** It reads a spec (and the plugin envelope around it) back into a `Command`, with `Flexi.Json`, which `Flap` already depends on. It rejects schema versions it does not know. `Plugin.ofEnvelope` returns the envelope's own fields too (`PluginInfo`: host, name, version, `minHostApi` and the command), which the host needs for its index.

## Finding plugins

**Where to look**, in order. Built-in commands always win over every plugin:

1. the managed folder: `<Dirs.dataDir app>/plugins/<name>/app-<name>` (`app-<name>.exe` on Windows), or the file the index records for `<name>`;
2. the folders named with `PluginHostOptions.directory`, in the order given;
3. the PATH, only with `PluginHostOptions.searchPath`, in PATH order.

The first match wins. Later copies are reported as shadowed by `app plugin list`, as kubectl does. A name must look like `[a-z0-9][a-z0-9_-]*` and the file must be executable; anything else is ignored.

**First word only (the default).** Only `argv[0]` is looked up, and `app-foo-bar` is a plugin named `foo-bar`, run as `app foo-bar`. A plugin with its own subcommands needs nothing more: its describe output carries the whole tree, so `app --help`, man pages and completions show `app foo deploy ...` at every level.

**Multi-word (`PluginHostOptions.multiWord`).** Dashes in a file name separate words and `_` stands for a literal dash: `app-remote-sync` is `app remote sync`, and `app-foo_bar` is `app foo-bar`. The longest match wins (running a plugin picks it; the stubs `Plugins.attach` builds forward `app remote sync` to `app-remote` while that exists, so `attach` is not enough on its own). A multi-word plugin under a built-in command (`app remote sync` next to a built-in `remote`) becomes a passthrough stub under that command; it can never replace a built-in subcommand. This lets separate binaries add commands to the same group.

**The index.** Installing a plugin writes an entry to `<Dirs.dataDir app>/plugins/index.json`: name, path, source, version, pinned reference, the installer that put it there, its state and the plugin's describe output. Help and completions read this one file and never start a plugin to list it.

**When describe runs.** For managed plugins, describe runs at `install`, `upgrade` and `plugin describe --refresh`. That is an explicit action by the user, with stdin closed and a timeout. Plugins found on the PATH or in named folders have no install step, so describe runs the first time help or completions need the listing, and the answer is cached in `Dirs.cacheDir`, keyed by the plugin's path, size and modification time. A plugin that gives no valid answer (not JSON, an unknown `flapPlugin` version, a timeout) is still runnable and listed by name only.

**Laziness.** When the first word is a built-in command, nothing is read. The index is read only for help, completions, docs, or an unknown subcommand. Folders and the PATH are scanned only for an unknown subcommand, or when help needs the listing.

## Running a plugin

`Plugins.attach` gives the root a handler for external subcommands and passthrough stubs:

1. look the name up; if no plugin has it, report the usual `unrecognized subcommand 'foo'` error (exit code 2), with the did-you-mean tip drawn from built-ins and plugins together;
2. start the plugin with the remaining words, inheriting stdin, stdout and stderr, and with the [environment contract](#the-environment-contract) set;
3. wait, and return the plugin's exit code.

A .NET process cannot replace itself the way `exec` does, so the host stays alive as a thin parent, as git does. Ctrl+C reaches both through the terminal's process group; the host cancels nothing of its own while a plugin runs. Exit codes follow the shell: 126 when the plugin cannot be started (permissions, a bad interpreter), 127 when it was listed but has gone, `128 + n` when it was killed by signal `n`.

**Dynamic completions** reuse the existing protocol. For `app foo --pro<TAB>`, the host sets `FOO_COMPLETE=<shell>` and calls `app-foo` with the words typed so far, as the plugin's own completion script would, and returns its answer. A plugin that does not speak the protocol is completed from its static description only. *Built:* the host asks only a plugin that described itself, using the variable of the root command it described, and falls back to the static description on a non-zero exit, no output or a timeout.

## Managing plugins

`Plugins.enable` adds a normal subcommand (called `plugin` by default; `PluginHostOptions.managementCommand` renames it and `noManagementCommand` leaves it out), so it is documented, completed and checked like any other. It is only a definition until the program runs through `Plugins.run` or its variants, which give its subcommands their handlers and a `PluginEnv`. A plugin never takes its name.

```
app plugin list [--output FORMAT]      name, version, source, path, describes itself?, shadowed copies, script marker
app plugin describe <name> [--refresh] the stored envelope, or describe it again
app plugin exec <name> [args...]       run a plugin even when a built-in has the same name
app plugin install <source> [--pin <ref>] [--name <name>] [--force]
app plugin upgrade [<name> | --all]
app plugin uninstall <name>
```

- **`list`** prints the table in any [`Output`](../reference/api.md) format (`table`, `json`, `yaml`, `csv`, `tsv`, `markdown`; the JSON and YAML keys are always English). The source is `managed`, `directory` or `PATH`. The notes column holds `script` for a Windows script and the paths of shadowed copies. Windows scripts found while `windowsScripts` is off are named on stderr (`found but not enabled: app-foo.cmd`), so they never mix into the data.
- **`describe`** prints the envelope that help and completions read: from the index for a managed plugin, else from the describe cache, asking the plugin once when neither has it. `--refresh` always asks again and keeps the answer in the index entry or the cache. A plugin that gives no valid answer is an error here (exit 1), where help and completions just list it by name.
- **`exec`** is for a plugin that a built-in command hides (a plugin found on the PATH, say, named like a later built-in). It resolves the name like running does (with `multiWord`, the longest match) and goes through the same code as a normal plugin run: the environment contract, exit codes 126 and 127, script quoting, Ctrl+C. Everything after the name is passed on untouched, `--help` included.
- **`install`, `upgrade` and `uninstall`** work only on the managed folder, `<managed>/<name>`, and keep `index.json` in step with it.
  - `install` takes the first installer that recognises the source and refuses a name already installed (unless `--force`) and a name a built-in command has: `app foo` would never reach the plugin. With `multiWord`, `app-build-extra` may still extend a built-in `build` group. It then runs describe (stdin closed, with the timeout) and writes the index. A plugin that does not describe itself is still installed, with a warning on stderr.
  - `upgrade <name>` and `upgrade --all` fetch again from the source and the pin recorded in the index, describe again and update the entry. `--all` goes on after a failure and reports it.
  - The same logic is public as `Plugins.upgrade` and `Plugins.upgradeAll` (and `plugin install` as `Plugins.install`, with `Plugins.ensure` for "install it if it is missing"), which print nothing and return a result per plugin, so an app can upgrade plugins from its own command or on first run. The subcommand is built on them, so the two cannot drift apart.
  - `remove` runs the installer's `Remove` hook when it has one, then deletes the plugin's folder and its index entry. A plugin that was not installed this way (found on the PATH or in a named folder) is never touched: the error says so. Names are checked against `[a-z0-9][a-z0-9_-]*` before any path is built, so `remove ../x` cannot leave the managed folder.
- Plugin names are completed for the commands that take one (`describe` and `exec` any plugin; `upgrade` and `uninstall` the installed ones).
- Every text goes through [`Messages`](../reference/messages.md) (English, Dutch, German). Set `App.messages` before `Plugins.enable`, which words the help when it is added.

### Installers

Where a plugin comes from is an `Installer`: what a source stands for, how to fetch it, and how to undo that.

```fsharp
type Installer =
    { Id: string                                                // stable, recorded in the index
      Name: string                                              // for messages: "local file"
      Recognises: string -> bool                                // looks at the text only
      SupportsPin: bool                                         // without it, `--pin` is refused before Fetch
      Plan: PluginEnv -> string -> Result<InstallPlan, string>  // the plugin name and the source to record; cheap
      Fetch: PluginEnv -> FetchRequest -> Result<Fetched, string>
      Remove: (PluginEnv -> InstalledPlugin -> Result<unit, string>) option }

type InstallPlan = { Name: string; Source: string }
type FetchRequest = { Source: string; Pin: string option; Folder: string; FileName: string; State: (string * string) list; Messages: Messages }
type Fetched = { Path: string; Source: string; Version: string option; State: (string * string) list }
```

The installer, not the host, says what name a source stands for: the host used to take the last path segment of what was typed, which cannot work for `nuget:Acme.Tool`, `npm:@scope/x@1.2` or anything with a feed URL in it. The host strips its prefix from the planned name, checks it (valid, not a built-in command, not installed yet), makes `<managed>/<name>`, and asks the installer to fetch. `--name` overrides the plan. The installer does its I/O through the `PluginEnv` it is given, so one is tested with a fake. `PluginHostOptions.installers` lists them, and the first whose `Recognises` accepts the source wins for `install`; the default is `[ Installer.localFile ]`.

Three things make room for tool managers (npm, `dotnet tool`, mise), which own their file layout:

- `Fetched.Path` may be anywhere. `scan` finds a managed plugin through the convention `<name>/<prefix><name>` *and* through the `path` in the index, so the installer does not fake a file at the conventional name.
- The index records which installer put a plugin there (`Id`) and what it wants back later (`State`, a string map). `upgrade` uses that installer, not whichever one recognises the source text first, and passes the state back; an index from before ids falls back to `Recognises`.
- `Remove` lets the installer undo what it did outside the plugin's folder; `remove` runs it first and deletes nothing when it fails.

The record is built with `Installer.create` and `with...` functions rather than a literal, so a new field is not a breaking change for authors.

`Installer.localFile` copies a file the user names, sets it executable on Unix and records the absolute path of the source, so `upgrade` copies it again. It recognises any source that is not a URL (it has no `://`). `--pin` means nothing for a file on disk, so `install --pin` is an error rather than being ignored: nobody should believe they pinned something they did not. An author's own installer, for an internal store for example, is built the same way.

Installers that download are the only part with real dependencies (HTTP, archives), so they are not in `Flap`, which stays free of them and keeps compiling for Fable and Native AOT. They live in the .NET-only package `Flap.Plugins.Dotnet`, which needs nothing new in the host: the `Installer` type and `--pin` are all it uses. Its `GitHub.installer` takes `gh:owner/repo[#plugin]` (the `#plugin` names one plugin of a release that holds several, and stays in the recorded source so `upgrade` finds it again), reads the latest release (the pin is a tag), picks the asset for the current OS and architecture, such as `app-foo-osx-arm64.tar.gz`, like `gh extension install`, and unpacks it. The network and the file write are fields of its options, so its tests make no request. `GitHubCli.installer` installs from the same releases with the `gh` CLI (`ghcli:owner/repo`, id `gh`), so login, private repositories, GitHub Enterprise and the rate limit are `gh`'s job; it has its own prefix because the first installer that recognises a source installs it and `upgrade` finds the installer by id, so two on `gh:` could not both be listed. Both share the asset choice, unpacking and final steps and differ only in how they get the release and the asset bytes. Its `NuGet.installer` sits beside it: it takes `nuget:Acme.Tool[@feed]` and has the `dotnet` CLI do the work (`dotnet tool update --tool-path` into the plugin's folder), so the plugin is the shim `dotnet` made there and the folder is self-contained. It needs the .NET SDK on the user's machine, and it uses `Remove` to run `dotnet tool uninstall`. The executable name and default feed are fields of its options, so its tests start no process.

### Windows scripts (`.cmd` and `.bat`)

On Windows only `.exe` files are plugins by default. Flap does not follow the whole `PATHEXT` list (which also names `.js`, `.vbs`, `.wsf` and more).

A `.cmd` or `.bat` file is not an executable: Windows runs it through `cmd.exe`, which reads the command line again with its own rules (`%VAR%` expansion, `^` escapes, `&`, `|`, `<` and `>`). Quoting that is right for an `.exe` (the MSVCRT rules `ArgumentList` follows) is wrong for `cmd.exe`, so a user's argument such as `"a&calc"` could run a command. This is the "BatBadBut" class of bugs: Rust (CVE-2024-24576) now escapes for batch files and refuses what it cannot escape, and Node (CVE-2024-27980) refuses to spawn `.bat` / `.cmd` without `shell: true`. A plugin host passes arbitrary user input along, so it must not get this wrong.

`PluginHostOptions.windowsScripts` also finds `.cmd` and `.bat`. The main reason to turn it on is npm: `npm install -g` puts a `.cmd` wrapper on the PATH, so a Node plugin looks like `app-foo.cmd`. With it on:

- a script plugin is run as `cmd.exe /d /s /c "<script> <args>"`: `/d` skips any AutoRun command set in the registry, and `/s` makes the handling of the outer quotes predictable;
- every argument is put in double quotes, and an argument containing `"`, `%`, `!`, `^`, `&`, `|`, `<`, `>`, a carriage return or a newline is **refused, not escaped**. The plugin is not started; the user gets an `error:` naming the argument and saying it cannot be passed safely to a script plugin (exit code 126). Escaping `%` and `!` correctly is where earlier fixes went wrong, and refusing is easy to test;
- describe is always safe, because the host builds `--flap-describe` itself, so script plugins are listed and completed like any other.

An `.exe` plugin is always started directly with `ArgumentList`, with no shell in between. `app plugin list` marks script plugins as `script`, and with the option off it reports `found but not enabled: app-foo.cmd`, so the user can see why it does not run. Plugin authors are advised to ship an `.exe` on Windows (for Node, a single-executable build).

On Unix none of this applies: a script with a `#!` line is executable like any other file.

## Trust

- Plugins run with the user's privileges and nothing is sandboxed. The docs must say so.
- By default only plugins the user installed are run, and their describe runs at install time. Searching the PATH is the author's explicit choice, and then a file on the PATH is as trusted as the PATH, as it is for git.
- Describe is the only thing run during help or completion, always with a timeout and stdin closed.
- The end user can turn plugins off with the variable named by `PluginHostOptions.disableEnv`.

## Testing

Because discovery, running and the management commands go through `PluginEnv`, a test gives a fake file system, a fake describe answer and a fake `Exec`, and checks help, completions, `plugin list` output and errors with `Flap.Testing` snapshots, without starting a process or touching a real file. `Cli.run` does not take a `PluginEnv` and `Flap.Testing` has no helper to build one; Flap's own tests keep a small fake in `tests/Flap.Tests/FakePluginEnv.fs`, which is a fair model to copy.

## Alternatives considered

- **Load assemblies in process** (MEF, `AssemblyLoadContext`). Ruled out by Native AOT, and it would tie plugins to .NET and to the host's dependency versions.
- **A long-lived plugin host over a socket or stdio (JSON-RPC, as language servers do).** More power (streaming, callbacks), much more to build and to get wrong; not needed for "run a command".
- **WebAssembly components.** Sandboxed and portable, but the tooling is still young and a plugin author needs a toolchain; worth revisiting.
- **PATH by default (git, kubectl).** Simpler, with no install step, but then help may start any matching file on the PATH to describe it. Kept as an opt-in.
- **kubectl's separate `kubectl_complete-foo` executable for completion.** The describe output and the `<NAME>_COMPLETE` protocol do the same with one binary.
- **Declared aliases in a config file** (`app alias foo = "bar baz"`). Cheap and safe, but not a plugin system. It could be built on the same passthrough stubs.
