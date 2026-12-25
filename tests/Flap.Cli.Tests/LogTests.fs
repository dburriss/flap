/// `flap log`: one line per message on stderr, the level coloured by the theme on a coloured terminal and plain
/// elsewhere, or logfmt / JSON. `--min-level` (env `FLAP_LOG_LEVEL`) drops lower levels; `fatal` exits 1.
module Flap.Cli.Tests.LogTests

open Xunit
open Flap.Console
open Flap.Testing
open Flap.Cli
open Flap.Cli.Display
open Flap.Cli.Tests.TestCli

/// stderr a coloured terminal.
let private colour = world |> withTty |> withEnv [ "COLORTERM", "truecolor" ]

// ---- text --------------------------------------------------------------------------------------------------

[<Fact>]
let ``log prints the level and the message on stderr, nothing on stdout`` () =
    let r = run world [ "log"; "deploy"; "started" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.Equal("INFO  deploy started\n", r.Stderr)

[<Fact>]
let ``--level sets the level, and the labels line up`` () =
    for level, label in [ "debug", "DEBUG"; "warn", "WARN "; "error", "ERROR" ] do
        let r = run world [ "log"; "--level"; level; "x" ] Cli.app
        Assert.Equal(label + " x\n", r.Stderr)

[<Fact>]
let ``--prefix, --field and --time make up the line`` () =
    let r = run world [ "log"; "-l"; "warn"; "--prefix"; "deploy"; "--time"; "-f"; "path=/var"; "--field"; "note=two words"; "disk is filling up" ] Cli.app
    Assert.Equal("2026-12-24T10:00:00 WARN  deploy: disk is filling up path=/var note=\"two words\"\n", r.Stderr)

[<Fact>]
let ``--time-format takes a name or a .NET format`` () =
    Assert.StartsWith("10:00AM INFO", (run world [ "log"; "--time-format"; "kitchen"; "x" ] Cli.app).Stderr)
    Assert.StartsWith("10:00:00.000 INFO", (run world [ "log"; "--time-format"; "HH:mm:ss.fff"; "x" ] Cli.app).Stderr)

[<Fact>]
let ``on a coloured terminal the level is coloured by the theme, and plain when piped`` () =
    let r = run colour [ "log"; "--level"; "error"; "boom" ] Cli.app
    Assert.True(hasEscape r.Stderr)
    Assert.Equal("ERROR boom\n", Width.stripAnsi r.Stderr)
    let piped = run (world |> withEnv [ "COLORTERM", "truecolor" ]) [ "log"; "--level"; "error"; "boom" ] Cli.app
    Assert.False(hasEscape piped.Stderr)

[<Fact>]
let ``each level has its own colour`` () =
    let paint level = (run colour [ "log"; "--level"; level; "x" ] Cli.app).Stderr
    let all = [ "debug"; "info"; "warn"; "error" ] |> List.map paint
    Assert.Equal(4, List.length (List.distinct all))

[<Fact>]
let ``a config file sets the style of a level`` () =
    let w = colour |> withFile ".flap.yaml" "log:\n  warn: bold white on red\n"
    let styled = (run w [ "log"; "--level"; "warn"; "x" ] Cli.app).Stderr
    let byMarkup = (run colour [ "format"; "[bold white on red]WARN [/]" ] Cli.app).Stdout.TrimEnd('\n')
    Assert.StartsWith(byMarkup, styled)

[<Fact>]
let ``a config style that is not a style is a usage error`` () =
    let r = run (colour |> withFile ".flap.yaml" "log:\n  warn: \"[oops\"\n") [ "log"; "--level"; "warn"; "x" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Contains("log.warn", r.Stderr)

[<Fact>]
let ``--stdout writes to stdout, coloured by stdout's terminal`` () =
    let r = run world [ "log"; "--stdout"; "x" ] Cli.app
    Assert.Equal("INFO  x\n", r.Stdout)
    Assert.Equal("", r.Stderr)

// ---- machine formats -----------------------------------------------------------------------------------------

[<Fact>]
let ``--format logfmt quotes what needs quoting and is never coloured`` () =
    let r = run colour [ "log"; "--format"; "logfmt"; "--prefix"; "ci"; "-f"; "n=1"; "-f"; "q=say \"hi\""; "two words" ] Cli.app
    Assert.Equal("level=info prefix=ci msg=\"two words\" n=1 q=\"say \\\"hi\\\"\"\n", r.Stderr)

[<Fact>]
let ``--format json is one object per line, every value a string`` () =
    let r = run world [ "log"; "--format"; "json"; "--time"; "-l"; "error"; "-f"; "path=C:\\x"; "line1\nline2" ] Cli.app
    Assert.Equal("{\"time\":\"2026-12-24T10:00:00\",\"level\":\"error\",\"msg\":\"line1\\nline2\",\"path\":\"C:\\\\x\"}\n", r.Stderr)

// ---- stdin, filtering, exit codes ------------------------------------------------------------------------

[<Fact>]
let ``with no message every line on stdin is logged`` () =
    let r = run (world |> withStdin [ "one"; "two" ]) [ "log"; "--level"; "warn" ] Cli.app
    Assert.Equal("WARN  one\nWARN  two\n", r.Stderr)

[<Fact>]
let ``no message and a terminal on stdin is a usage error`` () =
    let r = run (world |> withTty) [ "log" ] Cli.app
    Assert.Equal(2, r.ExitCode)

[<Fact>]
let ``--min-level and FLAP_LOG_LEVEL drop lower levels and still exit 0`` () =
    let r = run world [ "log"; "--min-level"; "warn"; "--level"; "info"; "x" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("", r.Stderr)
    let r = run (world |> withEnv [ "FLAP_LOG_LEVEL", "error" ]) [ "log"; "--level"; "warn"; "x" ] Cli.app
    Assert.Equal("", r.Stderr)
    let r = run (world |> withEnv [ "FLAP_LOG_LEVEL", "error" ]) [ "log"; "--level"; "error"; "x" ] Cli.app
    Assert.Equal("ERROR x\n", r.Stderr)

[<Fact>]
let ``fatal exits 1 after logging`` () =
    let r = run world [ "log"; "--level"; "fatal"; "giving up" ] Cli.app
    Assert.Equal(1, r.ExitCode)
    Assert.Equal("FATAL giving up\n", r.Stderr)

[<Fact>]
let ``a --field without = is a usage error`` () =
    Assert.Equal(2, (run world [ "log"; "--field"; "oops"; "x" ] Cli.app).ExitCode)

[<Fact>]
let ``logfmtValue leaves plain values alone`` () =
    Assert.Equal("abc", Log.logfmtValue "abc")
    Assert.Equal("\"\"", Log.logfmtValue "")
    Assert.Equal("\"a=b\"", Log.logfmtValue "a=b")
