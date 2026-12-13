module Flap.Demo.Prompts.Tests.CliTests

open System.IO
open Xunit
open Flap
open Flap.Console
open Flap.Testing
open Prompts.Cli
open Prompts.Domain

let private snapshots = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots"))

/// What the wizard saw on the console, and what it reported, with keys typed as a person would.
type private Fake =
    { Term: unit -> string
      Events: unit -> string list
      App: App }

/// The `Deps` of a test: a fake terminal with scripted keys behind the real prompt adapter, and a report that
/// writes into a list. `tty` says whether anybody can answer (false: nothing to ask on).
let private fake (tty: bool) (keys: Key list) : Fake =
    let log = ResizeArray<string>()
    let events = ResizeArray<string>()
    let term = TestTerminal.make log.Add 80 tty NoColour
    let input = TerminalInput.scripted tty keys []

    let report: Report =
        { Start = fun l -> events.Add("start " + l)
          Succeed = fun m -> events.Add("ok " + m)
          Progress = fun l f -> events.Add("bar " + l + " " + string (System.Math.Round(f, 2)))
          Wait = ignore }

    let deps: Deps = { Ask = ConsolePorts.ask (Ask.env term input); Report = report }
    { Term = fun () -> String.concat "" log
      Events = fun () -> List.ofSeq events
      App = Cli.root deps }

let private run (f: Fake) (argv: string list) = Cli.run Cli.defaults argv f.App
let private typed (s: string) = TerminalInput.typeText s @ [ Key.Enter ]

[<Fact>]
let ``help and errors are pinned`` () =
    let app = (fake false []).App
    Snapshot.help snapshots Cli.defaults app

    Snapshot.errors
        snapshots
        Cli.defaults
        app
        [ "unknown-subcommand", [ "wizrd" ]
          "bad-role", [ "wizard"; "--role"; "boss" ]
          "bad-output", [ "-o"; "xml" ]
          "ask-needs-a-kind", [ "ask" ]
          "ask-unknown-kind", [ "ask"; "slider" ] ]


[<Fact>]
let ``a person can answer the whole wizard with the keyboard`` () =
    let keys =
        typed "Grace Hopper" // name
        @ [ Key.Enter ] // email: the suggested one
        @ [ Key.Down; Key.Enter ] // role: designer
        @ [ Key.Down; Key.Down; Key.Character ' '; Key.Enter ] // features: add audit-log to the defaults
        @ typed "cobol1959" // password
        @ typed "cobol1959" // and again
        @ [ Key.Character 'y' ] // confirm

    let f = fake true keys
    let r = run f []
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("grace.hopper@example.com", r.Stdout)
    Assert.Contains("designer", r.Stdout)
    Assert.Contains("dashboards, alerts, audit-log", r.Stdout)
    Assert.Contains("set (9 characters, not shown)", r.Stdout)
    Assert.DoesNotContain("cobol1959", r.Stdout + f.Term ())
    Assert.Equal("", r.Stderr)

[<Fact>]
let ``the secret is asked twice, masked, and never echoed`` () =
    let keys =
        typed "Grace Hopper" @ [ Key.Enter ] @ [ Key.Enter ] @ [ Key.Enter ] @ typed "cobol1959" @ typed "cobol1959" @ [ Key.Character 'y' ]

    let f = fake true keys
    let r = run f []
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("Password (again)", f.Term ())
    Assert.DoesNotContain("cobol1959", f.Term ())
    Assert.Equal<string list>([ "start Creating account"; "ok Created account for grace.hopper@example.com" ], f.Events() |> List.take 2)

[<Fact>]
let ``an invalid answer is shown and asked again`` () =
    let keys = typed "G" @ typed "Grace" @ [ Key.Enter; Key.Enter; Key.Enter ] @ typed "pass" @ typed "cobol1959" @ typed "cobol1959" @ [ Key.Character 'y' ]
    let f = fake true keys
    let r = run f []
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("at least 2 characters", f.Term ())
    Assert.Contains("at least 8 characters", f.Term ())

