module Flap.Plugins.Dotnet.Tests.GitHubTests

open System
open System.IO
open System.IO.Compression
open System.Runtime.InteropServices
open System.Text
open Xunit
open Flap
open Flap.Plugins.Dotnet
open Flap.Tests.FakePluginEnv

// ---------------------------------------------------------------- fixtures

let private asset (name: string) : GitHub.Asset = { Name = name; Url = "https://api/assets/" + name }

/// A release as JSON: its tag under `tagKey` (`tag_name` in the API, `tagName` for `gh`) and these assets.
let releaseJson (tagKey: string) (tag: string) (names: string list) =
    let assets = names |> List.map (fun n -> $"{{\"name\":\"{n}\",\"url\":\"https://api/assets/{n}\"}}") |> String.concat ","
    $"{{\"{tagKey}\":\"{tag}\",\"assets\":[{assets}]}}"

let private release (names: string list) = releaseJson "tag_name" "v1" names

let zipOf (files: (string * string) list) : byte[] =
    use m = new MemoryStream()
    (use zip = new ZipArchive(m, ZipArchiveMode.Create, true)
     for name, content in files do
         let e = zip.CreateEntry name
         use w = new StreamWriter(e.Open())
         w.Write content)
    m.ToArray()

let tarGzOf (files: (string * string) list) : byte[] =
    use m = new MemoryStream()
    (use gz = new GZipStream(m, CompressionMode.Compress, true)
     use tar = new Formats.Tar.TarWriter(gz)
     for name, content in files do
         let e = new Formats.Tar.PaxTarEntry(Formats.Tar.TarEntryType.RegularFile, name)
         e.DataStream <- new MemoryStream(Encoding.UTF8.GetBytes content)
         tar.WriteEntry e)
    m.ToArray()

let bytes (s: string) = Encoding.UTF8.GetBytes s

/// A fake GitHub: the answers by URL, and what was asked and written.
type private Net(answers: (string * Result<byte[], string>) list) =
    let table = dict answers
    member val Asked = Collections.Generic.List<string * (string * string) list>() with get
    member val Written = Collections.Generic.List<string * byte[]>() with get
    member n.Options(fake: Fake) : GitHub.Options =
        { ApiBase = "https://api"
          Arch = Architecture.X64
          Get =
            fun url headers ->
                n.Asked.Add((url, headers))
                match table.TryGetValue url with
                | true, r -> r
                | _ -> Error("no answer for " + url)
          WriteBytes =
            fun path content ->
                n.Written.Add((path, content))
                fake.File(path, Encoding.UTF8.GetString content) }

let request source pin : FetchRequest =
    { Source = source
      Pin = pin
      Folder = "/data/plugins/foo"
      FileName = "app-foo"
      State = []
      Messages = Messages.english }

let linux () = Fake(Os.Linux, [ "HOME", "/home/u" ])

// ---------------------------------------------------------------- the source

[<Fact>]
let ``a source is gh:owner/repo`` () =
    Assert.Equal(Some("acme", "app-foo"), GitHub.parseSource "gh:acme/app-foo")
    Assert.Equal(None, GitHub.parseSource "gh:acme")
    Assert.Equal(None, GitHub.parseSource "gh:acme/a/b")
    Assert.Equal(None, GitHub.parseSource "gh:/app")
    Assert.Equal(None, GitHub.parseSource "acme/app-foo")

[<Fact>]
let ``the installer recognises gh sources only and supports a pin`` () =
    Assert.True(GitHub.github.Recognises "gh:acme/app-foo")
    Assert.False(GitHub.github.Recognises "/tmp/app-foo")
    Assert.False(GitHub.github.Recognises "https://github.com/acme/app-foo")
    Assert.True(GitHub.github.SupportsPin)

// ---------------------------------------------------------------- choosing the asset

let private pick os arch stem names =
    GitHub.pickAsset os arch stem (names |> List.map asset) |> Result.map (fun (a, _) -> a.Name)

