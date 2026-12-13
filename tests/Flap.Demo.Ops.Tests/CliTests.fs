module Flap.Demo.Ops.Tests.CliTests

open System
open System.IO
open System.Text.RegularExpressions
open Xunit
open Flap
open Flap.Console
open Flap.Testing
open Ops.Cli
open Ops.Cli.Cli
open Flap.Demo.Ops.Tests.Fakes

let private snapshots = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots"))

/// `Deps` on a fake terminal (the progress side, stderr) with scripted input; `out` reads what that terminal got.
let private depsOn (tty: bool) (input: Input) =
    let term, out = fakeTerm tty NoColour
    let ui = buildUi term (ManualTicker()) input
    { Ui = ui; Width = fun () -> 60 }, out

let private app () = fst (depsOn false notInteractive) |> root

let private run (argv: string list) = Cli.run Cli.defaults argv (app ())

// What `Cli.run` shows a handler for stdout: a coloured terminal, or not.
let private onTerminal = Cli.defaults |> Cli.withColour TrueColour |> Cli.withTty

// An ESC is a zero-weight character to a culture-aware `Assert.Contains`: ask for it by ordinal.
let private hasEscape (s: string) = s.Contains '\u001b'

let private stripEscapes (s: string) = Regex.Replace(s, "\u001b\\[[0-9;?]*[A-Za-z]", "")

// --- Help, errors and what the host reads, pinned ---

[<Fact>]
let ``help and usage errors are pinned`` () =
    Snapshot.help snapshots Cli.defaults (app ())

    Snapshot.errors
        snapshots
        Cli.defaults
        (app ())
        [ "no-command", []
          "unknown-command", [ "fech" ]
          "jobs-zero", [ "fetch"; "--jobs"; "0" ]
          "jobs-not-a-number", [ "fetch"; "--jobs"; "many" ]
          "delay-negative", [ "fetch"; "--delay=-5" ]
          "deploy-without-target", [ "deploy" ]
          "bad-output", [ "fetch"; "--output"; "xml" ] ]

[<Fact>]
let ``it is a plugin of any host and describes itself`` () =
    let r = run [ "--flap-describe" ]
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("\"name\": \"ops\"", r.Stdout)
    Assert.Contains("\"host\": \"*\"", r.Stdout)
    Assert.Contains("\"mirror\"", r.Stdout)

// --- Slices: parse and map (pure, no I/O) ---

let private context (argv: string list) : Context =
    match App.tryRun argv (app ()) with
    | Ok inv -> inv.Context
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``fetch maps defaults`` () =
    let expected: Ops.Domain.FetchJobs.Command = { Jobs = 3; DelayMs = 600; FailAt = None }
    Assert.Equal(expected, FetchCli.map (context [ "fetch" ]))

[<Fact>]
let ``fetch maps options`` () =
    let expected: Ops.Domain.FetchJobs.Command = { Jobs = 5; DelayMs = 10; FailAt = Some 2 }
    Assert.Equal(expected, FetchCli.map (context [ "fetch"; "--jobs"; "5"; "--delay"; "10"; "--fail-at"; "2" ]))

[<Fact>]
let ``deploy maps the target`` () =
    let expected: Ops.Domain.DeployApp.Command = { Target = "web"; DelayMs = 600 }
    Assert.Equal(expected, DeployCli.map (context [ "deploy"; "web" ]))

[<Fact>]
let ``mirror maps defaults and options`` () =
    let expected: Ops.Domain.MirrorSites.Command = { Sites = 4; DelayMs = 300; FailAt = None }
    Assert.Equal(expected, MirrorCli.map (context [ "mirror" ]))
    let ctx = context [ "mirror"; "--sites"; "2"; "--fail-at"; "1" ]
    Assert.Equal(2, (MirrorCli.map ctx).Sites)
    Assert.Equal(Some 1, (MirrorCli.map ctx).FailAt)

[<Fact>]
let ``rollout maps the delay`` () =
    Assert.Equal(700, (RolloutCli.map (context [ "rollout"; "-y" ])).DelayMs)

// --- Running: stdout is the result, the terminal gets the progress ---

[<Fact>]
let ``fetch prints its result on stdout as a table and draws progress on the terminal`` () =
    let deps, progress = depsOn false notInteractive
    let r = Cli.run Cli.defaults [ "fetch"; "--delay"; "0"; "--jobs"; "2" ] (root deps)

    Assert.Equal(0, r.ExitCode)
    Assert.Equal("", r.Stderr)
    Snapshot.verify snapshots "fetch-table.txt" r.Stdout
    Assert.Equal("Fetching 2 sources...\ndone: Fetching 2 sources\n", progress ())

