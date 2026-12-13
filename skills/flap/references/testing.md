# Flap.Testing reference

`dotnet add package Flap.Testing` (.NET only, depends on `Flap`, no test-framework dependency: use it from xUnit, NUnit, expecto or a script). Namespace `Flap.Testing`. It runs a Flap `App` in memory and snapshots help, errors, completions and docs. Contents: running · the result · snapshots · case files · patterns · gotchas.

## Run a command in memory: `Cli`
```fsharp
open Flap
open Flap.Console
open Flap.Testing

let r = Cli.run (Cli.defaults |> Cli.withEnv [ "MYAPP_PORT", "9" ] |> Cli.withWidth 80) [ "serve"; "--port"; "abc" ] app
// r : { ExitCode: int; Stdout: string; Stderr: string; Parsed: Result<Matches, ParseError> }
```
`argv` is a `string list`. `Cli.run` behaves like `App.runWith`: help, version, errors and the handler run with captured streams, it never exits the process and never reads the real environment, terminal or theme. `Cli.defaults`: 80 columns, no colour, the app's own theme, empty environment, not a TTY. Setters: `withEnv [(k,v)]` (the only environment the command sees), `withWidth n`, `withColour level` (`NoColour` default, `Colour16`, `Colour256`, `TrueColour`; sets `TERM`/`COLORTERM` the way a terminal would and forces the colour choice, so output is machine independent), `withTheme t`, `withTty`. `Cli.parse options argv app` is the pure parse (`App.tryParseIn`); `Cli.parseWith config ...` adds config values. `Cli.run` does not apply config files.

## Snapshots: `Snapshot`
`SnapshotOptions = { Dir; Update; Colour }`; `Snapshot.options dir` reads `FLAP_UPDATE_SNAPSHOTS` (set and not empty, `0` or `false` means update). `withColour Plain | Escaped` (Escaped writes ESC as `\e`).
| Function | Meaning |
|---|---|
| `Snapshot.check options name text` / `verify` | `Result<unit,string>` with a line diff / raises `SnapshotMismatch`; updating writes the file |
| `Snapshot.help options cli app` | `help/<command>.short.txt` (`-h`) and `.long.txt` (`--help`) for every visible command |
| `Snapshot.errors options cli app [ name, argv ]` | `errors/<name>.cli` per case |
| `Snapshot.completions options app` | `completions/<shell>.txt` for every shell |
| `Snapshot.docs options manOptions app` | man pages, Markdown and JSON spec |
| `checkAll` / `verifyAll options subdir items` | a generated set of `(file name, text)`; a stale file is an error |
| `Snapshot.diff expected actual` | the line diff (`-`, `+`, 3 lines of context) |
Here `cli` is the `CliOptions` the run uses. Accept new output with `FLAP_UPDATE_SNAPSHOTS=1 dotnet test`, then review the `git diff` of the snapshot files before committing. Never leave the variable set when checking that tests pass.

## Case files: `Cases`
A `*.cli` file is `$ myapp serve --port abc`, then `? <exit code>`, `--- stdout` and `--- stderr` sections (empty sections are left out). `Cases.check` / `Cases.verify options cli app dir` runs every file under `dir` and compares. Good for a table of invocations kept as data.

## Patterns
- **One test per rule** with a small assertion: `Assert.Equal(2, r.ExitCode)` and `r.Stderr.Contains "invalid value"`. Use snapshots for whole help pages, error wording, completion scripts and generated docs, where a hand-written string would be noisy.
- **Definition check in a test**: `App.debugAssert app` fails on duplicate ids or shorts and bad settings.
- **Pure parse for matches**: `(Cli.parse Cli.defaults argv app).Parsed` then `Matches.get port m`.
- **Colour**: assert plain output by default; add `Cli.withColour Colour256` only for tests about themes.
- **Plugins**: set `FLAP_PLUGIN_HOST` and `FLAP_PLUGIN_NAME` via `withEnv` to test a plugin as if the host started it.
- In a script, `Cli.run` is also the quickest way to try a CLI without a process.

## Gotchas
Tests run in parallel: never mutate process-wide state such as environment variables; pass them through `Cli.withEnv`. Handlers that read the real console or process env bypass the sandbox: take values from the `Context`. Under Fable the package is not available.