[<Fact>]
let ``the asset for this OS and CPU is chosen, whatever its spelling`` () =
    let all =
        [ "app-foo-linux-x64.tar.gz"; "app-foo-linux-arm64.tar.gz"; "app-foo-osx-arm64.tar.gz"; "app-foo-osx-x64.tar.gz"
          "app-foo-win-x64.zip"; "app-foo-win-arm64.zip" ]
    Assert.Equal(Ok "app-foo-linux-x64.tar.gz", pick Os.Linux Architecture.X64 "app-foo" all)
    Assert.Equal(Ok "app-foo-osx-arm64.tar.gz", pick Os.MacOs Architecture.Arm64 "app-foo" all)
    Assert.Equal(Ok "app-foo-win-x64.zip", pick Os.Windows Architecture.X64 "app-foo" all)
    Assert.Equal(Ok "foo_Darwin_arm64.tar.gz", pick Os.MacOs Architecture.Arm64 "app-foo" [ "foo_Linux_x86_64.tar.gz"; "foo_Darwin_arm64.tar.gz" ])
    Assert.Equal(Ok "foo-1.2.3-linux-amd64", pick Os.Linux Architecture.X64 "app-foo" [ "foo-1.2.3-linux-amd64"; "foo-1.2.3-linux-aarch64" ])
    Assert.Equal(Ok "foo-linux-x86_64", pick Os.Linux Architecture.X64 "app-foo" [ "foo-linux-x86_64"; "foo-linux-x86" ])

[<Fact>]
let ``darwin is not windows`` () =
    Assert.True((pick Os.Windows Architecture.X64 "app-foo" [ "app-foo-darwin-x64" ]) |> Result.isError)

[<Fact>]
let ``checksums, signatures and installers are not candidates`` () =
    Assert.Equal(
        Ok "app-foo-linux-x64",
        pick Os.Linux Architecture.X64 "app-foo" [ "app-foo-linux-x64.sha256"; "app-foo-linux-x64.sig"; "app-foo-linux-x64"; "app-foo-linux-x64.deb" ]
    )

[<Fact>]
let ``no match lists the assets, several matches name them`` () =
    match pick Os.Linux Architecture.Arm64 "app-foo" [ "app-foo-linux-x64"; "checksums.txt" ] with
    | Error e ->
        Assert.Contains("no release asset is for Linux on Arm64", e)
        Assert.Contains("app-foo-linux-x64, checksums.txt", e)
    | Ok _ -> failwith "expected an error"
    match pick Os.Linux Architecture.X64 "app-foo" [ "tool-a-linux-x64"; "tool-b-linux-x64" ] with
    | Error e -> Assert.Contains("more than one release asset", e)
    | Ok _ -> failwith "expected an error"

[<Fact>]
let ``the plugin's own name breaks a tie`` () =
    Assert.Equal(Ok "app-foo-linux-x64", pick Os.Linux Architecture.X64 "app-foo" [ "app-bar-linux-x64"; "app-foo-linux-x64" ])

// ---------------------------------------------------------------- the release

[<Fact>]
let ``a release is read for its assets`` () =
    match GitHub.parseRelease (release [ "a"; "b" ]) with
    | Ok assets -> Assert.Equal<string list>([ "a"; "b" ], assets |> List.map (fun a -> a.Name))
    | Error e -> failwith e
    Assert.True(GitHub.parseRelease "not json" |> Result.isError)
    Assert.True(GitHub.parseRelease "{}" |> Result.isError)

// ---------------------------------------------------------------- unpacking

[<Fact>]
let ``a plain file is the plugin`` () =
    Assert.Equal<byte[]>(bytes "x", GitHub.unpack GitHub.Raw "app-foo" (bytes "x") |> Result.defaultWith failwith)

[<Fact>]
let ``a zip or a tar.gz gives the file named like the plugin`` () =
    let files = [ "README.md", "docs"; "bin/app-foo", "plugin"; "LICENSE", "mit" ]
    Assert.Equal<byte[]>(bytes "plugin", GitHub.unpack GitHub.Zip "app-foo" (zipOf files) |> Result.defaultWith failwith)
    Assert.Equal<byte[]>(bytes "plugin", GitHub.unpack GitHub.TarGz "app-foo" (tarGzOf files) |> Result.defaultWith failwith)

[<Fact>]
let ``an archive of one file gives that file, whatever it is called; on Windows .exe is ignored`` () =
    Assert.Equal<byte[]>(bytes "only", GitHub.unpack GitHub.Zip "app-foo" (zipOf [ "foo", "only" ]) |> Result.defaultWith failwith)
    Assert.Equal<byte[]>(bytes "win", GitHub.unpack GitHub.Zip "app-foo.exe" (zipOf [ "app-foo.exe", "win"; "x.txt", "y" ]) |> Result.defaultWith failwith)

