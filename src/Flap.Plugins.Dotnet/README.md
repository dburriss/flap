# Flap.Plugins.Dotnet

Plugin installers for [Flap](https://github.com/dburriss/flap) apps that need .NET: from a GitHub release (it downloads and unpacks files, which `Flap` itself does not do) or from a NuGet tool package (it runs the `dotnet` CLI).

```fsharp
open Flap.Plugins.Dotnet

let host =
    PluginHostOptions.create "app"
    |> PluginHostOptions.installers [ GitHub.github; GitHubCli.gh; NuGet.nuget; Installer.localFile ]
```

```
app plugin install gh:owner/app-foo            # the latest release
app plugin install gh:owner/app-foo --pin v1.2 # the release tagged v1.2
app plugin upgrade foo
```

The installer has the id `github`, which the host records in the plugin index (`upgrade` uses it); the plugin is named after the repository without the `app-` prefix, or whatever `--name` says. The release tag is recorded as the version when the plugin does not describe one. The release asset whose name has your OS and CPU in it (`linux-x64`, `osx-arm64`, `win-x64`, ...) is used; it may be a plain file, a `.zip` or a `.tar.gz`. Set `GITHUB_TOKEN` for private repositories.

## GitHub releases with the `gh` CLI

```
app plugin install ghcli:owner/app-foo            # the latest release
app plugin install ghcli:owner/app-foo --pin v1.2 # the release tagged v1.2
```

The same releases and assets, but `gh release view` and `gh release download` do the work, so prefer it for private repositories, GitHub Enterprise (`GH_HOST`) or when you are logged in with `gh` already; no token is read or sent by the installer. It needs `gh` on the PATH (https://cli.github.com) and logged in; when it is not, the error says so, with `gh`'s own message. The installer has the id `gh` and its own prefix, `ghcli:`, so it can be listed next to `GitHub.github` (`gh:`). `GitHubCli.Options` holds the `gh` to run.

## NuGet tools

```
app plugin install nuget:Acme.Tool                 # the latest version, from nuget.org
app plugin install nuget:Acme.Tool --pin 1.2.0     # that version
app plugin install nuget:Acme.Tool@https://feed.example/v3/index.json
app plugin upgrade acme-tool
app plugin uninstall acme-tool
```

The installer has the id `nuget`. It needs the .NET SDK: it runs `dotnet tool update --tool-path <plugin folder>` (so the tool lives in the plugin's own folder and nothing is installed globally) and the plugin is the shim `dotnet` creates, whatever the tool's command is called. The plugin is named after the package in lower case with `.` as `-` (`Acme.Tool` is `acme-tool`), or whatever `--name` says; the package version is recorded as the version when the plugin does not describe one. `--pin` is the package version. `remove` runs `dotnet tool uninstall`. `NuGet.Options` holds the `dotnet` to run and the default feed.
