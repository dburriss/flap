# AGENTS.md

Flap: a clap-style, pipe-friendly CLI parser for F#. No attributes, no reflection; must stay Native AOT and Fable compatible.

## Layout
- `src/Flap` — library (targets `net10.0` and `netstandard2.1`). F# compile order matters: `Types → Arg → Value → Config → Matches → Help → Parser → CompletionModel → Complete → Completions → DocModel → Docs → Output → Dirs → ConfigFiles → Command` (see `Flap.fsproj`). `Output` and `ConfigFiles` are where `Flexi.Json` and `Flexi.Yaml` (the only package dependencies) are used.
- `src/Flap.Console` — ANSI colour package (no dependency on `Flap`; `Flap` depends on it).
- `src/Flap.Testing` — test helpers (`Cli.run`, `Snapshot`, `Cases`); framework-free, .NET only, not yet wired into `publish.sh` or the NuGet workflow.
- `tests/Flap.Tests`, `tests/Flap.Console.Tests` — xUnit v3 tests (Microsoft.Testing.Platform).
- `samples/` — example projects.

## Commands
- Build: `dotnet build flap.slnx`
- Test: `dotnet test tests/Flap.Tests`
- Build and run the tests **before** starting a change (to know the baseline) and **again after** it. Report the results of both; don't claim a change works from a build alone.
- AOT sample: `dotnet publish samples/Flap.Sample -c Release -r osx-arm64`
- Fable sample: `cd samples/Flap.Fable && dotnet fable --lang js`

## Rules
- Library is built with `--reflectionfree` and `TreatWarningsAsErrors`; don't use `%A`/`sprintf "%A"`, reflection, or APIs unavailable in Fable/netstandard2.1.
- Keep the parsing core pure (`Command.tryParse*` returns `Result`); console I/O belongs only in `Command.parse`.
- Add tests for behaviour changes; update `README.md` and the matching page in `docs/` (Diataxis layout, see `docs/index.md`) when the public API changes.

## Branching
- Work directly on `main`. Don't create branches or worktrees without asking first.
- If a change seems experimental or risky, ask permission before branching.

## Releasing
- `Flap` and `Flap.Console` are released independently, each with its own `<Version>`, `<PackageReleaseNotes>` and `CHANGELOG.md`.
- Run `./publish.sh flap` or `./publish.sh console` (`--dry-run` first): it bumps that package's `<Version>` (and `<PackageReleaseNotes>`) in its `.fsproj`, rolls its `CHANGELOG.md`, commits and tags `flap-vX.Y.Z` / `flap-console-vX.Y.Z`. Pushing the tag triggers `.github/workflows/publish-nuget.yml`, which publishes that package to NuGet via Trusted Publishing and creates a GitHub Release (needs the `NUGET_USER` secret and a nuget.org policy naming `publish-nuget.yml`).
- Release `Flap.Console` first when `Flap` needs a newer `Flap.Console` than the one on NuGet: `Flap`'s dependency version is the `Flap.Console` `<Version>` at pack time.
- CI checks the tag matches the package's `<Version>`; don't hand-edit `<Version>` or `<PackageReleaseNotes>` (`publish.sh` does).

## Commits & changelog
- Use [Conventional Commits](https://www.conventionalcommits.org/) (`feat:`, `fix:`, `docs:`, `refactor:`, `test:`, `chore:`, ...; `!` or `BREAKING CHANGE:` for breaking changes).
- Record every user- or developer-facing change in the affected package's `CHANGELOG.md` (`src/Flap/` or `src/Flap.Console/`) under `## [Unreleased]`, following [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) (Added / Changed / Deprecated / Removed / Fixed / Security).
- Don't log documentation-only changes (README, `AGENTS.md`, `CLAUDE.md`, docs, comments) in the changelog.
