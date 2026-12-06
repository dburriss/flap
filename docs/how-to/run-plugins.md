# How to let your app run plugins

Make `app foo` run an executable named `app-foo`, show it in help and completions, and give users a `plugin` command to install and remove plugins. This page is for the author of the host program. For writing the plugin see [write a plugin](write-a-plugin.md); for every option and function, the [plugins reference](../reference/plugins.md); for why it is built this way, [Plugins](../explanation/plugins.md).

## Turn plugins on

```fsharp
let root =
    Command.create "app"
    |> Command.subcommand build
    |> Plugins.enable (PluginHostOptions.create "app")
    |> App.ofCommand
    |> App.messages myMessages                      // optional; before Plugins.enable

[<EntryPoint>]
let main argv = Plugins.run (List.ofArray argv) root    // instead of Command.run
```

`Plugins.enable` records the options and adds the `plugin` subcommand. `Plugins.run` finds plugins, attaches them and runs the command. Use `Plugins.runTask` or `runAsync` for task handlers. Under Fable, or in a test, use `Plugins.runWith env io argv root` with your own [`PluginEnv`](../reference/plugins.md#pluginenv).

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

## Let users manage plugins

`Plugins.enable` adds this for free; it needs no extra code:

```
app plugin list [--output json]
app plugin install ./app-foo
app plugin upgrade --all
app plugin remove foo
app plugin describe foo [--refresh]
app plugin exec foo --some-flag          # run a plugin even if a built-in has its name
```

`install` takes a plugin from a local file and describes it. It refuses a name that a built-in command already has, and a name that is already installed unless `--force`. Rename the subcommand with `PluginHostOptions.managementCommand "extension"`, or leave it out with `noManagementCommand` if your app installs plugins some other way. The texts are in [`Messages`](../reference/messages.md), so `App.messages Messages.dutch` translates them.

## Install from somewhere other than a file

An [`Installer`](../reference/plugins.md#installers) says which sources it recognises and how to fetch them into a folder. List yours before `Installer.localFile`:

```fsharp
let store: Installer =
    { Name = "store"
      Recognises = fun source -> source.StartsWith "store:"
      SupportsPin = true                                    // `--pin <ref>` is passed on; false refuses it
      Fetch =
        fun env req ->
            // `download` is yours: fetch the source (at the pin) to a temporary file. Then put the executable
            // at req.Folder/req.FileName through `env` and make it executable.
            env.CopyFile (download req.Source req.Pin) (req.Folder + "/" + req.FileName)
            env.MakeExecutable (req.Folder + "/" + req.FileName)
            Ok { Path = req.Folder + "/" + req.FileName; Source = req.Source } }

PluginHostOptions.create "app" |> PluginHostOptions.installers [ store; Installer.localFile ]
```

`upgrade` calls the installer again with the `Source` and pin recorded in `index.json`. A GitHub-release installer is not built yet.

## Test a host

Pass a fake `PluginEnv` to `Plugins.runWith`: a fake file system, `Capture` for the describe answers and `Exec` for running, so no process starts and no file is touched. Pin help, `plugin list` output and errors with [`Flap.Testing` snapshots](snapshot-test-a-cli.md). Flap's own tests keep such a fake in `tests/Flap.Tests/FakePluginEnv.fs` that is a fair model to copy; `Cli.run` does not take a `PluginEnv`, so call `Plugins.runWith` directly and capture `RunIo.Out` and `Err`.

## Things to tell your users

- Plugins run with the user's privileges and nothing is sandboxed.
- `APP_NO_PLUGINS=1` (or whatever you named with `disableEnv`) turns plugins off.
- `app plugin list` shows where each plugin was found, which copies are shadowed, and (on Windows) script plugins that are found but not enabled.
