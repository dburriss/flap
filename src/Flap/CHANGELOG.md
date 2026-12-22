# Flap changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.3.2] - 2026-12-22

### Added

- Plugins: `Plugins.install` installs a plugin from code, as `plugin install <source>` does (`InstallOptions` holds `Pin`, `Name` and `Force`; `Plugins.installDefaults`), and `Plugins.ensure` installs it only when it is not installed yet, for a plugin an app needs on first run. Neither prints. `plugin install` is built on `install`.

## [0.3.1] - 2026-12-22

### Added

- Plugins: `Plugins.upgrade` and `Plugins.upgradeAll` upgrade managed plugins from code, as `plugin upgrade <name>` and `plugin upgrade --all` do, without printing. Each returns the new `IndexEntry` or a `HandlerError`.

## [0.3.0] - 2026-12-21

### Changed

- Plugins: `plugin remove` is now `plugin uninstall`, to pair with `plugin install`. `remove` still works as an alias.
- Plugins: `Installer.withRemove` is now `Installer.withUninstall`.

### Deprecated

- `Installer.withRemove`: use `Installer.withUninstall`. It will be removed before 1.0.

- `Arg.global'` is compiled as `Global`, so other .NET languages can call it. F# code is unaffected.

## [0.2.1] - 2026-12-13

### Fixed

- Plugins: a SIGTERM that reached the host while it was still starting a plugin ended the host instead of being forwarded. The handler is now registered before the plugin starts, and a SIGTERM in that gap is sent to the plugin as soon as it exists.

## [0.2.0] - 2026-12-13

### Added

- Plugins: a plugin that works under any Flap host. `App.pluginAnyHost` (`PluginOptions.anyHost`) names no host: its describe output says `"host": "*"` and a host accepts it. It takes the contract from the `--flap-contract key=value` words the host puts before its arguments (keys `api`, `host`, `name`, `host-bin`, `theme`), read before parsing like `--theme`, so they are not in help, docs, spec or completions. Inherited `FLAP_PLUGIN_*` variables are ignored, and `App.check` rejects `anyHost` together with `forHost`.
- Plugins: every `App.plugin` program's describe output now carries `"contractFlag": true` (`flapPlugin` stays `1`): it reads the contract from the command line as well as the environment. A host passes `--flap-contract` words, and no `FLAP_PLUGIN_*` variables, to a plugin whose index or describe cache entry says so, so those variables no longer reach the plugin's own children. A plugin without it, a script plugin and a plugin the host has not described yet get the variables as before; colour variables (`NO_COLOR`, `CLICOLOR_FORCE`) and `passEnv` rules stay in the environment.
- Plugins: `PluginHost.peel`, `PluginHost.contractArgs` and `PluginHost.tryReadAny` for plugins that read the flag themselves, `Context.pluginHost` to read the contract inside a handler, and `PluginInfo.ContractFlag`.

