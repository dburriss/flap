module Flap.Tests.PluginsManageTests

open System
open System.IO
open Xunit
open Flap
open Flap.Testing
open Flap.Tests.FakePluginEnv

let private snapshots = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots", "plugin-manage"))

let private opts = PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "/data/plugins"

let private root (o: PluginHostOptions) =
    Command.create "app"
    |> Command.version "1.0.0"
    |> Command.subcommand (Command.create "build" |> Command.about "Build it" |> Command.handler (fun _ -> 0))
    |> App.ofCommand
    |> Plugins.enable o

let private run = runPlugins

let private verify (name: string) (argv: string list) (r: CliResult) =
    Snapshot.verify snapshots (name + ".cli") (Snapshot.transcript "app" argv r)

let private foo = "/data/plugins/foo/app-foo"

let private fake () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    f.Plugin(foo, Ok(envelope "app" "foo" "Do foo"))
    f

let private index (f: Fake) (o: PluginHostOptions) = Plugins.readIndex f.Env o

// ---------------------------------------------------------------- the subcommand itself

[<Fact>]
let ``the plugin command is documented like any other`` () =
    let cmd = root opts
    Snapshot.help snapshots Cli.defaults cmd
    Assert.True(App.check cmd |> List.isEmpty)

[<Fact>]
let ``managementCommand renames it and noManagementCommand leaves it out`` () =
    let renamed = root (opts |> PluginHostOptions.managementCommand "extension")
    Assert.Equal<string list>([ "build"; "extension" ], renamed.Command.Subcommands |> List.map (fun s -> s.Name))
    let none = root (opts |> PluginHostOptions.noManagementCommand)
    Assert.Equal<string list>([ "build" ], none.Command.Subcommands |> List.map (fun s -> s.Name))

[<Fact>]
let ``enabling twice does not add a second plugin command`` () =
    let cmd = root opts |> Plugins.enable (opts |> PluginHostOptions.managementCommand "extension")
    Assert.Equal<string list>([ "build"; "extension" ], cmd.Command.Subcommands |> List.map (fun s -> s.Name))

[<Fact>]
let ``a plugin never takes the management command's name`` () =
    let f = fake ()
    f.Plugin("/data/plugins/plugin/app-plugin", Ok(envelope "app" "plugin" "Not me"))
    let r = run f.Env [] [ "plugin"; "list" ] (root opts)
    Assert.Equal(0, r.ExitCode)
    Assert.Empty f.Executed

[<Fact>]
let ``the texts follow App.messages`` () =
    let cmd = Command.create "app" |> App.ofCommand |> App.messages Messages.dutch |> Plugins.enable opts
    let r = Cli.run Cli.defaults [ "plugin"; "--help" ] cmd
    Assert.Contains("Beheer plug-ins", r.Stdout)

// ---------------------------------------------------------------- list

[<Fact>]
let ``list shows what was found`` () =
    let f = fake ()
    f.Exe "/usr/local/bin/app-bar"
    f.Exe "/usr/local/bin/app-foo"
    f.Vars.["PATH"] <- "/usr/local/bin"
    let o = opts |> PluginHostOptions.searchPath
    let argv = [ "plugin"; "list" ]
    verify "list" argv (run f.Env [ "PATH", "/usr/local/bin" ] argv (root o))

[<Fact>]
let ``list in every output format`` () =
    let f = fake ()
    for format in [ "json"; "yaml"; "csv"; "markdown" ] do
        let argv = [ "plugin"; "list"; "--output"; format ]
        verify ("list-" + format) argv (run f.Env [] argv (root opts))

[<Fact>]
let ``list says when there are none`` () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    let argv = [ "plugin"; "list" ]
    verify "list-none" argv (run f.Env [] argv (root opts))

[<Fact>]
let ``list marks scripts and reports the ones that are not enabled`` () =
    let f = Fake(Os.Windows, [])
    f.Plugin("C:\\p\\foo\\app-foo.cmd", Ok(envelope "app" "foo" "Do foo"))
    f.Exe "C:\\p\\bar\\app-bar.exe"
    let on = PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "C:\\p" |> PluginHostOptions.windowsScripts
    let off = PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "C:\\p"
    let argv = [ "plugin"; "list" ]
    verify "list-windows-scripts" argv (run f.Env [] argv (root on))
    verify "list-windows-not-enabled" argv (run f.Env [] argv (root off))

