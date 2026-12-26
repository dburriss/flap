<p align="center">
  <img src="docs/images/flap-logo.svg" alt="flap" width="280">
</p>

<h3 align="center">A clap-style, pipe-friendly CLI parser for F#.</h3>

<p align="center">
  Flap is a <a href="https://github.com/clap-rs/clap">clap</a>-style builder API for F#: modules and piping, no attributes, no reflection.
  Describe your commands with <code>|&gt;</code>, parse, and read typed values from the matches.
  Native AOT and Fable compatible.
</p>

<p align="center">
  <a href="https://www.nuget.org/packages/Flap"><img src="https://img.shields.io/nuget/vpre/Flap?logo=nuget&label=Flap" alt="NuGet Flap"></a>
  <a href="https://www.nuget.org/packages/Flap"><img src="https://img.shields.io/nuget/dt/Flap?logo=nuget" alt="NuGet downloads"></a>
  <a href="https://github.com/dburriss/flap/blob/main/LICENSE"><img src="https://img.shields.io/github/license/dburriss/flap" alt="License"></a>
</p>

## The `flap` command for shell scripts

The `Flap.Cli` package is a ready-made command for bash and zsh scripts, built on Flap and Flap.Console: prompts, tables, panels, spinners and progress bars, themes, and defaults when nobody can answer. Results go to stdout and drawing to stderr, so `$(...)` captures just the answer. Install with `dotnet tool install -g Flap.Cli` or download a Native AOT binary from the releases.

```sh
branch=$(git branch --format='%(refname:short)' | flap choose --header "Switch to")
config=$(flap file /etc --glob '*.conf')
flap confirm "Deploy to production?" --default no && ./deploy.sh
flap spin --title "Building" -- dotnet build
ls -l | flap table --sep ' ' --no-header
flap image logo.png --border rounded
```

See [Script with the `flap` command](docs/how-to/script-with-flap-cli.md) and the [`flap` command reference](docs/reference/flap-cli.md).

## What it does

The highlights are below; the [feature list](docs/reference/features.md) has everything Flap, Flap.Console and Flap.Testing do, and what is not built yet.

