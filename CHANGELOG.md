# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Initial release of Flap, a clap-style fluent CLI parser for F#: `Arg` and `Command` builders, `Matches` with typed getters, help/version output, did-you-mean suggestions and shell completions (Bash, Zsh, Fish, PowerShell, Nushell).
- Native AOT (reflection-free) and Fable compatibility, with samples.
- The `Flap` and `Flap.Console` packages ship their F# sources and project file under `fable/`, so Fable consumers can compile them from the NuGet packages.
- Releases create a GitHub Release from the tag, with the changelog notes and both `.nupkg` files attached. `Flap` and `Flap.Console` now share one version and set of release notes, kept in the root `Directory.Build.props`.
- `Matches.getWith`, `getInt`, `getBool` and `getFloat`: required typed getters returning `Result<'T, string>`.
- `Arg.allowHyphenValues`: options and positionals may take values starting with `-`.
- `Arg.trailingVarArg`: the last multi-value positional takes every remaining token verbatim (for exec-style wrappers like `tool run cmd --flag`). `Command.check` rejects it on any other arg.
- Help customization: `Command.longAbout`, `Command.beforeHelp`, `Command.afterHelp` and `Arg.helpHeading`.
- Value-aware shell completions: possible values complete for options and positionals, and the new `Arg.valueHint` (`ValueHint`: `AnyPath`, `FilePath`, `DirPath`, `Other`) completes file system paths.
- Dynamic completion building blocks: `Arg.completer` / `Arg.completerValues` attach a runtime completer to an arg, and the pure `Complete.candidates`, `Complete.envVarName` and `Complete.render` compute and format candidates (the per-app `<NAME>_COMPLETE` protocol). `Command.parse`/`parseWith` answer a completion request when `<NAME>_COMPLETE=<shell>` is set, printing candidates and exiting 0; apps that call `Command.tryParse` directly use the pure `Complete.respond`. Generated scripts for every shell (Bash, Zsh, Fish, PowerShell, Nushell) call back into the program only for args that have a completer; apps without one get unchanged static scripts. The `Shell` type now lives in `Types.fs` (same namespace, no API change).
- `Command.subcommandNegatesRequired`: when a subcommand is given, the parent's required args and required groups are not enforced (like clap's `subcommand_negates_reqs`), so `tool <input>` can coexist with `tool completions <shell>`.
- `Command.helpHeading`: list a subcommand under a custom heading in its parent's help instead of `Commands:` (mirrors `Arg.helpHeading`; help output only, parsing and completion are unchanged).
- Coloured help and errors: headings are bold and underlined, flag/command names green, `<PLACEHOLDERS>` cyan, `error:` bold red, `tip:` green. Automatic on a terminal; off for pipes, `NO_COLOR` and `TERM=dumb`. `Command.colour` (`ColourChoice.Auto`/`Always`/`Never`) overrides it. New `Command.tryParseWithTty`/`parseWithTty` take stdout/stderr TTY flags for `Auto` (`parse` detects them); `ParseError.renderWith` and `Help.usageWith`/`Help.renderWith` take a colour flag. Colour-off output is unchanged. `Flap` now depends on `Flap.Console`, and the release workflow packs both.
- `Flap.Console`, a new package (no dependency on `Flap`) for ANSI colour styling: pure `Color`, `Style` and `Paint` for building and rendering styled text, `Capability.supportsColour` (honours TTY, `NO_COLOR` and `TERM=dumb`) and a .NET-only `Terminal.supportsColour`. `Style.renderIf false` returns plain text so piped output stays clean.
- `Flap.Console` tables: pure `Table.render` with column alignment (`Left`/`Right`/`Centre`), a header row, `Ascii`/`Unicode`/`NoBorder` borders and widths that fit the given width (the widest columns shrink first; overflowing cells are truncated with `…`). Widths are display widths and ignore ANSI escapes, so styled cells align. New `Width` helpers: `display`, `stripAnsi`, `truncate`, `pad`.
- `Flap.Console` progress bars: pure `Progress.render` from a clamped 0.0 to 1.0 value and a width, with an optional label and percentage, `blocks` and `ascii` styles and graceful shrinking on narrow widths.
- `Flap.Console` spinners and a terminal driver: pure `Spinner` frame sequences (`dots`, `line`, `arrow`, `ascii`) and `Spinner.tick`; a `Terminal` record (`Write`, `Width`, `IsTty`, `SupportsColour`) with `Terminal.system ()`; and the .NET-only `Driver` (`run`, `runTask`, `start`/`succeed`/`fail`, `progress`) that redraws a line on a terminal and prints plain static lines when piped, redirected or `TERM=dumb`. New `Capability.supportsAnimation`. The `Terminal` module now shares its name with the new record (source compatible; its compiled name gains a `Module` suffix).
- Nushell completions (`Completions.generate Nushell`), generated as `extern` definitions with `@` completers.
- `mise.toml` pinning nushell, powershell and fish for smoke-testing the generated completion scripts.
- Release automation: `./publish.sh` bumps the version, updates the changelog and tags; the tag-triggered `publish-nuget.yml` workflow publishes the `Flap` package to NuGet through Trusted Publishing. The package now carries its metadata and README.

### Changed

- **Breaking:** `Matches.tryInt`, `tryBool` and `tryFloat` now return `Result<'T option, string>` instead of silently turning an invalid value into `None`. Match on the `Result`, or use the new `getInt`/`getBool`/`getFloat`.
- Completions now include global args inherited by subcommands, and PowerShell completion handles subcommand aliases.

### Fixed

- The missing-subcommand error no longer wraps its message in stray quotes.
- Environment variable values for flag args (`SetTrue`/`SetFalse`) are parsed as booleans, so `MYAPP_DEBUG=1` now reads as true.
- An invalid environment variable value is now reported as an `InvalidValue` error naming the variable, instead of being silently dropped.
- `Arg.numArgs` minimum is now enforced for positional arguments (`TooFewValues`).
- Fish completions no longer leak the continuation lines of multi-line help text as bogus candidates; help is collapsed to a single line.
