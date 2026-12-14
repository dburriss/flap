# Changelog

All notable changes to the demo set are recorded here: the `flap-demo` host (`Flap.Demo`), its plugin `Flap.Demo.Tui`
and the `flap-demo-prompts` and `flap-demo-ops` binaries. They share one version and one release (tag `flap-demo-vX.Y.Z`). The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

## [0.2.0] - 2026-12-14

### Added
- `flap-demo-prompts ask toggle` tries the new `Ask.toggle` prompt: a Yes/No choice drawn as two labels (Delete / Keep)
  with the highlight moved by the arrow keys.
- `flap-demo view` shows Markdown (`.md`, `.markdown`, or `--format markdown`, which stdin needs since it is only
  guessed as JSON or YAML), highlighted in the theme with `MarkdownHighlight`.
- `flap-demo tui` has a fifth tab, Guide (`5`, Alt+G, `--tab guide`): a short guide to using the console, written in
  Markdown and shown in a `DocView` highlighted with `MarkdownHighlight`.

## [0.1.0] - 2026-12-13

### Added
- `flap-demo`, a .NET tool touring Flap: `theme` (choose a theme with a live preview; `list`, `set` and `preview`
  without a prompt; saved and passed on to plugins), `view` (JSON and YAML highlighted in the theme, plain when piped)
  and `setup` (install the default plugins `tui`, `prompts` and `ops` through `plugin install`, with a spinner per
  plugin and a progress bar).
- `flap-demo-tui`, a .NET tool and `flap-demo` plugin (`nuget:Flap.Demo.Tui`): a full-screen fleet console built with
  `Flap.Tui`. Tabs for an overview (list and detail side by side, stacked when narrow), a sortable, filterable table
  with several rows to choose, a deploy form checked by the domain with the plan in a dialog, and each service's
  manifest highlighted as YAML or JSON. A menu bar (F10, Alt+F/V/H, mouse), a scrolling `?` help, the mouse on
  everywhere, hints that follow the focus, the host's theme, `--ascii`, and `tui list` (also what it prints without a
  terminal).
- `flap-demo-prompts`, a `flap-demo` plugin (`gh:dburriss/flap`, a native binary on the GitHub Release): an onboarding
  `wizard` (the default subcommand) and `ask <text|password|confirm|select|multiselect>`, showing the `Flap.Console`
  line-mode input, a spinner, a progress bar, and text, JSON or YAML output.
- `flap-demo-ops`, a `flap-demo` plugin (`ghcli:dburriss/flap`, a native binary on the GitHub Release): `fetch`,
  `deploy`, `mirror` and `rollout`, showing progress bars, spinners, questions and structured output reported from
  use cases through ports.