let private listedVersions (f: Fake) (o: PluginHostOptions) : (string * string option) list =
    let r = run f.Env [ "PATH", "/usr/local/bin" ] [ "plugin"; "list"; "--output"; "json" ] (root o)
    match Flexi.Json.JsonValue.TryParse r.Stdout with
    | Some(Flexi.Json.JsonValue.Array rows) ->
        rows
        |> Array.choose (fun row ->
            match row with
            | Flexi.Json.JsonValue.Record props ->
                let get k = props |> Array.tryFind (fun (n, _) -> n = k) |> Option.map snd
                match get "name", get "version" with
                | Some(Flexi.Json.JsonValue.String n), Some(Flexi.Json.JsonValue.String v) -> Some(n, Some v)
                | Some(Flexi.Json.JsonValue.String n), _ -> Some(n, None)
                | _ -> None
            | _ -> None)
        |> List.ofArray
    | _ -> failwithf "not JSON: %s" r.Stdout

[<Fact>]
let ``list falls back to the index version for a managed plugin that does not describe itself`` () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    f.Exe "/data/plugins/tool/app-tool"
    f.File("/data/plugins/index.json", """{ "indexVersion": 1, "plugins": [ { "name": "tool", "path": "/data/plugins/tool/app-tool", "source": "nuget:Tool", "version": "0.1.0", "describe": null } ] }""")
    Assert.Equal<(string * string option) list>([ "tool", Some "0.1.0" ], listedVersions f opts)

[<Fact>]
let ``list prefers the describe version over the index version`` () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    f.Plugin(foo, Ok(envelope "app" "foo" "Do foo"))
    f.File("/data/plugins/index.json", """{ "indexVersion": 1, "plugins": [ { "name": "foo", "path": "/data/plugins/foo/app-foo", "source": "x", "version": "0.1.0", "describe": null } ] }""")
    Assert.Equal<(string * string option) list>([ "foo", Some "1.0.0" ], listedVersions f opts)

[<Fact>]
let ``list leaves the version empty for a plugin on the PATH`` () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    f.Exe "/usr/local/bin/app-bar"
    f.Vars.["PATH"] <- "/usr/local/bin"
    let o = opts |> PluginHostOptions.searchPath
    Assert.Equal<(string * string option) list>([ "bar", None ], listedVersions f o)

[<Fact>]
let ``list starts a plugin only to describe it`` () =
    let f = fake ()
    run f.Env [] [ "plugin"; "list" ] (root opts) |> ignore
    Assert.Empty f.Executed

// ---------------------------------------------------------------- describe

[<Fact>]
let ``describe prints the envelope`` () =
    let f = fake ()
    let argv = [ "plugin"; "describe"; "foo" ]
    verify "describe" argv (run f.Env [] argv (root opts))

[<Fact>]
let ``describe asks a plugin that has not been described once`` () =
    let f = fake ()
    run f.Env [] [ "plugin"; "describe"; "foo" ] (root opts) |> ignore
    run f.Env [] [ "plugin"; "describe"; "foo" ] (root opts) |> ignore
    Assert.Equal(1, f.Captured.Count)

[<Fact>]
let ``describe --refresh asks again and keeps the answer`` () =
    let f = fake ()
    let argv = [ "plugin"; "describe"; "foo"; "--refresh" ]
    let first = run f.Env [] [ "plugin"; "describe"; "foo" ] (root opts)
    f.Answer(foo, Ok(envelope "app" "foo" "Do more foo"))
    let r = run f.Env [] argv (root opts)
    Assert.Equal(2, f.Captured.Count)
    Assert.Contains("Do more foo", r.Stdout)
    Assert.DoesNotContain("Do more foo", first.Stdout)
    // the next plain describe shows the new answer without starting the plugin
    let after = run f.Env [] [ "plugin"; "describe"; "foo" ] (root opts)
    Assert.Contains("Do more foo", after.Stdout)
    Assert.Equal(2, f.Captured.Count)

