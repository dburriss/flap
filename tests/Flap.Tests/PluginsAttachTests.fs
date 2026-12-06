module Flap.Tests.PluginsAttachTests

open System.IO
open Xunit
open Flap
open Flap.Testing
open Flap.Tests.FakePluginEnv

let private opts = PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "/data/plugins" |> PluginHostOptions.directory "/opt/app"
let private snapshots = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots", "plugins"))

let private remote = Command.create "remote" |> Command.about "Manage remotes" |> Command.subcommand (Command.create "add" |> Command.about "Add one")

let private root =
    Command.create "app"
    |> Command.about "The host"
    |> Command.version "2.0.0"
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag |> Arg.global' |> Arg.help "Print more")
    |> Command.subcommand (Command.create "build" |> Command.about "Build it")
    |> Command.subcommand remote
    |> App.ofCommand
    |> Plugins.enable opts

let private fake () =
    let f = Fake(Os.Linux, [])
    f.Plugin("/opt/app/app-foo", Ok(envelope "app" "foo" "Deploy things"))
    f.Plugin("/opt/app/app-bare", Error "not a flap program")
    f

let private attached (f: Fake) = Plugins.discoverWith f.Env opts |> fun ps -> Plugins.attach ps root

[<Fact>]
let ``each plugin is a passthrough stub carrying what it described`` () =
    let cmd = attached (fake ())
    let foo = cmd.Command.Subcommands |> List.find (fun s -> s.Name = "foo")
    Assert.True(foo.Passthrough)
    Assert.Equal(Some "Deploy things", foo.About)
    Assert.Equal(Some "1.0.0", foo.VersionText)
    Assert.Equal(1, foo.Subcommands.Length)
    let bare = cmd.Command.Subcommands |> List.find (fun s -> s.Name = "bare")
    Assert.True(bare.Passthrough)
    Assert.Equal(None, bare.About)
    Assert.Empty(App.check cmd)

[<Fact>]
let ``words after the plugin name are forwarded untouched`` () =
    let cmd = attached (fake ())
    match App.tryParse [ "-v"; "foo"; "deploy"; "prod"; "--help"; "-v" ] cmd with
    | Ok m ->
        Assert.True(Matches.flag "verbose" m)
        let (name, sm) = m.Sub.Value
        Assert.Equal("foo", name)
        Assert.Equal<string list>([ "deploy"; "prod"; "--help"; "-v" ], Matches.externalArgs sm)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``a built-in command always wins over a plugin of the same name`` () =
    let f = Fake(Os.Linux, [])
    f.Plugin("/opt/app/app-build", Ok(envelope "app" "build" "Imposter"))
    f.Plugin("/opt/app/app-help", Ok(envelope "app" "help" "Imposter"))
    f.Plugin("/opt/app/app-plugin", Ok(envelope "app" "plugin" "Imposter"))
    let cmd = Plugins.discoverWith f.Env opts |> fun ps -> Plugins.attach ps root
    Assert.Equal(root.Command.Subcommands.Length, cmd.Command.Subcommands.Length)
    Assert.Equal(Some "Build it", (cmd.Command.Subcommands |> List.find (fun s -> s.Name = "build")).About)
    Assert.False((cmd.Command.Subcommands |> List.find (fun s -> s.Name = "build")).Passthrough)

[<Fact>]
let ``a described alias does not take a name from a built-in`` () =
    let f = Fake(Os.Linux, [])
    let cmd = Command.create "foo" |> Command.alias "b" |> App.ofCommand |> App.plugin "app"
    let text = match App.tryParse [ "--flap-describe" ] cmd with Error(DisplayOutput t) -> t | _ -> failwith "x"
    f.Plugin("/opt/app/app-foo", Ok text)
    let attached = Plugins.discoverWith f.Env opts |> fun ps -> Plugins.attach ps root
    Assert.Empty((attached.Command.Subcommands |> List.find (fun s -> s.Name = "foo")).CommandAliases)
    Assert.Empty(App.check attached)