[<Fact>]
let ``declining leaves nothing created and exits 1`` () =
    let keys = typed "Grace" @ [ Key.Enter; Key.Enter; Key.Enter ] @ typed "cobol1959" @ typed "cobol1959" @ [ Key.Character 'n' ]
    let f = fake true keys
    let r = run f []
    Assert.Equal(1, r.ExitCode)
    Assert.Equal("error: not confirmed, nothing was created\n", r.Stderr)
    Assert.Empty(f.Events())

[<Fact>]
let ``ctrl+c in a prompt exits 130`` () =
    let r = run (fake true [ Key.Ctrl 'c' ]) []
    Assert.Equal(130, r.ExitCode)
    Assert.Equal("error: cancelled\n", r.Stderr)

[<Fact>]
let ``with no terminal the defaults are taken and a password is required`` () =
    let r = run (fake false []) []
    Assert.Equal(2, r.ExitCode)
    Assert.Equal("error: no password given and nobody to ask (pass --password or set PROMPTS_PASSWORD)\n", r.Stderr)

    let ok = run (fake false []) [ "--password"; "hunter22" ]
    Assert.Equal(0, ok.ExitCode)
    Assert.Contains("ada.lovelace@example.com", ok.Stdout)

[<Fact>]
let ``yes asks nothing even on a terminal`` () =
    let f = fake true []
    let r = run f [ "-y"; "--password"; "hunter22" ]
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("", f.Term ())

[<Fact>]
let ``the password can come from the environment`` () =
    let f = fake false []
    let r = Cli.run (Cli.defaults |> Cli.withEnv [ "PROMPTS_PASSWORD", "hunter22" ]) [ "-y" ] f.App
    Assert.Equal(0, r.ExitCode)

[<Fact>]
let ``json output is plain when piped and parseable`` () =
    let r = run (fake false []) [ "-y"; "--password"; "hunter22"; "-o"; "json"; "--feature"; "alerts" ]
    Assert.Equal(0, r.ExitCode)
    Assert.StartsWith("{\n  \"name\": \"Ada Lovelace\"", r.Stdout)
    Assert.False(r.Stdout.Contains '\u001b')
    Assert.DoesNotContain("hunter22", r.Stdout)

[<Fact>]
let ``yaml output is highlighted on a coloured terminal`` () =
    let r = Cli.run (Cli.defaults |> Cli.withColour Colour256 |> Cli.withTty) [ "-y"; "--password"; "hunter22"; "-o"; "yaml" ] (fake false []).App
    Assert.Equal(0, r.ExitCode)
    Assert.True(r.Stdout.Contains '\u001b')

[<Fact>]
let ``ask runs one prompt and prints the answer`` () =
    let f = fake true (Key.Down :: [ Key.Enter ])
    let r = run f [ "ask"; "select" ]
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("indigo\n", r.Stdout)

[<Fact>]
let ``the program describes itself as a plugin of any host`` () =
    let r = run (fake false []) [ "--flap-describe" ]
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("\"host\": \"*\"", r.Stdout)
    Assert.Contains("\"name\": \"prompts\"", r.Stdout)

[<Fact>]
let ``describe lists the wizard as the default and keeps its options off the root`` () =
    let r = run (fake false []) [ "--flap-describe" ]
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("\"name\": \"wizard\"", r.Stdout)
    Assert.Contains("\"name\": \"ask\"", r.Stdout)

[<Fact>]
let ``options given with no subcommand reach the default wizard`` () =
    let r = run (fake false []) [ "--yes"; "--password"; "hunter22"; "-o"; "json" ]
    let explicit = run (fake false []) [ "wizard"; "--yes"; "--password"; "hunter22"; "-o"; "json" ]
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(explicit.Stdout, r.Stdout)
