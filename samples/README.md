# Samples

Runnable example projects for Flap and Flap.Console. Each one is small and covers one theme. The `Flap.Fable` sample, the demo host and the `tui` plugin (a .NET tool) are not published as Native AOT; the rest are, and they reference the library projects in `src/`, so they always build against the code in this repository.

Run the commands from the repository root. Everything after `--` goes to the sample.

| Sample | Command | What it shows |
| --- | --- | --- |
| [Flap.Sample](#flapsample) | `sample` | A tour of most features, with a menu to run them |
| [Flap.Handlers](#flaphandlers) | `handlers` | Handlers, async, errors with exit codes, Ctrl+C, middleware |
| [Flap.Help](#flaphelp) | `helpdemo` | Custom help renderers |
| [Flap.Architecture](#flaparchitecture) | `todo` | A recommended layout for a real app: domain and CLI projects, one slice per command |
| [Flap.Demo](#flapdemo) | `flap-demo` | A host with a theme chooser, a document viewer and `setup`, which installs the three plugins below |
| [prompts](#flapdemopluginsprompts) | `flap-demo-prompts` | An onboarding wizard: every Flap.Console prompt, a spinner and a progress bar |
| [ops](#flapdemopluginsops) | `flap-demo-ops` | Use cases that report progress and ask questions without knowing about the console |
| [tui](#flapdemopluginstui) | `flap-demo-tui` | A full-screen fleet console (Flap.Tui): tabs, table, form, document view, mouse |
| [Flap.Fable](#flapfable) | `fable-sample` | Flap compiled to JavaScript with Fable |
| [console-prompts.fsx](console-prompts.fsx) | `dotnet fsi samples/console-prompts.fsx` | A script, no project: every Flap.Console prompt (text, password, yes/no, Yes/No toggle, select, multi-select) and a spinner. Build `src/Flap.Console` first (see the header) |
| [flap-prompts.sh](flap-prompts.sh) | `bash samples/flap-prompts.sh` | The `flap` command from a shell script: input, password, confirm, toggle, choose (one and many) and a spinner. Needs `flap` on the PATH |
| [flap-prompts.ps1](flap-prompts.ps1) | `pwsh samples/flap-prompts.ps1` | The same from PowerShell |

## Flap.Sample

The kitchen-sink sample, and the project CI publishes as Native AOT. Each command shows a part of Flap:

| Command | What it shows |
| --- | --- |
| `ui` (the default) | A menu that builds a command line from your answers and runs it |
| `greet` | Settings from the command line, the environment (`SAMPLE_GREET_NAME`), `sample.yaml` or a default; aliases; a `--[no-]loud` flag |
| `demo [DEMO]` | What Flap.Console draws: `table`, `links`, `layout`, `dashboard`, `charts`, `progress`, `spinners` or `all`; `--html FILE` saves it as a page |
| `values` | Typed values: durations, byte sizes, a port in a range, a file or `-` for stdin; completion directives and context-aware completers |
| `hello` | A multicall applet: a symlink named `hello` to the binary runs it |
| `completion <SHELL>` | A completion script, or how to install it with `--instructions` |

The global options change how everything looks: `--theme`, `--lang` (help and errors in `en`, `nl` or `de`), `--ascii`, `--hyperlinks`, `-o/--output` (`table`, `json`, `yaml`, `csv`, `tsv`, `markdown`) and `--show-sources` (where each value came from). The hidden `--generate-docs DIR` writes man pages, Markdown and a JSON spec.

Run it with no arguments for the menu. Pick a command and answer its questions; it runs as if you had typed it, and the command line is shown first so you learn the flags. **Settings** changes the theme, language, ASCII, output format, hyperlinks and `--show-sources` for everything you run from the menu until you quit. Esc goes back; Esc in the main menu quits. Without a terminal, `sample` prints its help instead.

```
dotnet run --project samples/Flap.Sample                                  # the menu
dotnet run --project samples/Flap.Sample -- --theme winter --ascii        # the menu, starting with these settings
dotnet run --project samples/Flap.Sample -- greet --name Ada --loud
dotnet run --project samples/Flap.Sample -- demo                          # every demo
dotnet run --project samples/Flap.Sample -- demo charts --theme cyberpunk
dotnet run --project samples/Flap.Sample -- demo table -o json            # the demo table as JSON (or yaml, csv, tsv, markdown)
dotnet run --project samples/Flap.Sample -- demo --html demo.html         # every drawing, as a standalone page
dotnet run --project samples/Flap.Sample -- values --timeout 1h30m --max-size 1.5GiB --port 80 -o json
echo hello | dotnet run --project samples/Flap.Sample -- values -i -
dotnet run --project samples/Flap.Sample -- --show-sources greet          # where each value came from
dotnet run --project samples/Flap.Sample -- --lang nl --help              # help in Dutch
dotnet run --project samples/Flap.Sample -- completion zsh
dotnet publish samples/Flap.Sample -c Release -r osx-arm64                # Native AOT
```

Run from `samples/Flap.Sample` to pick up its `sample.yaml` (a `greet:` and a `values:` section); `--config FILE` reads another.

## Flap.Handlers

Handlers on top of parsing: sync and async handlers, `Result` errors with a tip and an exit code, Ctrl+C cancellation, a deprecated alias, a default subcommand, and a `before` hook and timing middleware on the root.

```
dotnet run --project samples/Flap.Handlers -- hello --name Ada
dotnet run --project samples/Flap.Handlers -- --name Ada          # hello is the default command
dotnet run --project samples/Flap.Handlers -- wait --seconds 30   # press Ctrl+C: exit code 130
dotnet run --project samples/Flap.Handlers -- fail                # an error with exit code 74
dotnet run --project samples/Flap.Handlers -- -v hello            # the hook and middleware log to stderr
```

See [Handlers and dispatch](../docs/how-to/handlers-and-dispatch.md).

## Flap.Help

Replacing Flap's help layout with your own renderer: a pure function from the help as data (`HelpPage`) to text. `HELP_STYLE` picks one.

```
dotnet run --project samples/Flap.Help -- --help                          # Flap's own layout
HELP_STYLE=markdown dotnet run --project samples/Flap.Help -- --help      # Markdown
HELP_STYLE=compact dotnet run --project samples/Flap.Help -- build --help # one line per argument
```

See [Write a custom help renderer](../docs/how-to/custom-help-renderer.md).

## Flap.Architecture

A todo tool laid out the recommended way: `Todo.Domain` (no reference to Flap) and `Todo.Cli`, with one vertical slice per command (`add`, `list`, `complete`), each a Flap definition, a pure mapper and a run function.

```
dotnet run --project samples/Flap.Architecture/Todo.Cli -- add "buy milk" --priority high
dotnet run --project samples/Flap.Architecture/Todo.Cli -- list
dotnet publish samples/Flap.Architecture/Todo.Cli -c Release -r osx-arm64   # Native AOT
```

See [Structure an application](../docs/how-to/structure-an-application.md).

## Flap.Demo

The host: `flap-demo`, a .NET tool (`dotnet tool install -g Flap.Demo`) with a domain project that does not reference Flap and a CLI project with a folder per command. `theme` chooses and previews themes, `view` shows JSON or YAML highlighted, and `setup` installs the default plugins (`tui`, `prompts`, `ops`) with Flap's plugin support. The plugins live under `samples/Flap.Demo.Plugins` and are described below.

```
dotnet run --project samples/Flap.Demo/Demo.Cli -- theme list
dotnet run --project samples/Flap.Demo/Demo.Cli -- view config.yaml
dotnet run --project samples/Flap.Demo/Demo.Cli -- setup
```

More in its [README](Flap.Demo/README.md); see [Write a plugin](../docs/how-to/write-a-plugin.md).

## Flap.Demo.Plugins/prompts

Every value comes from the command line when given and from a prompt (text, select, multi-select, a password asked twice, a confirm) when not, in a `wizard` (the default subcommand) and in `ask <KIND>` for one prompt on its own. Prompts draw on stderr, so stdout carries only the result. With no terminal, in CI or with `CI` set it uses defaults or fails instead of asking.

```
dotnet run --project samples/Flap.Demo.Plugins/prompts/Prompts.Cli                       # the wizard
dotnet run --project samples/Flap.Demo.Plugins/prompts/Prompts.Cli -- ask select
dotnet run --project samples/Flap.Demo.Plugins/prompts/Prompts.Cli -- -y --password s3cretpass -o json | jq .   # asks nothing
```

More in its [README](Flap.Demo.Plugins/prompts/README.md); see [Prompts](../docs/how-to/prompts.md).

## Flap.Demo.Plugins/ops

Extends the architecture sample: use cases receive ports to report progress and ask questions, and the CLI supplies console-backed ones on `Driver.group` (one spinner row per job, several at once, questions asked inside `Driver.suspend`).

```
dotnet run --project samples/Flap.Demo.Plugins/ops/Ops.Cli -- fetch --jobs 5 --fail-at 3
dotnet run --project samples/Flap.Demo.Plugins/ops/Ops.Cli -- deploy web
dotnet run --project samples/Flap.Demo.Plugins/ops/Ops.Cli -- mirror --sites 5
dotnet run --project samples/Flap.Demo.Plugins/ops/Ops.Cli -- rollout
```

More in its [README](Flap.Demo.Plugins/ops/README.md); see [Report progress and ask from use cases](../docs/how-to/report-progress-and-ask-from-use-cases.md).

## Flap.Demo.Plugins/tui

A "fleet console" over a made-up, fixed set of services, built with `Flap.Tui` through `TuiCommand.handlerWith`: a menu bar, tabs (Overview, Table, Deploy, Manifest), split panes, a sortable table, a form, highlighted YAML and JSON, a `?` help overlay, the mouse and a clean quit. `tui list` prints the fleet as a table or JSON and works anywhere; `tui` with no terminal does what `list` does. The theme is the host's, and `--ascii` switches the glyphs.

```
dotnet run --project samples/Flap.Demo.Plugins/tui/Tui.Cli                          # the UI (needs a terminal)
dotnet run --project samples/Flap.Demo.Plugins/tui/Tui.Cli -- --tab manifest --ascii
dotnet run --project samples/Flap.Demo.Plugins/tui/Tui.Cli -- list --status degraded -o json
dotnet run --project samples/Flap.Demo.Plugins/tui/Tui.Cli | cat                  # piped: prints the table instead
```

Keys: Tab moves the focus, `1`-`4` pick a tab, `/` filters the table, `?` opens the help, `q` or Ctrl+C quits. The screen is a pure `Program` tested with `Scripted.run` in `tests/Flap.Demo.Tui.Tests`. More in its [README](Flap.Demo.Plugins/tui/README.md).

## Flap.Fable

Flap under Fable: the pure `Command.tryParseWith` with an environment lookup you supply, value parsers, config text and handlers, compiled to JavaScript. It runs a fixed list of command lines and prints the results.

```
dotnet tool restore
cd samples/Flap.Fable && dotnet fable --lang js
node Program.fs.js
```

See [Use Flap with Native AOT or Fable](../docs/how-to/aot-and-fable.md).
