module Flap.Tests.PluginSpecTests

open Xunit
open Flap
open Flap.Tests.DocsFixture

let private roundTrip (o: SpecOptions) (cmd: App) =
    let spec = Docs.spec o cmd
    match Plugin.ofSpec spec with
    | Ok back -> spec, Docs.spec o (App.ofCommand back)
    | Error e -> failwithf "ofSpec failed: %s" e

[<Fact>]
let ``Docs.spec |> Plugin.ofSpec |> Docs.spec is stable`` () =
    let before, after = roundTrip SpecOptions.create (App.ofCommand app)
    Assert.Equal(before, after)

[<Fact>]
let ``it is stable with hidden items included`` () =
    let o = SpecOptions.create |> SpecOptions.includeHidden
    let before, after = roundTrip o (App.ofCommand app)
    Assert.Equal(before, after)
    Assert.Contains("\"secret\"", after)

[<Fact>]
let ``it is stable for a plugin's own tree and its envelope`` () =
    let cmd = PluginTests.foo
    let before, after = roundTrip SpecOptions.create cmd
    Assert.Equal(before, after)
    match App.tryParse [ "--flap-describe" ] cmd with
    | Error(DisplayOutput envelope) ->
        match Plugin.ofSpec envelope with
        | Ok back -> Assert.Equal(before, Docs.spec SpecOptions.create (App.ofCommand back))
        | Error e -> failwith e
    | _ -> failwith "expected DisplayOutput"

[<Fact>]
let ``the rebuilt command parses like the original`` () =
    match Plugin.ofSpec (Docs.spec SpecOptions.create (App.ofCommand app)) with
    | Ok back ->
        match Command.tryParse [ "--name"; "Ada"; "--style"; "fancy"; "a.txt"; "b.txt"; "-v" ] back with
        | Ok m ->
            Assert.Equal(Some "Ada", Matches.tryString "name" m)
            Assert.Equal(Some "fancy", Matches.tryString "style" m)
            Assert.Equal<string list>([ "a.txt"; "b.txt" ], Matches.getMany "file" m)
            Assert.True(Matches.flag "verbose" m)
        | Error e -> failwith (ParseError.render e)
        Assert.True(Command.tryParse [ "--name"; "Ada"; "send"; "--to"; "bob"; "--by-post" ] back |> Result.isOk)
        // The required `--name` and the required group of `send` are still enforced.
        Assert.True(Command.tryParse [] back |> Result.isError)
        Assert.True(Command.tryParse [ "--name"; "Ada"; "send"; "--to"; "bob" ] back |> Result.isError)
    | Error e -> failwith e

[<Fact>]
let ``ofEnvelope returns what the plugin says about itself`` () =
    let cmd = PluginTests.foo |> App.pluginWith (PluginOptions.forHost "app" >> PluginOptions.minHostApi 2)
    match App.tryParse [ "--flap-describe" ] cmd with
    | Error(DisplayOutput envelope) ->
        match Plugin.ofEnvelope envelope with
        | Ok info ->
            Assert.Equal("app", info.Host)
            Assert.Equal("foo", info.Name)
            Assert.Equal(Some "0.3.1", info.Version)
            Assert.Equal(Some 2, info.MinHostApi)
            Assert.Equal("foo", info.Command.Name)
            Assert.Equal(1, info.Command.Subcommands.Length)
        | Error e -> failwith e
    | _ -> failwith "expected DisplayOutput"

let private reject (json: string) (expected: string) =
    for result in [ Plugin.ofSpec json; Plugin.ofEnvelope json |> Result.map (fun i -> i.Command) ] do
        match result with
        | Error m -> Assert.Contains(expected, m)
        | Ok _ -> failwithf "expected an error containing '%s'" expected

[<Fact>]
let ``an unknown specVersion is rejected`` () =
    Assert.Contains("specVersion: unsupported version 2", (Plugin.ofSpec """{ "specVersion": 2, "name": "x" }""" |> function Error m -> m | Ok _ -> ""))
    reject """{ "flapPlugin": 1, "host": "app", "name": "x", "command": { "specVersion": 2, "name": "x" } }""" "command.specVersion: unsupported version 2"

[<Fact>]
let ``an unknown flapPlugin version is rejected`` () =
    reject """{ "flapPlugin": 2, "host": "app", "name": "x", "command": { "specVersion": 1, "name": "x" } }""" "flapPlugin: unsupported version 2"

[<Fact>]
let ``bad input is an error that names the field`` () =
    Assert.StartsWith("not valid JSON", (Plugin.ofSpec "{ nope" |> function Error m -> m | Ok _ -> ""))
    Assert.Contains("specVersion: missing", (Plugin.ofSpec "{}" |> function Error m -> m | Ok _ -> ""))
    Assert.Contains("expected an object", (Plugin.ofSpec "[]" |> function Error m -> m | Ok _ -> ""))
    let bad = """{ "specVersion": 1, "name": "x", "args": [ { "id": "a", "kind": "option", "action": "bogus" } ] }"""
    Assert.Contains("x.args[0].action: unknown action 'bogus'", (Plugin.ofSpec bad |> function Error m -> m | Ok _ -> ""))
    let notString = """{ "specVersion": 1, "name": "x", "commands": [ { "name": 3 } ] }"""
    Assert.Contains("x.commands[0].name: expected a string", (Plugin.ofSpec notString |> function Error m -> m | Ok _ -> ""))

[<Fact>]
let ``unknown fields are ignored`` () =
    Assert.True(Plugin.ofSpec """{ "specVersion": 1, "name": "x", "future": [1, 2] }""" |> Result.isOk)
