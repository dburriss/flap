# Flap changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- `Arg.parser`: check each value with a typed parser (e.g. `Value.int`) while parsing. A value that does not convert (from the command line, an environment variable or a default) is an `InvalidValue` usage error with exit code 2, instead of an error only when the value is read. It runs before `Arg.validate`, and `Command.check` reports a default it rejects.
- `Arg.checkValue`: checks one value against an arg's possible values, parser and validator.
- Help wrapped to the terminal width. `Command.parse` wraps help to the terminal (at most 100 columns) when stdout is a terminal; `Command.helpWidth n` sets a fixed width for every parse function (only the root command's setting is used). About and before/after text wrap as paragraphs, option and command descriptions wrap under their column (or below the name when the column would be under 20 columns), and a long usage line continues aligned after `Usage: `. Without a width, output is unchanged.
- Typed argument handles: `Arg.typed` returns an `ArgKey<'T>`, added with `Command.argKey` and read with `Matches.get`, `Matches.tryGet` and `Matches.getAll` as `'T` values, without string ids.

- `Arg.negatable`: a `flag` with a long name also accepts `--no-<long>` (and `--no-<alias>`), which sets it to false. `--color --no-color` and the reverse are not errors (the last one wins) and either beats the arg's environment variable. A negated flag counts as not given for `requires`, `conflictsWith`, `requiredUnless` and groups, but still satisfies `required`. Help shows `--[no-]color`; every shell completion and did-you-mean suggestions include `--no-color`. `Command.check` rejects it on anything but a flag with a long name, and a clash with an existing `--no-` arg.
- `Arg.overridesWith id`: when the arg is given, the arg or group `id` is removed as if it was not given, so the later one wins instead of conflicting (in either order). An overridden arg falls back to its default and ignores its environment variable. With its own id it keeps only the last occurrence of an `append` option. A repeated plain option already kept the last value, so there is no separate override-self setting. `Command.check` reports unknown ids and its use on positionals.
- `Arg.defaultMissingValue v`: an option given without a value (`--color`) takes `v`; `--color=never` takes its value and an absent option takes the default. It checks `v` against `possibleValues`, `parser` and `validate` like a default, both in `Command.check` and when parsing (`InvalidValue`, "default missing value"). Without `requireEquals`, a following non-flag word is still taken as the value. Help shows `--color [<COLOR>]` and `[default missing: v]`.
- `Arg.requireEquals`: the option takes its value only as `--opt=value` or `-o=value`. A separate or attached value (`--opt value`, `-ovalue`) is the new `RequiresEquals` usage error (exit 2) with a `tip: use '--opt=value'`. A bare `--opt` uses `defaultMissingValue` and does not take the next word, which also changes how completions treat it. Help shows `--opt=<VALUE>` / `--opt[=<VALUE>]`.
- `Arg.longHelp`: longer help for an arg, shown by `--help` only. `-h` and shell completions show `Arg.help`, or the first paragraph of the long help when there is no `help`; `--help` shows `help` when there is no long help. When any arg has long help, `--help` lays its Arguments and Options out clap-style: the name, the description on the lines below (wrapped to `helpWidth`) with a blank line between paragraphs and between args, and notes such as `[default: x]` as their own paragraph. Output without any long help is unchanged. New `Help.shortText` and `Help.longText`. `Command.check` rejects long help on a hidden arg, which would never be shown.
- `Arg.hideShortHelp` and `Arg.hideLongHelp`: leave an arg out of `-h` only or `--help` only (both together equal `Arg.hidden`). The arg still parses and is still offered by completions, which drop only args hidden from both. Works for positionals and inherited globals; the usage line does not depend on the help mode. New `Arg.hiddenIn long arg` and `Arg.hiddenEverywhere arg`.
- `Command.example commandLine description`: adds an `Examples:` section to `--help` (not `-h`), printed after the options and before the after-help text. Each entry is a `# description` comment line (wrapped to `helpWidth`) above the command line, which is never wrapped so it stays copy-pasteable. Examples belong to the command that declares them, so `app help build` shows the ones on `build`.

### Changed

- **Breaking (output):** the usage line now spells out required options, like `Usage: app --name <NAME> [OPTIONS] <INPUT>`, instead of folding them into `[OPTIONS]`. This changes the `Usage:` line of help and of every usage error (including `MissingRequired`) for commands with required options. Required options are written with their long name (or short when there is none), their value placeholder (`--name <NAME>`, `--name=<NAME>` with `requireEquals`, `--name <NAME>...` when repeatable), and a required group of options as `<--a|--b>` (`...` when `multiple`). Required global args appear in the usage of every subcommand that inherits them. `[OPTIONS]` is kept for the remaining options and dropped when there are none. An arg that is `requiredUnless` another is not spelled out. New `Help.usageWithGlobals` takes the inherited global args; `Help.usage` and `usageWith` are unchanged.
- **Breaking:** new `ParseError.RequiresEquals` case (exhaustive matches on `ParseError` need a new branch), and `Arg` has four new fields (`Negatable`, `OverridesWith`, `DefaultMissing`, `RequireEquals`), so code that builds an `Arg` record literal instead of `Arg.create` must set them. `Arg` also gains `LongHelp`, `HideShortHelp` and `HideLongHelp`, and `Command` gains `Examples`, with the same consequence for record literals.
- `Command.check` (and so every parse) now also rejects: duplicate subcommand names or aliases; an arg that is both `required` and has a default (the default always satisfied it); a user arg named `-h`/`--help` or `-V`/`--version` while the built-in flag is on (use `Command.disableHelpFlag` / `disableVersionFlag` to replace it); a positional after one that takes unbounded values (it could never be filled); and a subcommand arg reusing the short or long name of a different inherited global arg. A subcommand may still redefine a global arg with the same id. Definitions like these used to parse with the later arg silently unreachable; they now fail with `DefinitionError`.

### Fixed

- A default value on an arg with `Arg.delimiter` is now split into separate values, like command-line and environment values. It was stored as one unsplit string.
- Option aliases (`Arg.alias`) now appear in help output after the long name, e.g. `-c, --colour, --color <WHEN>`.
- `app help remote add` now shows the help of the nested subcommand `remote add`; `help` previously resolved only the first level. An unknown name at any level reports `UnknownSubcommand` against that level's usage.
- `Arg.defaultValue` is now checked against `Arg.possibleValues` and `Arg.validate`. `Command.check` reports an invalid default, and parsing fails with an `InvalidValue` error naming it a default value instead of silently accepting it.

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
