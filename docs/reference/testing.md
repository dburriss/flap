# Testing reference

`Flap.Testing` (a separate package, `dotnet add package Flap.Testing`, .NET only) runs Flap commands in memory and snapshots their output. It has no dependency on a test framework. The how-to is [Snapshot test a CLI](../how-to/snapshot-test-a-cli.md).

## Running: `Cli`

```fsharp
type CliOptions =
    { Env: (string * string) list      // the only environment the command sees
      Width: int                       // help width, unless the command sets Command.helpWidth
      Colour: ColourLevel              // NoColour (default), Colour16, Colour256, TrueColour
      Theme: Theme option              // None = the command's own theme
      OutTty: bool
      ErrTty: bool }

type CliResult =
    { ExitCode: int
      Stdout: string
      Stderr: string
      Parsed: Result<Matches, ParseError> }
```

| Function | Meaning |
|---|---|
| `Cli.defaults` | 80 columns, no colour, the command's theme, no environment, not a terminal |
| `Cli.withEnv vars` / `withWidth n` / `withColour level` / `withTheme t` / `withTty` | set one input |
| `Cli.run options argv cmd` | like `Command.runWith`: help, version, errors and the handler, with captured streams; never exits the process |
| `Cli.parse options argv cmd` | the pure parse in the same world (`Command.tryParseIn`) |
| `Cli.parseWith config options argv cmd` | the same with config values (`Command.tryParseIn` with `ParseInput.withConfig`) |

The colour level is expressed to the command the way a terminal would (`TERM`, `COLORTERM`), and the colour choice is forced (`Never` for `NoColour`, `Always` otherwise), so output does not depend on the machine. Variables in `Env` win over those. `Cli.run` does not apply config; handlers read what `Command.runWith` gives them.

## Snapshots: `Snapshot`

`SnapshotOptions` is `{ Dir; Update; Colour }`. `Snapshot.options dir` reads `FLAP_UPDATE_SNAPSHOTS` (`Snapshot.updateOf` is the rule: set, and not empty, `0` or `false`); `withUpdate` and `withColour` (`Plain`, `Escaped`) change it.

| Function | Meaning |
|---|---|
| `Snapshot.check options name text` | `Result<unit, string>`: `Error` holds the diff; updating writes the file |
| `Snapshot.verify options name text` | `check`, raising `SnapshotMismatch` |
| `Snapshot.checkAll` / `verifyAll options subdir items` | a generated set of `(file name, text)`; a stale file under `subdir` is an error (deleted when updating); every problem is reported |
| `Snapshot.help options cli cmd` | `help/<command>.short.txt` (`-h`) and `.long.txt` (`--help`) for every visible command |
| `Snapshot.errors options cli cmd cases` | `errors/<name>.cli` for each `(name, argv)` |
| `Snapshot.completions options cmd` | `completions/<shell>.txt` for every shell |
| `Snapshot.docs options manOptions cmd` | `docs/man/*`, `docs/<name>.md` and `docs/<name>.json` |
| `helpFiles`, `runFiles`, `completionFiles`, `docFiles` | the `(file name, text)` lists, to check them yourself |
| `Snapshot.transcript program argv result` | a run as text (the case-file format) |
| `Snapshot.render options text` | the stored form: colour handled, `\n`, one trailing newline |
| `Snapshot.diff expected actual` | the line diff: `-`, `+`, three lines of context, `@@ line N @@` |

Stored form: `Plain` strips every escape sequence; `Escaped` writes ESC as `\e` and a carriage return as `\r`. Line endings are `\n` (a file checked out with CRLF still compares equal), and each file ends with one newline. Hidden commands are not snapshotted.

## Case files: `Cases`

A `*.cli` file starts with `$ ` and the command line (program name, then arguments, quoted like a shell), followed by `? <exit code>`, `--- stdout` and `--- stderr` sections (a section is left out when empty). `Cases.check` / `Cases.verify options cli cmd dir` run every file under `dir` (relative to the snapshot folder) and compare the transcript with the file; updating rewrites it. `Cases.tokenize` and `Cases.tryArgs` are the line parser.

## Releasing

`Flap.Testing` has its own `<Version>` and `CHANGELOG.md`, and is released like the other packages: `./publish.sh testing` (`--dry-run` first) bumps the version, rolls the changelog and tags `flap-testing-vX.Y.Z`; pushing the tag runs the publish workflow. It depends on `Flap` at the `Flap` version current when it is packed, so release `Flap` first when `Flap.Testing` needs a newer one.