- Plugins: the host forwards SIGTERM to the plugin it is running (`PluginEnv.system`'s `Exec` and `ExecTask`), so `kill <host pid>` stops the plugin, which can restore the terminal, instead of orphaning it. The host keeps waiting and returns the plugin's exit code (`143` when SIGTERM ended it). Unix on .NET 6 or later only: not on Windows or netstandard2.1. SIGINT and SIGHUP are not forwarded (the terminal and the kernel already signal the whole process group), and there is no timeout: a plugin that ignores SIGTERM keeps the host waiting.
- Plugins: `PluginHostOptions.hideManagementCommand` keeps the `plugin` subcommand working but leaves it out of help and completions, and `PluginHostOptions.asCommands` lists plugins with the ordinary commands (`Commands:`) instead of under the plugins heading. Both are off by default. `noManagementCommand` still leaves the subcommand out entirely. `PluginHostOptions` has two new fields, `HideManageCommand` and `PluginsAsCommands`; build it with `create` as before.

### Changed

- `PluginOptions` has a new field `AnyHost`, `PluginInfo` a new field `ContractFlag` and `Context` a new field `PluginHost`; build the first with `PluginOptions.*`, and code that builds a `Context` by hand needs the new field.
- A plugin's describe output has the new `contractFlag` field, so a pinned copy of it changes by that line.

### Fixed

- Docs and `--flap-describe`: a command with `Command.defaultSubcommand` no longer fails with `KeyNotFoundException`. The generated docs (and the describe output built from them) list only the command's own and inherited args; the default subcommand's options are on its own page.

## [0.1.1] - 2026-12-10

### Changed

- The package now depends on `FSharp.Core` 8.0.403 instead of the 11.0.101 the SDK put in the nuspec, so a project on an older `FSharp.Core` no longer fails restore with NU1605. The library sets `FSharpCoreImplicitPackageVersion`.

## [0.1.0] - 2026-12-10

### Added

- Handlers: `Context.Look` is a `Flap.Console.Look` for the run (stdout's colour level, `Theme`, and the glyph set the terminal can show), so the components of a full-screen UI draw as help and errors do. Code that builds a `Context` by hand needs the new field.
- App: `App.themeFlag id` names an option the end user can choose the theme with (`--theme winter`). It is read from the command line before parsing, so help and errors use it too, and it wins over `App.themeFromEnv` and `App.theme`; `Look.ThemeFlag` holds it and `App.check` rejects an id that is not an option of the root command.
- Handlers: `Context.Theme` is the run's theme as stdout can show it (the app's theme, `--theme` and `App.themeFromEnv` included, downgraded to stdout's colour level), so a handler that draws on stdout matches help and errors. Code that builds a `Context` by hand needs the new field.
- Plugins: an `Installer` says what plugin name a source stands for (`Plan`, with `InstallPlan`), reports a version and state (`Fetched.Version`, `State`), and can undo what it did outside the plugin's folder (`Remove`, with `InstalledPlugin`). Build installers with `Installer.create`, `withPin`, `withPlan` and `withRemove`, and results with `Fetched.create`, `withVersion` and `withState`.
- Plugins: `plugin install --name NAME` overrides the planned plugin name (also the way out of a name collision).
- Plugins: `index.json` records the `Installer.Id` and the installer's `State` (still `indexVersion` 1; older files are read as before), and a managed plugin may be an index entry whose `Path` is anywhere, found by `scan` as well as `<name>/<prefix><name>`.
- Plugins: `App.check` reports an installer with an empty id and installers that share an id.
- Plugins: `PluginHostOptions.passEnv` and `passEnvTo` set variables for every plugin, or one by name, when it is launched; the rule gets the environment lookup.
- Args: `Arg.typed` returns an `ArgKey<'T>` (added with `Command.argKey`, read with `Matches.get`, `tryGet`, `getAll`) so values are read without string ids.
- Args: `Arg.parser` / `parserWith` / `typedWith` check each value with a typed parser, and `Arg.checkValue` checks one value against possible values, parser and validator.
- Args: typed and computed defaults with `Arg.defaultTyped` and `Arg.defaultWith`, and conditional defaults with `Arg.defaultValueIf`, `defaultValueIfPresent` and `defaultValueIfs`.
- Args: `Arg.negatable` (`--no-<long>`), `overridesWith`, `defaultMissingValue`, `requireEquals`, `exclusive` and the value-conditional requirements `requiredIfEq`, `requiredIfEqAny`, `requiredIfEqAll` and `requiredUnlessAll`.
- Args: `Arg.shortAlias`, `visibleShortAlias`, visible and hidden aliases, and `Arg.displayOrder` plus `Command.displayOrder` / `sortHelp` to control help order.
- Args: `Arg.longHelp`, `hideShortHelp`, `hideLongHelp`, `hidePossibleValues`, `hideDefaultValue` and `hideEnv` for finer control of what help shows.
- Args: deprecation warnings with `Arg.deprecated` / `deprecatedWith` / `deprecatedAlias`, plus the same for `PossibleValue` and `Command`.
- Possible values: `PossibleValue` and `Arg.possibleValue` add a description, aliases and hidden values; `Arg.ignoreCase` matches in any case; invalid values get a did-you-mean tip, and descriptions appear in help and completions.
- Values: `Value.map`, `andThen`, `filter` and `mapError` to build your own parsers, `Value.describe` and `ValueParser<'T>` for a parser with a value name and completion hint.
- Values: more hand-written, culture-invariant parsers: `uint`, `uint64`, `decimal`, `range`, `ipv4`, plus `file`, `dir` and `fileOrStdin` (`-` means stdin) that do no I/O in the parser.
- Commands: `Command.validate` for cross-argument checks, and `Command.error` / `errorAt` / `errorWith` / `errorAtWith` with `ParseError.Custom` and `ParseError.withTip` to raise your own errors.
- Commands: `Command.defaultSubcommand`, `inferSubcommands`, `inferLongArgs`, `stopAtFirstPositional`, `disableHelpSubcommand`, `argsConflictWithSubcommands` and `subcommandPrecedenceOverArg`.
- Commands: `Command.multicall` and `forProgram` pick the subcommand from the program name (busybox style).
- Commands: `Command.passthrough` forwards the words after a subcommand untouched to `Matches.externalArgs`.
- Commands: `Command.responseFiles` expands `@file` words into arguments.
- Commands: `Command.propagateVersion`, `longVersion` and the opt-in `windowsHelp` (`-?`, `/?`).
- Parsing: `Command.tryParseAll` returns every parse error and `tryParsePartial` returns the partial `Matches` with the errors, for editors and linters.
- Parsing: `Matches.occurrences`, `indicesOf` and `occurrenceList` expose how often and where each value was typed.
- Parsing: advice for unknown short flags (`-x` gets a `-- -x` tip, `-verbose` suggests `--verbose`).
- Parsing input: one `ParseInput` record (`defaults`, `withEnv`, `withConfig`, `withResponseFiles`, `withConfigProblems`) drives `Command.tryParseIn`, `tryParseAllIn`, `tryParsePartialIn`, `tryRunIn`, `parseIn`, `runIn`, `runTaskIn` and `runAsyncIn`.
- Handlers: `Command.handler` / `handlerResult` with `Command.run`, async variants (`handlerTask`, `handlerAsync`, `runTask`, `runAsync`) with Ctrl+C cancellation, and `Command.middleware` for lifecycle hooks.
- Config: `Config` values under flags and env, `ConfigFiles.parseJson` / `parseYaml` / `loadFile` for JSON and YAML files, `Command.showConfigKeys` and `Arg.hideConfigKey`.
- Environment: `Command.envPrefix` derives an environment variable per option, and `Dirs` gives the standard config, data and cache directories per OS.
- Output: `Output` renders rows as table, JSON, YAML, CSV, TSV or Markdown, with `Output.parser` for an `--output` option and `Output.renderFor` for glyph sets.
- Messages: `Messages` and `Command.messages` make the text Flap writes replaceable, with `Messages.dutch`, `german`, `tryFind` and `fromLocale` for locale selection.
- Help: the help model `Help.page` returns a `HelpPage` as data, `Command.helpRenderer` draws help yourself, `Command.example` adds an `Examples:` section, and help wraps to the terminal width (`Command.helpWidth`).
- Themes: `Command.theme` takes a `Flap.Console.Theme`, `Command.themeFromEnv` lets users pick one, and `Help.renderThemed` and friends draw in a theme.
- Colour: auto colour honours `FORCE_COLOR`, `CLICOLOR_FORCE` and `CLICOLOR=0`.
- Completions: `Command.withCompletionCommand` adds a `completion <shell>` subcommand, `Completions.install`, Elvish support, `ValueHint.FileWithExt`, completion directives (`Arg.directive`, `noSpace`, `noFileFallback`, `keepOrder`) and context-aware completers (`Arg.completerWith`).
- Docs: `Docs.spec` (JSON spec), `Docs.markdown` / `markdownFiles` and `Docs.manPages` / `man` generate machine-readable, Markdown and man page reference from the command tree.
- Plugins: `Command.plugin` / `pluginWith` make a program a plugin of a host, `PluginHost.tryRead` reads the host contract, and `Plugin.ofSpec` reads a spec back into a `Command`.
- Plugins: the host side with `Plugins.enable`, `describe`, `attach`, and `run` / `runTask` / `runAsync` (and `...With` variants), driven by a `PluginEnv`; Windows `.cmd` / `.bat` plugins and dynamic completions inside plugins are supported.
- Plugins: a `plugin` management subcommand (list, install, remove and more) with `Installer`s for where plugins come from, configured through `PluginHostOptions`.
- Errors: `Command.renderErrorWith` draws an error as `Command.parse` does.

### Changed

- **Breaking:** `Installer` gained fields (`Id`, `Plan`, `Remove`), and `FetchRequest` (`State`), `Fetched` (`Version`, `State`) and `IndexEntry` (`Installer`, `State`) too, so a hand-built record no longer compiles. Migrate a custom installer to `Installer.create id name recognises fetch` (plus `Installer.withPin` when `SupportsPin` was true), and return `Fetched.create path source` from `Fetch`. `Installer.localFile` is built the same way, with the id `local-file`; its behaviour is unchanged.
- **Breaking:** `upgrade` and `remove` find an installer by the `Id` recorded in the index, not by running `Recognises` on the source again; an index entry without one (written by an older Flap) still uses `Recognises`.
- Plugins: the plugin name comes from the installer's `Plan` (by default the last path segment, as before) instead of being derived by the host; the "cannot make a plugin name" error now suggests `--name`.
- Plugins: `plugin remove` runs the installer's `Remove` hook first and deletes nothing when it fails. The version in the index is the one the plugin describes, else the one the installer reported.
- **Breaking:** a program is now an `App` (a command tree with `AppOptions` and `Look`, lifted with `App.ofCommand`), and root-only settings such as colour and theme moved from `Command` to `App`, so a subcommand cannot carry them.
- **Breaking:** the parser returns data. `ParseError` no longer carries pre-rendered usage or width, and is drawn with `ParseError.renderUsing` and a `HelpContext`; the `ParseError` module now comes after `Help`.
- **Breaking:** the combinatorial parse and run functions are replaced by `...In` functions taking a `ParseInput`, and `Command.parseIn` returns a `Result` instead of calling `exit`; `tryParseWithTty`, `tryParseWithConfig` and similar are removed.
- **Breaking:** the words of an external subcommand or passthrough move from `Matches.Values` to a new `Matches.External` field; `ParseError.DisplayCompletion` is replaced by `DisplayOutput`.
- **Breaking:** new fields and cases need updating in hand-built records and exhaustive matches: `Arg`, `Command`, `Matches`, `Colours`, `Messages` (with plugin text under `Messages.Plugin`) and `PluginEnv`, and the cases `Shell.Elvish`, `ValueHint.FileWithExt`, `ParseError.ExclusiveConflict`, `MissingRequiredIf`, `Custom` and `RequiresEquals`; `Arg.Completer` now takes a `CompletionContext`.
- **Breaking:** `Arg.PossibleValues` is now `PossibleValue list` (use `Arg.possibleValues`), and `ParseError.InvalidValue` has a new `suggestion` field.
- **Breaking (output):** the usage line spells out required options (`Usage: app --name <NAME> [OPTIONS] <INPUT>`).
- `Command.check` now also rejects duplicate subcommand names, empty arg ids, a required arg with a default, and invalid references in conditional rules.
- `@file` response files are expanded by the pure functions when the input has a reader.

### Fixed

- Native AOT: an app that publishes with `PublishAot` and `TreatWarningsAsErrors` no longer fails with `IL2104` and `IL3053` from `FSharp.Core` when it reaches `Output` or the plugin describe path. The cause was `Flexi.Json` and `Flexi.Yaml`: they were not built `--reflectionfree`, so the F# compiler gave their unions and records a `__DebugDisplay` that made FSharp.Core's reflection-based formatter reachable. Updated to `Flexi.Json` 0.3.0 and `Flexi.Yaml` 0.3.1, which are. The `<NoWarn>$(NoWarn);IL2104;IL3053</NoWarn>` workaround is no longer needed and can be removed.
- `plugin list` shows the version recorded in `index.json` for a managed plugin that does not describe itself (the describe version still wins), instead of an empty cell.
- A global arg given before a subcommand (`app --output json values`) is now that subcommand's value, not its default.
- Help, usage and error text wraps on grapheme clusters, so emoji sequences and combining marks are never split.
- A default on an arg with `Arg.delimiter` is split into separate values.
- Option aliases appear in help after the long name, and `app help remote add` shows nested subcommand help.
- `Arg.defaultValue` is checked against possible values and the validator.
- `Value.int` and `Value.int64` parse with the invariant culture.

## [0.0.2] - 2026-11-30

### Added

- Initial release of Flap, a clap-style fluent CLI parser for F#: `Arg` and `Command` builders, `Matches` with typed getters, help/version output, did-you-mean suggestions and shell completions (Bash, Zsh, Fish, PowerShell, Nushell).
- Fable consumers can compile the package: its F# sources and project file ship under `fable/` in the NuGet package.
- Native AOT (reflection-free) and Fable compatibility, with samples.
- `Matches.getWith`, `getInt`, `getBool` and `getFloat`: required typed getters returning `Result<'T, string>`.
- `Arg.allowHyphenValues`: options and positionals may take values starting with `-`.
- `Arg.trailingVarArg`: the last multi-value positional takes every remaining token verbatim (for exec-style wrappers like `tool run cmd --flag`). `Command.check` rejects it on any other arg.
- Help customization: `Command.longAbout`, `Command.beforeHelp`, `Command.afterHelp` and `Arg.helpHeading`.
- Value-aware shell completions: possible values complete for options and positionals, and the new `Arg.valueHint` (`ValueHint`: `AnyPath`, `FilePath`, `DirPath`, `Other`) completes file system paths.
- Dynamic completion building blocks: `Arg.completer` / `Arg.completerValues` attach a runtime completer to an arg, and the pure `Complete.candidates`, `Complete.envVarName` and `Complete.render` compute and format candidates (the per-app `<NAME>_COMPLETE` protocol). `Command.parse`/`parseWith` answer a completion request when `<NAME>_COMPLETE=<shell>` is set, printing candidates and exiting 0; apps that call `Command.tryParse` directly use the pure `Complete.respond`. Generated scripts for every shell (Bash, Zsh, Fish, PowerShell, Nushell) call back into the program only for args that have a completer; apps without one get unchanged static scripts. The `Shell` type now lives in `Types.fs` (same namespace, no API change).
- `Command.subcommandNegatesRequired`: when a subcommand is given, the parent's required args and required groups are not enforced (like clap's `subcommand_negates_reqs`), so `tool <input>` can coexist with `tool completions <shell>`.
- `Command.helpHeading`: list a subcommand under a custom heading in its parent's help instead of `Commands:` (mirrors `Arg.helpHeading`; help output only, parsing and completion are unchanged).
- Coloured help and errors: headings are bold and underlined, flag/command names green, `<PLACEHOLDERS>` cyan, `error:` bold red, `tip:` green. Automatic on a terminal; off for pipes, `NO_COLOR` and `TERM=dumb`. `Command.colour` (`ColourChoice.Auto`/`Always`/`Never`) overrides it. New `Command.tryParseWithTty`/`parseWithTty` take stdout/stderr TTY flags for `Auto` (`parse` detects them); `ParseError.renderWith` and `Help.usageWith`/`Help.renderWith` take a colour flag. Colour-off output is unchanged. `Flap` now depends on `Flap.Console`, so release `Flap.Console` first when `Flap` needs a newer version than the one on NuGet.
- Nushell completions (`Completions.generate Nushell`), generated as `extern` definitions with `@` completers.
- `mise.toml` pinning nushell, powershell and fish for smoke-testing the generated completion scripts.
- Release automation: `./publish.sh` bumps the version, updates the changelog and tags; the tag-triggered `publish-nuget.yml` workflow publishes the `Flap` package to NuGet through Trusted Publishing. The package now carries its metadata and README.
- CI builds, tests and packs on every push and PR and checks the Fable and Native AOT samples. Each package is released independently (`./publish.sh flap|console`, tags `flap-vX.Y.Z` / `flap-console-vX.Y.Z`), and a release creates a GitHub Release with the package's changelog notes and `.nupkg`.

### Changed

- **Breaking:** `Matches.tryInt`, `tryBool` and `tryFloat` now return `Result<'T option, string>` instead of silently turning an invalid value into `None`. Match on the `Result`, or use the new `getInt`/`getBool`/`getFloat`.
- Completions now include global args inherited by subcommands, and PowerShell completion handles subcommand aliases.

### Fixed

- The missing-subcommand error no longer wraps its message in stray quotes.
- Environment variable values for flag args (`SetTrue`/`SetFalse`) are parsed as booleans, so `MYAPP_DEBUG=1` now reads as true.
- An invalid environment variable value is now reported as an `InvalidValue` error naming the variable, instead of being silently dropped.
- `Arg.numArgs` minimum is now enforced for positional arguments (`TooFewValues`).
- Fish completions no longer leak the continuation lines of multi-line help text as bogus candidates; help is collapsed to a single line.
