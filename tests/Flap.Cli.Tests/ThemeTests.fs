/// `flap theme list` and `flap theme preview [NAME]`: the names on stdout, the preview drawn with the named theme
/// (no colour unless the terminal allows it), and an unknown name is a usage error.
module Flap.Cli.Tests.ThemeTests

open System.IO
open Xunit
open Flap
open Flap.Console
open Flap.Testing
open Flap.Cli
open Flap.Cli.Tests.TestCli

let private snapshots = Path.Combine(__SOURCE_DIRECTORY__, "snapshots")
let private plain = Snapshot.options snapshots
let private escaped = Snapshot.options snapshots |> Snapshot.withColour Escaped

let private colourTty = world |> withTty |> withEnv [ "COLORTERM", "truecolor" ]

// ---- theme list ------------------------------------------------------------------------------------------

[<Fact>]
let ``theme list prints every theme name, one per line`` () =
    let r = run world [ "theme"; "list" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(String.concat "\n" Theme.names + "\n", r.Stdout)
    Assert.Equal("", r.Stderr)

[<Fact>]
let ``theme list matches the snapshot`` () =
    let r = run world [ "theme"; "list" ] Cli.app
    Snapshot.verify plain "theme-list.txt" r.Stdout

[<Fact>]
let ``theme list on a coloured terminal still prints plain names`` () =
    let r = run colourTty [ "theme"; "list" ] Cli.app
    Assert.Equal(String.concat "\n" Theme.names + "\n", r.Stdout)
    Assert.False(hasEscape r.Stdout)

// ---- theme preview NAME ----------------------------------------------------------------------------------

[<Fact>]
let ``theme preview NAME with no colour prints no escape sequences`` () =
    let r = run world [ "theme"; "preview"; "winter" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.False(hasEscape r.Stdout)
    Assert.Contains("winter", r.Stdout)

[<Fact>]
let ``theme preview NAME with no colour matches the snapshot`` () =
    let r = run world [ "theme"; "preview"; "winter" ] Cli.app
    Snapshot.verify plain "theme-preview-winter-plain.txt" r.Stdout

[<Fact>]
let ``theme preview NAME on a coloured terminal matches the snapshot with colour shown`` () =
    let r = run colourTty [ "theme"; "preview"; "winter" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.True(hasEscape r.Stdout)
    Snapshot.verify escaped "theme-preview-winter-colour.txt" r.Stdout

[<Fact>]
let ``NO_COLOR turns the preview's colour off even on a terminal`` () =
    let r = run (colourTty |> withEnv [ "NO_COLOR", "1" ]) [ "theme"; "preview"; "winter" ] Cli.app
    Assert.False(hasEscape r.Stdout)

[<Fact>]
let ``theme preview draws the named theme, not the one given by --theme`` () =
    let named = run colourTty [ "theme"; "preview"; "winter" ] Cli.app
    let other = run colourTty [ "--theme"; "sand"; "theme"; "preview"; "winter" ] Cli.app
    Assert.Equal(named.Stdout, other.Stdout)

// ---- theme preview (every theme) -------------------------------------------------------------------------

[<Fact>]
let ``theme preview with no name previews every theme`` () =
    let r = run world [ "theme"; "preview" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    for name in Theme.names do
        Assert.Contains(name, r.Stdout)

[<Fact>]
let ``theme preview with no name matches the snapshot`` () =
    let r = run world [ "theme"; "preview" ] Cli.app
    Snapshot.verify plain "theme-preview-all-plain.txt" r.Stdout

// ---- usage errors ----------------------------------------------------------------------------------------

[<Fact>]
let ``an unknown theme name is a usage error`` () =
    let r = run world [ "theme"; "preview"; "nope" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.Contains("nope", r.Stderr)

[<Fact>]
let ``theme errors match the snapshot`` () =
    Snapshot.errors plain (TestCli.options world) (Cli.app (ports world)) [ "theme-preview-unknown", [ "theme"; "preview"; "nope" ] ]