[<Fact>]
let ``a plugin's flags may clash with the host's globals`` () =
    let f = Fake(Os.Linux, [])
    let plug = Command.create "foo" |> Command.arg (Arg.create "v" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag) |> App.ofCommand |> App.plugin "app"
    let text = match App.tryParse [ "--flap-describe" ] plug with Error(DisplayOutput t) -> t | _ -> failwith "x"
    f.Plugin("/opt/app/app-foo", Ok text)
    Assert.Empty(App.check (Plugins.discoverWith f.Env opts |> fun ps -> Plugins.attach ps root))

[<Fact>]
let ``an unknown name suggests built-ins and plugins together`` () =
    let cmd = attached (fake ())
    let r = Cli.run Cli.defaults [ "fo" ] cmd
    Assert.Equal(2, r.ExitCode)
    Assert.Contains("'foo'", r.Stderr)
    let b = Cli.run Cli.defaults [ "buidl" ] cmd
    Assert.Contains("'build'", b.Stderr)

[<Fact>]
let ``the heading comes from the options`` () =
    let f = fake ()
    let custom = opts |> PluginHostOptions.heading "Extensions:"
    let cmd = Plugins.attach (Plugins.discoverWith f.Env custom) (root |> Plugins.enable custom)
    let help = (Cli.run Cli.defaults [ "--help" ] cmd).Stdout
    Assert.Contains("Extensions:", help)
    Assert.DoesNotContain("Plugins:", help)

[<Fact>]
let ``without enable the heading is Plugins`` () =
    let cmd = Plugins.attach (Plugins.discoverWith (fake ()).Env opts) { root with Options = { root.Options with HostPlugins = None } }
    Assert.Contains("Plugins:", (Cli.run Cli.defaults [ "--help" ] cmd).Stdout)

let private multi = opts |> PluginHostOptions.multiWord

[<Fact>]
let ``multi-word plugins go under a built-in command or a new group`` () =
    let f = Fake(Os.Linux, [])
    f.Plugin("/opt/app/app-remote-sync", Ok(envelope "app" "sync" "Sync remotes"))
    f.Plugin("/opt/app/app-cloud-up", Ok(envelope "app" "up" "Start cloud"))
    f.Plugin("/opt/app/app-cloud-down", Ok(envelope "app" "down" "Stop cloud"))
    let cmd = Plugins.attach (Plugins.discoverWith f.Env multi) (root |> Plugins.enable multi)
    let remote = cmd.Command.Subcommands |> List.find (fun s -> s.Name = "remote")
    Assert.Equal<string list>([ "add"; "sync" ], remote.Subcommands |> List.map (fun s -> s.Name))
    Assert.True((remote.Subcommands |> List.find (fun s -> s.Name = "sync")).Passthrough)
    let cloud = cmd.Command.Subcommands |> List.find (fun s -> s.Name = "cloud")
    Assert.False(cloud.Passthrough)
    Assert.Equal<string list>([ "down"; "up" ], cloud.Subcommands |> List.map (fun s -> s.Name))
    Assert.Empty(App.check cmd)
    match App.tryParse [ "remote"; "sync"; "--now" ] cmd with
    | Ok m -> Assert.Equal<string list>([ "--now" ], Matches.externalArgs (snd (snd m.Sub.Value).Sub.Value))
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``no plugins leaves the command as it was`` () =
    // App has function-valued settings, so it has no structural equality: the tree is compared, the settings are untouched.
    let attached = Plugins.attach [] root
    Assert.Equal(root.Command, attached.Command)
    Assert.True(obj.ReferenceEquals(root.Options, attached.Options))
    Assert.True(obj.ReferenceEquals(root.Look, attached.Look))

[<Fact>]
let ``help, docs and completions see the plugins`` () =
    let cmd = attached (fake ())
    // `foo --help` goes to the plugin, so the stubs' own help is shown through `help <name>`.
    Snapshot.errors
        snapshots
        Cli.defaults
        cmd
        [ "root-help", [ "--help" ]
          "help-foo", [ "help"; "foo" ]
          "help-foo-deploy", [ "help"; "foo"; "deploy" ]
          "help-bare", [ "help"; "bare" ]
          "unknown", [ "fo" ] ]
    Snapshot.completions snapshots cmd
    Snapshot.docs snapshots (ManOptions.create "2026-12-06") cmd
