# AGENTS.md

Flap: a clap-style, pipe-friendly CLI parser for F#. No attributes, no reflection; must stay Native AOT and Fable compatible.

## Layout
- `src/Flap` — library (targets `net10.0` and `netstandard2.1`). F# compile order matters: `Messages → Types → Arg → Value → Config → ParseInput → Matches → Help → ParseError → Parser → CompletionModel → Complete → Completions → DocModel → Docs → Output → Dirs → ConfigFiles → CommandCheck → AppErrors → AppParse → Blocking → Dispatch → Edge → App → Command → Plugin → PluginEnv → PluginScan → PluginIndex → PluginRun → PluginManage → Plugins` (see `Flap.fsproj`). `App` is the public module: each job has an `internal` module before it (`CommandCheck` the definition check, `AppErrors` errors and colour, `AppParse` the pure parse, `Dispatch` handlers and middleware, `Edge` the process: env, terminals, console, files) and `App` forwards to them, so a new `App.*` function gets its doc comment and signature in `App.fs` and its logic in the matching module; `Plugins` works the same way (`PluginScan` finding plugins on disk, `PluginIndex` the index, describe cache and describe step, `PluginRun` stubs and the handler that starts a plugin, `PluginManage` the `plugin` subcommand; `PluginIndex` is public only because `Plugins.IndexEntry` is its type); `Blocking` is the one place that waits on a `Task` (not possible under Fable). `Output` and `ConfigFiles` are where `Flexi.Json` and `Flexi.Yaml` (the only package dependencies) are used.
- `src/Flap.Console` — ANSI colour package (no dependency on `Flap`; `Flap` depends on it).
- `src/Flap.Testing` — test helpers (`Cli.run`, `Snapshot`, `Cases`); framework-free, .NET only (it reads and writes files), depends on `Flap`. Released as its own package.
- `src/Flap.CSharp` — C# extension methods over `Command`, `Arg`, `App` and friends, a C# twin of each F# module function (same name in PascalCase), with no F# type in its public API (`Result<T, TError>`, nullables, `IReadOnlyList`). A C# project: it is not subject to `--reflectionfree`. `Generated/` and `api/flap-api.txt` are written by `tools/Flap.CSharp.Gen` from the F# API by reflection: never edit them, run `dotnet run --project tools/Flap.CSharp.Gen` after changing the F# API (or the generator) and commit the diff. Hand-written code is in the `*.Extras.cs` partials, for what the generator can't express. `tests/Flap.CSharp.Tests` fails if the generated files are stale, if an F# function has no C# twin (add it to the generator, or an `excluded` entry with a reason), if a public member mentions a `Microsoft.FSharp` type, or if the C# sample (`samples/Flap.CSharp.Handlers`) and its F# twin differ in output. Released as its own package (`./publish.sh csharp`, tag `flap-csharp-vX.Y.Z`).
- `tests/Flap.Tests`, `tests/Flap.Console.Tests` — xUnit v3 tests (Microsoft.Testing.Platform). `Flap.Tests` uses `Flap.Testing` (see Rules).
- `samples/` — example projects.
- `skills/flap/SKILL.md` — the agent skill for users of this library, so an agent can use Flap effectively in their own projects. It is not guidance for working on this repository; follow this file for that.

## Commands
- Build: `dotnet build flap.slnx`
- Test: `dotnet test tests/Flap.Tests`
- Build and run the tests **before** starting a change (to know the baseline) and **again after** it. Report the results of both; don't claim a change works from a build alone.
- AOT sample: `dotnet publish samples/Flap.Sample -c Release -r osx-arm64`
- Fable sample: `cd samples/Flap.Fable && dotnet fable --lang js`

