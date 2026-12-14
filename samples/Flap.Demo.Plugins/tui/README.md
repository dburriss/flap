# tui: the full-screen plugin

`flap-demo-tui` is a plugin for the `flap-demo` host (`flap-demo tui`). It is a small "fleet console" over a made-up, fixed set of services, built with `Flap.Tui`: a menu bar, tabs, split panes, a sortable table, a form and highlighted YAML and JSON, a guide in highlighted Markdown, with the mouse on.

It follows the [architecture sample](../../Flap.Architecture): `Tui.Domain` holds the data and the decisions with no reference to Flap, `Tui.Cli` is one slice per command with typed `Arg` keys and a pure `map`, `Deps` is built once in `main`, and `main` is one line.

## Run it

```
flap-demo plugin install nuget:Flap.Demo.Tui     # or: flap-demo setup
flap-demo tui                                    # the console
flap-demo tui --tab manifest --ascii             # start on a tab, ASCII glyphs and borders
flap-demo tui list --status degraded -o json     # the fleet as text, no terminal needed
flap-demo tui | cat                              # no terminal: prints the table that `list` prints
flap-demo theme set winter && flap-demo tui      # the host's theme restyles the UI

dotnet run --project samples/Flap.Demo.Plugins/tui/Tui.Cli               # standalone, without the host
```

## What is on screen

| Tab | What it shows |
|---|---|
| 1 Overview | The services on the left, the one under the cursor in detail on the right (stacked below 60 columns). Enter goes to the detail, Esc comes back. |
| 2 Table | A sortable `TableView` (`<` `>` `r`, or click a header) with a filter box (`/`), several rows to choose (Space, Ctrl+A, click the box) and a line with the counts. Enter, or a second click, opens a row. |
| 3 Deploy | A `Form` (services, version, canary, Deploy, Cancel) with the regions as a multi-select `Picker` beside it. The domain checks the request (`PlanDeploy.check`) and its messages are the form's; the plan opens in a dialog. |
| 4 Manifest | The selected service's manifest in a `DocView`, highlighted with `YamlHighlight` or `JsonHighlight` in the theme. `f` (or a click) switches the format, Left and Right the service. |
| 5 Guide | A short guide to using the console, written in Markdown (`GuideTab.text`) and shown in a `DocView`, highlighted with `MarkdownHighlight` in the theme. It scrolls like the manifest. |

Everywhere: `q` quits (not while typing in a field), Ctrl+C always quits (exit code 130), `?` opens the help (it scrolls when the terminal is short), `1`-`5` or Alt+O/T/D/M/G switch tabs, Tab and Shift+Tab move between panes, Esc backs out one level, F10 or Alt+F/V/H opens the menu, `d` deploys the selection, `m` shows its manifest. The status line starts with `q quit` and `? help`, then says what the focused pane's keys do, and its left side says what the last action did.

## Exit codes

| Code | Meaning |
|---|---|
| 0 | `q` or a closed stdin, or `list` / the no-terminal fallback printed its table |
| 1 | An unexpected failure (`error: ...` on stderr, after the terminal is restored) |
| 2 | Invalid input (a usage error) |
| 130 | Ctrl+C, typed or as SIGINT |
| 143 | SIGTERM |

## Layout

```
Tui.Domain/                  no reference to Flap
  Shared.fs                  Status, Service, the Fleet port, Regions, Version
  Fleet/SampleFleet.fs       the made-up fleet (the same every run)
  Fleet/Browse.fs            columns, sorting, filtering, summary, a service's facts and advice
  Manifest/Manifest.fs       a service's manifest as YAML or JSON text
  Deploy/PlanDeploy.fs       check a deploy request, plan the rollout

Tui.Cli/                     references Tui.Domain, Flap and Flap.Tui; builds flap-demo-tui
  Args.fs                    --status, --output
  Deps.fs                    Deps (the fleet, stdout's width), built once by Deps.system
  List/ListCli.fs            `tui list`, also the no-terminal fallback
  Console/Model.fs           the UI's model, the components' options, drawing helpers
  Console/Overview.fs        each tab: its region, keys, mouse and hints in one place
  Console/TableTab.fs
  Console/DeployTab.fs
  Console/ManifestTab.fs
  Console/GuideTab.fs
  Console/Ui.fs              menu, dialogs, the program-wide keys, layout, view, the Program
  Console/ConsoleCli.fs      the root's handler: TuiCommand.handlerWith, --tab, --ascii
  Cli.fs                     Cli.root deps: the slices and App.pluginAnyHost
  Program.fs                 one line

tests/Flap.Demo.Tui.Tests    domain tests, UI tests on Scripted.run (keys, mouse, sizes, snapshots),
                             CLI tests with Flap.Testing (Cli.run, Snapshot.help/errors)
```

### Details worth copying

- **Focus starts on the content.** The list on Overview, the rows on Table, the Deploy button on Deploy (the form is filled in for the selection, so the program's keys keep working until you Tab or click into a field), the document on Manifest and Guide.
- **One routing order** (`Ui.onKey`): an open dialog, an open menu, the menu's keys, Alt+letter for a tab, Tab and Shift+Tab, the program's shortcuts (only when `Focus.isShortcut` says the key is not text for a field), then the focused pane through its tab's `onKey`. The mouse goes to an open dialog or menu, then to what is under it (`Region.place` of the same layout `view` draws).
- **Every action shows a result**: the detail pane, a dialog, or a note on the status line.
- **The theme is the host's.** `App.pluginAnyHost` takes it from the contract and `Context.Look` carries it; the UI draws with that `Look` (`--ascii` only changes its glyphs).

## Publish it

`Tui.Cli` is a framework-dependent .NET tool (`PackAsTool`, `ToolCommandName` `flap-demo-tui`, `PackageId` `Flap.Demo.Tui`), which the host installs with its NuGet installer:

```
dotnet pack samples/Flap.Demo.Plugins/tui/Tui.Cli -c Release -o ./out
dotnet tool install Flap.Demo.Tui --tool-path ./tools --add-source ./out    # what `plugin install nuget:` does
```
