# Plan: Flap.Cli (`flap`), a gum-style tool for shell scripts

## Context
`Flap.Console` already has prompts (`Ask.*`), tables, panels, trees, charts, banners, calendars, highlighters, spinners, progress, themes and colour/glyph detection, but only as an F# library. Flap.Cli exposes them as one executable (`flap`) so a shell script can ask a question or draw a table with one line. The aim is the same job as gum, with three differences that come from the library: themes (`Theme.all`), strict no-colour/ASCII fallbacks (`NO_COLOR`, `TERM=dumb`, `GlyphSet`), and prompts that behave sensibly when no terminal exists (`NonInteractive`).

Decisions made: lives in `src/Flap.Cli`, released as a dotnet tool plus Native AOT binaries, executable named `flap`, first version includes prompts, display, spin and progress.

## The script contract (the thing to get right)
- **stdout carries only the result**; every prompt, spinner and bar draws on stderr (`Ask.system ()` and `Terminal.stderr ()` already do this). `x=$(flap choose a b c)` just works.
- **Exit codes**: 0 ok; 1 failure; 2 usage (Flap's own); 130 cancelled (Ctrl+C/Esc); 3 no terminal and no default (a distinct code so scripts can branch). `flap confirm` exits 0 for yes and 1 for no, usable in `if`.
- **Global options on the root** (root-only settings, per CLAUDE.md, so they belong on `App`/`Look`, not on subcommands): `--theme NAME` (env `FLAP_THEME`; `flap theme list|preview` to choose), `--no-color` (plus `NO_COLOR`, already honoured by `Capability.colourLevel`), `--ascii`, `--width N`, `--non-interactive` (env `FLAP_NON_INTERACTIVE`).
- **Non-interactive** (the differentiator): every prompt takes `--default`. With no terminal or `--non-interactive`, it prints the default and exits 0, or exits 3 with a one-line error if there is none; `--fail-if-no-tty` flips that to always fail. Passwords never take a default. This maps to `Ask.withNonInteractive` (`UseDefault`/`Fail`); `Ask` mode (answers piped in one per line) is also available as `--answers-from-stdin`, which makes scripted prompts testable.
- **Data in on stdin, one item per line**, for `choose`, `filter`, `table`, `list`, `tree`, `bar`, `sparkline`, `json`/`yaml`/`markdown`, `format`, `progress`. Positional arguments are accepted as an alternative for short lists.
- Display commands are decorative: when stdout is not a terminal they emit the same text with no colour (the library's `renderThemed` with `NoColour`), so `flap table | less` and `flap table > file` are clean.

## Commands (v1)
| Group | Commands | Library piece |
|---|---|---|
| Prompts | `input`, `password`, `confirm`, `toggle`, `choose` (`--multi`), `filter` (choose with filtering on), `write` (editor) | `Ask.text/password/confirm/toggle/select/multiSelect/editor` and their `withDefault/withValidation/withFilter/withPageSize` |
| Display | `table` (CSV/TSV/`--sep`), `panel`, `tree`, `list`, `rule`, `banner` (FIGlet), `bar`, `sparkline`, `calendar`, `format` (markup), `json`, `yaml`, `markdown`, `style` | `Table`, `Panel`, `Tree`, `Bullets`, `Divider`, `Figlet`, `BarChart`, `Sparkline`, `Calendar`, `Markup`, `*Highlight`, `Style` |
| Activity | `spin -- CMD ARGS...` (runs a command under a spinner, passes its stdout through, returns its exit code), `progress` (reads `N/TOTAL` or a percentage per line from stdin and draws a bar/line template; `--total`, `--template`), `track` (wrap stdin lines with a bar, tqdm style) | `Driver.start`, `Driver.progress`, `Driver.track`, `Line.ofTemplate` |
| Meta | `theme list|preview`, `completions SHELL`, `docs` | Flap's built-in completion and docs generation |

## Known gap to resolve first (spike)
`TerminalInput.system ()` reads keys with `Console.ReadKey` from stdin. `ls | flap choose` has stdin as the data, so keys must come from the controlling terminal (`/dev/tty`; `CONIN$` on Windows). Before building `choose`/`filter`:
1. Write a failing test and a small spike for a `TerminalInput` over `/dev/tty`. Prefer reusing `Flap.Tui`'s `Decoder` and `RawMode` (they already decode arrows/keys from bytes and handle raw mode and restore) to turn bytes into `Flap.Console.Key` (`KeyPress.toKey`). Check that this works under AOT.
2. If it belongs in the library, propose it as a `Flap.Console` addition (`TerminalInput.tty`) and check with the user before adding public API; otherwise keep it internal to Flap.Cli.

## Structure (follows the repo's conventions)
- `src/Flap.Cli/Flap.Cli.fsproj`: `net10.0`, `PublishAot`, `InvariantGlobalization`, `--reflectionfree`, `TreatWarningsAsErrors`, `PackAsTool` with `ToolCommandName` `flap`, own `<Version>`/`<PackageReleaseNotes>`/`CHANGELOG.md`. References `Flap`, `Flap.Console`, `Flap.Tui` (only if the spike uses its decoder).
- One folder per command group, each file holding the Flap definition, the mapper and the handler (same slice layout as `samples/Flap.Demo.Plugins/prompts/Prompts.Cli`): `Prompts/`, `Display/`, `Activity/`, `Meta/`, plus `Env.fs` (builds terminal from flags/env: theme, colour level, glyphs, width) and `Program.fs` (Ctrl+C handling copied from the prompts plugin: restore cursor, exit 130).
- Ports for the console, stdin and process launching are injected so handlers are testable with `Cli.run` and a fixed env, width and theme (never the process environment).
- No `sprintf`/`%A` (AOT crash, see memory), no reflection.

## Tests (test-first, per project memory)
`tests/Flap.Cli.Tests` (xUnit v3, uses `Flap.Testing`, added to `flap.slnx`), written before each command:
- `*.cli` case files and `Snapshot.help/errors/completions/docs` for help, errors and every display command at fixed width, in plain and a themed colour level, and with `--ascii`.
- Prompt tests with scripted `TerminalInput` and with `--answers-from-stdin`; non-interactive matrix (default present/absent, `--fail-if-no-tty`, password).
- Contract tests: stdout vs stderr separation, exit codes, `--no-color`/`NO_COLOR` produce no escape sequences.
- An end-to-end shell script test against the published AOT binary (see Verification).

## Release and docs
- `scripts/publish.fsx`, `publish.sh` and `choose-package.fsx` get a `cli` package (`./publish.sh cli`, tag `flap-cli-vX.Y.Z`, between Flap.Tui and plugins-dotnet in the release order); `.github/workflows/publish-nuget.yml` gets the tag filter, a NuGet pack and an AOT binary matrix (osx-arm64, osx-x64, linux-x64, linux-arm64, win-x64) reusing the packing approach of `scripts/pack-demo-plugin.sh`, with assets named `flap-<os>-<arch>.tar.gz` (`.zip` for win).
- Docs (Diataxis): how-to `docs/how-to/script-with-flap-cli.md` (recipes: pick a branch, confirm a deploy, spinner around a build, CI usage), reference page for commands/options/exit codes, link from `docs/index.md` and `README.md`; add the package to the layout list in `AGENTS.md`/`CLAUDE.md` and the release lists. Changelog in `src/Flap.Cli/CHANGELOG.md`.
- Conventional commits, committed directly on `main`; commit each verified slice before starting the next.

## Order of work
1. Baseline: `dotnet build flap.slnx` and `dotnet test tests/Flap.Tests` (report results).
2. Project skeleton, root app with global options, `theme list`, snapshot of `--help` (failing test first).
3. Spike and implement the `/dev/tty` key source.
4. Prompts (`confirm`, `input`, `password`, `toggle`, `choose`, `filter`, `write`) with the non-interactive matrix.
5. Display commands, then `spin`, `progress`, `track`.
6. `completions`/`docs`, packaging and release wiring, docs.
7. Re-run the full build and tests; run the AOT publish and the script test.

## Work breakdown
Each item is rated **Easy** (follows an existing pattern, little judgement), **Average** (some design or edge cases) or **Difficult** (unknowns, platform behaviour, AOT risk, or a decision every other item depends on). The rating picks the model (see Model assignment).

| # | Work item | Depends on | Rating |
|---|---|---|---|
| W1 | Baseline build and tests, report results | none | Easy |
| W2 | Project skeleton: `Flap.Cli.fsproj` (AOT, reflection-free, tool packing), test project, `flap.slnx` entries, root `App` with global options, `--help` snapshot | W1 | Easy |
| W3 | `Env.fs`: terminal from flags and env (theme, colour level, glyphs, width, non-interactive), injected ports (console, stdin, process), `Program.fs` Ctrl+C and exit codes 0/1/2/3/130 | W2 | Difficult |
| W4 | `theme list` / `theme preview` | W3 | Easy |
| W5 | Spike: `/dev/tty` key source (`CONIN$` on Windows) using `Flap.Tui`'s `Decoder`/`RawMode`, checked under AOT | W3 | Difficult |
| W6 | Simple prompts: `confirm`, `input`, `password`, `toggle` plus the non-interactive matrix (`--default`, `--fail-if-no-tty`, `--answers-from-stdin`, no default for passwords) | W3 | Difficult |
| W7 | List prompts: `choose` (`--multi`), `filter`, data on stdin and keys from the tty | W5, W6 | Average |
| W8 | `write` (editor prompt) | W6 | Average |
| W9 | Display, text group: `panel`, `rule`, `banner`, `style`, `format`, `list` | W3 | Easy |
| W10 | Display, data group: `table` (CSV/TSV/`--sep`, header on/off), `tree` (indented input), `bar`, `sparkline`, `calendar` | W3 | Average |
| W11 | Display, highlighters: `json`, `yaml`, `markdown` | W3 | Easy |
| W12 | `spin -- CMD ARGS...` (stdout passed through, exit code returned, signals forwarded, spinner on stderr) | W3 | Difficult |
| W13 | `progress` and `track` | W3 | Average |
| W14 | `completions SHELL`, `docs` with snapshots | W2 | Easy |
| W15 | Release wiring: `publish.fsx`, `publish.sh`, `choose-package.fsx`, workflow tag filter, NuGet pack, AOT binary matrix and archives | W2 | Average |
| W16 | Docs: how-to recipes, reference page, `docs/index.md`, `README.md`, `AGENTS.md`/`CLAUDE.md` lists, `CHANGELOG.md` | W6–W14 | Average |
| W17 | Final verification: full build and tests, AOT publish, script test against the published binary, no-tty and `CI=1` runs | all | Difficult |

Critical path: W1 → W2 → W3 → W5 → W7 → W17. W9–W14 can run alongside W5–W8 once W3 is in.

## Model assignment
Edit these three lines to change which model does which rating:

- **Easy:** `haiku`
- **Average:** `sonnet`
- **Difficult:** `opus`

## How the work is run
- Every work item is done by a subagent, using the model for its rating above. The subagents work unsupervised: nobody watches or steers them while they run.
- A subagent may make assumptions to keep going when they are small and cause no damage (a name, a default, a file layout that follows existing conventions). It records each assumption in its final report.
- A subagent stops and reports instead of guessing when it is stuck (the same failure after a few honest attempts, or no clear way forward), or when a choice is large or hard to undo: public API in `Flap.Console` or `Flap`, `Flap.Testing` additions, deleting or rewriting existing code outside `src/Flap.Cli` and `tests/Flap.Cli.Tests`, changes to release scripts beyond adding the `cli` package, anything that pushes, tags or publishes, branches or worktrees.
- Each subagent follows CLAUDE.md: test first, run the build and tests before and after, and commit its verified slice with a conventional commit before it finishes. It never pushes.
- Agents share one working tree on `main`, and all of them touch `Flap.Cli.fsproj` (compile order) and the snapshots folder. Run at most two at a time, on separate command folders, and start the next only after the previous one has committed. Good pairs after W3: W5 with W9, W6 with W10/W11, W7 with W12, W13 with W14.

## Verification
- `dotnet build flap.slnx`, `dotnet test tests/Flap.Tests tests/Flap.Cli.Tests`, and the C# generator check unaffected (`tests/Flap.CSharp.Tests`) if any public API in `Flap.Console` changed.
- `dotnet publish src/Flap.Cli -c Release -r osx-arm64`, then run the **published binary** (AOT-only failures show only there) through a script: `branch=$(git branch --format='%(refname:short)' | flap choose)`, `flap confirm "Deploy?" --default no </dev/null; echo $?`, `ls | flap table --sep ' ' --theme cyberpunk`, `NO_COLOR=1 flap panel hi | cat -v` (no escapes), `flap spin -- sleep 2`, `seq 1 100 | flap track`.
- `CI=1` and no-tty runs of each prompt give the documented default or exit code 3.

## Open items to confirm during implementation
- Whether the `/dev/tty` key source becomes public `Flap.Console` API (ask first).
- Table input defaults: decided in W10. The first row is the header by default (`--no-header` makes it data); columns are as wide as the widest row and short rows are padded (`Table` accepts ragged rows); all-numeric columns align right; a whitespace `--sep` collapses runs.