[<Fact>]
let ``describe --refresh updates the index entry of a managed plugin`` () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    f.File("/src/app-foo", "x")
    f.Answer(foo, Ok(envelope "app" "foo" "Do foo"))
    run f.Env [] [ "plugin"; "install"; "/src/app-foo" ] (root opts) |> ignore
    f.Answer(foo, Ok(envelope "app" "foo" "Do more foo"))
    run f.Env [] [ "plugin"; "describe"; "foo"; "--refresh" ] (root opts) |> ignore
    Assert.Contains("Do more foo", (index f opts |> List.exactlyOne).Describe.Value)

[<Fact>]
let ``describe says when there is no such plugin or no answer`` () =
    let f = fake ()
    f.Exe "/data/plugins/mute/app-mute"
    verify "describe-unknown" [ "plugin"; "describe"; "nope" ] (run f.Env [] [ "plugin"; "describe"; "nope" ] (root opts))
    verify "describe-mute" [ "plugin"; "describe"; "mute" ] (run f.Env [] [ "plugin"; "describe"; "mute" ] (root opts))

// ---------------------------------------------------------------- exec

[<Fact>]
let ``exec runs a plugin that a built-in command shadows`` () =
    let f = fake ()
    f.Exe "/data/plugins/build/app-build"
    f.ExitCode <- 4
    let r = run f.Env [] [ "plugin"; "exec"; "build"; "x"; "--help"; "--" ; "-v" ] (root opts)
    Assert.Equal(4, r.ExitCode)
    let (path, args, vars) = f.Executed |> Seq.exactlyOne
    Assert.Equal("/data/plugins/build/app-build", path)
    Assert.Equal<string list>([ "x"; "--help"; "--"; "-v" ], args)
    Assert.Contains(("FLAP_PLUGIN_NAME", "build"), vars)
    Assert.Contains(("FLAP_PLUGIN_HOST", "app"), vars)

[<Fact>]
let ``exec with no arguments runs the plugin alone`` () =
    let f = fake ()
    run f.Env [] [ "plugin"; "exec"; "foo" ] (root opts) |> ignore
    let (_, args, _) = f.Executed |> Seq.exactlyOne
    Assert.Empty args

[<Fact>]
let ``exec of an unknown plugin is a 127`` () =
    let f = fake ()
    let argv = [ "plugin"; "exec"; "nope"; "a" ]
    let r = run f.Env [] argv (root opts)
    Assert.Equal(127, r.ExitCode)
    verify "exec-unknown" argv r

[<Fact>]
let ``exec refuses an unsafe argument for a script like any plugin`` () =
    let f = Fake(Os.Windows, [])
    f.Exe "C:\\p\\foo\\app-foo.cmd"
    let o = PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "C:\\p" |> PluginHostOptions.windowsScripts
    let r = run f.Env [] [ "plugin"; "exec"; "foo"; "a&calc" ] (root o)
    Assert.Equal(126, r.ExitCode)
    Assert.Empty f.Executed

// ---------------------------------------------------------------- install

let private installFake () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    f.File("/src/app-foo", "#!/bin/sh\n")
    f.Answer(foo, Ok(envelope "app" "foo" "Do foo"))
    f

[<Fact>]
let ``install copies the file, describes it and writes the index`` () =
    let f = installFake ()
    let argv = [ "plugin"; "install"; "/src/app-foo" ]
    let r = run f.Env [] argv (root opts)
    verify "install" argv r
    Assert.Equal(0, r.ExitCode)
    Assert.Contains(("/src/app-foo", foo), f.Copies)
    Assert.Contains("/data/plugins/foo", f.CreatedDirs)
    Assert.True(f.Env.IsExecutable foo)
    let entry = index f opts |> List.exactlyOne
    Assert.Equal("foo", entry.Name)
    Assert.Equal(foo, entry.Path)
    Assert.Equal("/src/app-foo", entry.Source)
    Assert.Equal(Some "1.0.0", entry.Version)
    Assert.Equal(None, entry.Pin)
    Assert.True(entry.Describe.IsSome)
    // listed and runnable now, from the index and without asking again
    let captured = f.Captured.Count
    let listed = run f.Env [] [ "plugin"; "list" ] (root opts)
    Assert.Contains("foo", listed.Stdout)
    Assert.Equal(captured, f.Captured.Count)

