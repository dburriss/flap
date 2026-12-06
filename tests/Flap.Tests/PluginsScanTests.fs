module Flap.Tests.PluginsScanTests

open Xunit
open Flap
open Flap.Tests.FakePluginEnv

let private opts = PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "/data/plugins"
let private names (ps: DiscoveredPlugin list) = ps |> List.map (fun p -> p.Name)

[<Fact>]
let ``options default as the design says`` () =
    let o = PluginHostOptions.create "app"
    Assert.Equal("app-", o.NamePrefix)
    Assert.False(o.UsePath)
    Assert.Equal(Some "plugin", o.ManageCommand)
    Assert.Equal("Plugins:", o.Heading)
    Assert.Equal(System.TimeSpan.FromSeconds 2., o.DescribeTimeout)

[<Fact>]
let ``the managed folder is under the data dir by default`` () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    Assert.Equal(Some "/home/u/.local/share/app/plugins", Plugins.managedDirectory f.Env (PluginHostOptions.create "app"))
    Assert.Equal(Some "/home/u/.local/share/app/plugins/index.json", Plugins.indexPath f.Env (PluginHostOptions.create "app"))
    Assert.Equal(Some "/home/u/.cache/app/plugins/describe.json", Plugins.cachePath f.Env (PluginHostOptions.create "app"))
    Assert.Equal(None, Plugins.managedDirectory f.Env (PluginHostOptions.create "app" |> PluginHostOptions.noManagedDirectory))

[<Fact>]
let ``finds managed plugins as folder slash prefix name`` () =
    let f = Fake(Os.Linux, [])
    f.Exe "/data/plugins/foo/app-foo"
    f.Exe "/data/plugins/bar/app-bar"
    f.Exe "/data/plugins/wrong/app-other"      // the file must be named for its folder
    f.File("/data/plugins/index.json", "{}")  // not a plugin
    let found = Plugins.scan f.Env opts
    Assert.Equal<string list>([ "bar"; "foo" ], names found)
    Assert.Equal("/data/plugins/foo/app-foo", (found |> List.find (fun p -> p.Name = "foo")).Path)
    Assert.Equal(Managed, found.Head.Source)

[<Fact>]
let ``a file that is not executable is ignored`` () =
    let f = Fake(Os.Linux, [])
    f.File("/data/plugins/foo/app-foo", "x")
    Assert.Empty(Plugins.scan f.Env opts)

[<Fact>]
let ``named folders come after the managed one, the PATH only when asked`` () =
    let f = Fake(Os.Linux, [ "PATH", "/usr/bin::/opt/bin" ])
    f.Exe "/opt/app/app-foo"
    f.Exe "/opt/bin/app-bar"
    f.Exe "/usr/bin/app-baz"
    f.Exe "/usr/bin/ls"
    let o = opts |> PluginHostOptions.directory "/opt/app"
    Assert.Equal<string list>([ "foo" ], names (Plugins.scan f.Env o))
    let withPath = Plugins.scan f.Env (o |> PluginHostOptions.searchPath)
    Assert.Equal<string list>([ "bar"; "baz"; "foo" ], names withPath)
    Assert.Equal(Directory "/opt/app", (withPath |> List.find (fun p -> p.Name = "foo")).Source)
    Assert.Equal(OnPath, (withPath |> List.find (fun p -> p.Name = "bar")).Source)

[<Fact>]
let ``the first match wins and the others are shadowed`` () =
    let f = Fake(Os.Linux, [ "PATH", "/usr/bin:/opt/bin" ])
    f.Exe "/data/plugins/foo/app-foo"
    f.Exe "/opt/app/app-foo"
    f.Exe "/usr/bin/app-foo"
    f.Exe "/opt/bin/app-foo"
    let found = Plugins.scan f.Env (opts |> PluginHostOptions.directory "/opt/app" |> PluginHostOptions.searchPath)
    let foo = found |> List.exactlyOne
    Assert.Equal("/data/plugins/foo/app-foo", foo.Path)
    Assert.Equal<string list>([ "/opt/app/app-foo"; "/usr/bin/app-foo"; "/opt/bin/app-foo" ], foo.Shadowed)

