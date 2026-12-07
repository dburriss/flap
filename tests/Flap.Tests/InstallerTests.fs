module Flap.Tests.InstallerTests

open Xunit
open Flap
open Flap.Tests.FakePluginEnv

let private request source : FetchRequest =
    { Source = source
      Pin = None
      Folder = "/data/plugins/foo"
      FileName = "app-foo"
      State = []
      Messages = Messages.english }

[<Fact>]
let ``the default installers are the local file one`` () =
    let o = PluginHostOptions.create "app"
    Assert.Equal<string list>([ "local file" ], o.Installers |> List.map (fun i -> i.Name))

[<Fact>]
let ``installers replaces the list`` () =
    let other = { Installer.localFile with Name = "store" }
    let o = PluginHostOptions.create "app" |> PluginHostOptions.installers [ other ]
    Assert.Equal<string list>([ "store" ], o.Installers |> List.map (fun i -> i.Name))

[<Fact>]
let ``localFile recognises what is not a URL and does not support a pin`` () =
    Assert.True(Installer.localFile.Recognises "/tmp/app-foo")
    Assert.True(Installer.localFile.Recognises "./app-foo")
    Assert.False(Installer.localFile.Recognises "https://example.com/app-foo")
    Assert.False(Installer.localFile.SupportsPin)

[<Fact>]
let ``localFile copies the file, makes it executable and records the source`` () =
    let f = Fake(Os.Linux, [])
    f.File("/tmp/src/app-foo", "#!/bin/sh\n")
    let fetched = Installer.localFile.Fetch f.Env (request "/tmp/src/app-foo")
    match fetched with
    | Ok r ->
        Assert.Equal("/data/plugins/foo/app-foo", r.Path)
        Assert.Equal("/tmp/src/app-foo", r.Source)
        Assert.True(f.Env.IsExecutable r.Path)
        Assert.Equal(Some "#!/bin/sh\n", f.Content r.Path)
    | Error e -> failwith e

[<Fact>]
let ``localFile joins with a backslash on Windows`` () =
    let f = Fake(Os.Windows, [])
    f.File("C:\\src\\app-foo.exe", "x")
    let r = Installer.localFile.Fetch f.Env { request "C:\\src\\app-foo.exe" with Folder = "C:\\p\\foo"; FileName = "app-foo.exe" }
    Assert.Equal(Ok "C:\\p\\foo\\app-foo.exe", r |> Result.map (fun x -> x.Path))

[<Fact>]
let ``localFile says when the file is missing`` () =
    let f = Fake(Os.Linux, [])
    Assert.Equal(Error "there is no file '/nope'", Installer.localFile.Fetch f.Env (request "/nope") |> Result.map (fun x -> x.Path))
    Assert.Empty f.Copies

[<Fact>]
let ``localFile reports a copy that fails`` () =
    let f = Fake(Os.Linux, [])
    f.File("/tmp/app-foo", "x")
    f.FailCopies <- true
    Assert.Equal(Error "access denied", Installer.localFile.Fetch f.Env (request "/tmp/app-foo") |> Result.map (fun x -> x.Path))
