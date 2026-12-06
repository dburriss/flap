# How to snapshot test a CLI

`Flap.Testing` runs a Flap command in memory and compares what it prints with files on disk: help, errors, completion scripts and generated docs. It knows nothing about test frameworks, so it works with xUnit, NUnit, Expecto or a plain script. For every function and option see the [Testing reference](../reference/testing.md).

```
dotnet add package Flap.Testing
```

## Run a command in memory

`Cli.run` takes the world the program runs in (environment, width, colour, theme), the arguments and the program (an `App`: lift a `Command` with `App.ofCommand`), and returns the exit code, stdout, stderr and the parse:

```fsharp
open Flap
open Flap.Testing

let cli = Cli.defaults |> Cli.withEnv [ "GREET_NAME", "Ada" ] |> Cli.withWidth 100

let r = Cli.run cli [ "send"; "--to"; "bob" ] app
// r.ExitCode, r.Stdout, r.Stderr, r.Parsed (Ok matches, or the ParseError)
```

Nothing touches the process (the colour, theme and width are set on the app's `Look` for the run, never on its definition): the environment is only what you give it, help wraps to the width you choose, and colour is off unless you ask (`Cli.withColour TrueColour`, `Cli.withTheme Theme.winter`). The handler, middleware and exit codes are the ones `App.run` would use, so the same test works in any terminal and on any machine.

## Snapshot help, errors, completions and docs

Make the snapshot options once, pointing at a folder in your test project, then call one function per thing you want to pin:

```fsharp
let snap = Snapshot.options (System.IO.Path.Combine(__SOURCE_DIRECTORY__, "snapshots"))

[<Fact>]
let ``help is stable`` () = Snapshot.help snap Cli.defaults app

[<Fact>]
let ``errors are stable`` () =
    Snapshot.errors snap Cli.defaults app
        [ "bad-flag", [ "--bogus" ]
          "no-name", [] ]

[<Fact>]
let ``completions and docs are stable`` () =
    Snapshot.completions snap app
    Snapshot.docs snap (ManOptions.create "2026-01-01") app
```

This writes and checks plain text files:

```
snapshots/help/greet.short.txt         greet.long.txt          -h and --help of every visible command
snapshots/help/greet-send.short.txt    greet-send.long.txt
snapshots/errors/bad-flag.cli                                   $ greet --bogus, ? 2, stderr
snapshots/completions/bash.txt  zsh.txt  fish.txt ...
snapshots/docs/man/greet.1   docs/greet.md   docs/greet.json
```

A snapshot you want to check by hand: `Snapshot.verify snap "name.txt" text`.

## Review a failure

A mismatch raises `SnapshotMismatch`, and its message is the diff, so your test runner shows it:

```
snapshot 'help/greet.short.txt' differs (- snapshot, + actual); run with FLAP_UPDATE_SNAPSHOTS=1 to accept:
@@ line 1 @@
- Greets people
+ Something else
  
  Usage: greet --name <NAME> [OPTIONS] [<FILE>]... [COMMAND]
```

When the change is what you meant, run the tests with `FLAP_UPDATE_SNAPSHOTS=1`. The files are rewritten (and snapshots nothing generates any more are deleted), and the diff in git is the review. A missing snapshot fails and says the same.

## Look at colour

Snapshots are plain text by default: colour is stripped, so changing a colour does not touch every file. To pin the colours too, run with a colour level and store the escapes as visible markers:

```fsharp
open Flap.Console

let themed = Cli.defaults |> Cli.withColour Colour256 |> Cli.withTheme Theme.winter
let snapEsc = snap |> Snapshot.withColour Escaped

Snapshot.help snapEsc themed app    // escapes appear as \e[...m in the files
```

## Write the case in one file

A case file holds a command line and what it should print, like clap's trycmd:

```
$ greet --name Ada -v
? 0
--- stdout
Hello, Ada!
```

Put such files in a folder of their own (`snapshots/cases/`) and run them all with `Cases.verify snap cli app "cases"`. Write only the `$ ` line and run once with `FLAP_UPDATE_SNAPSHOTS=1`: the rest is filled in. (`Snapshot.errors` uses the same format in `errors/`, which it owns.)

## What it does not do

- It runs handlers in the test process; give them fakes through your own composition (see [Compose without a DI container](compose-without-di.md)).
- Stdin is not simulated, and the process working directory and files are whatever your test sets up.
- It is .NET only: it reads and writes files, which Fable cannot.
