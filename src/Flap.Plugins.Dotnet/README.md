# Flap.Plugins.Dotnet

Plugin installers for [Flap](https://github.com/dburriss/flap) apps that need .NET (they download and unpack files, which `Flap` itself does not do).

```fsharp
open Flap.Plugins.Dotnet

let host =
    PluginHostOptions.create "app"
    |> PluginHostOptions.installers [ GitHub.github; Installer.localFile ]
```

```
app plugin install gh:owner/app-foo            # the latest release
app plugin install gh:owner/app-foo --pin v1.2 # the release tagged v1.2
app plugin upgrade foo
```

The installer has the id `github`, which the host records in the plugin index (`upgrade` uses it); the plugin is named after the repository without the `app-` prefix, or whatever `--name` says. The release tag is recorded as the version when the plugin does not describe one. The release asset whose name has your OS and CPU in it (`linux-x64`, `osx-arm64`, `win-x64`, ...) is used; it may be a plain file, a `.zip` or a `.tar.gz`. Set `GITHUB_TOKEN` for private repositories.
