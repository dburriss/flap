# Flap documentation

The docs are split by what you are trying to do.

| I want to… | Read |
|---|---|
| See everything Flap can do, and what is not built yet | [Feature list](reference/features.md) |
| Build my first CLI with Flap | [Getting started](tutorials/getting-started.md) |
| Publish as Native AOT or run under Fable | [AOT and Fable](how-to/aot-and-fable.md) |
| Structure a larger application (domain + CLI) | [Structure an application](how-to/structure-an-application.md) |
| Attach handlers to commands and let Flap dispatch | [Handlers and dispatch](how-to/handlers-and-dispatch.md), [Hooks and middleware](reference/hooks.md) |
| Deprecate an option, value, subcommand or alias | [Deprecation reference](reference/deprecation.md) |
| Run a subcommand when none is given | [Default subcommand](how-to/default-subcommand.md) |
| Pass dependencies to handlers without a DI container | [Compose without a DI container](how-to/compose-without-di.md) |
| Ship shell completions | [Shell completions](how-to/shell-completions.md) |
| Offer values that are only known at runtime | [Dynamic completions](how-to/dynamic-completions.md) |
| Write a wrapper tool that passes options on to another program | [Write a wrapper tool](how-to/wrapper-tools.md) |
| Add short or hidden aliases, suggestions for unknown flags and other parser settings | [Parsing options](reference/parsing-options.md) |
| Describe, alias or hide the values an option accepts | [Possible values](how-to/possible-values.md) |
| Require an arg only for certain values, default it by another arg, or make it exclusive | [Argument relationships](how-to/argument-relationships.md) |
| Write a value parser of my own (ranges, durations, sizes, your own types) | [Write your own value parser](how-to/write-a-value-parser.md) |
| Validate across arguments or raise your own error | [Custom validation and errors](how-to/custom-validation-and-errors.md) |
| Show help and errors in another language, or change Flap's own wording | [Localise help and errors](how-to/localise-messages.md), [Messages reference](reference/messages.md) |
| Use Flap from a C# project, with no F# types in my code | [Use Flap from C#](how-to/use-flap-from-csharp.md), [C# reference](reference/csharp.md) |
| Test my CLI: run it in memory and snapshot its help, errors, completions and docs | [Snapshot test a CLI](how-to/snapshot-test-a-cli.md), [Testing reference](reference/testing.md) |
| Generate man pages, Markdown docs or a JSON spec from the command definition | [Generate documentation](how-to/generate-docs.md) |
| Customize `--help` output | [Customize help](how-to/customize-help.md) |
| Take the version from the project file, without reflection | [Version from the build](how-to/version-from-the-build.md) |
| Draw help your own way (Markdown, compact, house style) | [Draw help yourself](how-to/custom-help-renderer.md), [Help model reference](reference/help-model.md) |
| Colour console output | [Colour output](how-to/colour-output.md) |
| Colour help, errors and console output with a theme (named or your own), and let users choose | [Themes](how-to/themes.md), [Themes reference](reference/themes.md) |
| Write styled text with markup | [Markup](how-to/markup.md) |
| Make text clickable (hyperlinks), and draw `✔` `✘` and other symbols with an ASCII fallback | [Links and symbols](how-to/links-and-symbols.md), [Links and symbols reference](reference/links-and-symbols.md) |
| Print a table | [Tables](how-to/tables.md), [Tables reference](reference/tables.md) |
| Colour parts of a table, or print rows as CSV, TSV, JSON, YAML or Markdown (`--output`) | [Style and export tables](how-to/style-and-export-tables.md) |
| Draw panels, trees, dividers and lists, and put them side by side or inside each other | [Compose layouts](how-to/compose-layouts.md), [Layout reference](reference/layout.md) |
| Draw bar charts, a stacked breakdown or a sparkline | [Draw charts](how-to/charts.md), [Charts reference](reference/charts.md) |
| Highlight JSON, YAML or Markdown text | [Highlight JSON and Markdown](how-to/highlight-text.md), [Highlighting reference](reference/highlighting.md) |
| Draw big banner text from a FIGlet font, in the theme's font and colours | [Draw a banner](how-to/banners.md), [FIGlet reference](reference/figlet.md) |
| Show a month, a quarter or a year as a calendar, with today and deadlines marked | [Show a calendar](how-to/calendar.md), [Calendar reference](reference/calendar.md) |
| Wrap long text to the terminal width | [Wrap text](how-to/wrap-text.md) |
| Understand how display width is measured (emoji, combining marks, CJK) and where terminals disagree | [How display width is measured](explanation/how-width-is-measured.md) |
| Turn console output into HTML, or record what a terminal is given | [Export output to HTML](how-to/export-output-to-html.md), [Terminal, size and recording reference](reference/terminal-and-recording.md) |
| Show a progress bar | [Progress bars](how-to/progress-bars.md) |
| Show a spinner while work runs | [Spinners](how-to/spinners.md) |
| Show several progress bars at once, and log above them | [Several progress bars](how-to/multiple-progress-bars.md) |
| Ask the user for text, a yes/no answer or an argument they left out | [Prompts](how-to/prompts.md) |
| Report progress and ask questions from a use case | [Report progress and ask](how-to/report-progress-and-ask-from-use-cases.md) |
| Add a menu bar, a sortable table, a scrolling document viewer or a form to a full-screen UI (`Flap.Tui`) | [Menu bar, sortable table, viewer and form](how-to/tui-widgets.md), [Full-screen terminal UIs](explanation/tui-design.md) |
| Add `--no-x`, last-one-wins overrides, optional option values or `--opt=value` only | [Negatable flags and overrides](how-to/negatable-flags-and-overrides.md) |
| Read options from a config file (JSON or YAML), with `MYAPP_PORT`-style env vars for every option | [Read settings from a config file](how-to/config-file.md), [Config reference](reference/config.md) |
| Build the config layers with Foncig instead | [Use Foncig for the config layers](how-to/foncig.md) |
| Wrap another command (`tool run cmd --flag`) | [Exec-style wrappers](how-to/exec-style-wrappers.md) |
| Script with prompts, tables, panels, spinners and progress bars from the shell (the `flap` command) | [Script with the `flap` command](how-to/script-with-flap-cli.md), [`flap` command reference](reference/flap-cli.md) |
| Look up a function, type or option | [API reference](reference/api.md), [Value parsers reference](reference/value-parsers.md), [Links and symbols reference](reference/links-and-symbols.md), [Tables reference](reference/tables.md), [Layout reference](reference/layout.md), [Charts reference](reference/charts.md), [Highlighting reference](reference/highlighting.md), [FIGlet reference](reference/figlet.md), [Calendar reference](reference/calendar.md), [Themes reference](reference/themes.md), [Terminal, size and recording reference](reference/terminal-and-recording.md), [Config reference](reference/config.md), [Completions reference](reference/completions.md), [Documentation generation reference](reference/docs.md), [Help model reference](reference/help-model.md), [Testing reference](reference/testing.md), [C# reference](reference/csharp.md), [Messages reference](reference/messages.md), [Plugins reference](reference/plugins.md), [Full-screen UI reference](reference/tui.md), [`flap` command reference](reference/flap-cli.md) |
| Understand why Flap is designed this way | [Design](explanation/design.md) |
| Write a plugin (`app-foo`) for a Flap app | [Write a plugin](how-to/write-a-plugin.md), [Plugins reference](reference/plugins.md) |
| Let your app run plugins (`app foo` running `app-foo`), manage them with `app plugin`, or install them from elsewhere | [Let your app run plugins](how-to/run-plugins.md), [Plugins reference](reference/plugins.md) |
| Understand how plugins work and why | [Plugins](explanation/plugins.md) |
