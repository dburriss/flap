module Flap.Tests.PassthroughTests

open System.IO
open Xunit
open Flap
open Flap.Testing

// A host with a global `-v` and a passthrough stub `foo` that reuses `-v` for something else.
let private foo =
    Command.create "foo"
    |> Command.about "Deploy things"
    |> Command.arg (Arg.create "deploy-verbose" |> Arg.short 'v' |> Arg.long "verbose-deploy" |> Arg.help "Plugin verbose flag")
    |> Command.arg (Arg.create "region" |> Arg.long "region" |> Arg.valueName "REGION" |> Arg.required |> Arg.help "Where to deploy")
    |> Command.subcommand (Command.create "deploy" |> Command.about "Deploy now" |> Command.arg (Arg.create "target" |> Arg.positional 1 |> Arg.required))
    |> Command.passthrough

let host =
    Command.create "plug-host"
    |> Command.about "Host of a passthrough"
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag |> Arg.global' |> Arg.help "Host verbose")
    |> Command.subcommand (Command.create "build" |> Command.about "Build")
    |> Command.subcommand foo

let private snapshots = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots", "passthrough"))

let private external' argv =
    match Command.tryParse argv host with
    | Ok m ->
        match m.Sub with
        | Some("foo", sm) -> Matches.externalArgs sm
        | other -> failwithf "expected foo, got %A" (other |> Option.map fst)
    | Error e -> failwithf "unexpected %s" (ParseError.render e)

[<Fact>]
let ``every word after the name is forwarded untouched`` () =
    Assert.Equal<string list>([ "deploy"; "prod"; "--region"; "eu"; "-x"; "--"; "--help" ], external' [ "foo"; "deploy"; "prod"; "--region"; "eu"; "-x"; "--"; "--help" ])
    Assert.Equal<string list>([], external' [ "foo" ])

[<Fact>]
let ``help and version flags are forwarded, not answered`` () =
    Assert.Equal<string list>([ "--help" ], external' [ "foo"; "--help" ])
    Assert.Equal<string list>([ "-h"; "-V" ], external' [ "foo"; "-h"; "-V" ])

[<Fact>]
let ``host args before the name still apply, after it they are forwarded`` () =
    match Command.tryParse [ "-v"; "foo"; "-v" ] host with
    | Ok m ->
        Assert.True(Matches.flag "verbose" m)
        Assert.Equal<string list>([ "-v" ], Matches.externalArgs (snd m.Sub.Value))
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``a flag that clashes with a host global is not a definition error`` () =
    Assert.Empty(Command.check host)

[<Fact>]
let ``the same clash on an ordinary subcommand is still reported`` () =
    let plain = { foo with Passthrough = false }
    let cmd = { host with Subcommands = [ plain ] }
    Assert.NotEmpty(Command.check cmd)

[<Fact>]
let ``required args of the stub are not enforced`` () =
    Assert.True((Command.tryParse [ "foo"; "deploy" ] host |> Result.isOk))

[<Fact>]
let ``a handler gets the words in Context.External`` () =
    let cmd = { host with Subcommands = host.Subcommands |> List.map (fun s -> if s.Name = "foo" then Command.handler (fun _ -> 0) s else s) }
    match Command.tryRun [ "foo"; "deploy"; "prod" ] cmd with
    | Ok inv ->
        Assert.Equal<string list>([ "foo" ], inv.Context.Path)
        Assert.Equal(Some("foo", [ "deploy"; "prod" ]), inv.Context.External)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``help for the stub shows its own flags and not the host's globals`` () =
    let r = Cli.run Cli.defaults [ "help"; "foo" ] (App.ofCommand host)
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("--verbose-deploy", r.Stdout)
    Assert.Contains("--region", r.Stdout)
    Assert.DoesNotContain("Host verbose", r.Stdout)

[<Fact>]
let ``the host's help lists the stub with its about`` () =
    let r = Cli.run Cli.defaults [ "--help" ] (App.ofCommand host)
    Assert.Contains("foo", r.Stdout)
    Assert.Contains("Deploy things", r.Stdout)

[<Fact>]
let ``help and completions are pinned`` () =
    // `foo --help` is forwarded to the program, so the stub's help is shown through `help foo`.
    Snapshot.errors
        snapshots
        Cli.defaults
        (App.ofCommand host)
        [ "root-help", [ "--help" ]
          "stub-help", [ "help"; "foo" ]
          "stub-subcommand-help", [ "help"; "foo"; "deploy" ]
          "unknown-subcommand", [ "fo" ] ]
    Snapshot.completions snapshots (App.ofCommand host)

[<Fact>]
let ``the spec describes the stub in full`` () =
    let spec = Docs.spec SpecOptions.create (App.ofCommand host)
    Assert.Contains("\"verbose-deploy\"", spec)
    Assert.Contains("\"deploy\"", spec)

[<Fact>]
let ``forwarded words are in External, not in Values`` () =
    match Command.tryParse [ "foo"; "deploy"; "prod" ] host with
    | Ok m ->
        let sm = snd m.Sub.Value
        Assert.Equal<string list>([ "deploy"; "prod" ], sm.External)
        Assert.True(sm.Values.IsEmpty)
        Assert.False(Matches.contains "" sm)
        // the root has declared args and no external words
        Assert.True(m.External.IsEmpty)
        Assert.False(m.Values.ContainsKey "")
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``an external subcommand's words are in External, not in Values`` () =
    let cmd = Command.create "app" |> Command.arg (Arg.create "v" |> Arg.short 'v' |> Arg.flag) |> Command.allowExternalSubcommands
    match Command.tryParse [ "-v"; "ext"; "a"; "--b" ] cmd with
    | Ok m ->
        let name, sm = m.Sub.Value
        Assert.Equal("ext", name)
        Assert.Equal<string list>([ "a"; "--b" ], sm.External)
        Assert.Equal<string list>([ "a"; "--b" ], Matches.externalArgs sm)
        Assert.True(sm.Values.IsEmpty)
        Assert.False(m.Values.ContainsKey "")
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``an arg with an empty id is a definition error`` () =
    let cmd = Command.create "app" |> Command.arg (Arg.create "" |> Arg.long "x")
    Assert.Contains(Command.check cmd, fun e -> e.Contains "empty id")
