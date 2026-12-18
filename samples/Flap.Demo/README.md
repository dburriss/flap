# Flap.Demo

`flap-demo` is a tour of [Flap](https://github.com/dburriss/flap), the F# command line parser, as a .NET tool.

```
dotnet tool install -g Flap.Demo
flap-demo setup            # install the default plugins: tui, prompts and ops
flap-demo theme            # choose a theme, previewing each one as you move to it
flap-demo view README.md   # JSON, YAML or Markdown, highlighted in the theme (plain when piped)
```

- `theme list`, `theme set <THEME>` and `theme preview [THEME...]` work without a prompt. The theme is saved in
  `~/.config/flap-demo/settings` and passed on to plugins; `FLAP_DEMO_THEME` overrides it for one run.
- `setup` installs each default plugin with `flap-demo plugin install`, showing a spinner per plugin and a bar across
  them: `tui` is a NuGet tool (it needs the .NET SDK), `prompts` a GitHub release, and `ops` a GitHub release fetched
  with the `gh` CLI (it needs `gh auth login`). `flap-demo plugin list`, `upgrade` and `uninstall` manage them afterwards.

The source is in `samples/Flap.Demo`: a domain project with no reference to Flap, and a CLI project with a folder per
command.

## Releasing

The demo set is released as one set: one release, `./publish.sh demo` (tag `flap-demo-vX.Y.Z`, one shared `<Version>` in `samples/Flap.Demo/Version.props`, one changelog `samples/Flap.Demo/CHANGELOG.md`). Pushing the tag makes `publish-nuget.yml` build the Native AOT binaries of the `prompts` and `ops` plugins (a matrix job per plugin and OS, packed by `scripts/pack-demo-plugin.sh`), publish the NuGet tools `Flap.Demo` and `Flap.Demo.Tui`, and create one GitHub Release holding the two `.nupkg` files and the binaries. Binary assets are named `flap-demo-<plugin>-<os>-<arch>.tar.gz` (`.zip` for `win`) with os `osx`/`linux`/`win` and arch `arm64`/`x64` (`osx-arm64`, `linux-x64`, `win-x64`), each holding only an executable named `flap-demo-<plugin>` (`.exe` on Windows); `Flap.Plugins.Dotnet`'s `gh:` and `ghcli:` installers choose by those words and the plugin's file name, so keep the names. The host pins its plugins to this tag and version (`DefaultPlugins.Version`, which is `Host.Version`, and the plugins' `Command.version`); `publish.sh demo` rewrites them with `Version.props`, and `Flap.Demo.Tests` `VersionTests` fails when they differ.