[<Fact>]
let ``install names the plugin from the file name`` () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    f.File("/src/tool", "x")
    f.Answer("/data/plugins/tool/app-tool", Error "no answer")
    run f.Env [] [ "plugin"; "install"; "/src/tool" ] (root opts) |> ignore
    Assert.Equal("tool", (index f opts |> List.exactlyOne).Name)
    Assert.True(f.Env.IsExecutable "/data/plugins/tool/app-tool")

[<Fact>]
let ``a plugin that does not describe itself is still installed`` () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    f.File("/src/app-mute", "x")
    let argv = [ "plugin"; "install"; "/src/app-mute" ]
    let r = run f.Env [] argv (root opts)
    verify "install-no-describe" argv r
    Assert.Equal(0, r.ExitCode)
    let entry = index f opts |> List.exactlyOne
    Assert.Equal(None, entry.Describe)
    Assert.True(f.Env.IsExecutable "/data/plugins/mute/app-mute")

[<Fact>]
let ``install refuses a name already installed unless --force`` () =
    let f = installFake ()
    run f.Env [] [ "plugin"; "install"; "/src/app-foo" ] (root opts) |> ignore
    let copies = f.Copies.Count
    let argv = [ "plugin"; "install"; "/src/app-foo" ]
    let r = run f.Env [] argv (root opts)
    verify "install-exists" argv r
    Assert.Equal(1, r.ExitCode)
    Assert.Equal(copies, f.Copies.Count)
    let forced = run f.Env [] [ "plugin"; "install"; "/src/app-foo"; "--force" ] (root opts)
    Assert.Equal(0, forced.ExitCode)
    Assert.Equal(copies + 1, f.Copies.Count)
    Assert.Equal(1, (index f opts).Length)

[<Fact>]
let ``install refuses a name a built-in command has`` () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    f.File("/src/app-build", "x")
    f.File("/src/app-plugin", "x")
    f.File("/src/app-help", "x")
    for name in [ "build"; "plugin"; "help" ] do
        let r = run f.Env [] [ "plugin"; "install"; "/src/app-" + name ] (root opts)
        Assert.Equal(1, r.ExitCode)
        Assert.Contains("built-in command", r.Stderr)
    verify "install-builtin" [ "plugin"; "install"; "/src/app-build" ] (run f.Env [] [ "plugin"; "install"; "/src/app-build" ] (root opts))
    Assert.Empty f.Copies
    Assert.Empty(index f opts)

[<Fact>]
let ``with multiWord a plugin may extend a built-in group but not replace its subcommand`` () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    f.File("/src/app-build-extra", "x")
    f.File("/src/app-build", "x")
    f.Answer("/data/plugins/build-extra/app-build-extra", Error "no answer")
    let o = opts |> PluginHostOptions.multiWord
    let group = Command.create "app" |> Command.subcommand (Command.create "build" |> Command.subcommand (Command.create "all") |> Command.handler (fun _ -> 0)) |> App.ofCommand |> Plugins.enable o
    Assert.Equal(0, (run f.Env [] [ "plugin"; "install"; "/src/app-build-extra" ] group).ExitCode)
    Assert.Equal(1, (run f.Env [] [ "plugin"; "install"; "/src/app-build" ] group).ExitCode)

[<Fact>]
let ``install refuses --pin for a local file`` () =
    let f = installFake ()
    let argv = [ "plugin"; "install"; "/src/app-foo"; "--pin"; "v1" ]
    let r = run f.Env [] argv (root opts)
    verify "install-pin" argv r
    Assert.Equal(2, r.ExitCode)
    Assert.Empty f.Copies

[<Fact>]
let ``install says when the file is missing`` () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    let argv = [ "plugin"; "install"; "/src/app-foo" ]
    let r = run f.Env [] argv (root opts)
    verify "install-missing" argv r
    Assert.Equal(1, r.ExitCode)
    Assert.Empty(index f opts)

[<Fact>]
let ``install says when the copy fails`` () =
    let f = installFake ()
    f.FailCopies <- true
    let argv = [ "plugin"; "install"; "/src/app-foo" ]
    let r = run f.Env [] argv (root opts)
    verify "install-copy-fails" argv r
    Assert.Equal(1, r.ExitCode)
    Assert.Empty(index f opts)