## Rules
- Library is built with `--reflectionfree` and `TreatWarningsAsErrors`; don't use `%A`/`sprintf "%A"`, reflection, or APIs unavailable in Fable/netstandard2.1.
- Keep the parsing core pure (`App.tryParse*` and `Command.tryParse*` return `Result`); console I/O belongs only in `App.parse` / `Command.parse` and the `run` edge.
- Settings only the root has belong on `App` (`AppOptions` for what the author fixes, `Look` for how it is drawn), never on `Command`: a subcommand must not be able to carry them. A new root-only setting is an `App` field and an `App` function, and `App.check` validates it.
- Dogfood `Flap.Testing` when testing Flap itself: run commands with `Cli.run` (fixed env, width, colour, theme; never read the process environment) and pin help, errors, completions and generated docs with `Snapshot.help` / `errors` / `completions` / `docs` or `*.cli` case files (`Cases`) in `tests/Flap.Tests/snapshots/`, instead of hand-written string assertions, wherever that reads more clearly. Keep small targeted assertions for a specific rule. To accept new output run `FLAP_UPDATE_SNAPSHOTS=1 dotnet test tests/Flap.Tests`, then review the `git diff` of the snapshot files before committing; never leave the variable set when checking that tests pass. Keep `Flap.Testing`'s surface small: add a helper only when several use cases need it, and check any addition with the user first. If the helpers can't express a test, say so and ask before adding anything; meanwhile write the test with a local helper in the test project. When an addition is agreed, update its docs and changelog. Tests run in parallel: don't mutate process-wide state such as environment variables.
- Add tests for behaviour changes; update `README.md` and the matching page in `docs/` (Diataxis layout, see `docs/index.md`) when the public API changes.

## Branching
- Work directly on `main`. Don't create branches or worktrees without asking first.
- If a change seems experimental or risky, ask permission before branching.

## Releasing
- `Flap`, `Flap.Console`, `Flap.Testing`, `Flap.CSharp`, `Flap.Tui` and `Flap.Plugins.Dotnet` are released independently, each with its own `<Version>`, `<PackageReleaseNotes>` and `CHANGELOG.md`.
- Run `./publish.sh flap`, `./publish.sh console`, `./publish.sh testing`, `./publish.sh csharp` or `./publish.sh tui` (`--dry-run` first): it bumps that package's `<Version>` (and `<PackageReleaseNotes>`) in its `.fsproj`, rolls its `CHANGELOG.md`, commits and tags `flap-vX.Y.Z` / `flap-console-vX.Y.Z` / `flap-testing-vX.Y.Z` / `flap-csharp-vX.Y.Z` / `flap-tui-vX.Y.Z`. Pushing the tag triggers `.github/workflows/publish-nuget.yml`, which publishes that package to NuGet via Trusted Publishing and creates a GitHub Release (needs the `NUGET_USER` secret and a nuget.org policy naming `publish-nuget.yml`).
- Release `Flap.Console` first when `Flap` needs a newer `Flap.Console` than the one on NuGet: `Flap`'s dependency version is the `Flap.Console` `<Version>` at pack time. Likewise release `Flap` first when `Flap.Testing` or `Flap.CSharp` needs a newer `Flap` (its dependency is the `Flap` `<Version>` at pack time); `Flap.Tui` depends on both `Flap` and `Flap.Console` the same way.
- The demo set is the exception: one release, one shared version, `./publish.sh demo` (tag `flap-demo-vX.Y.Z`). How it is built and released is in `samples/Flap.Demo/README.md`; its changelog is `samples/Flap.Demo/CHANGELOG.md`.
- Release order: `Flap.Console`, `Flap`, then `Flap.CSharp`, `Flap.Tui`, `Flap.Plugins.Dotnet` (each needs the released `Flap`; `Flap.Tui` also `Flap.Console`), then `demo` last: the host installs its plugins from NuGet and from the release of its own tag, and depends on the released `Flap` and `Flap.Plugins.Dotnet`.
- `./publish.sh <package> --dry-run` only prints what would change (the version, release notes, the synced files, the git commands); it skips the build, tests, file writes and git, so it does not prove the binaries build. The demo binaries and the Trusted Publishing push can only be verified by a real tag push (a `-beta` tag is a prerelease). Locally, run `scripts/pack-demo-plugin.sh <prompts|ops> <rid>` and `dotnet pack` the two demo tools to an output folder outside the repo.
- CI checks the tag matches the package's `<Version>`; don't hand-edit `<Version>` or `<PackageReleaseNotes>` (`publish.sh` does).

## Commits & changelog
- Use [Conventional Commits](https://www.conventionalcommits.org/) (`feat:`, `fix:`, `docs:`, `refactor:`, `test:`, `chore:`, ...; `!` or `BREAKING CHANGE:` for breaking changes).
- Record every user- or developer-facing change in the affected package's `CHANGELOG.md` (`src/Flap/`, `src/Flap.Console/`, `src/Flap.Testing/`, `src/Flap.CSharp/`, `src/Flap.Tui/`, `src/Flap.Plugins.Dotnet/` or, for the demo set, `samples/Flap.Demo/`) under `## [Unreleased]`, following [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) (Added / Changed / Deprecated / Removed / Fixed / Security).
- Don't log documentation-only changes (README, `AGENTS.md`, `CLAUDE.md`, docs, comments) in the changelog.
