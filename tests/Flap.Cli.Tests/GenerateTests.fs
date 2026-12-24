/// `flap completions SHELL` and `flap docs [--format FORMAT]`: Flap's own completion scripts and reference docs for
/// the whole `flap` tree, printed on stdout with nothing else. The expected text is what `Flap.Completions` and
/// `Flap.Docs` generate from the same app; the snapshots pin every shell and every format.
module Flap.Cli.Tests.GenerateTests

open System.IO
open Xunit
open Flap
open Flap.Testing
open Flap.Cli
open Flap.Cli.Tests.TestCli

let private snapshots = Path.Combine(__SOURCE_DIRECTORY__, "snapshots")

/// The `flap` app in the fixed world (the clock reads 2026-12-24, which the man page is dated with).
let private reference : App = Cli.app (ports world)

let private man = ManOptions.create "2026-12-24"

let private shells = [ Bash; Zsh; Fish; PowerShell; Nushell; Elvish ]

let private shellOf (name: string) : Shell =
    shells |> List.find (fun s -> Completions.shellName s = name)

// ---- completions SHELL ----------------------------------------------------------------------------------------

[<Theory>]
[<InlineData("bash")>]
[<InlineData("zsh")>]
[<InlineData("fish")>]
[<InlineData("powershell")>]
[<InlineData("nushell")>]
[<InlineData("elvish")>]
let ``completions SHELL prints the completion script for that shell`` (name: string) =
    let r = run world [ "completions"; name ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(Completions.generate (shellOf name) reference, r.Stdout)
    Assert.Equal("", r.Stderr)

[<Fact>]
let ``completions SHELL on a coloured terminal still prints a plain script`` () =
    let colourTty = world |> withTty |> withEnv [ "COLORTERM", "truecolor" ]
    let r = run colourTty [ "completions"; "bash" ] Cli.app
    Assert.False(hasEscape r.Stdout)

[<Fact>]
let ``completions with an unknown shell is a usage error`` () =
    let r = run world [ "completions"; "tcsh" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Equal("", r.Stdout)

[<Fact>]
let ``completions with no shell is a usage error`` () =
    let r = run world [ "completions" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Equal("", r.Stdout)

[<Fact>]
let ``completion scripts of every shell match the snapshots`` () =
    Snapshot.completions (Snapshot.options snapshots) reference

// ---- docs [--format FORMAT] -----------------------------------------------------------------------------------

[<Fact>]
let ``docs prints the Markdown reference by default`` () =
    let r = run world [ "docs" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(Docs.markdown MarkdownOptions.create reference, r.Stdout)
    Assert.Equal("", r.Stderr)

[<Fact>]
let ``docs --format markdown is the default`` () =
    let r = run world [ "docs"; "--format"; "markdown" ] Cli.app
    Assert.Equal(Docs.markdown MarkdownOptions.create reference, r.Stdout)

[<Fact>]
let ``docs --format man prints the man page dated by the clock`` () =
    let r = run world [ "docs"; "--format"; "man" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(Docs.man man reference, r.Stdout)

[<Fact>]
let ``docs --format json prints the command tree as JSON`` () =
    let r = run world [ "docs"; "--format"; "json" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(Docs.spec SpecOptions.create reference, r.Stdout)

[<Fact>]
let ``docs with an unknown format is a usage error`` () =
    let r = run world [ "docs"; "--format"; "html" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Equal("", r.Stdout)

[<Fact>]
let ``generated docs of every format match the snapshots`` () =
    Snapshot.docs (Snapshot.options snapshots) man reference
