# Flap.Testing changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- First version. `Cli.run` runs a Flap command in memory (env, width, colour level and theme fixed; exit code, stdout, stderr and the parse back), `Cli.parse` / `parseWith` give the pure parse. `Snapshot` compares text with files and rewrites them with `FLAP_UPDATE_SNAPSHOTS=1`, with a readable line diff, colour stripped or shown as `\e` markers, stale-file detection, and ready-made snapshots of `-h` / `--help` for every command (`Snapshot.help`), errors (`Snapshot.errors`), completions and generated docs. `Cases` runs trycmd-style `*.cli` files (a command line and its expected output in one file). No test framework dependency: a failure is a `SnapshotMismatch` exception whose message is the diff.
