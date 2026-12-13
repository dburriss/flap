module Flap.Tests.DefaultSubcommandTests

open Xunit
open Flap
open Flap.Tests.HandlerTests

let port = Arg.create "port" |> Arg.short 'p' |> Arg.long "port" |> Arg.defaultValue "8080" |> Arg.typed Value.int
let file = Arg.create "file" |> Arg.positional 1

let serve =
    Command.create "serve"
    |> Command.about "Start the server"
    |> Command.argKey port
    |> Command.handler (fun ctx ->
        ctx.Out("serve " + string (Context.get port ctx) + "\n")
        0)

let build =
    Command.create "build"
    |> Command.about "Build it"
    |> Command.handler (fun ctx ->
        ctx.Out "build\n"
        0)

let app =
    Command.create "app"
    |> Command.arg (Arg.create "quiet" |> Arg.short 'q' |> Arg.long "quiet" |> Arg.flag)
    |> Command.subcommand serve
    |> Command.subcommand build
    |> Command.defaultSubcommand "serve"

let parseOk argv cmd =
    match Command.tryParse argv cmd with
    | Ok m -> m
    | Error e -> failwith (ParseError.render e)

let subOf (m: Matches) = Matches.subcommand m

[<Fact>]
let ``no arguments: the default subcommand runs with its defaults`` () =
    let m = parseOk [] app
    match subOf m with
    | Some("serve", sm) -> Assert.Equal(Some "8080", Matches.tryString "port" sm)
    | _ -> failwith "expected serve"

[<Fact>]
let ``the default's flags work at the root`` () =
    let m = parseOk [ "--port"; "9090" ] app
    match subOf m with
    | Some("serve", sm) -> Assert.Equal(Some "9090", Matches.tryString "port" sm)
    | _ -> failwith "expected serve"
    let m = parseOk [ "-p"; "7" ] app
    Assert.Equal(Some "7", subOf m |> Option.bind (fun (_, sm) -> Matches.tryString "port" sm))

[<Fact>]
let ``the root's own options are still read at the root`` () =
    let m = parseOk [ "-q"; "--port"; "1" ] app
    Assert.True(Matches.flag "quiet" m)
    Assert.Equal(Some "1", subOf m |> Option.bind (fun (_, sm) -> Matches.tryString "port" sm))

[<Fact>]
let ``naming a subcommand selects it, default or not`` () =
    Assert.Equal(Some "build", parseOk [ "build" ] app |> subOf |> Option.map fst)
    Assert.Equal(Some "serve", parseOk [ "serve"; "-p"; "2" ] app |> subOf |> Option.map fst)

[<Fact>]
let ``a word that is no subcommand is an unknown subcommand when the default takes no positionals`` () =
    match Command.tryParse [ "serv" ] app with
    | Error(UnknownSubcommand("serv", Some "serve", _)) -> ()
    | r -> failwithf "unexpected %A" (r |> Result.map (fun _ -> "ok") |> Result.mapError ParseError.render)

[<Fact>]
let ``an unknown flag the default does not know is the default's error`` () =
    match Command.tryParse [ "--zzz" ] app with
    | Error(UnknownArgument("--zzz", _, _, usage)) -> Assert.Contains("app serve", usageText usage)
    | _ -> failwith "expected UnknownArgument from serve"

let withPositional =
    Command.create "app"
    |> Command.subcommand (Command.create "run" |> Command.arg file |> Command.arg (Arg.create "fast" |> Arg.long "fast" |> Arg.flag))
    |> Command.subcommand build
    |> Command.defaultSubcommand "run"

[<Fact>]
let ``a positional goes to a default that takes positionals`` () =
    let m = parseOk [ "a.txt"; "--fast" ] withPositional
    match subOf m with
    | Some("run", sm) ->
        Assert.Equal(Some "a.txt", Matches.tryString "file" sm)
        Assert.True(Matches.flag "fast" sm)
    | _ -> failwith "expected run"

[<Fact>]
let ``after -- everything is the default's positionals`` () =
    let m = parseOk [ "--"; "--fast" ] withPositional
    match subOf m with
    | Some("run", sm) ->
        Assert.Equal(Some "--fast", Matches.tryString "file" sm)
        Assert.False(Matches.flag "fast" sm)
    | _ -> failwith "expected run"

[<Fact>]
let ``a positional declared by the root wins over the default`` () =
    let root = withPositional |> Command.arg (Arg.create "target" |> Arg.positional 1)
    let m = parseOk [ "x" ] root
    Assert.Equal(Some "x", Matches.tryString "target" m)

[<Fact>]
let ``a required arg of the default is reported with the default's usage`` () =
    let strict =
        Command.create "app"
        |> Command.subcommand (Command.create "run" |> Command.arg (Arg.create "file" |> Arg.positional 1 |> Arg.required))
        |> Command.defaultSubcommand "run"
    match Command.tryParse [] strict with
    | Error(MissingRequired([ _ ], usage)) -> Assert.Contains("app run", usageText usage)
    | _ -> failwith "expected MissingRequired"

