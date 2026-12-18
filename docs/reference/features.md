# Features

Everything Flap, Flap.Console and Flap.Testing do, in one list, with a link to where each is explained. Features marked *opt-in* change nothing until you turn them on. What is not built yet is at the [end](#not-built-yet).

- [Flap: parsing](#flap-parsing)
- [Flap: values and validation](#flap-values-and-validation)
- [Flap: configuration](#flap-configuration)
- [Flap: commands and running](#flap-commands-and-running)
- [Flap: help, errors and text](#flap-help-errors-and-text)
- [Flap: completions and generated docs](#flap-completions-and-generated-docs)
- [Flap: plugins](#flap-plugins)
- [Flap.Console: colour and text](#flapconsole-colour-and-text)
- [Flap.Console: tables and layout](#flapconsole-tables-and-layout)
- [Flap.Console: progress and prompts](#flapconsole-progress-and-prompts)
- [Flap.Console: terminal](#flapconsole-terminal)
- [Flap.Testing](#flaptesting)
- [Flap.CSharp](#flapcsharp)
- [Platforms](#platforms)

## Flap: parsing

The parse is pure: `Command.tryParse` / `App.tryParse` take the words and return a `Result`, and console I/O happens only in `parse` and `run`. See the [API reference](api.md) and [Parsing options](parsing-options.md).

| Feature | API |
|---|---|
| Flags, counts (`-vvv`), options, positionals and multi-value args | `Arg.flag`, `count`, `takesValue`, `positional`, `append` |
| Short and long forms, clustered short flags (`-abc`), `--opt=value` and `-o value` | built in |
| Subcommands, nested to any depth, with global args | `Command.subcommand`, `Arg.global` |
| Aliases for args and subcommands: visible, hidden, long or short | `Arg.shortAlias`, `hiddenAlias`, `Command.hiddenAlias` |
| External subcommands (an unknown name and its words handed to the app) | `Command.allowExternalSubcommands`, `Matches.externalArgs` |
| A described subcommand whose words are forwarded untouched | `Command.passthrough` |
| Negatable flags (`--no-color`, shown as `--[no-]color`) | `Arg.negatable` |
| Last one wins between args | `Arg.overridesWith` |
| An option value that may be left out (`--color` means `always`) | `Arg.defaultMissingValue` |
| `--opt=value` only | `Arg.requireEquals` |
| Long options and subcommands by unambiguous prefix (`--verb`, `app ins`), *opt-in* | `Command.inferLongArgs`, `inferSubcommands` |
| Stop reading options at the first positional (wrapper tools), *opt-in* | `Command.stopAtFirstPositional` |
| `@file` response files, nested, *opt-in* | `App.responseFiles` |
| Busybox-style multicall: the program name picks the subcommand, *opt-in* | `App.multicall`, `App.forProgram` |
| Every error at once, or the matches plus the errors | `Command.tryParseAll`, `tryParsePartial` |
| Values grouped per appearance, with their argv index | `Matches.occurrences`, `indicesOf` |
| Turn off the `help` subcommand; args that conflict with subcommands; a subcommand name that ends an option's values | `Command.disableHelpSubcommand`, `argsConflictWithSubcommands`, `subcommandPrecedenceOverArg` |
| Advice for unknown short flags (`-verbose` suggests `--verbose`, `-- -x` to pass a value) | built in |
| One input record for everything a parse reads besides argv (env, config, a file reader) | `ParseInput`, `Command.tryParseIn` |
| A check of the definition: duplicate names, bad references, unreachable args and more | `Command.check`, `App.check` |

## Flap: values and validation

See [Value parsers](value-parsers.md), [Write your own value parser](../how-to/write-a-value-parser.md), [Possible values](../how-to/possible-values.md), [Argument relationships](../how-to/argument-relationships.md) and [Custom validation and errors](../how-to/custom-validation-and-errors.md).

| Feature | API |
|---|---|
| A parser bound to the arg, so a bad value is a usage error (exit 2) for command-line, env and default values | `Arg.parser` |
| Typed handles instead of string ids | `Arg.typed`, `Command.argKey`, `Matches.get` |
| Numbers and ranges, `Guid`, `Uri`, IPv4, durations (`1h30m`), ISO 8601 dates, byte sizes (`1.5GiB`) | `Value.int`, `uint`, `decimal`, `range`, `guid`, `uri`, `ipv4`, `duration`, `date`, `size`, ... |
| Files, directories, existing paths, and `-` for stdin | `Value.file`, `existingFile`, `fileOrStdin`, `Input.openRead` |
| Build your own parser from the built-in ones | `Value.map`, `andThen`, `filter`, `mapError` |
| Possible values with descriptions, aliases, hidden values and any case, with did-you-mean | `Arg.possibleValue`, `PossibleValue.help`, `Arg.ignoreCase` |
| Defaults, typed and computed defaults, all validated | `Arg.defaultValue`, `defaultTyped`, `defaultWith` |
| Required args, groups, conflicts and requirements | `Arg.required`, `Arg.group`, `conflictsWith`, `requires` |
| Requirements and defaults that depend on another arg's value | `Arg.requiredIfEq`, `requiresIf`, `defaultValueIf` |
| An arg that must be used on its own | `Arg.exclusive` |
| Per-value validators and validators across args | `Arg.validate`, `Command.validate` |
| Your own errors in the parser's style, with a tip | `Command.error`, `errorAt`, `ParseError.withTip` |
| Deprecated args, values, subcommands and aliases: accepted, with a warning on stderr | `Arg.deprecated`, `PossibleValue.deprecated`, `Command.deprecated` ([reference](deprecation.md)) |

## Flap: configuration

See [Read settings from a config file](../how-to/config-file.md) and the [Config reference](config.md).

| Feature | API |
|---|---|
| Environment variables per arg | `Arg.env`, `Arg.noEnv` |
| An environment variable for every option from a prefix (`MYAPP_PORT`) | `App.envPrefix` |
| Config as data, layered as command line > env > config > default | `ParseInput.withConfig`, `ValueSource.Config` |
| JSON and YAML config files, searched in the standard places, plus `--config FILE` | `Command.parseWithConfigFiles`, `ConfigSearch`, `Arg.configFile` |
| What to do with unknown config keys | `App.configUnknownKeys` |
| Config keys shown in help (`[config: server.port]`) | `Command.showConfigKeys` |
| Config, data and cache directories (XDG, `%APPDATA%`, macOS) | `Dirs.configDir`, `dataDir`, `cacheDir` |
| Foncig for the config layers instead | [Use Foncig](../how-to/foncig.md) |

## Flap: commands and running

Optional: an app that only parses never touches it. See [Handlers and dispatch](../how-to/handlers-and-dispatch.md), [Hooks and middleware](hooks.md) and [Compose without a DI container](../how-to/compose-without-di.md).

| Feature | API |
|---|---|
| Handlers on commands; `run` parses, runs the deepest handler and returns its exit code | `Command.handler`, `handlerResult`, `Command.run`, `App.run` |
| Async and `Task` handlers with a `CancellationToken` cancelled by Ctrl+C (exit 130) | `Command.handlerAsync`, `handlerTask`, `runAsync`, `runTask` |
| Middleware and before/after hooks that apply to every subcommand below | `Command.middleware`, `before`, `after` |
| A default subcommand (`app` runs `serve`) | `Command.defaultSubcommand` |
| Testable dispatch with every effect passed in | `Command.tryRun`, `runWith`, `RunIo` |
| Settings only the root has (theme, colour, messages, env prefix, ...) live on the app, so a subcommand cannot carry them | `App.ofCommand`, `AppOptions`, `Look` |
| `--version`, a long version, and versions on subcommands, *opt-in* | `Command.version`, `longVersion`, `propagateVersion` |
| Version from the project file, without reflection | [Version from the build](../how-to/version-from-the-build.md) |
| Structured output: one table as table, JSON, YAML, CSV, TSV or Markdown (`--output`) | `Output.parser`, `Output.render` ([how-to](../how-to/style-and-export-tables.md)) |

## Flap: help, errors and text

See [Customize help](../how-to/customize-help.md), [Draw help yourself](../how-to/custom-help-renderer.md), [Help model reference](help-model.md) and [Localise help and errors](../how-to/localise-messages.md).

| Feature | API |
|---|---|
| Generated `-h` / `--help`, wrapped to the terminal width (max 100) or a fixed one | built in, `App.helpWidth` |
| Required options spelled out in the usage line | built in |
| Short and long help per arg (`-h` compact, `--help` in full) | `Arg.help`, `Arg.longHelp` |
| Hide an arg from `-h`, `--help` or both; hide its default, env or values | `Arg.hideShortHelp`, `hideLongHelp`, `hidden`, `hideDefaultValue`, `hideEnv`, `hidePossibleValues` |
| An `Examples:` section, before and after text | `Command.example`, `beforeHelp`, `afterHelp` |
| Display order or alphabetical help | `Arg.displayOrder`, `Command.displayOrder`, `Command.sortHelp` |
| `help a b c` for nested subcommands | built in |
| `-?` and `/?` as help, *opt-in* | `Command.windowsHelp` |
| Help as data, drawn by your own renderer (Markdown, compact, house style) | `Help.page`, `App.helpRenderer` |
| Did-you-mean for subcommands, options and values | built in |
| Errors as data (`ParseError`), drawn with usage and a tip; exit code 2 | `ParseError.renderUsing`, `ParseError.exitCode` |
| Colour on a terminal, off for pipes, `NO_COLOR`, `CLICOLOR=0`, `TERM=dumb`; `FORCE_COLOR` honoured | built in, `App.colour` |
| Themes for help and errors, chosen in code or by the user from an env var | `App.theme`, `App.themeFromEnv` ([themes](../how-to/themes.md)) |
| Every text Flap writes is a `Messages` record: English, Dutch, German or your own | `App.messages`, `Messages.fromLocale` ([reference](messages.md)) |

## Flap: completions and generated docs

See [Shell completions](../how-to/shell-completions.md), [Dynamic completions](../how-to/dynamic-completions.md), the [Completions reference](completions.md), [Generate documentation](../how-to/generate-docs.md) and the [Documentation generation reference](docs.md).

| Feature | API |
|---|---|
| Completion scripts for Bash, Zsh, Fish, PowerShell, Nushell and Elvish | `Completions.generate` |
| A built-in `completion <shell>` subcommand with install instructions | `App.withCompletionCommand`, `Completions.install` |
| Value-aware: possible values with descriptions, file, directory and extension hints | `Arg.valueHint`, `ValueHint.FileWithExt` |
| Values computed at runtime, seeing the args typed so far | `Arg.completer`, `completerWith`, `CompletionContext` |
| Per-arg directives: no space, no file fallback, keep order | `Arg.directive`, `noSpace`, `noFileFallback`, `keepOrder` |
| Man pages, one per command or one for the tree | `Docs.manPages`, `Docs.man` |
| Markdown reference docs, one file or one per command, and a README section kept up to date | `Docs.markdown`, `markdownFiles`, `replaceBetween` |
| A versioned JSON spec of the whole command tree (for completion engines and AI agents) | `Docs.spec` |

## Flap: plugins

`app foo` runs a separate executable `app-foo`, the way `git foo` runs `git-foo`. See [Write a plugin](../how-to/write-a-plugin.md), [Let your app run plugins](../how-to/run-plugins.md), the [Plugins reference](plugins.md) and the [explanation](../explanation/plugins.md).

| Feature | API |
|---|---|
| Make a program a plugin of a host: a hidden `--flap-describe` prints its command tree | `App.plugin`, `PluginOptions` |
| Read the host's contract from the environment, to call back into the host | `PluginHost.tryRead` |
| Read a plugin's description back into a `Command` | `Plugin.ofSpec`, `Plugin.ofEnvelope` |
| Find plugins in a managed folder, named folders or the `PATH` (opt-in) | `Plugins.enable`, `PluginHostOptions`, `Plugins.scan` |
| Plugins listed in help, docs and completions like built-in commands, with a describe cache | `Plugins.describe`, `Plugins.attach` |
| Run plugins with an environment contract, exit codes 126 / 127, Ctrl+C left to the plugin | `Plugins.run`, `runTask`, `runAsync` |
| Completions inside a plugin answered by the plugin | built in |
| Windows `.cmd` / `.bat` plugins with strict argument quoting, *opt-in* | `PluginHostOptions.windowsScripts` |
| A `plugin` subcommand: `list`, `describe`, `exec`, `install`, `upgrade`, `uninstall` | `Plugins.enable`, `Installer.create`, `Installer.localFile`, `GitHub.github`, `GitHubCli.gh`, `NuGet.nuget` (package `Flap.Plugins.Dotnet`) |
| Every effect in one fakeable record, so plugin hosting is testable | `PluginEnv`, `PluginEnv.system` |

## Flap.Console: colour and text

A standalone package: use it without Flap for your own output. See [Colour output](../how-to/colour-output.md), [Markup](../how-to/markup.md), [Themes reference](themes.md), [Links and symbols](../how-to/links-and-symbols.md) and [Wrap text](../how-to/wrap-text.md).

| Feature | API |
|---|---|
| Bold, dim, italic, underline, inverse, strikethrough and more; nested styles | `Style`, `Paint` |
| 16, 256 and 24-bit colours, hex and named colours | `Color.Ansi256`, `Rgb`, `Color.tryHex`, `tryName` |
| Colour level detected and colours downgraded to fit | `Capability.colourLevel`, `Color.downgrade`, `Style.renderAt` |
| Write styled text, downgraded or stripped for the stream | `Terminal.print`, `println` |
| Markup: `[bold red]Error:[/] file [underline]x[/]` | `Markup.render`, `Terminal.printMarkup` |
| Themes: ten roles, seven named themes at WCAG AA contrast, or your own | `Theme`, `Theme.tryFind`, `Theme.downgrade` |
| Hyperlinks (OSC 8) with a plain fallback | `Style.link`, `Terminal.link`, `[link=url]` |
| Symbols (`✔ ✘ ⚠ ℹ →`) with ASCII fallbacks | `Symbols.glyph`, `[icon=success]`, `GlyphSet` |
| Display width by grapheme cluster (emoji, flags, CJK, combining marks; Unicode 17) | `Width` ([explanation](../explanation/how-width-is-measured.md)) |
| ANSI-aware word wrap with hanging indents | `Width.wrap`, `wrapIndented` |
| Highlight and pretty-print JSON | `JsonHighlight` ([reference](highlighting.md)) |
| Highlight YAML (comments, keys, scalars, anchors, tags, flow and block scalars) | `YamlHighlight` ([reference](highlighting.md)) |
| Highlight Markdown (headings, emphasis, code, fences, quotes, lists, links, tables, HTML, front matter) | `MarkdownHighlight` ([reference](highlighting.md#markdown-highlighting)) |
| Big banner text from FIGlet fonts, nine bundled | `Figlet.render`, `Figlet.renderThemed` ([how-to](../how-to/banners.md)) |

## Flap.Console: tables and layout

See [Tables](../how-to/tables.md), [Style and export tables](../how-to/style-and-export-tables.md), the [Tables reference](tables.md), [Compose layouts](../how-to/compose-layouts.md), the [Layout reference](layout.md), [Charts](../how-to/charts.md) and [Calendar](../how-to/calendar.md).

| Feature | API |
|---|---|
| Aligned tables that fit the width: truncate or wrap cells, multi-line cells | `Table.render`, `Table.wrapCol` |
| Nine border presets (rounded, heavy, double, minimal, Markdown, ...) or your own | `Border.rounded`, `Border.markdown`, `Border.chars` |
| Separators, footer, title, caption, padding, expand and percentage widths | `Table.separators`, `footer`, `title`, `caption`, `expand`, `widthPct` |
| Styles per header, column, cell and border | `Table.renderStyled`, `TableStyle` |
| Rows as CSV, TSV or records | `Table.toCsv`, `toTsv`, `toRecords` |
| Panels with titles, padding and margin | `Panel` |
| Trees from a structure or a flat list | `Tree`, `Tree.ofFlat` |
| Dividers and bulleted or numbered lists | `Divider`, `Bullets` |
| Blocks side by side, stacked, in grids with spans, or in named regions | `Block.joinH`, `joinV`, `Block.grid`, `Region` |
| Bar charts, a stacked breakdown and sparklines | `BarChart`, `Breakdown`, `Sparkline` |
| Calendars: a month, a run of months or a year, with marked days | `Calendar.month`, `Calendar.renderYear` |

## Flap.Console: progress and prompts

See [Progress bars](../how-to/progress-bars.md), [Spinners](../how-to/spinners.md), [Several progress bars](../how-to/multiple-progress-bars.md), [Prompts](../how-to/prompts.md) and [Report progress and ask from use cases](../how-to/report-progress-and-ask-from-use-cases.md).

| Feature | API |
|---|---|
| Progress bars and spinners on stderr, static lines when redirected | `Progress`, `Spinner`, `Driver`, `Terminal.stderr` |
| ETA, rate, elapsed, byte sizes, and lines built from a template | `Format.bytes`, `Line.template` |
| Several bars and spinners at once, with log lines above them | `Driver.group`, `Driver.println` |
| Progress over a sequence | `Driver.track` |
| A pulsing bar while the length is unknown; sixteen spinner styles | `Progress.pulse`, `Spinner.all` |
| `IProgress` adapters | `Driver.asIProgress`, `toIProgress` |
| Throttled redraws, cursor restored on Ctrl+C, redraw on resize | built in |
| Text, confirm, select, multi-select (with filter), password and `$EDITOR` prompts | `Ask.text`, `confirm`, `select`, `multiSelect`, `password`, `editor` |
| A clear policy without a terminal or in CI: use the default, fail, or read a line | `NonInteractive` |
| Ask only for what the command line left out | `Ask.ifMissing` |

## Flap.Console: terminal

See the [Terminal, size and recording reference](terminal-and-recording.md) and [Export output to HTML](../how-to/export-output-to-html.md).

| Feature | API |
|---|---|
| A fakeable terminal for stdout and stderr | `Terminal.system`, `Terminal.stderr` |
| Width, height and resize notifications | `Terminal.Height`, `OnResize` |
| Key reading and a fakeable input | `TerminalInput`, `TerminalInput.scripted`, `Terminal.isInputTty` |
| Record what a terminal is given and export it as text or HTML | `Recording.capture`, `Ansi.toHtml` |

## Flap.Testing

A separate package that works with any test framework. See [Snapshot test a CLI](../how-to/snapshot-test-a-cli.md) and the [Testing reference](testing.md).

| Feature | API |
|---|---|
| Run a command in memory with env, width, colour and theme fixed | `Cli.run` |
| Snapshot help for every command, errors, completion scripts and generated docs | `Snapshot.help`, `errors`, `completions`, `docs` |
| A command line and its expected output in one `*.cli` file | `Cases` |
| Readable diffs; accept new output with `FLAP_UPDATE_SNAPSHOTS=1` | built in |

## Flap.CSharp

A separate, beta package: the parser, handlers and errors as a fluent C# API with no F# types. See [Use Flap from C#](../how-to/use-flap-from-csharp.md) and the [C# reference](csharp.md).

| Feature | API |
|---|---|
| Describe commands and args by chaining, in the same names as F# | `FlapCommand`, `FlapArg`, `FlapApp`, `FlapValue` |
| Results, nullables and `IReadOnlyList` instead of F# types | `Result<T, TError>` |
| Read values, and where they came from | `Get`, `TryGet`, `Source`, `SourceOrigin`, `Occurrences` |
| Handle a parse error without matching an F# union | `Kind()`, `ParseErrorKind`, `Render()`, `ExitCode()` |

## Platforms

- **Native AOT and Fable.** No attributes, no reflection: Flap publishes as Native AOT and runs under Fable. A few edge functions that read files, start processes or wait on tasks are .NET only. See [AOT and Fable](../how-to/aot-and-fable.md).
- **Targets.** `net10.0` and `netstandard2.1`.

## Not built yet

- TOML config files (JSON and YAML are supported).
- Table column and row spans.
- Live-updating status regions and nested task lists.
- Markdown rendering in the terminal (planned as a separate package).
- Pretty exception output.
- Raw mode, cursor control and the alternate screen as public API, or a full TUI framework.
- xonsh completions.
- Reading the version from the assembly (it needs reflection; see [Version from the build](../how-to/version-from-the-build.md)).
