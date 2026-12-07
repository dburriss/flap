module Flap.Tests.PluginsDescribeTests

open Xunit
open Flap
open Flap.Tests.FakePluginEnv

let private opts =
    PluginHostOptions.create "app"
    |> PluginHostOptions.managedDirectory "/data/plugins"
    |> PluginHostOptions.directory "/opt/app"

let private env () = Fake(Os.Linux, [ "HOME", "/home/u" ])
let private cacheFile = "/home/u/.cache/app/plugins/describe.json"
let private foo = "/opt/app/app-foo"

[<Fact>]
let ``describe runs the plugin with --flap-describe and the timeout`` () =
    let f = env ()
    f.Plugin(foo, Ok(envelope "app" "foo" "Deploy things"))
    let p = Plugins.discoverWith f.Env opts |> List.exactlyOne
    Assert.Equal("Deploy things", p.Description.Value.Command.About.Value)
    Assert.Equal(Some "1.0.0", p.Description.Value.Version)
    let (path, args, timeout) = f.Captured |> Seq.exactlyOne
    Assert.Equal(foo, path)
    Assert.Equal<string list>([ "--flap-describe" ], args)
    Assert.Equal(System.TimeSpan.FromSeconds 2., timeout)

[<Fact>]
let ``the answer is cached, so the next time nothing is started`` () =
    let f = env ()
    f.Plugin(foo, Ok(envelope "app" "foo" "Deploy things"))
    Plugins.discoverWith f.Env opts |> ignore
    Assert.Contains(cacheFile, f.Writes |> Seq.map fst)
    let again = Plugins.discoverWith f.Env opts |> List.exactlyOne
    Assert.Equal(1, f.Captured.Count)
    Assert.Equal("Deploy things", again.Description.Value.Command.About.Value)

[<Fact>]
let ``a changed file is described again`` () =
    let f = env ()
    f.Plugin(foo, Ok(envelope "app" "foo" "v1"))
    Plugins.discoverWith f.Env opts |> ignore
    f.Plugin(foo, Ok(envelope "app" "foo" "v2"))
    f.Restamp(foo, 99L, 5L)
    let p = Plugins.discoverWith f.Env opts |> List.exactlyOne
    Assert.Equal(2, f.Captured.Count)
    Assert.Equal("v2", p.Description.Value.Command.About.Value)
    // and the cache holds one entry for the path, not two
    Assert.Equal(1, (f.Content cacheFile).Value.Split("\"path\"").Length - 1)

[<Fact>]
let ``a plugin without a valid answer is listed without a description, and that is cached`` () =
    let f = env ()
    f.Plugin(foo, Error "timed out")
    f.Plugin("/opt/app/app-bar", Ok "not json")
    f.Plugin("/opt/app/app-baz", Ok """{ "flapPlugin": 2, "host": "app", "name": "baz", "command": { "specVersion": 1, "name": "baz" } }""")
    f.Plugin("/opt/app/app-qux", Ok(envelope "other" "qux" "for another host"))
    let found = Plugins.discoverWith f.Env opts
    Assert.Equal(4, found.Length)
    Assert.All(found, fun p -> Assert.True(p.Description.IsNone))
    Plugins.discoverWith f.Env opts |> ignore
    Assert.Equal(4, f.Captured.Count)

[<Fact>]
let ``a managed plugin takes its description from the index without starting it`` () =
    let f = env ()
    f.Exe "/data/plugins/foo/app-foo"
    let entry: Plugins.IndexEntry =
        { Name = "foo"; Path = "/data/plugins/foo/app-foo"; Source = "/tmp/app-foo"; Version = Some "1.0.0"; Pin = None
          Describe = Some(envelope "app" "foo" "From the index"); Installer = None; State = [] }
    Assert.Equal(Ok(), Plugins.writeIndex f.Env opts [ entry ])
    let p = Plugins.discoverWith f.Env opts |> List.exactlyOne
    Assert.Equal("From the index", p.Description.Value.Command.About.Value)
    Assert.Empty(f.Captured)
    Assert.Empty(f.Writes |> Seq.filter (fun (path, _) -> path = cacheFile))

[<Fact>]
let ``a managed plugin missing from the index is described like any other`` () =
    let f = env ()
    f.Plugin("/data/plugins/foo/app-foo", Ok(envelope "app" "foo" "By hand"))
    let p = Plugins.discoverWith f.Env opts |> List.exactlyOne
    Assert.Equal("By hand", p.Description.Value.Command.About.Value)
    Assert.Equal(1, f.Captured.Count)

[<Fact>]
let ``the index round-trips`` () =
    let f = env ()
    let entries: Plugins.IndexEntry list =
        [ { Name = "foo"; Path = "/data/plugins/foo/app-foo"; Source = "https://x/y"; Version = Some "1.2.3"; Pin = Some "v1.2.3"
            Describe = Some(envelope "app" "foo" "Foo"); Installer = Some "github"; State = [ "feed", "https://f/index.json" ] }
          { Name = "bar"; Path = "/data/plugins/bar/app-bar"; Source = "local"; Version = None; Pin = None; Describe = None; Installer = None; State = [] } ]
    Assert.Equal(Ok(), Plugins.writeIndex f.Env opts entries)
    Assert.Equal("/data/plugins/index.json", f.Writes |> Seq.last |> fst)
    let back = Plugins.readIndex f.Env opts
    Assert.Equal(2, back.Length)
    Assert.Equal(entries.[0].Source, back.[0].Source)
    Assert.Equal(Some "v1.2.3", back.[0].Pin)
    Assert.Equal(Some "github", back.[0].Installer)
    Assert.Equal<(string * string) list>([ "feed", "https://f/index.json" ], back.[0].State)
    Assert.Equal(None, back.[1].Installer)
    Assert.Equal<(string * string) list>([], back.[1].State)
    Assert.Equal(None, back.[1].Version)
    Assert.Equal(None, back.[1].Describe)
    Assert.True(Plugin.ofEnvelope back.[0].Describe.Value |> Result.isOk)

[<Fact>]
let ``a missing, broken or newer index is empty`` () =
    let f = env ()
    Assert.Empty(Plugins.readIndex f.Env opts)
    f.File("/data/plugins/index.json", "{ nope")
    Assert.Empty(Plugins.readIndex f.Env opts)
    f.File("/data/plugins/index.json", """{ "indexVersion": 2, "plugins": [ { "name": "x", "path": "/x" } ] }""")
    Assert.Empty(Plugins.readIndex f.Env opts)

[<Fact>]
let ``a write that fails is an error for the index and silent for the cache`` () =
    let f = env ()
    f.FailWrites <- true
    Assert.Equal(Error "disk full", Plugins.writeIndex f.Env opts [])
    f.Plugin(foo, Ok(envelope "app" "foo" "x"))
    let p = Plugins.discoverWith f.Env opts |> List.exactlyOne
    Assert.True(p.Description.IsSome)

[<Fact>]
let ``no index without a managed folder`` () =
    let f = env ()
    let o = PluginHostOptions.create "app" |> PluginHostOptions.noManagedDirectory
    Assert.True(Plugins.writeIndex f.Env o [] |> Result.isError)
    Assert.Empty(Plugins.readIndex f.Env o)

[<Fact>]
let ``nothing is described when plugins are turned off`` () =
    let f = env ()
    f.Plugin(foo, Ok(envelope "app" "foo" "x"))
    f.Vars.["APP_NO_PLUGINS"] <- "1"
    Assert.Empty(Plugins.discoverWith f.Env (opts |> PluginHostOptions.disableEnv "APP_NO_PLUGINS"))
    Assert.Empty(f.Captured)
