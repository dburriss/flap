# Plugins reference (`app foo` runs `app-foo`, like `git foo`)

Built into `Flap`; the downloading installers are in `Flap.Plugins.Dotnet` (`dotnet add package Flap.Plugins.Dotnet --prerelease`, .NET only). A plugin is any executable named `<prefix><name>`; it can be written in anything, F#/Flap plugins just describe themselves richly. Contents: author side · host side · management subcommand · installers · gotchas.

## Plugin author (the plugin is a Flap app)
```fsharp
Command.create "foo"                       // installed as app-foo
|> Command.version "0.3.1" |> Command.subcommand deploy
|> App.ofCommand
|> App.pluginWith (PluginOptions.forHost "app" >> PluginOptions.minHostApi 1)   // or App.plugin "app"
|> App.run argv

// a plugin of whichever Flap host starts it (`app foo` under app, `tool foo` under tool):
//   |> App.pluginAnyHost      // = App.pluginWith PluginOptions.anyHost; not together with forHost
```
`App.plugin` does three things: adds a hidden `--flap-describe` root flag that prints the command tree as a JSON envelope (`{"flapPlugin":1,"host","name","version","minHostApi","contractFlag":true,"command":{spec}}`, built from `Docs.spec`; `host` is `"*"` for `pluginAnyHost`; a non-Flap plugin can print the same JSON by hand); makes usage, help, version and errors say `app foo` when the host started it; and takes the host's theme from `FLAP_PLUGIN_THEME` (order: `App.themeFromEnv` variable, then the host's theme, then the plugin's own `App.theme`; `PluginOptions.ownTheme` keeps its own). It acts as host-started only when the contract names the declared host and this plugin's name (from `FLAP_PLUGIN_HOST` / `FLAP_PLUGIN_NAME`, or from the contract flag below); otherwise it is a normal standalone program. An any-host plugin trusts only the flag, never inherited variables. Call it after the tree is built. In handlers use `App.errorWith env app msg` so usage says `app foo`. `--flap-describe` is reserved.

Environment contract the host sets: `FLAP_PLUGIN_API` (1), `FLAP_PLUGIN_HOST`, `FLAP_PLUGIN_NAME`, `FLAP_PLUGIN_HOST_BIN` (to call back into the host), `FLAP_PLUGIN_THEME`. Read it with `PluginHost.tryRead "app" "foo" env : PluginHost option`, or in a handler `Context.pluginHost ctx : PluginHost option` (works for both kinds of plugin).

Contract flag: every `App.plugin` program says `"contractFlag": true` in its describe output. A host that has that on record (index or describe cache) starts the plugin as `app-foo --flap-contract api=1 --flap-contract host=app --flap-contract name=foo ... deploy prod` and sets no `FLAP_PLUGIN_*` variables, so none leak to the plugin's children. Flap plugins read the leading pairs before parsing (`PluginHost.peel`; not an `Arg`, so not in help, docs or completions) and need do nothing; a hand-written plugin prints `"contractFlag": true` (and `"host": "*"` for any host) and reads the leading `--flap-contract key=value` pairs itself (keys `api`, `host`, `name`, `host-bin`, `theme`; split at the first `=`; stop at the first other word; ignore unknown keys). `PluginHost.tryReadAny "foo" env` is `tryRead` for any host. Plugins without it, Windows scripts, and plugins the host has not described yet still get the variables; `NO_COLOR` / `CLICOLOR_FORCE` always stay variables.

## Host (the app that runs plugins)
```fsharp
let root =
    Command.create "app" |> Command.subcommand remote
    |> App.ofCommand
    |> Plugins.enable (PluginHostOptions.create "app")      // records options, adds the `plugin` subcommand

[<EntryPoint>]
let main argv = Plugins.run (List.ofArray argv) root        // use instead of App.run
```
`Plugins.run` / `runTask` / `runAsync` (process I/O) and `runWith` / `runTaskWith` / `runAsyncWith` (a `PluginEnv` and `RunIo` passed in, for tests and Fable). `PluginEnv.system ()` is the real environment (.NET); every effect (`ListDir`, `Exec`, `Capture`, `CopyFile`, ...) is a record field so tests use a fake and never touch the PATH.

`PluginHostOptions.create "app"` defaults: prefix `app-`, managed folder `<Dirs.dataDir app>/plugins`, no PATH search, first word only, management command `plugin`, heading `Plugins:`, 2 s describe timeout, installers `[ Installer.localFile ]`. Change with: `prefix`, `searchPath` (also scan PATH), `directory dir`, `managedDirectory dir`, `noManagedDirectory`, `multiWord` (`app-remote-sync` is `app remote sync`; `_` is a literal dash), `windowsScripts` (`.cmd`/`.bat`), `managementCommand name` / `noManagementCommand`, `disableEnv "APP_NO_PLUGINS"`, `passEnv rule` / `passEnvTo plugin rule` (variables for every / one plugin), `heading`, `describeTimeout`, `installers [..]`.

