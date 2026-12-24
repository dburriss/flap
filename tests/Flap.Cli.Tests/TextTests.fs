/// The display text group: `panel`, `rule`, `banner`, `style`, `format` and `list`. Each draws on stdout with the
/// colour and glyphs `Env` gives stdout, so piped output has no escape sequences. The text comes from the
/// arguments or, with none, from the lines on stdin (a usage error when stdin is a terminal).
module Flap.Cli.Tests.TextTests

open System.IO
open Xunit
open Flap
open Flap.Testing
open Flap.Cli
open Flap.Cli.Tests.TestCli

let private snapshots = Path.Combine(__SOURCE_DIRECTORY__, "snapshots")
let private plain = Snapshot.options snapshots
let private escaped = Snapshot.options snapshots |> Snapshot.withColour Escaped

/// A coloured terminal on stdout and stderr.
let private colourTty = world |> withTty |> withEnv [ "COLORTERM", "truecolor" ]

/// Coloured capability, but stdout is piped (the case of `flap panel ... > file`).
let private colourPiped = world |> withEnv [ "COLORTERM", "truecolor" ]

let private panelArgv = [ "panel"; "--title"; "Notes"; "hello"; "world" ]
let private ruleArgv = [ "rule"; "--title"; "Section" ]
let private bannerArgv = [ "banner"; "hi" ]
let private styleArgv = [ "style"; "--fg"; "red"; "--bold"; "hello" ]
let private formatArgv = [ "format"; "[bold red]alert[/] done" ]
let private listArgv = [ "list"; "one"; "two"; "three" ]

let private everyCommand = [ panelArgv; ruleArgv; bannerArgv; styleArgv; formatArgv; listArgv ]

// ---- plain output and the snapshots ----------------------------------------------------------------------

[<Fact>]
let ``panel with no colour matches the snapshot`` () =
    Snapshot.verify plain "text-panel-plain.txt" (run world panelArgv Cli.app).Stdout

[<Fact>]
let ``rule with no colour matches the snapshot`` () =
    Snapshot.verify plain "text-rule-plain.txt" (run world ruleArgv Cli.app).Stdout

[<Fact>]
let ``banner with no colour matches the snapshot`` () =
    Snapshot.verify plain "text-banner-plain.txt" (run world bannerArgv Cli.app).Stdout

[<Fact>]
let ``style with no colour matches the snapshot`` () =
    Snapshot.verify plain "text-style-plain.txt" (run world styleArgv Cli.app).Stdout

[<Fact>]
let ``format with no colour matches the snapshot`` () =
    Snapshot.verify plain "text-format-plain.txt" (run world formatArgv Cli.app).Stdout

[<Fact>]
let ``list with no colour matches the snapshot`` () =
    Snapshot.verify plain "text-list-plain.txt" (run world listArgv Cli.app).Stdout

// ---- coloured output (a terminal with truecolor) ----------------------------------------------------------

[<Fact>]
let ``panel on a coloured terminal matches the snapshot with colour shown`` () =
    let r = run colourTty panelArgv Cli.app
    Assert.True(hasEscape r.Stdout)
    Snapshot.verify escaped "text-panel-colour.txt" r.Stdout

[<Fact>]
let ``banner on a coloured terminal matches the snapshot with colour shown`` () =
    let r = run colourTty bannerArgv Cli.app
    Assert.True(hasEscape r.Stdout)
    Snapshot.verify escaped "text-banner-colour.txt" r.Stdout

[<Fact>]
let ``style on a coloured terminal matches the snapshot with colour shown`` () =
    let r = run colourTty styleArgv Cli.app
    Assert.True(hasEscape r.Stdout)
    Snapshot.verify escaped "text-style-colour.txt" r.Stdout

[<Fact>]
let ``format on a coloured terminal matches the snapshot with colour shown`` () =
    let r = run colourTty formatArgv Cli.app
    Assert.True(hasEscape r.Stdout)
    Snapshot.verify escaped "text-format-colour.txt" r.Stdout

// ---- ASCII (--ascii) -------------------------------------------------------------------------------------

[<Fact>]
let ``panel and rule with --ascii match the snapshot`` () =
    let panel = run world ("--ascii" :: panelArgv) Cli.app
    let rule = run world ("--ascii" :: ruleArgv) Cli.app
    Snapshot.verify plain "text-panel-ascii.txt" panel.Stdout
    Snapshot.verify plain "text-rule-ascii.txt" rule.Stdout

[<Fact>]
let ``list with --ascii uses ASCII markers and matches the snapshot`` () =
    let r = run world ("--ascii" :: listArgv) Cli.app
    Snapshot.verify plain "text-list-ascii.txt" r.Stdout

// ---- stdin and positional text give the same output --------------------------------------------------------

