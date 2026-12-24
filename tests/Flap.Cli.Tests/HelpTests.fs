module Flap.Cli.Tests.HelpTests

open System.IO
open Xunit
open Flap
open Flap.Testing

let private snapshots = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots"))

// `flap --help` and `flap -h`, at a fixed width with no colour, pinned in snapshots/help/flap.*.txt.
[<Fact>]
let ``flap --help matches the snapshot`` () =
    let cli = Cli.defaults |> Cli.withWidth 80
    Snapshot.help snapshots cli (Flap.Cli.Cli.app (TestCli.ports TestCli.world))
