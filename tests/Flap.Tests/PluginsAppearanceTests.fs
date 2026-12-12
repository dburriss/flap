module Flap.Tests.PluginsAppearanceTests

open Xunit
open Flap
open Flap.Tests.FakePluginEnv

let private baseOpts = PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "/data/plugins" |> PluginHostOptions.directory "/opt/app"

let private rootWith (o: PluginHostOptions) =
    Command.create "app"
    |> Command.subcommand (Command.create "build" |> Command.about "Build it")
    |> App.ofCommand
    |> Plugins.enable o

let private fake () =
    let f = Fake(Os.Linux, [])
    f.Plugin("/opt/app/app-foo", Ok(envelope "app" "foo" "Deploy things"))
    f.Plugin("/opt/app/app-remote-sync", Ok(envelope "app" "remote-sync" "Sync remotes"))
    f

let private attached (o: PluginHostOptions) =
    let f = fake ()
    Plugins.discoverWith f.Env o |> fun ps -> Plugins.attach ps (rootWith o)

let private helpText (app: App) =
    match App.tryParse [ "--help" ] app with
    | Error(DisplayHelpText t) -> t
    | _ -> failwith "expected help"

let private sub name (app: App) = app.Command.Subcommands |> List.find (fun s -> s.Name = name)

[<Fact>]
let ``by default plugins have their own heading and the plugin command is visible`` () =
    let app = attached baseOpts
    Assert.Equal(Some "Plugins", (sub "foo" app).CommandHelpHeading)
    Assert.False((sub "plugin" app).HiddenCommand)
    let help = helpText app
    Assert.Contains("Plugins:", help)
    Assert.Contains("plugin", help)

[<Fact>]
let ``hideManagementCommand hides plugin from help but it still parses`` () =
    let app = attached (baseOpts |> PluginHostOptions.hideManagementCommand)
    Assert.True((sub "plugin" app).HiddenCommand)
    Assert.DoesNotContain("  plugin ", helpText app)
    Assert.Contains("foo", helpText app)
    Assert.True((App.tryParse [ "plugin"; "list" ] app |> Result.isOk))
    Assert.Empty(App.check app)

[<Fact>]
let ``enabling again keeps the management command hidden once`` () =
    let o = baseOpts |> PluginHostOptions.hideManagementCommand
    let app = rootWith o |> Plugins.enable o
    Assert.Equal(1, app.Command.Subcommands |> List.filter (fun s -> s.Name = "plugin") |> List.length)
    Assert.True((sub "plugin" app).HiddenCommand)

[<Fact>]
let ``asCommands lists plugins with the ordinary commands`` () =
    let app = attached (baseOpts |> PluginHostOptions.asCommands)
    Assert.Equal(None, (sub "foo" app).CommandHelpHeading)
    let help = helpText app
    Assert.DoesNotContain("Plugins:", help)
    Assert.Contains("foo", help)
    Assert.Contains("Deploy things", help)
    Assert.Empty(App.check app)

[<Fact>]
let ``asCommands wins over heading`` () =
    let app = attached (baseOpts |> PluginHostOptions.heading "Extensions:" |> PluginHostOptions.asCommands)
    Assert.Equal(None, (sub "foo" app).CommandHelpHeading)
    Assert.DoesNotContain("Extensions:", helpText app)

[<Fact>]
let ``heading still renames the group without asCommands`` () =
    let app = attached (baseOpts |> PluginHostOptions.heading "Extensions:")
    Assert.Equal(Some "Extensions", (sub "foo" app).CommandHelpHeading)

[<Fact>]
let ``asCommands also applies to multi-word groups`` () =
    let o = baseOpts |> PluginHostOptions.multiWord |> PluginHostOptions.asCommands
    let app = attached o
    Assert.Equal(None, (sub "remote" app).CommandHelpHeading)
    Assert.Equal(None, ((sub "remote" app).Subcommands |> List.find (fun s -> s.Name = "sync")).CommandHelpHeading)
    Assert.DoesNotContain("Plugins:", helpText app)

[<Fact>]
let ``noManagementCommand leaves no plugin command but plugins still attach`` () =
    let app = attached (baseOpts |> PluginHostOptions.noManagementCommand)
    Assert.False(app.Command.Subcommands |> List.exists (fun s -> s.Name = "plugin"))
    Assert.True((sub "foo" app).Passthrough)
    match App.tryParse [ "plugin"; "list" ] app with
    | Error(UnknownSubcommand _) -> ()
    | other -> failwithf "expected UnknownSubcommand, got %s" (match other with Ok _ -> "Ok" | Error e -> ParseError.render e)
    Assert.DoesNotContain("plugin", helpText app)