How it behaves:
- **Lazy.** If the words parse as a built-in command nothing is scanned. Otherwise names are scanned and each plugin becomes a *passthrough* stub (`Command.passthrough`: described in help, man pages, docs, spec and completions, but its following words are forwarded untouched; `Context.External` holds them). Only help and completion output ask plugins to describe themselves (index, then cache `<cacheDir>/plugins/describe.json` keyed by path, size and mtime, then run `<plugin> --flap-describe`). A plugin that cannot describe itself is still listed by name and still runs.
- **Built-ins win**: a plugin never shadows a command or alias, `help`, or the management command.
- **Exit codes**: the plugin's own; 127 file vanished; 126 cannot start (or a Windows script argument that cannot be quoted safely: refused, not escaped); killed by signal `n` gives `128 + n`. Ctrl+C reaches the plugin too; the host waits and returns its code.
- **Dynamic completions** are forwarded: `app foo --pro<TAB>` runs the plugin with `FOO_COMPLETE=<shell>`, falling back to the static description.

## `plugin` management subcommand (added by `Plugins.enable`)
`plugin list [-o FORMAT]` (table/json/yaml/...), `plugin describe <name> [--refresh]`, `plugin exec <name> [args...]` (run even if a built-in has that name), `plugin install <source> [--pin REF] [--name NAME] [--force]`, `plugin upgrade <name> | --all`, `plugin uninstall <name>` (alias `remove`). Install, upgrade and uninstall touch only the managed folder, never PATH plugins. Names match `[a-z0-9][a-z0-9_-]*` and may not collide with a built-in. Exit 0 ok, 1 failure, 2 usage. It needs `Plugins.run`; with plain `App.run` it parses but has nothing to run. Help text is English, Dutch and German.

To do it from your own code (an `update-plugins` command, or on first run): `Plugins.install env options app messages source { Plugins.installDefaults with Pin = ...; Name = ...; Force = ... }`, `Plugins.ensure` (same arguments; installs only when missing, returns the existing entry otherwise; use it on start-up), `Plugins.upgrade env options messages name` and `Plugins.upgradeAll env options messages`: no printing, `Result<IndexEntry, HandlerError>` per plugin (`upgradeAll` returns `(name, result)` and tries every plugin). `messages` is `Messages.english` or what you gave `App.messages`; `Plugins.readIndex env options` says what is installed. Not wrapped for C#.

## Installers
`PluginHostOptions.installers [ ... ]` lists them in order; the first whose `Recognises source` accepts wins; `upgrade`/`remove` find the installer by its recorded `Id`. Built-in: `Installer.localFile` (any source without `://`, copies the file; list it last). From `Flap.Plugins.Dotnet` (`open Flap.Plugins.Dotnet`):
| Installer | Source | Notes |
|---|---|---|
| `GitHub.github` | `gh:owner/repo` | latest release or `--pin TAG`; picks the asset by OS and CPU words in its name; unpacks `.zip`/`.tar.gz`; `GITHUB_TOKEN`/`GH_TOKEN` as bearer |
| `GitHubCli.gh` | `ghcli:owner/repo` | same releases through the `gh` CLI (its login, `GH_HOST`); error `the gh CLI is needed` if missing |
| `NuGet.nuget` | `nuget:Id` or `nuget:Id@feed` | a .NET tool via `dotnet tool update --tool-path`; needs the SDK; pin is the version |

Own installer: `Installer.create "id" "name" recognises fetch` then `Installer.withPin`, `withPlan` (name and normalised source, no network), `withUninstall`; `fetch` gets `FetchRequest` (`Source`, `Pin`, `Folder`, `FileName`, `State`) and returns `Fetched.create path source |> Fetched.withVersion v`. Build with the functions, not record literals (fields are added over time). `App.check` rejects empty or duplicate ids.

## Gotchas
- An any-host plugin runs as a standalone program (usage says `foo`, no host theme) until the host has described it: installed with `plugin install`, or listed, completed or shown in help. Running a plugin never starts it just to ask.
- Plugin and host should agree on `FLAP_PLUGIN_API` version; set `minHostApi` if the plugin needs newer features.
- Describe runs with stdin closed and a timeout: a plugin that prompts or does work at startup will be marked undescribed; put side effects behind handlers, not the root.
- Test hosts with a fake `PluginEnv`; test plugins with `Cli.run`, giving the host's contract as leading `--flap-contract key=value` words (or, for a declared-host plugin, as variables via `Cli.withEnv`).
- Pure pieces: `Plugins.scan`, `describe`, `discoverWith`, `attach plugins app`; `Plugin.ofSpec` / `ofEnvelope` parse a description back into a `Command`.
