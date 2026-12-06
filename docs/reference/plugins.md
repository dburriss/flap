# Plugins reference

The pure pieces of the [plugin system](../explanation/plugins.md) (phase 1): what a plugin author uses, and the building blocks a host will use. Everything here is pure, reflection-free, Native AOT and Fable compatible. Running, finding and installing plugins is not built yet.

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
