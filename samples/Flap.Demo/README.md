# Flap.Demo

`flap-demo` is a tour of [Flap](https://github.com/dburriss/flap), the F# command line parser, as a .NET tool.

```
dotnet tool install -g Flap.Demo
flap-demo setup            # install the default plugins: tui, prompts and ops
flap-demo theme            # choose a theme, previewing each one as you move to it
flap-demo view config.yaml # JSON or YAML, highlighted in the theme (plain when piped)
```

- `theme list`, `theme set <THEME>` and `theme preview [THEME...]` work without a prompt. The theme is saved in
  `~/.config/flap-demo/settings` and passed on to plugins; `FLAP_DEMO_THEME` overrides it for one run.
- `setup` installs each default plugin with `flap-demo plugin install`, showing a spinner per plugin and a bar across
  them: `tui` is a NuGet tool (it needs the .NET SDK), `prompts` a GitHub release, and `ops` a GitHub release fetched
  with the `gh` CLI (it needs `gh auth login`). `flap-demo plugin list`, `upgrade` and `remove` manage them afterwards.

The source is in `samples/Flap.Demo`: a domain project with no reference to Flap, and a CLI project with a folder per
command.