- **Flags, counts, options and positionals.** Short and long forms, repeated flags as counts, multi-value args. See the [API reference](docs/reference/api.md).
- **Subcommands.** Nested commands, global args, aliases (visible or hidden, long or short; see [Parsing options](docs/reference/parsing-options.md)) and external subcommands. See [Structure an application](docs/how-to/structure-an-application.md).
- **Deprecations.** `Arg.deprecated`, `Arg.deprecatedAlias`, `PossibleValue.deprecated` and `Command.deprecated` keep the old spelling working but warn on stderr (styled with the theme's warning role, never on stdout); the warnings also come back in `Matches.warnings`. See [Deprecation reference](docs/reference/deprecation.md).
- **Default subcommand.** `Command.defaultSubcommand "serve"` runs `serve` when none is named, and `app --port 80` reaches its options. See [Default subcommand](docs/how-to/default-subcommand.md).
- **Handlers and dispatch (optional).** Attach a handler to a command (`Command.handler`, `handlerResult`) and `Command.run argv` parses, runs the deepest matched command's handler and returns its exit code; errors become styled `error:` output with an exit code, and dispatch is testable with `Command.tryRun` and `Command.runWith`. Handlers can be async (`handlerAsync`, `handlerTask`) and get a `CancellationToken` cancelled by the first Ctrl+C (the second exits with code 130). `Command.middleware`, `before` and `after` run around every handler below a command (logging from `-v`, timing, a login check) and can stop the run with an exit code. Parsing stays pure and unchanged for apps that don't use it. See [Handlers and dispatch](docs/how-to/handlers-and-dispatch.md) and [Hooks and middleware](docs/reference/hooks.md) and [Compose without a DI container](docs/how-to/compose-without-di.md).
- **Typed values.** Parsers for numbers (`uint`, `decimal`, `Value.range`), `Guid`, `Uri`, IPv4 addresses, durations (`5s`, `1h30m`), ISO 8601 dates, byte sizes (`10MB`, `1.5GiB`), files and `-` for stdin, all hand-written, culture-invariant and identical under Fable, plus `map` / `andThen` / `filter` to build your own and typed or computed defaults. See [Value parsers](docs/reference/value-parsers.md) and [Write your own value parser](docs/how-to/write-a-value-parser.md).
- **Validation.** Defaults, env vars, possible values (with descriptions, aliases, case-insensitivity and did-you-mean; see [Possible values](docs/how-to/possible-values.md)), validators (per value and across arguments with `Command.validate`), your own errors in the parser's style (`Command.error`), conflicts, requires, value-conditional requirements and defaults (`requiredIfEq`, `requiresIf`, `defaultValueIf`), `exclusive` args and groups. See [Custom validation and errors](docs/how-to/custom-validation-and-errors.md) and [Argument relationships](docs/how-to/argument-relationships.md).
- **Config files.** Settings from JSON or YAML under the command line and the environment (command line > env > config > default): `Command.parseWithConfigFiles (ConfigSearch.defaultFor "myapp")` reads `/etc`, the user's config directory and `.myapp.yaml`, plus `--config FILE` (`Arg.configFile`); `App.envPrefix "MYAPP"` gives every option a variable (`MYAPP_PORT`); help can show `[config: server.port]`. The parser takes the config as data (`Command.tryParseIn` with `ParseInput.withConfig`), so it stays pure; errors name the file and key. See [Read settings from a config file](docs/how-to/config-file.md), the [Config reference](docs/reference/config.md) and [Use Foncig for the config layers](docs/how-to/foncig.md).
- **Parser options.** Short and hidden aliases (`Arg.shortAlias`, `hiddenAlias`, `Command.hiddenAlias`), prefix-matched long options and subcommands (`Command.inferLongArgs`, `inferSubcommands`, with an ambiguity error), `stopAtFirstPositional` for wrapper tools, `@file` response files (`App.responseFiles`), per-appearance values and argv indices (`Matches.occurrences`, `indicesOf`), busybox-style `App.multicall`, `disableHelpSubcommand`, `argsConflictWithSubcommands` and `subcommandPrecedenceOverArg`, advice for unknown short flags, and `Command.tryParseAll` for every error at once and `Command.tryParsePartial` for the matches plus the errors. All opt-in. See [Parsing options](docs/reference/parsing-options.md) and [Write a wrapper tool](docs/how-to/wrapper-tools.md).
- **Flag conveniences.** `--no-x` negation, last-one-wins overrides, optional option values (`--color` / `--color=never`) and `--opt=value` only.
- **Help and version.** Generated `--help`/`--version` wrapped to the terminal width, did-you-mean suggestions and room to customize. The help is also available as data (`Help.page`), so `App.helpRenderer` can draw it your own way. See [Draw help yourself](docs/how-to/custom-help-renderer.md).
- **Shell completions.** Bash, Zsh, Fish, PowerShell, Nushell and Elvish, value-aware, with a built-in `completion <shell>` subcommand (`App.withCompletionCommand`) that prints the script or how to install it. Values can also be computed at runtime. See [Shell completions](docs/how-to/shell-completions.md) and [Offer values that are only known at runtime](docs/how-to/dynamic-completions.md).
- **Generated docs.** Man pages (`Docs.manPages`, `Docs.man`) and Markdown reference docs (`Docs.markdown`, `Docs.markdownFiles`, `Docs.replaceBetween` for a README section) and a versioned JSON spec for completion engines and AI agents (`Docs.spec`) from the command tree: usage line, options, defaults, env, possible values, examples and exit status, one page or file per command or one for the whole tree. Pure functions; you write the files. See [Generate documentation](docs/how-to/generate-docs.md).
- **Localised text.** The text Flap writes itself (help headings, `[default: ..]` notes, `error:` and `tip:`, every parse error, deprecation warnings) is a `Messages` record: English by default, Dutch and German built in, or your own (`App.messages Messages.dutch`). Templates are functions, so a translation can reorder a sentence or pick a plural; `Messages.fromLocale` picks a language from `LC_ALL` / `LC_MESSAGES` / `LANG` at the edge of your program, so parsing stays pure. See [Localise help and errors](docs/how-to/localise-messages.md) and the [Messages reference](docs/reference/messages.md).
- **Testing.** The optional `Flap.Testing` package runs a command in memory (`Cli.run`: env, width, colour and theme fixed, exit code, stdout, stderr and matches back) and snapshots help for every command, errors, completion scripts and generated docs against files on disk, with a readable diff and `FLAP_UPDATE_SNAPSHOTS=1` to accept changes. It works with any test framework. See [Snapshot test a CLI](docs/how-to/snapshot-test-a-cli.md) and the [Testing reference](docs/reference/testing.md).
- **C# support.** The optional, beta `Flap.CSharp` package is the parser, handlers and errors, and the `Flap.Console` toolkit (tables, colour, prompts, spinners), as a fluent C# API with no F# types: `FlapCommand.Create("serve").ArgKey(port).Handler(ctx => ...)`, a `Result<T, TError>`, nullables and `IReadOnlyList`, `ParseErrorKind` to handle a parse error, and `Source` / `Occurrences` to see where a value came from. Most of it is generated from the F# API, and tests keep it in step. See [Use Flap from C#](docs/how-to/use-flap-from-csharp.md) and the [C# reference](docs/reference/csharp.md).
- **Plugins.** `app foo` runs a separate executable `app-foo`, the way `git foo` runs `git-foo`. A plugin author calls `App.plugin "app"`, or `App.pluginAnyHost` to work under any Flap host (a hidden `--flap-describe` prints the command tree as JSON; usage says `app foo` when the host started it; the host gives its contract as `--flap-contract` words, so no `FLAP_PLUGIN_*` variables reach the plugin's children). A host calls `Plugins.enable` and `Plugins.run` instead of `Command.run`: it finds plugins (the managed folder, named folders, the PATH on request, through a fakeable `PluginEnv`; `PluginEnv.system ()` on .NET), shows them as passthrough stubs in help, docs and completions, runs them with an environment contract and forwards dynamic completions to them. Windows `.cmd` / `.bat` plugins run through `cmd.exe` with arguments that cannot be quoted safely refused. `Plugins.enable` also adds a `plugin` subcommand (`list`, `describe`, `exec`, `install`, `upgrade`, `uninstall`; texts in English, Dutch and German) and `Installer.localFile`, with `PluginHostOptions.installers` for your own sources (build one with `Installer.create`: it says what plugin name a source stands for, `install --name` overrides it); the .NET-only package `Flap.Plugins.Dotnet` adds installers for GitHub releases (`app plugin install gh:owner/app-foo`, or `ghcli:owner/app-foo` through the `gh` CLI). See [write a plugin](docs/how-to/write-a-plugin.md), [let your app run plugins](docs/how-to/run-plugins.md) and the [Plugins reference](docs/reference/plugins.md).
- **Pure core.** `Command.tryParse*` returns a `Result` with no console I/O, and a `ParseError` is data: it holds no colour or theme, so the same error can be drawn plain in a test and coloured in a terminal (`ParseError.render*`, `App.renderErrorWith`). Everything a parse reads besides `argv` is one `ParseInput` (`ParseInput.defaults |> ParseInput.withEnv env |> ParseInput.withConfig config`) given to `Command.tryParseIn`, `parseIn` or `runIn`; only `Command.parse` prints and exits.
- **Settings only the root has.** A program is a command tree lifted once into an `App` (`Command.create "app" |> ... |> App.ofCommand |> App.theme Theme.winter |> App.envPrefix "APP" |> App.run argv`). What applies to the whole program (theme, colour, help width and renderer, messages, environment prefix, response files, multicall, the `completion` subcommand, plugin settings) is set on the `App`, not on a command, so a subcommand cannot be given one by mistake; `App.check` validates them. A plain `Command` still parses and runs with the defaults (`Command.tryParse`, `Command.run`), so Flap stays a plain parser when that is all you want. See the [API reference](docs/reference/api.md#app).
- **Coloured help and errors.** Automatic on a terminal; off for pipes, `NO_COLOR`, `CLICOLOR=0` and `TERM=dumb`, forced on with `FORCE_COLOR` or `CLICOLOR_FORCE`, and overridable with `App.colour`. Built on the standalone `Flap.Console` package, which you can also use for your own output. See [Customize help](docs/how-to/customize-help.md#colour) and [Colour console output](docs/how-to/colour-output.md).
- **Themes.** Seven named themes (`cyberpunk`, `winter`, `vampire` for dark terminals; `coffee`, `sand`, `harvest`, `smiley` for light ones, all at WCAG AA contrast) or your own colour help, usage and errors (`App.theme Theme.winter`), prompts, spinners, tables and progress bars, converted to 256 or 16 colours as needed, with `App.themeFromEnv "MYAPP_THEME"` to let users choose. The default theme leaves output unchanged. See [Themes](docs/how-to/themes.md) and the [Themes reference](docs/reference/themes.md).
- **Tables, progress bars and spinners.** `Flap.Console` also renders aligned tables (truncating or wrapping long cells, nine border presets from rounded to Markdown, per-cell styles, row separators, footer, title and caption, expand and padding) that can also be exported as CSV, TSV, JSON or YAML (`Output`, the `--output` option) and progress bars and lines with ETA, rate, byte sizes and `{msg} {bar} {pos}/{len} {eta}` templates (pure), and drives several bars and spinners at once with log lines above them (`Driver.group`) or around a sequence (`items |> Driver.track`), spinners and progress on stderr (so they never end up in piped stdout), falling back to plain static lines when redirected. See [Tables](docs/how-to/tables.md), [Style and export tables](docs/how-to/style-and-export-tables.md), [Progress bars](docs/how-to/progress-bars.md) and [Spinners](docs/how-to/spinners.md).
- **Layout.** `Flap.Console` also draws panels (a box with a title in the border, padding, margin, any border preset), trees (`├──` guides, `▾` / `▸` marks, built from a recursive structure or a flat list with a parent function), dividers with a title, bulleted and numbered lists with nesting, puts blocks side by side or stacked (`Block.joinH`, `joinV`, `columns`), flows them into an auto-sized grid with spans (`Block.grid`, `gridCells`) and splits a width into named, nested regions of fixed, ratio or fill size (`Region`). They nest (a tree in a panel, a table in a panel, panels in panels), wrap to the width, keep ANSI and wide characters aligned, have ASCII fallbacks and are pure. See [Compose layouts](docs/how-to/compose-layouts.md) and the [Layout reference](docs/reference/layout.md).
- **Charts and highlighting.** `Flap.Console` also draws horizontal and vertical bar charts (eighths of a cell, scaled to the largest value or a stated maximum, long labels shortened, bad values drawn as empty bars), a stacked breakdown bar with a legend whose segments always add up to the width, sparklines, and highlights JSON, YAML and Markdown text (lenient: invalid or truncated input comes back unchanged apart from colour; JSON also has a pretty-printer). They are pure, have ASCII fallbacks and nest in panels, grids and regions. See [Draw charts](docs/how-to/charts.md) and the [Charts reference](docs/reference/charts.md), and [Highlight JSON and Markdown](docs/how-to/highlight-text.md) and the [Highlighting reference](docs/reference/highlighting.md).
- **Banners.** `Flap.Console` also draws large text from FIGlet fonts (`Figlet.render`, `Figlet.renderIn` to a width, wrapping between words then letters, aligned left, centre or right) with full width, fitting or smushing layouts. Nine fonts are bundled, one for each built-in theme (`small` for `smiley`) (`Figlet.forTheme`), and `Figlet.renderThemed theme level text` draws the theme's own font in the theme's own colours, with an optional gradient. Pure, ASCII output, no file loading. See [Draw a banner](docs/how-to/banners.md) and the [FIGlet reference](docs/reference/figlet.md).
- **Calendars.** `Flap.Console` draws a month as a grid of days (`Calendar.month 2026 12 |> Calendar.render`), a run of months or a year (`Calendar.renderYear`) to a width, with the first day of the week, ISO week numbers, neighbouring days, borders and your own names. Today and marked days stay visible without colour (`( )` and `[ ]` in the gaps), `Calendar.renderThemed theme level` colours every built-in theme from its own elements, and a month too wide for the terminal gives up its border, then its week numbers, then becomes a wrapped list. Dates are a hand-written `CalendarDate` (years 1 to 9999, no `DateTime`, no culture, no clock), so it is pure and Native AOT and Fable friendly. See [Show a calendar](docs/how-to/calendar.md) and the [Calendar reference](docs/reference/calendar.md).
- **Prompts.** `Flap.Console` asks for text (with a default, validation and a parser), yes/no answers and a choice of one or several items (arrow keys, paging, filter as you type) and hidden secrets (masked, asked twice) and, on .NET, multi-line input in `$EDITOR`, all pure state machines; it draws on stderr, collapses each answer to one line, never hangs without a terminal (default, fail or read a line, your choice) and pairs with Flap args: `Ask.ifMissing (Matches.tryString "name" m) (fun () -> Ask.text env ...)`. See [Prompts](docs/how-to/prompts.md).
- **Styled text with markup.** `Flap.Console` renders `"[bold red]Error:[/] file [underline]x[/] not found"` with nesting, escaping for untrusted text, automatic colour downgrade and plain output when colour is off. See [Markup](docs/how-to/markup.md).
- **Width, size and export.** `Flap.Console` measures, pads, truncates and wraps by grapheme cluster (Unicode 17 tables generated by `scripts/gen-width-tables.fsx`): ZWJ emoji (👩‍💻 is 2 columns), flags, skin tones, VS15/VS16 and combining marks come out as terminals draw them, and nothing is cut inside a cluster. `Terminal` has a height and an `OnResize` subscription (`SIGWINCH` on net10.0 for Unix, polling elsewhere) that progress bars and groups follow, and `Recording.capture` records what a terminal is given so it can be exported as plain text or HTML (`Recording.htmlPage`, or `Ansi.toHtml` on any string you rendered, with 16/256/RGB colours, attributes and OSC 8 links in the theme's palette). See [How display width is measured](docs/explanation/how-width-is-measured.md), [Export output to HTML](docs/how-to/export-output-to-html.md) and the [Terminal, size and recording reference](docs/reference/terminal-and-recording.md).
- **Links and symbols.** `Flap.Console` writes hyperlinks (OSC 8: `Style.link url`, `Terminal.link`, or markup `[link=https://flap.dev]docs[/]`) where the terminal supports them and `docs (https://flap.dev)` where it does not, detected from `FORCE_HYPERLINK`, `TERM_PROGRAM`, `WT_SESSION`, `VTE_VERSION` and more, with URLs and text checked so a link cannot inject escape sequences, and wrapping that keeps a link linked on every line. Symbols (`✔ ✘ ⚠ ℹ → …`, `Symbols.glyph`, `[icon=success]`) have ASCII fallbacks chosen from `TERM`, the locale and the platform; the driver, spinners, prompts and (with `forGlyphs`) tables, panels, trees and lists follow the terminal's glyph set. See [Links and symbols](docs/how-to/links-and-symbols.md).
- **Native AOT and Fable.** Reflection-free, so it publishes as Native AOT and runs under Fable. See [AOT and Fable](docs/how-to/aot-and-fable.md).

## Get started

Add the [`Flap`](https://www.nuget.org/packages/Flap) package to an F# console project (beta, hence `--prerelease`; .NET 10 SDK required, and the library also targets `netstandard2.1`):

```bash
dotnet add package Flap --prerelease
```

Then define a command and parse:

```fsharp
open Flap

// A typed handle: `--port abc` is a usage error (exit code 2), and reading it gives an int.
let port = Arg.create "port" |> Arg.short 'p' |> Arg.long "port" |> Arg.defaultValue "8080" |> Arg.typed Value.int

[<EntryPoint>]
let main argv =
    let cmd =
        Command.create "myapp"
        |> Command.version "1.0"
        |> Command.about "Does things"
        |> Command.arg (Arg.create "name" |> Arg.short 'n' |> Arg.long "name" |> Arg.required)
        |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.count)
        |> Command.argKey port
        |> Command.arg (Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "fast"; "slow" ] |> Arg.defaultValue "fast")
        |> Command.subcommand (Command.create "build" |> Command.arg (Arg.create "release" |> Arg.long "release" |> Arg.flag))

    let m = cmd |> Command.parse (List.ofArray argv)   // prints help/errors and exits like clap
    let name = m |> Matches.getString "name"
    let verbosity = m |> Matches.count "verbose"
    let port : int = m |> Matches.get port
    0
```

The [getting started tutorial](docs/tutorials/getting-started.md) walks through building a complete CLI, and [Structure an application](docs/how-to/structure-an-application.md) shows how to lay out a larger one.

## Documentation

Organised by [Diataxis](https://diataxis.fr/), starting at the [docs index](docs/index.md):

| I want to... | Go to |
| --- | --- |
| Learn Flap by doing | [Getting started](docs/tutorials/getting-started.md) |
| Get a specific job done | [Structure an application](docs/how-to/structure-an-application.md), [Shell completions](docs/how-to/shell-completions.md), [Dynamic completions](docs/how-to/dynamic-completions.md), [Generate documentation](docs/how-to/generate-docs.md), [AOT and Fable](docs/how-to/aot-and-fable.md), [Colour output](docs/how-to/colour-output.md), [Themes](docs/how-to/themes.md), [Snapshot test a CLI](docs/how-to/snapshot-test-a-cli.md), [Localise help and errors](docs/how-to/localise-messages.md), [Write a plugin](docs/how-to/write-a-plugin.md), [Let your app run plugins](docs/how-to/run-plugins.md) |
| See everything Flap can do | [Feature list](docs/reference/features.md) |
| Script from the shell with the `flap` command | [Script with the `flap` command](docs/how-to/script-with-flap-cli.md), [`flap` command reference](docs/reference/flap-cli.md) |
| Run working examples | [Samples](samples/README.md) |
| Look up a function or type | [API reference](docs/reference/api.md), [Completions reference](docs/reference/completions.md), [Documentation generation reference](docs/reference/docs.md), [Testing reference](docs/reference/testing.md), [Messages reference](docs/reference/messages.md), [Plugins reference](docs/reference/plugins.md) |
| Understand why it works this way | [Design](docs/explanation/design.md), [Plugins](docs/explanation/plugins.md) |

More: changelogs: [Flap](src/Flap/CHANGELOG.md), [Flap.Console](src/Flap.Console/CHANGELOG.md), [Flap.Testing](src/Flap.Testing/CHANGELOG.md) · [contributing](AGENTS.md)

## License

[MIT](LICENSE)
