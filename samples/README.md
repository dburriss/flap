# Samples

Runnable example projects for Flap and Flap.Console. Each one is small and covers one theme. All of them except `Flap.Fable` publish as Native AOT, and they reference the library projects in `src/`, so they always build against the code in this repository.

Run the commands from the repository root. Everything after `--` goes to the sample.

| Sample | Command | What it shows |
| --- | --- | --- |
| [Flap.Sample](#flapsample) | `sample` | A tour of most features, with a menu to run them |
| [Flap.Handlers](#flaphandlers) | `handlers` | Handlers, async, errors with exit codes, Ctrl+C, middleware |
| [Flap.Help](#flaphelp) | `helpdemo` | Custom help renderers |
| [Flap.Prompts](#flapprompts) | `prompts` | "Pass `--name` or answer the prompt" with Flap.Console prompts |
| [Flap.Architecture](#flaparchitecture) | `todo` | A recommended layout for a real app: domain and CLI projects, one slice per command |
| [Flap.Progress](#flapprogress) | `ops` | Use cases that report progress and ask questions without knowing about the console |
| [Flap.Explorer](#flapexplorer) | `explorer` | A full-screen log explorer (Flap.Tui): tabs, filter, table, level list, mouse, with a `list` command that works without a terminal |
| [Flap.Fable](#flapfable) | `fable-sample` | Flap compiled to JavaScript with Fable |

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

## Flap.Prompts

Every value comes from the command line when given and from a prompt (text, filterable select, multi-select, a password asked twice, a confirm, an editor) when not. Prompts draw on stderr, so stdout carries only the result. With no terminal, in CI or with `--no-input` it uses defaults or fails instead of asking.

```
dotnet run --project samples/Flap.Prompts                    # asks for everything
dotnet run --project samples/Flap.Prompts -- -n Devon --port 80 --region us-east-1 --feature auth --token s3cret --yes
dotnet run --project samples/Flap.Prompts -- --no-input      # never ask
```

More in its [README](Flap.Prompts/README.md); see [Prompts](../docs/how-to/prompts.md).

## Flap.Architecture

A todo tool laid out the recommended way: `Todo.Domain` (no reference to Flap) and `Todo.Cli`, with one vertical slice per command (`add`, `list`, `complete`), each a Flap definition, a pure mapper and a run function.

```
dotnet run --project samples/Flap.Architecture/Todo.Cli -- add "buy milk" --priority high
dotnet run --project samples/Flap.Architecture/Todo.Cli -- list
dotnet publish samples/Flap.Architecture/Todo.Cli -c Release -r osx-arm64   # Native AOT
```

See [Structure an application](../docs/how-to/structure-an-application.md).

## Flap.Progress

Extends the architecture sample: use cases receive ports to report progress and ask questions, and the CLI supplies console-backed ones, in two forms (a lock host for one job at a time, a mailbox host for several at once).

```
dotnet run --project samples/Flap.Progress/Ops.Cli -- fetch --jobs 5 --fail-at 3
dotnet run --project samples/Flap.Progress/Ops.Cli -- deploy web
dotnet run --project samples/Flap.Progress/Ops.Cli -- mirror --sites 5
dotnet run --project samples/Flap.Progress/Ops.Cli -- rollout
```

More in its [README](Flap.Progress/README.md); see [Report progress and ask from use cases](../docs/how-to/report-progress-and-ask-from-use-cases.md).

## Flap.Explorer

The first real client of `Flap.Tui`: a log explorer over 240 entries the sample ships with (no files, no network). `explorer tui` opens a full-screen UI through `TuiCommand.handlerWith`: tabs (Logs, Services), a filter box, a table with selection, a level list, a status line of key hints, a `?` help overlay, the mouse, and a clean quit. `explorer list` prints the same entries as a table or JSON and works anywhere; `tui` does what `list` does when stdin or stdout is not a terminal, so `explorer tui --json | jq` works. `--theme NAME` (or `EXPLORER_THEME`) and `--ascii` are global: help, errors and the UI follow them (`App.themeFlag`, `Context.Look`). Everything else (parsing, help, completions, the theme) is Flap's.

```
dotnet run --project samples/Flap.Explorer -- tui                      # the UI (needs a terminal)
dotnet run --project samples/Flap.Explorer -- tui -f auth -l warn      # start with a filter and a level
dotnet run --project samples/Flap.Explorer -- list --level error       # a table, no terminal needed
dotnet run --project samples/Flap.Explorer -- list -f billing --json
dotnet run --project samples/Flap.Explorer -- tui | cat                # piped: prints the table instead
EXPLORER_THEME=winter dotnet run --project samples/Flap.Explorer -- tui
dotnet publish samples/Flap.Explorer -c Release -r osx-arm64           # Native AOT
```

Keys: Tab moves the focus (filter, tabs, levels, table), `/` goes to the filter, `1` `2` `3` and `?` pick a tab, Up and Down or `j` and `k` move, Enter selects a row (on Services it shows that service's logs), `q` or Ctrl+C quits. The screen is a pure `Program` (`Ui.fs`) tested with `Scripted.run` in `tests/Flap.Explorer.Tests`. `EXPLORER_CRASH=update|run|pool` and the key `!` throw on purpose, to check that the terminal is handed back.

## Flap.Fable

Flap under Fable: the pure `Command.tryParseWith` with an environment lookup you supply, value parsers, config text and handlers, compiled to JavaScript. It runs a fixed list of command lines and prints the results.

```
dotnet tool restore
cd samples/Flap.Fable && dotnet fable --lang js
node Program.fs.js
```

See [Use Flap with Native AOT or Fable](../docs/how-to/aot-and-fable.md).