[<Fact>]
let ``an archive without the plugin says so`` () =
    for kind, data in [ GitHub.Zip, zipOf [ "a", "1"; "b", "2" ]; GitHub.TarGz, tarGzOf [ "a", "1"; "b", "2" ] ] do
        match GitHub.unpack kind "app-foo" data with
        | Error e -> Assert.Contains("no file named 'app-foo'", e)
        | Ok _ -> failwith "expected an error"

// ---------------------------------------------------------------- Fetch

let private latest = "https://api/repos/acme/app-foo/releases/latest"

[<Fact>]
let ``fetch downloads the asset for this machine and makes it executable`` () =
    let f = linux ()
    let net =
        Net [ latest, Ok(bytes (release [ "app-foo-linux-x64"; "app-foo-osx-arm64" ]))
              "https://api/assets/app-foo-linux-x64", Ok(bytes "binary") ]
    let r = (GitHub.installer (net.Options f)).Fetch f.Env (request "gh:acme/app-foo" None)
    Assert.Equal(Ok(Fetched.create "/data/plugins/foo/app-foo" "gh:acme/app-foo" |> Fetched.withVersion "v1"), r)
    Assert.Equal<string>("binary", f.Content "/data/plugins/foo/app-foo" |> Option.get)
    Assert.True(f.Env.IsExecutable "/data/plugins/foo/app-foo")
    Assert.Equal<string list>([ latest; "https://api/assets/app-foo-linux-x64" ], net.Asked |> Seq.map fst |> List.ofSeq)
    Assert.Contains(("Accept", "application/octet-stream"), net.Asked.[1] |> snd)

[<Fact>]
let ``fetch with a pin reads the release with that tag`` () =
    let f = linux ()
    let net =
        Net [ "https://api/repos/acme/app-foo/releases/tags/v1.2", Ok(bytes (release [ "app-foo-linux-x64" ]))
              "https://api/assets/app-foo-linux-x64", Ok(bytes "b") ]
    let r = (GitHub.installer (net.Options f)).Fetch f.Env (request "gh:acme/app-foo" (Some "v1.2"))
    Assert.True(Result.isOk r)

[<Fact>]
let ``fetch unpacks an archive`` () =
    let f = linux ()
    let net =
        Net [ latest, Ok(bytes (release [ "app-foo-linux-x64.tar.gz" ]))
              "https://api/assets/app-foo-linux-x64.tar.gz", Ok(tarGzOf [ "LICENSE", "mit"; "app-foo", "plugin" ]) ]
    Assert.True(Result.isOk ((GitHub.installer (net.Options f)).Fetch f.Env (request "gh:acme/app-foo" None)))
    Assert.Equal<string>("plugin", f.Content "/data/plugins/foo/app-foo" |> Option.get)

[<Fact>]
let ``fetch sends the token as a bearer when there is one`` () =
    let f = Fake(Os.Linux, [ "GITHUB_TOKEN", "secret" ])
    let net = Net [ latest, Error "nope" ]
    (GitHub.installer (net.Options f)).Fetch f.Env (request "gh:acme/app-foo" None) |> ignore
    Assert.Contains(("Authorization", "Bearer secret"), net.Asked.[0] |> snd)
    let g = linux ()
    let net2 = Net [ latest, Error "nope" ]
    (GitHub.installer (net2.Options g)).Fetch g.Env (request "gh:acme/app-foo" None) |> ignore
    Assert.DoesNotContain(net2.Asked.[0] |> snd, fun (k, _) -> k = "Authorization")

[<Fact>]
let ``fetch reports a failed request, a missing asset and a bad source`` () =
    let f = linux ()
    Assert.Equal(Error "HTTP 404", (GitHub.installer (Net([ latest, Error "HTTP 404" ]).Options f)).Fetch f.Env (request "gh:acme/app-foo" None))
    match (GitHub.installer (Net([ latest, Ok(bytes (release [ "app-foo-osx-arm64" ])) ]).Options f)).Fetch f.Env (request "gh:acme/app-foo" None) with
    | Error e -> Assert.Contains("no release asset is for Linux on X64", e)
    | Ok _ -> failwith "expected an error"
    Assert.Equal(Error "'gh:acme' is not gh:owner/repo[#plugin]", (GitHub.installer (Net([]).Options f)).Fetch f.Env (request "gh:acme" None))

