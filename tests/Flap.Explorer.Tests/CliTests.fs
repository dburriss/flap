/// The command line of the explorer through `Cli.run`: help, errors, completions, `list`. The `tui` command's
/// no-terminal behaviour is `TuiCommand`'s and is tested in Flap.Tui.Tests with a fake host.
module Flap.Explorer.Tests.CliTests

open Xunit
open Flap
open Flap.Testing
open Flap.Explorer.Tests.Helpers

[<Fact>]
let ``help, errors and completions of the app with the UI command`` () =
    Snapshot.help snapshots Cli.defaults Flap.Explorer.Cli.app

    Snapshot.errors
        snapshots
        Cli.defaults
        Flap.Explorer.Cli.app
        [ "unknown-command", [ "tuii" ]
          "bad-level", [ "list"; "--level"; "loud" ] ]

    Snapshot.completions snapshots Flap.Explorer.Cli.app

[<Fact>]
let ``list prints a table, filtered`` () =
    let r = Cli.run Cli.defaults [ "list"; "--level"; "error"; "-f"; "billing" ] Flap.Explorer.Cli.app
    Assert.Equal(0, r.ExitCode)
    verify "cli/list-billing-errors.txt" r.Stdout

[<Fact>]
let ``list --json prints JSON`` () =
    let r = Cli.run Cli.defaults [ "list"; "--json"; "-f"; "17" ] Flap.Explorer.Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.StartsWith("[", r.Stdout)
    Assert.Contains("\"Service\"", r.Stdout)

let private lookFor (argv: string list) : Flap.Console.Look =
    match Command.tryRun argv Flap.Explorer.Cli.app.Command with
    | Ok inv ->
        // the run's look as the edge builds it: a coloured terminal in the winter theme, Unicode glyphs
        let winter = Flap.Console.Theme.downgrade Flap.Console.Colour256 Flap.Console.Theme.winter
        Flap.Explorer.Cli.lookOf
            { inv.Context with Look = { Level = Flap.Console.Colour256; Theme = winter; Glyphs = Flap.Console.GlyphSet.Unicode } }
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``the UI's look is the run's look, with ASCII glyphs when --ascii is given`` () =
    let plain = lookFor [ "tui" ]
    Assert.Equal(Flap.Console.Colour256, plain.Level)
    Assert.Equal("winter", plain.Theme.Name)
    Assert.Equal(Flap.Console.GlyphSet.Unicode, plain.Glyphs)
    let ascii = lookFor [ "tui"; "--ascii" ]
    Assert.Equal(Flap.Console.GlyphSet.Ascii, ascii.Glyphs)
    Assert.Equal(plain.Theme, ascii.Theme)

[<Fact>]
let ``--theme draws help and errors in that theme`` () =
    let colour = Cli.defaults |> Cli.withColour Flap.Console.TrueColour
    let help (app: App) argv = (Cli.run colour argv app).Stdout
    let flagged = help Flap.Explorer.Cli.app [ "--theme"; "winter"; "--help" ]
    Assert.NotEqual<string>(help Flap.Explorer.Cli.app [ "--help" ], flagged)
    Assert.Equal<string>(help (Flap.Explorer.Cli.app |> App.theme Flap.Console.Theme.winter) [ "--help" ], flagged)