[<Fact>]
let ``help flags still show the root's help`` () =
    for flag in [ "--help"; "-h" ] do
        match Command.tryParse [ flag ] app with
        | Error(DisplayHelp _) -> ()
        | _ -> failwith "expected help"

[<Fact>]
let ``help marks the default and lists its options`` () =
    match Command.tryParse [ "--help" ] app with
    | Error(DisplayHelpText text) ->
        Assert.Contains("serve", text)
        Assert.Contains("Start the server (default)", text)
        Assert.Contains("Options of the default command 'serve':", text)
        Assert.Contains("--port <PORT>", text)
        Assert.DoesNotContain("(default)", (text.Split('\n') |> Array.filter (fun l -> l.Contains "build") |> String.concat ""))
    | _ -> failwith "expected help"

[<Fact>]
let ``the help model flags the default command`` () =
    let page = Help.page Messages.english false "app" app []
    let items = page.Commands |> List.collect (fun g -> g.Items)
    Assert.True((items |> List.find (fun c -> c.Name = "serve")).Default)
    Assert.False((items |> List.find (fun c -> c.Name = "build")).Default)

[<Fact>]
let ``run: the default handler runs without a subcommand`` () =
    let code, out, _ = run [ "--port"; "1" ] app
    Assert.Equal(0, code)
    Assert.Equal("serve 1\n", out)
    let _, out, _ = run [] app
    Assert.Equal("serve 8080\n", out)
    let _, out, _ = run [ "build" ] app
    Assert.Equal("build\n", out)

// ---- Command.check ----

let errors cmd = Command.check cmd

[<Fact>]
let ``check: a default that is not a subcommand`` () =
    let bad = Command.create "app" |> Command.subcommand build |> Command.defaultSubcommand "nope"
    Assert.Equal<string list>([ "app: default subcommand 'nope' is not one of its subcommands" ], errors bad)

[<Fact>]
let ``check: a default with subcommandRequired, argRequiredElseHelp or external subcommands`` () =
    let b = Command.create "app" |> Command.subcommand build |> Command.defaultSubcommand "build"
    Assert.Equal<string list>([ "app: default subcommand 'build' cannot be combined with subcommandRequired" ], errors (b |> Command.subcommandRequired))
    Assert.Equal<string list>([ "app: default subcommand 'build' cannot be combined with argRequiredElseHelp" ], errors (b |> Command.argRequiredElseHelp))
    Assert.Equal<string list>([ "app: default subcommand 'build' cannot be combined with allowExternalSubcommands" ], errors (b |> Command.allowExternalSubcommands))

[<Fact>]
let ``check: a default arg that reuses a root arg's flag`` () =
    let root = app |> Command.arg (Arg.create "port2" |> Arg.long "port")
    Assert.Equal<string list>(
        [ "app: default subcommand 'serve' has an arg '--port' that 'app' also takes, so the root would read it" ],
        errors root
    )

[<Fact>]
let ``check: a valid default is fine`` () = Assert.Empty(errors app)

[<Fact>]
let ``check: the error is reported by parse as a definition error`` () =
    let bad = Command.create "app" |> Command.defaultSubcommand "nope"
    match Command.tryParse [] bad with
    | Error(DefinitionError _) -> ()
    | _ -> failwith "expected DefinitionError"

[<Fact>]
let ``apps without a default parse as before`` () =
    let plain = Command.create "app" |> Command.subcommand serve
    match Command.tryParse [] plain with
    | Ok m -> Assert.True((subOf m).IsNone)
    | Error e -> failwith (ParseError.render e)

// ---- generated output for an app with a default subcommand (the default's own options) ----

let private pluginWithDefault =
    Command.create "tool"
    |> Command.about "A tool"
    |> Command.arg (Arg.create "quiet" |> Arg.short 'q' |> Arg.long "quiet" |> Arg.flag)
    |> Command.subcommand serve
    |> Command.subcommand build
    |> Command.defaultSubcommand "serve"

[<Fact>]
let ``--flap-describe works for a plugin with a default subcommand`` () =
    for app in [ App.ofCommand pluginWithDefault |> App.plugin "host"; App.ofCommand pluginWithDefault |> App.pluginAnyHost ] do
        match App.tryParse [ "--flap-describe" ] app with
        | Error(DisplayOutput t) ->
            Assert.Contains("serve", t)
            Assert.Contains("port", t)
        | _ -> failwith "no envelope"

[<Fact>]
let ``generated docs work for a default subcommand and list its options on its own page`` () =
    let app = App.ofCommand pluginWithDefault
    let md = Docs.markdown MarkdownOptions.create app
    Assert.Contains("--port", md)
    Assert.Contains("\\-\\-port", Docs.man (ManOptions.create "2026-12-04") app)
    Assert.Contains("\"port\"", Docs.spec SpecOptions.create app)

[<Fact>]
let ``completion scripts generate for a default subcommand`` () =
    let app = App.ofCommand pluginWithDefault
    for shell in [ Bash; Zsh; Fish; PowerShell; Nushell ] do
        Assert.Contains("serve", Completions.generate shell app)