[<Fact>]
let ``fetch reports a download that fails`` () =
    let f = linux ()
    let net = Net [ latest, Ok(bytes (release [ "app-foo-linux-x64" ])); "https://api/assets/app-foo-linux-x64", Error "connection reset" ]
    Assert.Equal(Error "connection reset", (GitHub.installer (net.Options f)).Fetch f.Env (request "gh:acme/app-foo" None))
    Assert.Empty net.Written

[<Fact>]
let ``fetch on Windows writes the .exe`` () =
    let f = Fake(Os.Windows, [])
    let net = Net [ latest, Ok(bytes (release [ "app-foo-win-x64.zip" ])); "https://api/assets/app-foo-win-x64.zip", Ok(zipOf [ "app-foo.exe", "win" ]) ]
    let req = { request "gh:acme/app-foo" None with Folder = "C:\\plugins\\foo"; FileName = "app-foo.exe" }
    let r = (GitHub.installer (net.Options f)).Fetch f.Env req
    Assert.Equal(Ok(Fetched.create "C:\\plugins\\foo\\app-foo.exe" "gh:acme/app-foo" |> Fetched.withVersion "v1"), r)

// ---------------------------------------------------------------- through `plugin install` and `upgrade`

let private host (f: Fake) (net: Net) =
    PluginHostOptions.create "app"
    |> PluginHostOptions.managedDirectory "/data/plugins"
    |> PluginHostOptions.installers [ GitHub.installer (net.Options f); Installer.localFile ]

let private app (o: PluginHostOptions) =
    Command.create "app" |> Command.version "1.0.0" |> App.ofCommand |> Plugins.enable o

[<Fact>]
let ``plugin install gh: installs, records the source and pin, and upgrade fetches again`` () =
    let f = linux ()
    f.Answer("/data/plugins/foo/app-foo", Ok(envelope "app" "foo" "Do foo"))
    let net =
        Net [ "https://api/repos/acme/app-foo/releases/tags/v1", Ok(bytes (release [ "app-foo-linux-x64" ]))
              "https://api/assets/app-foo-linux-x64", Ok(bytes "binary") ]
    let o = host f net
    let r = runPlugins f.Env [] [ "plugin"; "install"; "gh:acme/app-foo"; "--pin"; "v1" ] (app o)
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("Installed plugin 'foo' from gh:acme/app-foo", r.Stdout)
    let entry = Plugins.readIndex f.Env o |> List.exactlyOne
    Assert.Equal("gh:acme/app-foo", entry.Source)
    Assert.Equal(Some "v1", entry.Pin)
    Assert.Equal(Some "github", entry.Installer)
    let up = runPlugins f.Env [] [ "plugin"; "upgrade"; "foo" ] (app o)
    Assert.Equal(0, up.ExitCode)
    Assert.Equal(2, net.Asked |> Seq.filter (fun (u, _) -> u.EndsWith "/releases/tags/v1") |> Seq.length)

[<Fact>]
let ``plugin install gh: shows why a release cannot be installed`` () =
    let f = linux ()
    let net = Net [ "https://api/repos/acme/app-foo/releases/latest", Error "https://api/... answered 404 Not Found" ]
    let r = runPlugins f.Env [] [ "plugin"; "install"; "gh:acme/app-foo" ] (app (host f net))
    Assert.Equal(1, r.ExitCode)
    Assert.Contains("cannot install 'gh:acme/app-foo': https://api/... answered 404 Not Found", r.Stderr)

[<Fact>]
let ``the release tag is the version when the plugin does not describe one`` () =
    let f = linux ()
    f.Answer("/data/plugins/foo/app-foo", Error "no answer")
    let net =
        Net [ "https://api/repos/acme/app-foo/releases/latest", Ok(bytes (release [ "app-foo-linux-x64" ]))
              "https://api/assets/app-foo-linux-x64", Ok(bytes "binary") ]
    let o = host f net
    Assert.Equal(0, (runPlugins f.Env [] [ "plugin"; "install"; "gh:acme/app-foo" ] (app o)).ExitCode)
    Assert.Equal(Some "v1", (Plugins.readIndex f.Env o |> List.exactlyOne).Version)

