module Flap.Tests.PluginTests

open System.IO
open Xunit
open Flap
open Flap.Console
open Flap.Testing

let private deploy =
    Command.create "deploy"
    |> Command.about "Deploy now"
    |> Command.arg (Arg.create "target" |> Arg.positional 1 |> Arg.required |> Arg.help "Where to")

// A plugin `foo` of host `app`, with a required arg and a required subcommand, so describing it must skip both.
let foo =
    Command.create "foo"
    |> Command.about "Deploy things"
    |> Command.version "0.3.1"
    |> Command.arg (Arg.create "region" |> Arg.long "region" |> Arg.required |> Arg.help "Region")
    |> Command.subcommand deploy
    |> Command.subcommandRequired
    |> App.ofCommand
    |> App.plugin "app"

let private hosted = Cli.defaults |> Cli.withEnv [ "FLAP_PLUGIN_HOST", "app"; "FLAP_PLUGIN_NAME", "foo"; "FLAP_PLUGIN_API", "1" ]
let private snapshots sub = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots", "plugin", sub))

[<Fact>]
let ``--flap-describe prints the envelope and exits 0, skipping required args`` () =
    let r = Cli.run Cli.defaults [ "--flap-describe" ] foo
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("", r.Stderr)
    match r.Parsed with
    | Error(DisplayOutput json) ->
        Assert.Equal(json, r.Stdout)
        Assert.StartsWith("{\n  \"flapPlugin\": 1,\n  \"host\": \"app\",\n  \"name\": \"foo\",\n  \"version\": \"0.3.1\",\n  \"contractFlag\": true,\n  \"command\": {\n    \"specVersion\": 1,", json)
        Assert.DoesNotContain("minHostApi", json)
    | _ -> failwith "expected DisplayOutput"

[<Fact>]
let ``the describe flag is hidden from the description`` () =
    match App.tryParse [ "--flap-describe" ] foo with
    | Error(DisplayOutput json) -> Assert.DoesNotContain("--flap-describe", json)
    | _ -> failwith "expected DisplayOutput"

[<Fact>]
let ``minHostApi is written to the envelope`` () =
    let cmd = { foo with Options = { foo.Options with Plugin = None } } |> App.pluginWith (PluginOptions.forHost "app" >> PluginOptions.minHostApi 2)
    match App.tryParse [ "--flap-describe" ] cmd with
    | Error(DisplayOutput json) -> Assert.Contains("\"minHostApi\": 2,", json)
    | _ -> failwith "expected DisplayOutput"

[<Fact>]
let ``a plugin without a version describes it as null`` () =
    let cmd = Command.create "bar" |> App.ofCommand |> App.plugin "app"
    match App.tryParse [ "--flap-describe" ] cmd with
    | Error(DisplayOutput json) -> Assert.Contains("\"version\": null,", json)
    | _ -> failwith "expected DisplayOutput"

[<Fact>]
let ``without the flag a plugin parses like any command`` () =
    match App.tryParse [ "--region"; "eu"; "deploy"; "prod" ] foo with
    | Ok m -> Assert.Equal(Some "eu", Matches.tryString "region" m)
    | Error e -> failwith (ParseError.render e)
    match App.tryParse [ "deploy"; "prod" ] foo with
    | Error(MissingRequired _) -> ()
    | _ -> failwith "expected MissingRequired"

[<Fact>]
let ``started by its host, usage and errors say app foo`` () =
    let r = Cli.run hosted [ "--region"; "eu" ] foo
    Assert.Equal(2, r.ExitCode)
    Assert.Contains("Usage: app foo ", r.Stderr)
    let h = Cli.run hosted [ "--help" ] foo
    Assert.Contains("Usage: app foo ", h.Stdout)
    let d = Cli.run hosted [ "deploy" ] foo
    Assert.Contains("Usage: app foo deploy", d.Stderr)
    let v = Cli.run hosted [ "--version" ] foo
    Assert.Contains("app foo 0.3.1", v.Stdout)

[<Fact>]
let ``standalone without the variables`` () =
    let r = Cli.run Cli.defaults [ "--region"; "eu" ] foo
    Assert.Contains("Usage: foo ", r.Stderr)
    Assert.DoesNotContain("app foo", r.Stderr)

[<Fact>]
let ``variables for another host or plugin do not apply`` () =
    for env in [ [ "FLAP_PLUGIN_HOST", "other"; "FLAP_PLUGIN_NAME", "foo" ]
                 [ "FLAP_PLUGIN_HOST", "app"; "FLAP_PLUGIN_NAME", "bar" ]
                 [ "FLAP_PLUGIN_HOST", "app" ] ] do
        let r = Cli.run (Cli.defaults |> Cli.withEnv env) [ "--help" ] foo
        Assert.Contains("Usage: foo ", r.Stdout)
        Assert.DoesNotContain("app foo", r.Stdout)

[<Fact>]
let ``a command that is not a plugin ignores the variables`` () =
    let plain = Command.create "foo" |> Command.about "x"
    let r = Cli.run hosted [ "--help" ] (App.ofCommand plain)
    Assert.Contains("Usage: foo", r.Stdout)

let private coloured = Cli.withColour Colour16 Cli.defaults |> fun o -> o

let private helpOf (cli: CliOptions) (cmd: App) = (Cli.run cli [ "--help" ] cmd).Stdout

