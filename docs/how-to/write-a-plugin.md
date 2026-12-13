# How to write a plugin for a Flap app

A plugin is a separate executable named `app-foo` that the host runs for `app foo`. This page is for the author of that executable. For the host side see [let your app run plugins](run-plugins.md); for the full API, the [plugins reference](../reference/plugins.md).

## Make a Flap program a plugin

Name the program after the plugin, give it a description, and call `App.plugin` with the host's name on the app:

```fsharp
open Flap

[<EntryPoint>]
let main argv =
    Command.create "foo"                               // installed as app-foo
    |> Command.about "Deploy things"
    |> Command.version "0.3.1"
    |> Command.subcommand (
        Command.create "deploy"
        |> Command.about "Deploy now"
        |> Command.arg (Arg.create "target" |> Arg.positional 1 |> Arg.required)
        |> Command.handler (fun ctx ->
            ctx.Out("deploying " + Context.getString "target" ctx + "\n")
            0)
    )
    |> App.ofCommand
    |> App.plugin "app"                            // the host this is a plugin of
    |> App.run (List.ofArray argv)
```

`App.plugin` adds a hidden `--flap-describe` flag that prints the command tree as JSON, which is how the host shows your plugin in `app --help`, man pages and completions without running it for real. When the host starts the program, usage, help and errors say `app foo` instead of `app-foo`, and the host's colour choice and theme apply. Run on its own, the program behaves as a normal one. It works under Native AOT and Fable.

Try it before installing anything:

```
$ ./app-foo --flap-describe          # the envelope the host reads
$ ./app-foo deploy prod
```

## Install it into a host to test it

```
$ app plugin install ./app-foo       # copies it to the host's plugin folder, runs describe, makes it executable
$ app plugin list
$ app plugin describe foo
$ app foo deploy prod                # runs app-foo deploy prod
$ app plugin upgrade foo             # after a rebuild: copies the file again
```

`app foo --help` goes to your plugin, so your own help is what the user sees; `app help foo` shows the description the host stored.

## Say which host versions you work with

```fsharp
|> App.pluginWith (PluginOptions.forHost "app" >> PluginOptions.minHostApi 1)
```

`minHostApi` is written to the description; the host checks it. Use `PluginOptions.ownTheme` to keep your own theme instead of the host's.

## Work under any host

`App.plugin "app"` ties the program to one host. To work under whichever Flap host starts it, use `App.pluginAnyHost` (or `PluginOptions.anyHost`, which combines with `minHostApi` and `ownTheme` but not with `forHost`):

```fsharp
Command.create "foo"
|> Command.about "Deploy things"
|> App.ofCommand
|> App.pluginAnyHost      // `app foo` under app, `tool foo` under tool
```

The host gives the contract on the command line (`--flap-contract`), which the program reads before parsing, so usage, errors and the theme follow the host that started it, and run on its own it is a normal program. A handler that must call back into the host reads `Context.pluginHost ctx`. The host learns that the plugin works this way from its describe output, which it records when the plugin is installed through `plugin install` or listed, completed or shown in help; until then the plugin runs as a standalone program.

## Call back into the host, or fail in the host's name

The host passes a few environment variables ([the contract](../reference/plugins.md#the-environment-contract)). Read them with `PluginHost.tryRead`; it returns `None` when they were meant for another program:

```fsharp
let env (name: string) =
    match System.Environment.GetEnvironmentVariable name with
    | null -> None
    | v -> Some v

match PluginHost.tryRead "app" "foo" env with
| Some host -> host.HostBin   // the host's own path, to run `app something` from the plugin
| None -> None                // started on its own, or by another program
```

For errors raised by your own code use `App.errorWith env cmd message`, which says `app foo` when the host started you.

## Stop cleanly on SIGTERM

While a plugin runs, the host forwards SIGTERM to it ([reference](../reference/plugins.md)): `kill <host pid>` stops the plugin, not only the host, and the host returns the plugin's exit code. A plugin that holds the terminal, such as a TUI, should handle SIGTERM, put the terminal back (leave the alternate screen, show the cursor) and exit. With `Flap.Tui` that is the restore function returned by `RawMode.enter`, which you can call from the handler. A plugin that ignores SIGTERM keeps the host waiting, because the host has no timeout. The forwarding is for Unix on .NET 6 or later; on Windows nothing is forwarded.

A TUI plugin must also answer `--flap-describe` before it starts its UI, since the host runs it that way to describe it. `App.plugin` does this by default. Every `App.plugin` program sets `contractFlag`, so it gets the host's name and theme as `--flap-contract` words and not as `FLAP_PLUGIN_*` variables: read them with `Context.pluginHost`, not by reading `FLAP_PLUGIN_HOST`.

## Complete words dynamically

A Flap plugin already answers `FOO_COMPLETE=<shell>` (for the root command named `foo`) like any Flap program. Add `Arg.completer` to an argument and `app foo deploy <TAB>` calls your plugin for the candidates. The host asks only plugins that described themselves and falls back to the static description on any failure or when your plugin takes longer than the host's describe timeout.

## Not written with Flap?

Print the same JSON for `--flap-describe` and exit 0 (a program that cannot describe itself is still run, listed by name only). The envelope is `{ "flapPlugin": 1, "host": "app", "name": "foo", "version": "0.3.1", "command": <what Docs.spec prints> }`; add `"contractFlag": true` to have the host pass the contract as `--flap-contract key=value` words before your arguments instead of in variables (see [the contract flag](../reference/plugins.md#the-contract-flag); read the leading pairs, stop at the first other word, and ignore keys you do not know), and `"host": "*"` to work under any host; see [the describe envelope](../reference/plugins.md#the-describe-envelope). Read the contract variables (`FLAP_PLUGIN_API`, `FLAP_PLUGIN_HOST`, `FLAP_PLUGIN_NAME`, `FLAP_PLUGIN_HOST_BIN`, `FLAP_PLUGIN_THEME`, `NO_COLOR`, `CLICOLOR_FORCE`) from the environment in your language, and check that `FLAP_PLUGIN_HOST` and `FLAP_PLUGIN_NAME` are the ones you expect before you trust them.

## Ship it

- Name the file `app-foo` (`app-foo.exe` on Windows). Only an `.exe` is found on Windows unless the host turned on `windowsScripts`; for a Node plugin ship a single-executable build rather than an npm `.cmd` wrapper.
- Make sure it prints its description in well under the host's describe timeout (2 seconds by default); a plugin that starts slowly is listed by name only.
- A plugin runs with the user's privileges and nothing is sandboxed. Say so in your own docs.