[<Fact>]
let ``plan names the plugin after the repository`` () =
    let f = linux ()
    let i = GitHub.installer (Net([]).Options f)
    Assert.Equal(Ok { Name = "app-foo"; Source = "gh:acme/app-foo" }, i.Plan f.Env "gh:acme/app-foo")
    Assert.True(Result.isError (i.Plan f.Env "gh:acme"))
    Assert.Equal("github", i.Id)
    Assert.True(i.SupportsPin)

[<Fact>]
let ``a #name on the source names the plugin and is kept in the recorded source`` () =
    let f = linux ()
    let i = GitHub.installer (Net([]).Options f)
    Assert.Equal(Ok { Name = "foo"; Source = "gh:acme/tools#foo" }, i.Plan f.Env "gh:acme/tools#foo")
    Assert.Equal(Ok { Name = "tools"; Source = "gh:acme/tools" }, i.Plan f.Env "gh:acme/tools")
    for bad in [ "gh:acme/tools#"; "gh:acme/tools#a#b"; "gh:acme#foo"; "gh:acme/tools/x#foo" ] do
        Assert.True(Result.isError (i.Plan f.Env bad), bad)
    Assert.Equal(Some("acme", "tools", Some "foo"), GitHub.parseSourceNamed "gh:acme/tools#foo")
    Assert.Equal(Some("acme", "tools", None), GitHub.parseSourceNamed "gh:acme/tools")

[<Fact>]
let ``two plugins from one repo install by #name, each with its own asset, and upgrade keeps it`` () =
    let f = linux ()
    f.Answer("/data/plugins/foo/app-foo", Error "no answer")
    f.Answer("/data/plugins/bar/app-bar", Error "no answer")
    let url = "https://api/repos/acme/tools/releases/latest"
    let net =
        Net [ url, Ok(bytes (release [ "app-foo-linux-x64"; "app-bar-linux-x64" ]))
              "https://api/assets/app-foo-linux-x64", Ok(bytes "foo-binary")
              "https://api/assets/app-bar-linux-x64", Ok(bytes "bar-binary") ]
    let o = host f net
    for name in [ "foo"; "bar" ] do
        Assert.Equal(0, (runPlugins f.Env [] [ "plugin"; "install"; $"gh:acme/tools#{name}" ] (app o)).ExitCode)
    Assert.Equal<string>("foo-binary", f.Content "/data/plugins/foo/app-foo" |> Option.get)
    Assert.Equal<string>("bar-binary", f.Content "/data/plugins/bar/app-bar" |> Option.get)
    Assert.Equal<string list>([ "gh:acme/tools#bar"; "gh:acme/tools#foo" ], Plugins.readIndex f.Env o |> List.map (fun e -> e.Source) |> List.sort)
    Assert.Equal(0, (runPlugins f.Env [] [ "plugin"; "upgrade"; "foo" ] (app o)).ExitCode)
    Assert.Equal<string>("foo-binary", f.Content "/data/plugins/foo/app-foo" |> Option.get)

[<Fact>]
let ``two plugins in one release: the plugin's own file name picks its asset on every OS and CPU`` () =
    // The release of the flap-demo set: both plugins' binaries and the NuGet packages. `gh:` and `ghcli:` both
    // pick with the plugin's file name (`<prefix><name>`, `flap-demo-prompts`) as the stem.
    let release =
        [ "Flap.Demo.0.1.0-beta1.nupkg"; "Flap.Demo.Tui.0.1.0-beta1.nupkg" ]
        @ [ for plugin in [ "prompts"; "ops" ] do
              for os, arch, ext in [ "osx", "arm64", "tar.gz"; "linux", "x64", "tar.gz"; "win", "x64", "zip" ] ->
                  $"flap-demo-{plugin}-{os}-{arch}.{ext}" ]
    for plugin in [ "prompts"; "ops" ] do
        let stem = "flap-demo-" + plugin
        Assert.Equal(Ok $"{stem}-osx-arm64.tar.gz", pick Os.MacOs Architecture.Arm64 stem release)
        Assert.Equal(Ok $"{stem}-linux-x64.tar.gz", pick Os.Linux Architecture.X64 stem release)
        Assert.Equal(Ok $"{stem}-win-x64.zip", pick Os.Windows Architecture.X64 stem release)
    // Without the stem the two plugins are ambiguous: the stem is what disambiguates.
    Assert.True((pick Os.Linux Architecture.X64 "unrelated" release) |> Result.isError)