[<Fact>]
let ``names must look like a-z0-9 then a-z0-9 underscore dash`` () =
    let f = Fake(Os.Linux, [])
    for n in [ "good"; "a1"; "foo-bar"; "foo_bar"; "Upper"; "-x"; "_x"; "has.dot"; "has space" ] do
        f.Exe("/opt/app/app-" + n)
    f.Exe "/opt/app/app-"
    f.Exe "/opt/app/other-thing"
    let found = Plugins.scan f.Env (opts |> PluginHostOptions.directory "/opt/app")
    Assert.Equal<string list>([ "a1"; "foo-bar"; "foo_bar"; "good" ], names found)

[<Fact>]
let ``a custom prefix`` () =
    let f = Fake(Os.Linux, [])
    f.Exe "/opt/app/tool-foo"
    f.Exe "/opt/app/app-bar"
    let found = Plugins.scan f.Env (opts |> PluginHostOptions.prefix "tool-" |> PluginHostOptions.directory "/opt/app")
    Assert.Equal<string list>([ "foo" ], names found)

[<Fact>]
let ``multi-word splits at dashes and underscore is a dash`` () =
    let f = Fake(Os.Linux, [])
    f.Exe "/opt/app/app-remote-sync"
    f.Exe "/opt/app/app-foo_bar"
    f.Exe "/opt/app/app-a--b"
    f.Exe "/opt/app/app-c-"
    let o = opts |> PluginHostOptions.directory "/opt/app"
    let single = Plugins.scan f.Env o
    Assert.Contains("remote-sync", names single)
    let multi = Plugins.scan f.Env (o |> PluginHostOptions.multiWord)
    let sync = multi |> List.find (fun p -> p.Name = "remote sync")
    Assert.Equal<string list>([ "remote"; "sync" ], sync.Words)
    Assert.Equal<string list>([ "foo-bar" ], (multi |> List.find (fun p -> p.Name = "foo-bar")).Words)
    Assert.DoesNotContain(multi, fun p -> p.Name.StartsWith "a" || p.Name.StartsWith "c")

[<Fact>]
let ``on Windows only exe files are plugins, scripts when asked`` () =
    let f = Fake(Os.Windows, [ "PATH", "C:\\bin;C:\\tools" ])
    f.Exe "C:\\bin\\app-foo.exe"
    f.Exe "C:\\bin\\app-bar.cmd"
    f.Exe "C:\\tools\\app-baz.bat"
    f.Exe "C:\\tools\\app-qux"
    f.Exe "C:\\tools\\app-APP.EXE"
    let o = PluginHostOptions.create "app" |> PluginHostOptions.noManagedDirectory |> PluginHostOptions.searchPath
    Assert.Equal<string list>([ "foo" ], names (Plugins.scan f.Env o))
    let withScripts = Plugins.scan f.Env (o |> PluginHostOptions.windowsScripts)
    Assert.Equal<string list>([ "bar"; "baz"; "foo" ], names withScripts)
    Assert.True((withScripts |> List.find (fun p -> p.Name = "bar")).Script)
    Assert.False((withScripts |> List.find (fun p -> p.Name = "foo")).Script)

[<Fact>]
let ``the managed folder on Windows uses exe`` () =
    let f = Fake(Os.Windows, [])
    f.Exe "C:\\p\\foo\\app-foo.exe"
    let found = Plugins.scan f.Env (PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "C:\\p")
    Assert.Equal("C:\\p\\foo\\app-foo.exe", (found |> List.exactlyOne).Path)

[<Fact>]
let ``the end user can turn plugins off`` () =
    let f = Fake(Os.Linux, [])
    f.Exe "/data/plugins/foo/app-foo"
    let o = opts |> PluginHostOptions.disableEnv "APP_NO_PLUGINS"
    Assert.Equal(1, (Plugins.scan f.Env o).Length)
    for off in [ "1"; "true"; "yes" ] do
        f.Vars.["APP_NO_PLUGINS"] <- off
        Assert.Empty(Plugins.scan f.Env o)
    for on in [ ""; "0"; "false" ] do
        f.Vars.["APP_NO_PLUGINS"] <- on
        Assert.Equal(1, (Plugins.scan f.Env o).Length)

[<Fact>]
let ``scanning runs nothing`` () =
    let f = Fake(Os.Linux, [])
    f.Exe "/data/plugins/foo/app-foo"
    Plugins.scan f.Env opts |> ignore
    Assert.Empty(f.Captured)
    Assert.Empty(f.Executed)

[<Fact>]
let ``enable records the options on the command`` () =
    let c = Command.create "app" |> App.ofCommand |> Plugins.enable opts
    Assert.Equal(Some opts, c.Options.HostPlugins)
