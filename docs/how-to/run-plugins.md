# How to let your app run plugins

Make `app foo` run an executable named `app-foo`, show it in help and completions, and give users a `plugin` command to install and remove plugins. This page is for the author of the host program. For writing the plugin see [write a plugin](write-a-plugin.md); for every option and function, the [plugins reference](../reference/plugins.md); for why it is built this way, [Plugins](../explanation/plugins.md).

## Turn plugins on

```fsharp
let root =
    Command.create "app"
    |> Command.subcommand build
    |> App.ofCommand
    |> App.messages myMessages                      // optional; before Plugins.enable
    |> Plugins.enable (PluginHostOptions.create "app")

[<EntryPoint>]
let main argv = Plugins.run (List.ofArray argv) root    // instead of App.run
```

`Plugins.enable` records the options and adds the `plugin` subcommand. `Plugins.run` finds plugins, attaches them and runs the app. Use `Plugins.runTask` or `runAsync` for task handlers. Under Fable, or in a test, use `Plugins.runWith env io argv root` with your own [`PluginEnv`](../reference/plugins.md#pluginenv).

By default plugins are found in `<data dir>/app/plugins/<name>/app-<name>` (see `Dirs.dataDir`), the PATH is not searched, and only the first word picks a plugin. A built-in command always wins over a plugin of the same name, and nothing is read from disk when the first word is a built-in command.

## Choose where plugins come from

```fsharp
PluginHostOptions.create "app"
|> PluginHostOptions.searchPath                       // also look on the PATH, git style
|> PluginHostOptions.directory "/opt/app/plugins"     // and in this folder
|> PluginHostOptions.managedDirectory "/srv/app"      // move the folder `plugin install` writes to
|> PluginHostOptions.multiWord                        // app-remote-sync is `app remote sync`
|> PluginHostOptions.windowsScripts                   // also .cmd and .bat on Windows
|> PluginHostOptions.disableEnv "APP_NO_PLUGINS"      // the end user can turn plugins off
```

Searching the PATH means a file on the PATH is as trusted as the PATH is: help may start it to ask how it describes itself. Leave `searchPath` out if you want only plugins the user installed. See [the options table](../reference/plugins.md#pluginhostoptions).

## Make plugins look built-in

For a host that ships its own plugins, users may never need to manage them or know they are plugins:

```fsharp
PluginHostOptions.create "app"
|> PluginHostOptions.asCommands                // listed under `Commands:`, no `Plugins:` heading
|> PluginHostOptions.hideManagementCommand     // `app plugin ...` still works, but is not in help or completions
// or: |> PluginHostOptions.noManagementCommand   // no `plugin` command at all
```

The `plugin` command has three states: visible (the default), hidden (`hideManagementCommand`: active, only left out of help and completions) and not active (`noManagementCommand`: `app plugin ...` is an unknown command). Plugins are found and run in all three.

## Let users manage plugins

`Plugins.enable` adds this for free; it needs no extra code:

```
app plugin list [--output json]
app plugin install ./app-foo
app plugin upgrade --all
app plugin uninstall foo
app plugin describe foo [--refresh]
app plugin exec foo --some-flag          # run a plugin even if a built-in has its name
```

`install` takes a plugin from a local file (or from another source, see below) and describes it. It refuses a name that a built-in command already has, and a name that is already installed unless `--force`. Rename the subcommand with `PluginHostOptions.managementCommand "extension"`, or leave it out with `noManagementCommand` if your app installs plugins some other way. The texts are in [`Messages`](../reference/messages.md), so `App.messages Messages.dutch` translates them.

## Install and upgrade plugins from code

`app plugin install` and `app plugin upgrade` are for the user. To do the same from your own code, call `Plugins.install`, `Plugins.ensure`, `Plugins.upgrade` (one plugin, by name) or `Plugins.upgradeAll`. None of them prints; you decide what to say. `env` is `PluginEnv.system ()` and `options` the `PluginHostOptions` you gave `Plugins.enable`, and `messages` the texts of the errors (`Messages.english`, or what you gave `App.messages`).

A command of your own that upgrades everything:

```fsharp
let update (env: PluginEnv) (options: PluginHostOptions) (messages: Messages) : Command =
    Command.create "update-plugins"
    |> Command.about "Upgrade every installed plugin"
    |> Command.handlerResult (fun ctx ->
        let failed =
            Plugins.upgradeAll env options messages
            |> List.filter (fun (name, result) ->
                match result with
                | Ok entry -> ctx.Out(name + " " + defaultArg entry.Version "upgraded" + "\n"); false
                | Error e -> ctx.Err(name + ": " + e.Message + "\n"); true)
        Ok(if failed.IsEmpty then 0 else 1))
```

`Plugins.ensure` installs a plugin the app needs when it is missing, and does nothing when it is there, so it can run on every start:

```fsharp
match Plugins.ensure env options app messages "gh:acme/app-foo" Plugins.installDefaults with
| Ok entry -> ()                     // entry.Version is what is installed
| Error e -> eprintfn "%s" e.Message
```

`Plugins.install` is the same without the check: it fails when the name is installed, unless `{ Plugins.installDefaults with Force = true }`. `Pin` and `Name` are `--pin` and `--name`. Both refuse a name a built-in command of the `app` has, which is why they take it. To bring an installed plugin up to date, call `Plugins.upgrade env options messages "foo"`.

## Install from somewhere other than a file

An [`Installer`](../reference/plugins.md#installers) says which sources it recognises, what plugin name a source stands for and how to fetch it. Build one with `Installer.create` and list it before `Installer.localFile`:

```fsharp
let store: Installer =
    Installer.create "store" "internal store" (fun source -> source.StartsWith "store:") (fun env req ->
        // `download` is yours: fetch the source (at the pin) to a temporary file. Then put the executable
        // at req.Folder/req.FileName through `env` and make it executable.
        env.CopyFile (download req.Source req.Pin) (req.Folder + "/" + req.FileName)
        env.MakeExecutable (req.Folder + "/" + req.FileName)
        Ok(Fetched.create (req.Folder + "/" + req.FileName) req.Source))
    |> Installer.withPin                                    // `--pin <ref>` is passed on; without it `--pin` is refused
    |> Installer.withPlan (fun _ source ->                   // `store:Acme.Tool` is the plugin `acme-tool`
        Ok { Name = source.Substring(6).ToLowerInvariant().Replace('.', '-'); Source = source })

PluginHostOptions.create "app" |> PluginHostOptions.installers [ store; Installer.localFile ]
```

The first argument of `create` is the installer's id. It is recorded in `index.json`, and `upgrade` and `remove` find the installer by it, so keep it stable and unique. Without `withPlan` the plugin is named after the last path segment of the source; with it, any source can name its plugin, and the user can still choose another name with `app plugin install <source> --name <name>`.

`upgrade` calls the installer again with the `Source`, pin and `State` recorded in `index.json`.

### Keep the plugin where the tool manager puts it

A tool manager (npm, `dotnet tool`, mise) owns its files. Report where the plugin ended up in `Fetched.Path` instead of copying it to `req.FileName`; the host finds a managed plugin through the index, so the file can be anywhere that is executable (on Windows an `.exe`, or a `.cmd` / `.bat` with `windowsScripts`). Add `Fetched.withVersion` for the version installed and `Fetched.withState` for anything `upgrade` or `remove` needs again (a feed URL, a tool path).

### Undo what an installer put elsewhere

`plugin remove` deletes `<managed>/<name>` and the index entry. When the installer put something outside that folder, give it a hook that runs first:

```fsharp
|> Installer.withUninstall (fun env plugin -> uninstall plugin.State)   // Error reason: nothing is deleted
```

### Migrating a custom installer

Installers were record literals; they are built with `Installer.create` now (a record literal no longer compiles, which is the point: later fields will not break you). Give it an id, wrap `Fetch`'s result with `Fetched.create path source`, and add `Installer.withPin` when `SupportsPin` was `true`.

## Install from a GitHub release

Add the `Flap.Plugins.Dotnet` package and list its installer before `Installer.localFile`:

```fsharp
open Flap.Plugins.Dotnet

PluginHostOptions.create "app" |> PluginHostOptions.installers [ GitHub.github; Installer.localFile ]
```

```
app plugin install gh:acme/app-foo             # the latest release
app plugin install gh:acme/app-foo --pin v1.2  # the release tagged v1.2
app plugin upgrade foo                         # the latest again, or v1.2 again when pinned
```

One release can hold several plugins. Add `#name` to pick one, or pass `--name`; the plugin's file name (`app-foo`) is what chooses its asset and its file in an archive:

```
app plugin install gh:acme/tools#foo     # app-foo-<os>-<cpu>... from acme/tools
app plugin install gh:acme/tools#bar
app plugin install gh:acme/tools --name foo   # the same as the first
```

The release needs an asset with your OS and CPU in its name (`app-foo-linux-x64.tar.gz`, `app-foo-osx-arm64`, `app-foo-win-x64.zip`); a plain file, a `.zip` and a `.tar.gz` all work. Set `GITHUB_TOKEN` for a private repository. See the [reference](../reference/plugins.md#github-releases-flapplugindotnet) for how the asset is chosen.

### With the `gh` CLI

For a private repository, GitHub Enterprise, or when `gh` is logged in already, list `GitHubCli.gh` as well; it has its own prefix, `ghcli:`, so both can be listed:

```fsharp
PluginHostOptions.create "app" |> PluginHostOptions.installers [ GitHubCli.gh; GitHub.github; Installer.localFile ]
```

```
app plugin install ghcli:acme/app-foo            # the latest release, through `gh release download`
app plugin install ghcli:acme/app-foo --pin v1.2
```

The user needs `gh` on the PATH and logged in (`gh auth login`; `GH_HOST` for Enterprise); `GITHUB_TOKEN` is `gh`'s to read, not the installer's. The assets are chosen the same way. See the [reference](../reference/plugins.md#github-releases-with-the-gh-cli-flapplugindotnet).

## Install from a NuGet package

A plugin written as a .NET tool can be installed from NuGet. The user needs the .NET SDK: the installer runs `dotnet tool update` into the plugin's own folder. List it before `Installer.localFile`:

```fsharp
open Flap.Plugins.Dotnet

PluginHostOptions.create "app" |> PluginHostOptions.installers [ NuGet.nuget; GitHub.github; Installer.localFile ]
```

```
app plugin install nuget:Acme.Tool                        # the latest version, from nuget.org
app plugin install nuget:Acme.Tool --pin 1.2.0            # that version
app plugin install nuget:Acme.Tool@https://feed.example/v3/index.json   # from another feed
app plugin upgrade acme-tool                              # the latest again, or 1.2.0 again when pinned
app plugin uninstall acme-tool                               # uninstalls the tool, then deletes the folder
```

The plugin is named after the package (`Acme.Tool` is `acme-tool`; `--name` changes it). The tool's command may be called anything: the installer finds it. See the [reference](../reference/plugins.md#nuget-tools-flapplugindotnet) for the details.

## Test a host

Pass a fake `PluginEnv` to `Plugins.runWith`: a fake file system, `Capture` for the describe answers and `Exec` for running, so no process starts and no file is touched. Pin help, `plugin list` output and errors with [`Flap.Testing` snapshots](snapshot-test-a-cli.md). Flap's own tests keep such a fake in `tests/Flap.Tests/FakePluginEnv.fs` that is a fair model to copy; `Cli.run` does not take a `PluginEnv`, so call `Plugins.runWith` directly and capture `RunIo.Out` and `Err`.

## Things to tell your users

- Plugins run with the user's privileges and nothing is sandboxed.
- `APP_NO_PLUGINS=1` (or whatever you named with `disableEnv`) turns plugins off.
- `app plugin list` shows where each plugin was found, which copies are shadowed, and (on Windows) script plugins that are found but not enabled.
