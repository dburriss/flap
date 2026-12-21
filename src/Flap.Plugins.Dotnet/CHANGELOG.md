# Flap.Plugins.Dotnet changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.2.0] - 2026-12-21

### Added

- `gh:owner/repo#plugin` and `ghcli:owner/repo#plugin` name the plugin to install from a release that holds several (`app plugin install gh:acme/tools#foo` installs `app-foo`), so `--name` is no longer needed for it. The `#plugin` is kept in the recorded source, so `upgrade` installs the same plugin again.

## [0.1.1] - 2026-12-13

### Changed

- `GitHub.installer` is built on the reworked `Installer` (id `github`): it plans the plugin name from the repository name, reports the release tag as the version, and is recorded in the index so `upgrade` finds it by id. Behaviour is otherwise unchanged. Needs the `Flap` version with `Installer.create`.

### Added

- `GitHubCli.installer` (and `GitHubCli.gh`, with `GitHubCli.defaults`) installs a plugin from a GitHub release with the `gh` CLI: `app plugin install ghcli:owner/app-foo [--pin TAG]` (id `gh`). It reads the release with `gh release view` and downloads the asset with `gh release download`, so `gh`'s login, `GH_HOST` and rate limit apply and no token is read or sent; it shares the asset choice, unpacking and recorded version with `GitHub.installer`, whose behaviour is unchanged. It reports a missing `gh` and shows `gh`'s exit code and stderr when it fails.
- `NuGet.installer` (and `NuGet.nuget`, with `NuGet.defaults`) installs a plugin from a NuGet .NET tool package: `app plugin install nuget:Acme.Tool[@feed] [--pin VERSION]` (id `nuget`). It runs `dotnet tool update --tool-path` into the plugin's folder, so it needs the .NET SDK, finds the shim whatever the tool's command is called, reports the installed version, and `remove` runs `dotnet tool uninstall`.
- First version. `GitHub.installer` (and `GitHub.github`, with `GitHub.defaults`) installs a plugin from a GitHub release: `app plugin install gh:owner/app-foo [--pin TAG]`. It picks the release asset built for the host's OS and CPU (a plain file, a `.zip` or a `.tar.gz`) and sends `GITHUB_TOKEN` when set.
