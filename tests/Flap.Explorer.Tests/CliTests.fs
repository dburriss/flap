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
