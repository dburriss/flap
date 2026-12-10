# Flap.Testing changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- The package now depends on `FSharp.Core` 9.0.300 instead of the 11.0.101 that the SDK's implicit reference put in the nuspec, so a project on an older `FSharp.Core` no longer fails restore with NU1605. The library sets `DisableImplicitFSharpCoreReference` and references 9.0.300 itself.

## [0.1.0] - 2026-12-10

### Changed

- **Breaking** (with the `App` type of `Flap`): `Cli.run`, `Cli.parse`, `Cli.parseWith`, `Snapshot.help`, `errors`, `completions`, `docs`, `runFiles`, `helpFiles`, `completionFiles`, `docFiles`, `Cases.check` and `Cases.verify` take an `App` instead of a `Command` (lift one with `App.ofCommand`). The colour, theme and width of a run are now set on the app's `Look` for that run instead of rewriting the command.

### Added

- First version. `Cli.run` runs a Flap command in memory (env, width, colour level and theme fixed; exit code, stdout, stderr and the parse back), `Cli.parse` / `parseWith` give the pure parse. `Snapshot` compares text with files and rewrites them with `FLAP_UPDATE_SNAPSHOTS=1`, with a readable line diff, colour stripped or shown as `\e` markers, stale-file detection, and ready-made snapshots of `-h` / `--help` for every command (`Snapshot.help`), errors (`Snapshot.errors`), completions and generated docs. `Cases` runs trycmd-style `*.cli` files (a command line and its expected output in one file). No test framework dependency: a failure is a `SnapshotMismatch` exception whose message is the diff.