[<Fact>]
let ``fetch fails with exit code 2 and a message`` () =
    let deps, progress = depsOn false notInteractive
    let r = Cli.run Cli.defaults [ "fetch"; "--delay"; "0"; "--fail-at"; "2" ] (root deps)

    Assert.Equal(2, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.Equal("error: job 2 failed\n", r.Stderr)
    Assert.Contains("failed: Fetching 3 sources failed", progress ())

[<Fact>]
let ``deploy without a terminal does not guess and says to pass --yes`` () =
    let deps, progress = depsOn false notInteractive
    let r = Cli.run Cli.defaults [ "deploy"; "web"; "--delay"; "0" ] (root deps)

    Assert.Equal(2, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.Contains("pass --yes", r.Stderr)
    Assert.DoesNotContain("Deploying", progress ())

[<Fact>]
let ``deploy --yes confirms without asking`` () =
    let deps, progress = depsOn false notInteractive
    let r = Cli.run Cli.defaults [ "deploy"; "web"; "--yes"; "--delay"; "0" ] (root deps)

    Assert.Equal(0, r.ExitCode)
    Assert.Contains("done: Deploying web", progress ())
    Assert.Contains("deploy", r.Stdout)

[<Fact>]
let ``deploy declined at the prompt exits 1`` () =
    let deps, progress = depsOn true (typed (Some "n"))
    let r = Cli.run Cli.defaults [ "deploy"; "web"; "--delay"; "0" ] (root deps)

    Assert.Equal(1, r.ExitCode)
    Assert.Equal("error: declined\n", r.Stderr)
    Assert.Contains("? Deploy web to production? [y/N] ", progress ())
    Assert.DoesNotContain("Deploying", progress ())

[<Fact>]
let ``deploy answered yes at the prompt deploys`` () =
    let deps, progress = depsOn true (typed (Some "y"))
    let r = Cli.run Cli.defaults [ "deploy"; "web"; "--delay"; "0" ] (root deps)

    Assert.Equal(0, r.ExitCode)
    Assert.Contains("Deploying web", progress ())

[<Fact>]
let ``mirror lets the other sites finish and exits 2 when one fails`` () =
    let deps, progress = depsOn false notInteractive
    let r = Cli.run Cli.defaults [ "mirror"; "--sites"; "3"; "--delay"; "0"; "--fail-at"; "2" ] (root deps)

    Assert.Equal(2, r.ExitCode)
    Assert.Contains("done: site-1: mirroring", progress ())
    Assert.Contains("failed: site-2: mirroring failed", progress ())
    Assert.Contains("done: site-3: mirroring", progress ())

[<Fact>]
let ``rollout --yes asks nobody and rolls out every service`` () =
    let deps, _ = depsOn false notInteractive
    let r = Cli.run Cli.defaults [ "rollout"; "--yes"; "--delay"; "0"; "--output"; "csv" ] (root deps)

    Assert.Equal(0, r.ExitCode)
    Assert.Equal("command,item\nrollout,api\nrollout,web\nrollout,worker\n", r.Stdout)

// --- --output json|yaml: highlighted on a terminal, plain text otherwise ---

let private fetchWith (o: CliOptions) (format: string) =
    let deps, _ = depsOn false notInteractive
    Cli.run o [ "fetch"; "--delay"; "0"; "--jobs"; "1"; "--output"; format ] (root deps)

[<Fact>]
let ``json piped is exactly the data`` () =
    let r = fetchWith Cli.defaults "json"
    Snapshot.verify snapshots "fetch-json.txt" r.Stdout
    Assert.False(hasEscape r.Stdout)

[<Fact>]
let ``yaml piped is exactly the data`` () =
    let r = fetchWith Cli.defaults "yaml"
    Snapshot.verify snapshots "fetch-yaml.txt" r.Stdout
    Assert.False(hasEscape r.Stdout)

[<Theory>]
[<InlineData("json")>]
[<InlineData("yaml")>]
let ``on a terminal json and yaml are highlighted and the text is unchanged`` (format: string) =
    let plain = (fetchWith Cli.defaults format).Stdout
    let coloured = (fetchWith onTerminal format).Stdout

    Assert.True(hasEscape coloured)
    Assert.Equal(plain, stripEscapes coloured)

[<Fact>]
let ``the table format is not highlighted`` () =
    let r = fetchWith onTerminal "table"
    Assert.False(hasEscape r.Stdout)
