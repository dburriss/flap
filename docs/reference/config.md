# Config reference

Config values sit between the environment and the defaults. For how to set it up, see
[Read settings from a config file](../how-to/config-file.md).

## Precedence

| Rank | Source | `Matches.valueSource` |
|---|---|---|
| 1 | The command line | `CommandLine` |
| 2 | An environment variable (`Arg.env`, or `App.envPrefix`) | `EnvVar` |
| 3 | Config | `Config origin` |
| 4 | The default (`defaultValue`, `defaultWith`, `defaultValueIf`) | `DefaultValue` |

A value from a higher source replaces the whole value of a lower one: a list on the command line replaces a
config list, it is not appended to it. A config value counts as given for `required`, `requiredIfEq`,
`requiresIf`, `defaultValueIf` and conflicts, like an env value. An arg removed by `overridesWith` ignores its
config value too. An `exclusive` arg only counts when it is on the command line.

## The `Config` type

```fsharp
type ConfigEntry = { Values: string list; Origin: string }
type Config = { Entries: Map<string, ConfigEntry> }
```

Plain data: flat keys joined with `.`, a list of raw values (one for a scalar) and an origin used in messages and in
`ValueSource.Config`. Keys ignore case and treat `_` like `-`; they are stored as `lower-case-with-dashes`.

| Function | Purpose |
|---|---|
| `Config.empty` / `isEmpty` | No values |
| `Config.ofList origin [ "server.port", [ "80" ] ]` | Build from pairs, all with one origin |
| `Config.add key values origin c` | Add or replace one entry |
| `Config.layer [ system; user; project ]` | Merge in order; a later layer wins per key and its list replaces the earlier one |
| `Config.tryFind key c` / `keys c` | Look up, list keys |
| `Config.key [ "server"; "port" ]` | `server.port`, normalised |
| `Config.unknownKeys cmd c` | `(key, origin)` of the keys that match no arg |
| `Config.candidateKeys section inherited arg` | The keys an arg is read from, most specific first |

## How keys map to args

For the arg of the command at `section` (the subcommand names from the root, `["remote"; "add"]`):

| Arg | Key |
|---|---|
| An option or flag | `<section>.<long name>`, or `<section>.<id>` without a long name: `remote.add.url` |
| With `Arg.configKey "server.port"` | `<section>.server.port` (relative to the section) |
| A global arg inherited from above | Looked up from the nearest section up to the root: `remote.add.verbose`, `remote.verbose`, `verbose` |
| A positional | Only with `Arg.configKey`; none otherwise |
| With `Arg.noConfig`, or `-h` / `-V` | Never read |

The root command has an empty section, so `--port` is `port`. A subcommand is addressed by its name, not an alias.
`Command.check` reports two args of one command that read the same key.

## How values map to arg kinds

| Arg | Config value | Notes |
|---|---|---|
| Option (one value) | A scalar | A list is an error: `expected a single value, found a list` |
| `Append`, or more than one value (`numArgs`) | A list, or a scalar | One entry per item |
| With a delimiter | A scalar or list | Each item is split like a command-line value |
| `SetTrue`, a negatable flag | `true` / `false` (`Value.bool`: `1`, `yes`, `on` ...) | `false` stays `false` |
| `SetFalse` | A boolean | True stores `false`, false stores nothing (as for env) |
| `Count` | An integer | The number is the count |

`null` is skipped (YAML `~`, JSON `null`). Every value then goes through the arg's `parser`, `possibleValues`
(aliases and case are resolved to the stored name; a close value gets a `tip:`) and `validate`, exactly like a
command-line value. Errors read:

```
error: invalid value 'abc' for '--port <PORT>': from config /home/d/.config/myapp/config.yaml (key 'port'): not a valid integer
```

## Unknown keys

`App.configUnknownKeys` (a setting of the app):

| Mode | `tryParseIn` with a config | `parseIn` / `parseWithConfigFiles` |
|---|---|---|
| `Ignore` (default) | Succeeds | Succeeds |
| `Warn` | Succeeds | Succeeds, `warning: unknown key 'server.prot' in config ./.myapp.yaml` on stderr per key |
| `Reject` | `Custom` error: `unknown key 'server.prot' in config ./.myapp.yaml`, with `tip: a similar key exists: 'server.port'` | The same, exit 2 |

A global arg's key counts in every section. `Reject` never hides `--help`, `--version` or a completion request.

## Parsing with config

| Function | Notes |
|---|---|
| `Command.tryParseIn (ParseInput.defaults \|> ParseInput.withConfig config) argv cmd` | Pure; returns `Result<Matches, ParseError>`. Add `ParseInput.withEnv env` for environment variables |
| `Command.parseIn io (ParseInput.defaults \|> ParseInput.withConfig config) argv cmd` | The edge with callbacks in a `RunIo`: prints help and errors, prints `Warn` warnings to `io.Err`, returns `Ok matches` or `Error exitCode` |
| `ParseInput.withConfigProblems problems` | Config files that could not be read (rendered with `ConfigError.render`): an error (exit 2) unless help or version was asked for |
| `App.explicitConfigPath env explicitArg argv app` | Pure: the file named by `--config FILE` or its env variable; load it yourself and pass the result to `withConfig` |
| `Command.parseWithConfigFiles search argv cmd` | .NET only. Reads the files of a `ConfigSearch`, parses, prints and exits |

The same `ParseInput` works with `runIn`, `tryRunIn`, `tryParseAllIn` and `tryParsePartialIn`.

## Loaders

`ConfigFiles` (uses `Flexi.Json` and `Flexi.Yaml`):

