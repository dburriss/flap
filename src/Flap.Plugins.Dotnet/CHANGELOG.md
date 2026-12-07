# Flap.Plugins.Dotnet changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- First version. `GitHub.installer` (and `GitHub.github`, with `GitHub.defaults`) installs a plugin from a GitHub release: `app plugin install gh:owner/app-foo [--pin TAG]`. It picks the release asset built for the host's OS and CPU (a plain file, a `.zip` or a `.tar.gz`) and sends `GITHUB_TOKEN` when set.