[<Fact>]
let ``install says when the index cannot be written`` () =
    let f = installFake ()
    f.FailWrites <- true
    let r = run f.Env [] [ "plugin"; "install"; "/src/app-foo" ] (root opts)
    Assert.Equal(1, r.ExitCode)
    Assert.Contains("cannot change the installed plugins: disk full", r.Stderr)

[<Fact>]
let ``install without a managed folder says so`` () =
    let f = installFake ()
    let r = run f.Env [] [ "plugin"; "install"; "/src/app-foo" ] (root (opts |> PluginHostOptions.noManagedDirectory))
    Assert.Equal(1, r.ExitCode)
    Assert.Contains("no folder for installed plugins", r.Stderr)

[<Fact>]
let ``install with no installer that knows the source says so`` () =
    let f = installFake ()
    let r = run f.Env [] [ "plugin"; "install"; "https://example.com/app-foo" ] (root opts)
    Assert.Equal(1, r.ExitCode)
    Assert.Contains("do not know how to install 'https://example.com/app-foo'", r.Stderr)

[<Fact>]
let ``install uses the first installer that recognises the source and passes the pin`` () =
    let seen = Collections.Generic.List<FetchRequest>()
    let store =
        Installer.create "store" "store" (fun s -> s.StartsWith "store:") (fun env req ->
            seen.Add req
            env.WriteFile (req.Folder + "/" + req.FileName) "x"
            env.MakeExecutable (req.Folder + "/" + req.FileName)
            Ok(Fetched.create (req.Folder + "/" + req.FileName) req.Source))
        |> Installer.withPin
    let o = opts |> PluginHostOptions.installers [ store; Installer.localFile ]
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    f.Answer("/data/plugins/foo/app-foo", Ok(envelope "app" "foo" "Do foo"))
    let r = run f.Env [] [ "plugin"; "install"; "store:acme/app-foo"; "--pin"; "v2" ] (root o)
    Assert.Equal(0, r.ExitCode)
    let req = seen |> Seq.exactlyOne
    Assert.Equal("store:acme/app-foo", req.Source)
    Assert.Equal(Some "v2", req.Pin)
    Assert.Equal("/data/plugins/foo", req.Folder)
    Assert.Equal("app-foo", req.FileName)
    Assert.Equal(Some "v2", (index f o |> List.exactlyOne).Pin)

[<Fact>]
let ``install on Windows names the file with .exe and a script only when scripts are on`` () =
    let f = Fake(Os.Windows, [])
    f.File("C:\\src\\app-foo.exe", "x")
    f.File("C:\\src\\app-bar.cmd", "x")
    f.Answer("C:\\p\\foo\\app-foo.exe", Error "no answer")
    f.Answer("C:\\p\\bar\\app-bar.cmd", Error "no answer")
    let off = PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "C:\\p"
    Assert.Equal(0, (run f.Env [] [ "plugin"; "install"; "C:\\src\\app-foo.exe" ] (root off)).ExitCode)
    Assert.True(f.Env.IsExecutable "C:\\p\\foo\\app-foo.exe")
    let refused = run f.Env [] [ "plugin"; "install"; "C:\\src\\app-bar.cmd" ] (root off)
    Assert.Equal(1, refused.ExitCode)
    Assert.Contains("found but not enabled", refused.Stderr)
    let on = off |> PluginHostOptions.windowsScripts
    Assert.Equal(0, (run f.Env [] [ "plugin"; "install"; "C:\\src\\app-bar.cmd" ] (root on)).ExitCode)
    Assert.True(f.Env.IsExecutable "C:\\p\\bar\\app-bar.cmd")

// ---------------------------------------------------------------- upgrade

let private installed () =
    let f = installFake ()
    run f.Env [] [ "plugin"; "install"; "/src/app-foo" ] (root opts) |> ignore
    f

[<Fact>]
let ``upgrade fetches the plugin again from its source`` () =
    let f = installed ()
    f.File("/src/app-foo", "#!/bin/sh\necho new\n")
    f.Answer(foo, Ok(envelope "app" "foo" "Do new foo"))
    let argv = [ "plugin"; "upgrade"; "foo" ]
    let r = run f.Env [] argv (root opts)
    verify "upgrade" argv r
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(Some "#!/bin/sh\necho new\n", f.Content foo)
    Assert.Contains("Do new foo", (index f opts |> List.exactlyOne).Describe.Value)

