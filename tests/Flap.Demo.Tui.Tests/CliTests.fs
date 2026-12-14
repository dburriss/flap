/// The command line through `Flap.Testing`'s `Cli.run`: help, errors, what the host reads, `list`, the mappers and
/// the no-terminal fallback.
module Flap.Demo.Tui.Tests.CliTests

open Xunit
open Flap
open Flap.Console
open Flap.Testing
open Tui.Domain
open Tui.Cli
open Tui.Cli.Console
open Flap.Demo.Tui.Tests.Helpers

let private app () = Cli.root deps

let private run (argv: string list) = Cli.run Cli.defaults argv (app ())

[<Fact>]
let ``help and usage errors are pinned`` () =
    Snapshot.help snapshots Cli.defaults (app ())

    Snapshot.errors
        snapshots
        Cli.defaults
        (app ())
        [ "unknown-command", [ "lst" ]
          "bad-tab", [ "--tab"; "logs" ]
          "bad-status", [ "list"; "--status"; "sleepy" ]
          "bad-output", [ "list"; "--output"; "xml" ] ]

[<Fact>]
let ``it is a plugin of any host and describes itself`` () =
    let r = run [ "--flap-describe" ]
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("\"name\": \"tui\"", r.Stdout)
    Assert.Contains("\"host\": \"*\"", r.Stdout)
    Assert.Contains("\"list\"", r.Stdout)

[<Fact>]
let ``list prints the fleet; --status narrows it; -o json is JSON`` () =
    let r = run [ "list" ]
    Assert.Equal(0, r.ExitCode)
    verify "cli/list.txt" r.Stdout
    let degraded = run [ "list"; "--status"; "Degraded"; "-o"; "json" ]
    Assert.Equal(0, degraded.ExitCode)
    Assert.StartsWith("[", degraded.Stdout)
    Assert.Contains("\"Service\": \"auth\"", degraded.Stdout)
    Assert.DoesNotContain("\"web\"", degraded.Stdout)

let private context (argv: string list) : Context =
    match App.tryRun argv (app ()) with
    | Ok inv -> inv.Context
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``the mappers: the start tab, the list query`` () =
    Assert.Equal({ Tab = OverviewTab }, ConsoleCli.map (context []))
    Assert.Equal({ Tab = ManifestTab }, ConsoleCli.map (context [ "--tab"; "manifest" ]))
    Assert.Equal({ Tab = GuideTab }, ConsoleCli.map (context [ "--tab"; "guide" ]))
    let q = ListCli.map (context [ "list"; "-s"; "down"; "-o"; "yaml" ])
    Assert.Equal({ ListCli.Query.Status = Some Down; ListCli.Query.Format = OutputFormat.Yaml }, q)

[<Fact>]
let ``the UI draws with the run's look, in ASCII with --ascii`` () =
    let ctx = context [ "--ascii" ]
    let winter = { Level = TrueColour; Theme = Theme.winter; Glyphs = GlyphSet.Unicode }
    let look = ConsoleCli.lookOf { ctx with Look = winter }
    Assert.Equal(GlyphSet.Ascii, look.Glyphs)
    Assert.Equal("winter", look.Theme.Name)
    Assert.Equal(GlyphSet.Unicode, (ConsoleCli.lookOf { context [] with Look = winter }).Glyphs)

[<Fact>]
let ``the host's theme reaches the run's look through the contract`` () =
    // what `flap-demo theme set winter` leads to: the host passes `theme=winter`, and `-o json` on a coloured
    // terminal is highlighted in it (the UI draws with the same `Context.Look`)
    let onTerminal = Cli.defaults |> Cli.withColour TrueColour |> Cli.withTty
    let json (argv: string list) = (Cli.run onTerminal (argv @ [ "list"; "-o"; "json" ]) (app ())).Stdout
    let contract = [ "--flap-contract"; "host=flap-demo"; "--flap-contract"; "name=tui"; "--flap-contract"; "theme=winter" ]
    Assert.NotEqual<string>(json [], json contract)
    Assert.Equal(JsonHighlight.renderThemed Theme.winter TrueColour (Flap.Output.render OutputFormat.Json 80 (ListCli.table SampleFleet.services)) + "\n", json contract)

[<Fact>]
let ``without a terminal the root prints what list prints`` () =
    let fromList = (run [ "list" ]).Stdout
    let out = System.Text.StringBuilder()
    let ctx = { context [] with Out = fun s -> out.Append s |> ignore }
    Assert.Equal(Ok 0, ConsoleCli.fallback deps ctx)
    Assert.Equal(fromList, out.ToString())