[<Fact>]
let ``the host's theme applies to a plugin it started`` () =
    let winter = Theme.tryFind "winter" |> Option.get
    let env = [ "FLAP_PLUGIN_HOST", "app"; "FLAP_PLUGIN_NAME", "foo"; "FLAP_PLUGIN_THEME", "winter" ]
    let viaHost = helpOf (coloured |> Cli.withEnv env) foo
    let viaOwn = helpOf (coloured |> Cli.withEnv (env |> List.filter (fun (k, _) -> k <> "FLAP_PLUGIN_THEME"))) foo
    // The same plugin with the host's theme set directly: it differs from the plugin's own theme, and matches.
    let direct = helpOf (coloured |> Cli.withEnv (env |> List.filter (fun (k, _) -> k <> "FLAP_PLUGIN_THEME"))) (foo |> App.theme winter)
    Assert.NotEqual<string>(viaOwn, viaHost)
    Assert.Equal<string>(direct, viaHost)

[<Fact>]
let ``ownTheme keeps the plugin's theme`` () =
    let own = { foo with Options = { foo.Options with Plugin = None } } |> App.pluginWith (PluginOptions.forHost "app" >> PluginOptions.ownTheme)
    let env = [ "FLAP_PLUGIN_HOST", "app"; "FLAP_PLUGIN_NAME", "foo"; "FLAP_PLUGIN_THEME", "winter" ]
    let a = helpOf (coloured |> Cli.withEnv env) own
    let b = helpOf (coloured |> Cli.withEnv (env |> List.filter (fun (k, _) -> k <> "FLAP_PLUGIN_THEME"))) own
    Assert.Equal<string>(b, a)

[<Fact>]
let ``the user's themeFromEnv variable wins over the host's theme`` () =
    let cmd = foo |> App.themeFromEnv "FOO_THEME"
    let host = [ "FLAP_PLUGIN_HOST", "app"; "FLAP_PLUGIN_NAME", "foo"; "FLAP_PLUGIN_THEME", "winter" ]
    let user = helpOf (coloured |> Cli.withEnv (host @ [ "FOO_THEME", "cyberpunk" ])) cmd
    let userOnly = helpOf (coloured |> Cli.withEnv (host @ [ "FOO_THEME", "cyberpunk" ] |> List.filter (fun (k, _) -> k <> "FLAP_PLUGIN_THEME"))) cmd
    Assert.Equal<string>(userOnly, user)

[<Fact>]
let ``the theme variable is ignored outside the contract`` () =
    let env = [ "FLAP_PLUGIN_THEME", "winter" ]
    Assert.Equal<string>(helpOf coloured foo, helpOf (coloured |> Cli.withEnv env) foo)

[<Fact>]
let ``describe and help are pinned`` () =
    Snapshot.errors
        (snapshots "standalone")
        Cli.defaults
        foo
        [ "describe", [ "--flap-describe" ]
          "standalone-help", [ "--help" ]
          "standalone-error", [ "--region"; "eu" ] ]
    Snapshot.errors
        (snapshots "hosted")
        hosted
        foo
        [ "hosted-help", [ "--help" ]
          "hosted-error", [ "--region"; "eu" ]
          "hosted-subcommand-error", [ "deploy" ] ]

[<Fact>]
let ``an arg of the app's own named flap-describe is a definition error`` () =
    let clash = Command.create "foo" |> Command.arg (Arg.create "x" |> Arg.long "flap-describe" |> Arg.flag) |> App.ofCommand |> App.plugin "app"
    Assert.Contains(App.check clash, fun m -> m.Contains "reserved for App.plugin")
    let sameId = Command.create "foo" |> Command.arg (Arg.create "flap-describe" |> Arg.flag) |> App.ofCommand |> App.plugin "app"
    Assert.Contains(App.check sameId, fun m -> m.Contains "reserved for App.plugin")
    match App.tryParse [] clash with
    | Error(DefinitionError m) -> Assert.Contains("reserved for App.plugin", m)
    | _ -> failwith "expected DefinitionError"

[<Fact>]
let ``calling plugin twice is fine`` () =
    Assert.Empty(App.check (foo |> App.plugin "other"))

let private hostedEnv = function
    | "FLAP_PLUGIN_HOST" -> Some "app"
    | "FLAP_PLUGIN_NAME" -> Some "foo"
    | _ -> None

[<Fact>]
let ``errors raised by the app say app foo when the host started the plugin`` () =
    let usage (e: ParseError) = match e with Custom(_, _, u) -> usageText u | _ -> failwith "expected Custom"
    Assert.StartsWith("Usage: app foo ", usage (App.errorWith hostedEnv foo "bad"))
    Assert.StartsWith("Usage: foo ", usage (App.errorWith (fun _ -> None) foo "bad"))
    Assert.StartsWith("Usage: foo ", usage (App.error foo "bad"))
    Assert.StartsWith("Usage: app foo deploy", usage (App.errorAtWith hostedEnv [ "deploy" ] foo "bad"))
    Assert.StartsWith("Usage: foo deploy", usage (App.errorAt [ "deploy" ] foo "bad"))

[<Fact>]
let ``the no-handler message says app foo`` () =
    let r = Cli.run hosted [ "--region"; "eu"; "deploy"; "x" ] foo
    Assert.Contains("no handler for 'app foo deploy'", r.Stderr)
    let s = Cli.run Cli.defaults [ "--region"; "eu"; "deploy"; "x" ] foo
    Assert.Contains("no handler for 'foo deploy'", s.Stderr)
