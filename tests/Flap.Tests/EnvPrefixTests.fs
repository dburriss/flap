module Flap.Tests.EnvPrefixTests

open Xunit
open Flap

let private envOf (pairs: (string * string) list) (name: string) = pairs |> List.tryFind (fun (k, _) -> k = name) |> Option.map snd

let private app =
    Command.create "app"
    |> Command.arg (Arg.create "port" |> Arg.long "port")
    |> Command.arg (Arg.create "dry" |> Arg.long "dry-run" |> Arg.action SetTrue)
    |> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.action Count |> Arg.global')
    |> Command.arg (Arg.create "explicit" |> Arg.long "explicit" |> Arg.env "CUSTOM_VAR")
    |> Command.arg (Arg.create "skip" |> Arg.long "skip" |> Arg.noEnv)
    |> Command.arg (Arg.create "file" |> Arg.positional 1)
    |> Command.subcommand (
        Command.create "remote"
        |> Command.subcommand (Command.create "add" |> Command.arg (Arg.create "url" |> Arg.long "url" |> Arg.alias "u" |> Arg.help "The url"))
    )
    |> App.ofCommand
    |> App.envPrefix "MYAPP"

let private help cmd args =
    match App.tryParse args cmd with
    | Error(DisplayHelpText t) -> t
    | _ -> failwith "expected help"

let private ok env argv cmd =
    match App.tryParseWith env argv cmd with
    | Ok m -> m
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``a long name maps to PREFIX_NAME with dashes as underscores`` () =
    let m = ok (envOf [ "MYAPP_PORT", "80"; "MYAPP_DRY_RUN", "1" ]) [] app
    Assert.Equal(Some "80", Matches.tryString "port" m)
    Assert.True(Matches.flag "dry" m)
    Assert.Equal(Some EnvVar, Matches.valueSource "port" m)

[<Fact>]
let ``a subcommand arg includes the subcommand path`` () =
    let m = ok (envOf [ "MYAPP_REMOTE_ADD_URL", "x" ]) [ "remote"; "add" ] app
    let _, r = m.Sub.Value
    let _, add = r.Sub.Value
    Assert.Equal(Some "x", Matches.tryString "url" add)

[<Fact>]
let ``a global has one variable named from the command that declares it`` () =
    let m = ok (envOf [ "MYAPP_VERBOSE", "2" ]) [ "remote"; "add" ] app
    let _, r = m.Sub.Value
    let _, add = r.Sub.Value
    Assert.Equal(Some "2", Matches.tryString "verbose" add)

[<Fact>]
let ``explicit env wins and the generated name is not used`` () =
    let m = ok (envOf [ "CUSTOM_VAR", "c"; "MYAPP_EXPLICIT", "no" ]) [] app
    Assert.Equal(Some "c", Matches.tryString "explicit" m)

[<Fact>]
let ``noEnv opts out and positionals get no variable`` () =
    let m = ok (envOf [ "MYAPP_SKIP", "s"; "MYAPP_FILE", "f" ]) [] app
    Assert.False(Matches.contains "skip" m)
    Assert.False(Matches.contains "file" m)

[<Fact>]
let ``command line beats the generated variable`` () =
    Assert.Equal(Some "9", Matches.tryString "port" (ok (envOf [ "MYAPP_PORT", "80" ]) [ "--port"; "9" ] app))

[<Fact>]
let ``an invalid value names the variable`` () =
    let cmd = Command.create "app" |> Command.arg (Arg.create "n" |> Arg.long "n" |> Arg.parser Value.int) |> App.ofCommand |> App.envPrefix "MYAPP"
    match App.tryParseWith (envOf [ "MYAPP_N", "x" ]) [] cmd with
    | Error e -> Assert.Contains("environment variable MYAPP_N", ParseError.render e)
    | Ok _ -> failwith "expected error"

[<Fact>]
let ``help shows the generated variable and hideEnv hides it`` () =
    let h = help app [ "--help" ]
    Assert.Contains("--port <PORT>", h)
    Assert.Contains("[env: MYAPP_PORT]", h)
    Assert.Contains("[env: CUSTOM_VAR]", h)
    Assert.DoesNotContain("MYAPP_SKIP", h)
    Assert.DoesNotContain("MYAPP_FILE", h)
    let hidden = app |> App.map (fun c -> { c with Args = c.Args |> List.map (fun a -> if a.Id = "port" then Arg.hideEnv a else a) })
    Assert.DoesNotContain("MYAPP_PORT", help hidden [ "--help" ])

[<Fact>]
let ``help of a subcommand shows its path variable and the root global's name`` () =
    let h = help app [ "remote"; "add"; "--help" ]
    Assert.Contains("[env: MYAPP_REMOTE_ADD_URL]", h)
    Assert.Contains("[env: MYAPP_VERBOSE]", h)

[<Fact>]
let ``the prefix can be set after the subcommands`` () =
    let cmd =
        Command.create "app"
        |> Command.subcommand (Command.create "serve" |> Command.arg (Arg.create "port" |> Arg.long "port"))
        |> App.ofCommand
        |> App.envPrefix "X_"
    Assert.Contains("[env: X_SERVE_PORT]", help cmd [ "serve"; "--help" ])

[<Fact>]
let ``man pages and the spec carry the variable`` () =
    Assert.Contains("MYAPP_PORT", Docs.man (ManOptions.create "2026-12-04") app)
    Assert.Contains("\"env\":\"MYAPP_PORT\"", (Docs.spec (SpecOptions.create) app).Replace(" ", ""))

[<Fact>]
let ``check reports two args with the same variable and the completion variable`` () =
    let clash =
        Command.create "app"
        |> Command.arg (Arg.create "a" |> Arg.long "x-y")
        |> Command.arg (Arg.create "b" |> Arg.long "x_y")
        |> App.ofCommand
        |> App.envPrefix "P"
    Assert.Contains(App.check clash, fun e -> e.Contains "P_X_Y")
    let complete = Command.create "app" |> Command.arg (Arg.create "c" |> Arg.long "complete") |> App.ofCommand |> App.envPrefix "APP"
    Assert.Contains(App.check complete, fun e -> e.Contains "completion variable")

[<Fact>]
let ``without a prefix nothing changes`` () =
    let plain = Command.create "app" |> Command.arg (Arg.create "port" |> Arg.long "port")
    Assert.DoesNotContain("[env:", help (App.ofCommand plain) [ "--help" ])
    Assert.True((Command.tryParseWith (envOf [ "PORT", "1" ]) [] plain |> Result.map (fun m -> Matches.contains "port" m)) = Ok false)