| Function | Notes |
|---|---|
| `ConfigFiles.parseJson origin text` / `parseYaml origin text` / `parse origin text` | Pure; `parse` picks the format from the extension of `origin` (`.json`, `.yaml`, `.yml`). Returns `Result<Config, ConfigError>` |
| `ConfigFiles.loadFile path` | .NET only; reads and parses a file |
| `ConfigError.render e` | `cannot read config file ./.myapp.yaml (line 4, column 3): ...` |

| In the file | Becomes |
|---|---|
| `server: { port: 80 }` | `server.port` = `80` |
| A list of plain values | A list |
| `null`, `~` | Skipped |
| Numbers, booleans, timestamps | The text they were written as (`1.10` stays `1.10`) |
| An empty YAML file | An empty config |
| A list of mappings or lists, or a top level that is not a mapping | An error naming the key |
| JSON comments | An error (strict JSON; use YAML for comments) |

TOML is not supported yet: it needs a new dependency. To use another source, build a `Config` yourself, or see
[Use Foncig for the config layers](../how-to/foncig.md).

## `--config` and the search path

`Arg.configFile` is `--config <FILE>`: id `config`, global, `noConfig`, completes `.json`, `.yaml` and `.yml`.

```fsharp
type ConfigSearch = { Layers: string list list; ExplicitArg: string option }
```

| Function | Notes |
|---|---|
| `ConfigSearch.defaultFor app` | .NET only. System, user, then project layers (below) |
| `ConfigSearch.defaultWith env os app` | Pure form of `defaultFor` |
| `ConfigSearch.empty` | No layers; `--config` (id `config`) is the explicit file |
| `ConfigSearch.layer candidates` | Add a more specific layer; the first existing candidate is read |
| `ConfigSearch.explicitArg id` / `noExplicit` | Another arg id for the explicit file, or none |
| `ConfigSearch.load explicitPath search` | .NET only. The merged `Config` and the `ConfigError`s |

The default layers, least specific first (each tried as `.yaml`, `.yml`, `.json`; the first that exists is read):

| Layer | Path |
|---|---|
| System | `/etc/<app>/config.*`; `%PROGRAMDATA%\<app>\config.*` on Windows |
| User | `<config dir>/<app>/config.*` (see below) |
| Project | `.<app>.*` in the current directory (not searched upwards) |
| Explicit | The file named by `--config`, or by its env var; it must exist |

The explicit path is found with a lenient parse of the command line and the environment before the real parse, so
`MYAPP_CONFIG` works like `--config`. A discovered file that is missing is skipped; one that cannot be read or
parsed is an error (exit 2) unless help or version was asked for.

## Environment prefix

`App.envPrefix "MYAPP"` (a setting of the app; it names the variables of every command):

| Arg | Variable |
|---|---|
| `--port` | `MYAPP_PORT` |
| `--dry-run` | `MYAPP_DRY_RUN` |
| `remote add --url` | `MYAPP_REMOTE_ADD_URL` |
| A global declared on the root, used in `remote add` | `MYAPP_VERBOSE` (named from the command that declares it) |
| With `Arg.env "X"` | `X` (explicit wins) |
| With `Arg.noEnv`, a positional, `-h` / `-V` | None |

The name is the prefix, the subcommand path and the long name (or id), upper case, with `-` and `.` as `_`. Help, man
pages and the spec show it as `[env: MYAPP_PORT]`, and `Arg.hideEnv` hides it. `App.check` reports two args with
the same variable and an arg that would read `MYAPP_COMPLETE` (the completion protocol variable).

## Showing config keys in help

`Command.showConfigKeys` adds `[config: server.port]` after `[env: ..]`; `Arg.hideConfigKey` hides it for one
arg. `HelpArg.Config` holds it, man pages and Markdown print `Config: ..`, and the JSON spec has a `config` field
(only when set). Without `showConfigKeys` nothing changes.

## Directories

`Dirs` finds the standard directories of an app. Each is `<base>/<app>`; nothing is created.

| Function | Linux and macOS | Windows |
|---|---|---|
| `configDirWith env os app` | `$XDG_CONFIG_HOME/app`, else `~/.config/app` | `%APPDATA%\app`, else `%USERPROFILE%\AppData\Roaming\app` |
| `dataDirWith env os app` | `$XDG_DATA_HOME/app`, else `~/.local/share/app` | `%LOCALAPPDATA%\app` |
| `cacheDirWith env os app` | `$XDG_CACHE_HOME/app`, else `~/.cache/app` | `%LOCALAPPDATA%\app\cache` |
| `systemConfigDirWith env os app` | `/etc/app` | `%PROGRAMDATA%\app` |

The `...With` functions are pure: `env` is a lookup and `os` is `Os.Linux`, `Os.MacOs` or `Os.Windows`. They return
`None` when there is no home directory. A relative XDG value is ignored, as the XDG specification says.
`Dirs.configDir`, `dataDir`, `cacheDir`, `systemConfigDir` and `currentOs` use the real environment (.NET only).

## Native AOT and Fable

No reflection and no `sprintf`. `Flexi.Yaml` needs `<NoWarn>$(NoWarn);IL2104;IL3053</NoWarn>` in a Native AOT app
that loads YAML (the same line `Output` needs). Under Fable, `ConfigFiles.parse*`, `Config`, `tryParseIn`
and `App.envPrefix` work; `loadFile`, `ConfigSearch.defaultFor` / `load`, `parseWithConfigFiles` and the `Dirs`
readers are .NET only, so read the text yourself and pass it to `parseYaml` or `parseJson`.