[<Fact>]
let ``each command reads its text from stdin when no text is given`` () =
    let cases =
        [ [ "panel"; "--title"; "Notes" ], [ "hello"; "world" ]
          [ "banner" ], [ "hi" ]
          [ "style"; "--fg"; "red"; "--bold" ], [ "hello" ]
          [ "format" ], [ "[bold red]alert[/] done" ]
          [ "list" ], [ "one"; "two"; "three" ] ]
    for argv, lines in cases do
        let fromStdin = run (world |> withStdin lines) argv Cli.app
        let fromArgs = run world (argv @ lines) Cli.app
        Assert.Equal(0, fromStdin.ExitCode)
        Assert.Equal(fromArgs.Stdout, fromStdin.Stdout)

[<Fact>]
let ``list takes one item per line from stdin`` () =
    let r = run (world |> withStdin [ "alpha"; "beta" ]) [ "list" ] Cli.app
    Assert.Equal("• alpha\n• beta\n", r.Stdout)

[<Fact>]
let ``with no text and a terminal on stdin, a text command is a usage error`` () =
    for argv in [ [ "panel" ]; [ "banner" ]; [ "style" ]; [ "format" ]; [ "list" ] ] do
        let r = run (world |> withTty) argv Cli.app
        Assert.Equal(2, r.ExitCode)
        Assert.Equal("", r.Stdout)
        Assert.Contains("TEXT", r.Stderr)

// ---- piped output and the colour switches -----------------------------------------------------------------

[<Fact>]
let ``piped output of every text command has no escape sequences`` () =
    for argv in everyCommand do
        let r = run colourPiped argv Cli.app
        Assert.Equal(0, r.ExitCode)
        Assert.False(hasEscape r.Stdout, String.concat " " argv)

[<Fact>]
let ``NO_COLOR turns the colour off on a terminal`` () =
    let noColour = colourTty |> withEnv [ "NO_COLOR", "1" ]
    for argv in everyCommand do
        let r = run noColour argv Cli.app
        Assert.False(hasEscape r.Stdout, String.concat " " argv)

[<Fact>]
let ``--no-color turns the colour off on a terminal`` () =
    for argv in everyCommand do
        let r = run colourTty ("--no-color" :: argv) Cli.app
        Assert.False(hasEscape r.Stdout, String.concat " " argv)

// ---- options ----------------------------------------------------------------------------------------------

[<Fact>]
let ``rule --title draws the title in a line of the width`` () =
    let r = run world [ "rule"; "--title"; "Hi" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    let line = r.Stdout.TrimEnd('\n')
    Assert.Contains("Hi", line)
    Assert.Equal(80, line.Length)

[<Fact>]
let ``rule with no --title is a plain line`` () =
    let r = run world [ "rule" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(80, r.Stdout.TrimEnd('\n').Length)

[<Fact>]
let ``banner --font uses that font`` () =
    let font = run world [ "banner"; "--font"; "slant"; "hi" ] Cli.app
    let other = run world [ "banner"; "--font"; "standard"; "hi" ] Cli.app
    Assert.Equal(0, font.ExitCode)
    Assert.NotEqual<string>(other.Stdout, font.Stdout)

[<Fact>]
let ``list --style number numbers the items`` () =
    let r = run world [ "list"; "--style"; "number"; "one"; "two" ] Cli.app
    Assert.Equal("1. one\n2. two\n", r.Stdout)
    Snapshot.verify plain "text-list-number.txt" r.Stdout

[<Fact>]
let ``panel --border heavy draws a heavy frame`` () =
    let r = run world [ "panel"; "--border"; "heavy"; "hi" ] Cli.app
    Assert.Contains("┏", r.Stdout)

// ---- usage and format errors ------------------------------------------------------------------------------

[<Fact>]
let ``an unknown colour is a usage error`` () =
    let r = run world [ "style"; "--fg"; "nope"; "hi" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.Contains("nope", r.Stderr)

[<Fact>]
let ``an unknown font is a usage error`` () =
    let r = run world [ "banner"; "--font"; "nope"; "hi" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Contains("nope", r.Stderr)

[<Fact>]
let ``malformed markup is an error that prints nothing`` () =
    let r = run world [ "format"; "[bold" ] Cli.app
    Assert.Equal(1, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.NotEmpty(r.Stderr)

[<Fact>]
let ``text command errors match the snapshot`` () =
    let cases =
        [ "text-style-bad-colour", [ "style"; "--fg"; "nope"; "hi" ]
          "text-banner-bad-font", [ "banner"; "--font"; "nope"; "hi" ]
          "text-list-bad-style", [ "list"; "--style"; "nope"; "a" ]
          "text-format-bad-markup", [ "format"; "[bold" ] ]
    // Its own folder: `Snapshot.errors` deletes the files of the folder it does not generate.
    let files = Snapshot.runFiles "text-errors" (TestCli.options world) (Cli.app (ports world)) cases
    Snapshot.verifyAll plain "text-errors" files
