# Changelog

All notable changes to `Flap.Demo.Tui` are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Added
- `flap-demo-tui`, a .NET tool and `flap-demo` plugin (`nuget:Flap.Demo.Tui`): a full-screen fleet console built with
  `Flap.Tui`. Tabs for an overview (list and detail side by side, stacked when narrow), a sortable, filterable table
  with several rows to choose, a deploy form checked by the domain with the plan in a dialog, and each service's
  manifest highlighted as YAML or JSON. A menu bar (F10, Alt+F/V/H, mouse), a scrolling `?` help, the mouse on
  everywhere, hints that follow the focus, the host's theme, `--ascii`, and `tui list` (also what it prints without a
  terminal).