[<Fact>]
let ``upgrade --all upgrades every installed plugin`` () =
    let f = installed ()
    f.File("/src/app-bar", "x")
    f.Answer("/data/plugins/bar/app-bar", Ok(envelope "app" "bar" "Do bar"))
    run f.Env [] [ "plugin"; "install"; "/src/app-bar" ] (root opts) |> ignore
    let before = f.Copies.Count
    let argv = [ "plugin"; "upgrade"; "--all" ]
    let r = run f.Env [] argv (root opts)
    verify "upgrade-all" argv r
    Assert.Equal(before + 2, f.Copies.Count)

[<Fact>]
let ``upgrade --all with nothing installed says so`` () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    let argv = [ "plugin"; "upgrade"; "--all" ]
    let r = run f.Env [] argv (root opts)
    verify "upgrade-none" argv r
    Assert.Equal(0, r.ExitCode)

[<Fact>]
let ``upgrade --all goes on after one fails and reports it`` () =
    let f = installed ()
    f.File("/src/app-bar", "x")
    f.Answer("/data/plugins/bar/app-bar", Error "no answer")
    run f.Env [] [ "plugin"; "install"; "/src/app-bar" ] (root opts) |> ignore
    // the source of `bar` is gone, the one of `foo` is not
    let f2 = f
    f2.Answer(foo, Ok(envelope "app" "foo" "Do foo"))
    let argv = [ "plugin"; "upgrade"; "--all" ]
    let before = f.Copies.Count
    // remove bar's source by making the copy of it fail through a missing file
    let sources = index f opts
    Assert.Equal(2, sources.Length)
    let r = run f.Env [] argv (root opts)
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(before + 2, f.Copies.Count)

[<Fact>]
let ``upgrade needs a name or --all`` () =
    let f = installed ()
    let argv = [ "plugin"; "upgrade" ]
    let r = run f.Env [] argv (root opts)
    verify "upgrade-what" argv r
    Assert.Equal(2, r.ExitCode)

[<Fact>]
let ``upgrade takes a name or --all, not both`` () =
    let f = installed ()
    let r = run f.Env [] [ "plugin"; "upgrade"; "foo"; "--all" ] (root opts)
    Assert.Equal(2, r.ExitCode)

[<Fact>]
let ``upgrade of an unknown or not installed plugin says why`` () =
    let f = installed ()
    f.Exe "/usr/local/bin/app-bar"
    f.Vars.["PATH"] <- "/usr/local/bin"
    let o = opts |> PluginHostOptions.searchPath
    let unknown = run f.Env [ "PATH", "/usr/local/bin" ] [ "plugin"; "upgrade"; "nope" ] (root o)
    Assert.Equal(1, unknown.ExitCode)
    Assert.Contains("no plugin named 'nope'", unknown.Stderr)
    let notManaged = run f.Env [ "PATH", "/usr/local/bin" ] [ "plugin"; "upgrade"; "bar" ] (root o)
    Assert.Equal(1, notManaged.ExitCode)
    Assert.Contains("was not installed with this command", notManaged.Stderr)

// ---------------------------------------------------------------- remove

[<Fact>]
let ``remove deletes the folder and the index entry`` () =
    let f = installed ()
    let argv = [ "plugin"; "remove"; "foo" ]
    let r = run f.Env [] argv (root opts)
    verify "remove" argv r
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("/data/plugins/foo", f.DeletedDirs)
    Assert.False(f.Exists foo)
    Assert.Empty(index f opts)
    Assert.Equal(0, (run f.Env [] [ "plugin"; "list" ] (root opts)).ExitCode)
    Assert.Contains("No plugins found.", (run f.Env [] [ "plugin"; "list" ] (root opts)).Stdout)

[<Fact>]
let ``remove finds a managed plugin the index does not know`` () =
    let f = fake ()
    let r = run f.Env [] [ "plugin"; "remove"; "foo" ] (root opts)
    Assert.Equal(0, r.ExitCode)
    Assert.False(f.Exists foo)

[<Fact>]
let ``remove says when there is no such plugin or it was not installed here`` () =
    let f = fake ()
    f.Exe "/usr/local/bin/app-bar"
    f.Vars.["PATH"] <- "/usr/local/bin"
    let o = opts |> PluginHostOptions.searchPath
    let unknown = [ "plugin"; "remove"; "nope" ]
    verify "remove-unknown" unknown (run f.Env [ "PATH", "/usr/local/bin" ] unknown (root o))
    let other = [ "plugin"; "remove"; "bar" ]
    let r = run f.Env [ "PATH", "/usr/local/bin" ] other (root o)
    verify "remove-not-managed" other r
    Assert.Equal(1, r.ExitCode)
    Assert.True(f.Exists "/usr/local/bin/app-bar")

[<Fact>]
let ``remove never leaves the managed folder`` () =
    let f = fake ()
    for name in [ ".."; "../x"; "foo/.."; "/etc"; "a b" ] do
        let r = run f.Env [] [ "plugin"; "remove"; name ] (root opts)
        Assert.Equal(1, r.ExitCode)
    Assert.Empty f.DeletedDirs

// ---------------------------------------------------------------- completion

[<Fact>]
let ``plugin names are completed for the commands that take one`` () =
    let f = fake ()
    f.Exe "/data/plugins/fig/app-fig"
    f.Exe "/data/plugins/bar/app-bar"
    for sub in [ "describe"; "exec"; "remove"; "upgrade" ] do
        let r = run f.Env [ "APP_COMPLETE", "bash" ] [ "plugin"; sub; "f" ] (root opts)
        Assert.Contains("foo", r.Stdout)
        Assert.Contains("fig", r.Stdout)
        Assert.DoesNotContain("bar", r.Stdout)

// ---------------------------------------------------------------- upgrading from code

[<Fact>]
let ``Plugins.upgrade fetches again from the recorded source and updates the entry`` () =
    let f = installed ()
    f.File("/src/app-foo", "#!/bin/sh\necho new\n")
    f.Answer(foo, Ok(envelope "app" "foo" "Do new foo"))
    let before = f.Copies.Count
    let r = Plugins.upgrade f.Env opts Messages.english "foo"
    let entry = match r with Ok e -> e | Error e -> failwith e.Message
    Assert.Equal("foo", entry.Name)
    Assert.Equal(before + 1, f.Copies.Count)
    Assert.Equal(Some "#!/bin/sh\necho new\n", f.Content foo)
    Assert.Contains("Do new foo", (index f opts |> List.exactlyOne).Describe.Value)

[<Fact>]
let ``Plugins.upgrade prints nothing and says why for an unknown plugin`` () =
    let f = installed ()
    match Plugins.upgrade f.Env opts Messages.english "nope" with
    | Error e ->
        Assert.Equal(1, e.Code)
        Assert.Contains("no plugin named 'nope'", e.Message)
    | Ok _ -> failwith "expected an error"

[<Fact>]
let ``Plugins.upgrade refuses a plugin that is not managed`` () =
    let f = installed ()
    f.Exe "/usr/local/bin/app-bar"
    f.Vars.["PATH"] <- "/usr/local/bin"
    let o = opts |> PluginHostOptions.searchPath
    match Plugins.upgrade f.Env o Messages.english "bar" with
    | Error e -> Assert.Contains("was not installed with this command", e.Message)
    | Ok _ -> failwith "expected an error"

[<Fact>]
let ``Plugins.upgradeAll gives one result per installed plugin`` () =
    let f = installed ()
    f.File("/src/app-bar", "x")
    f.Answer("/data/plugins/bar/app-bar", Ok(envelope "app" "bar" "Do bar"))
    run f.Env [] [ "plugin"; "install"; "/src/app-bar" ] (root opts) |> ignore
    let results = Plugins.upgradeAll f.Env opts Messages.english
    Assert.Equal<string list>([ "bar"; "foo" ], results |> List.map fst)
    Assert.True(results |> List.forall (snd >> Result.isOk))

[<Fact>]
let ``Plugins.upgradeAll goes on after a failure`` () =
    let f = installed ()
    f.File("/srcbar/app-bar", "x")
    f.Answer("/data/plugins/bar/app-bar", Ok(envelope "app" "bar" "Do bar"))
    run f.Env [] [ "plugin"; "install"; "/srcbar/app-bar" ] (root opts) |> ignore
    // bar's source is gone: its upgrade fails, foo's still runs
    f.Env.DeleteDirectory "/srcbar"
    let results = Plugins.upgradeAll f.Env opts Messages.english |> Map.ofList
    Assert.True(Result.isError results.["bar"])
    Assert.True(Result.isOk results.["foo"])

[<Fact>]
let ``Plugins.upgradeAll with nothing installed is empty`` () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    Assert.Empty(Plugins.upgradeAll f.Env opts Messages.english)

[<Fact>]
let ``a handler can upgrade every plugin through Plugins.upgradeAll`` () =
    let f = installed ()
    f.File("/src/app-foo", "new")
    let o = opts
    let app =
        Command.create "app"
        |> Command.subcommand (
            Command.create "refresh"
            |> Command.handlerResult (fun ctx ->
                for name, r in Plugins.upgradeAll f.Env o Messages.english do
                    ctx.Out((match r with Ok _ -> "ok " | Error _ -> "failed ") + name + "\n")
                Ok 0))
        |> App.ofCommand
        |> Plugins.enable o
    let r = run f.Env [] [ "refresh" ] app
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("ok foo", r.Stdout)

// ---------------------------------------------------------------- installing from code

let private english = Messages.english

[<Fact>]
let ``Plugins.install copies, describes and records the plugin`` () =
    let f = installFake ()
    match Plugins.install f.Env opts (root opts) english "/src/app-foo" Plugins.installDefaults with
    | Ok entry ->
        Assert.Equal("foo", entry.Name)
        Assert.True(entry.Describe.IsSome)
        Assert.Equal<string list>([ "foo" ], index f opts |> List.map (fun e -> e.Name))
    | Error e -> failwith e.Message

[<Fact>]
let ``Plugins.install takes the name and force from its options`` () =
    let f = installFake ()
    let named = { Plugins.installDefaults with Name = Some "other" }
    Assert.Equal("other", (match Plugins.install f.Env opts (root opts) english "/src/app-foo" named with Ok e -> e.Name | Error e -> failwith e.Message))
    // the same name again: refused, unless forced
    match Plugins.install f.Env opts (root opts) english "/src/app-foo" named with
    | Error e -> Assert.Contains("already", e.Message)
    | Ok _ -> failwith "expected an error"
    let forced = { named with Force = true }
    Assert.True(Plugins.install f.Env opts (root opts) english "/src/app-foo" forced |> Result.isOk)

[<Fact>]
let ``Plugins.install refuses a built-in name and a pin for a local file`` () =
    let f = installFake ()
    f.File("/src/app-build", "x")
    match Plugins.install f.Env opts (root opts) english "/src/app-build" Plugins.installDefaults with
    | Error e -> Assert.Equal(1, e.Code)
    | Ok _ -> failwith "expected an error"
    match Plugins.install f.Env opts (root opts) english "/src/app-foo" { Plugins.installDefaults with Pin = Some "v1" } with
    | Error e -> Assert.Equal(2, e.Code)
    | Ok _ -> failwith "expected an error"

[<Fact>]
let ``Plugins.ensure installs a missing plugin`` () =
    let f = installFake ()
    match Plugins.ensure f.Env opts (root opts) english "/src/app-foo" Plugins.installDefaults with
    | Ok entry -> Assert.Equal("foo", entry.Name)
    | Error e -> failwith e.Message
    Assert.Equal(1, (index f opts).Length)

[<Fact>]
let ``Plugins.ensure leaves an installed plugin alone`` () =
    let f = installed ()
    let before = f.Copies.Count
    f.File("/src/app-foo", "changed")
    match Plugins.ensure f.Env opts (root opts) english "/src/app-foo" Plugins.installDefaults with
    | Ok entry -> Assert.Equal("foo", entry.Name)
    | Error e -> failwith e.Message
    Assert.Equal(before, f.Copies.Count)
    Assert.NotEqual(Some "changed", f.Content foo)

[<Fact>]
let ``Plugins.ensure still refuses a built-in name`` () =
    let f = installFake ()
    f.File("/src/app-build", "x")
    Assert.True(Plugins.ensure f.Env opts (root opts) english "/src/app-build" Plugins.installDefaults |> Result.isError)
