module Flap.Plugins.Dotnet.Tests.GitHubCliTests

open System
open System.IO
open System.Runtime.InteropServices
open Xunit
open Flap
open Flap.Plugins.Dotnet
open Flap.Tests.FakePluginEnv
open Flap.Plugins.Dotnet.Tests.GitHubTests

// ---------------------------------------------------------------- a fake gh

let private ran code out err : GitHubCli.Ran = { ExitCode = code; Stdout = out; Stderr = err }

/// A fake `gh`: what `release view` prints, what `release download` puts in `--dir` (by asset name), what it was
/// asked, and the folders it was given.
type private Gh(view: Result<GitHubCli.Ran, string>, files: (string * byte[]) list) =
    let table = dict files
    member val Calls = Collections.Generic.List<string * string list>() with get
    member val Written = Collections.Generic.List<string * byte[]>() with get
    member val Dirs = Collections.Generic.List<string>() with get
    /// What `release download` does instead of writing the file, when set.
    member val Download: (GitHubCli.Ran) option = None with get, set
    member g.Options(fake: Fake, ?arch: Architecture) : GitHubCli.Options =
        { Gh = "gh"
          Arch = defaultArg arch Architecture.X64
          Run =
            fun program args ->
                g.Calls.Add((program, args))
                match args with
                | "release" :: "view" :: _ -> view
                | "release" :: "download" :: _ ->
                    let after (flag: string) = args |> List.pairwise |> List.pick (fun (a, b) -> if a = flag then Some b else None)
                    let dir = after "--dir"
                    g.Dirs.Add dir
                    match g.Download with
                    | Some failed -> Ok failed
                    | None ->
                        match table.TryGetValue(after "--pattern") with
                        | true, content ->
                            File.WriteAllBytes(Path.Combine(dir, after "--pattern"), content)
                            Ok(ran 0 "" "")
                        | _ -> Ok(ran 0 "" "")
                | _ -> Error "unexpected"
          WriteBytes =
            fun path content ->
                g.Written.Add((path, content))
                fake.File(path, Text.Encoding.UTF8.GetString content) }

let private viewOk tag names = Ok(ran 0 (releaseJson "tagName" tag names) "")

let private fetch (g: Gh) (f: Fake) source pin =
    (GitHubCli.installer (g.Options f)).Fetch f.Env (request source pin)

let private viewArgs = [ "release"; "view"; "--repo"; "acme/app-foo"; "--json"; "tagName,assets" ]

// ---------------------------------------------------------------- the source

[<Fact>]
let ``the installer is gh, takes ghcli: sources only and supports a pin`` () =
    let f = linux ()
    let i = GitHubCli.installer (Gh(Error "", []).Options f)
    Assert.Equal("gh", i.Id)
    Assert.True(i.Recognises "ghcli:acme/app-foo")
    Assert.False(i.Recognises "gh:acme/app-foo")
    Assert.False(GitHub.github.Recognises "ghcli:acme/app-foo")
    Assert.True(i.SupportsPin)
    Assert.Equal(Ok { Name = "app-foo"; Source = "ghcli:acme/app-foo" }, i.Plan f.Env "ghcli:acme/app-foo")
    Assert.Equal(Ok { Name = "foo"; Source = "ghcli:acme/tools#foo" }, i.Plan f.Env "ghcli:acme/tools#foo")

[<Fact>]
let ``a bad source is rejected without running gh`` () =
    let f = linux ()
    for source in [ "ghcli:acme"; "ghcli:acme/a/b"; "ghcli:/app"; "ghcli:-x/app"; "ghcli:acme/-app"; "ghcli:ac me/app"; "gh:acme/app"; "ghcli:acme/tools#"; "ghcli:acme/tools#-x"; "ghcli:acme/tools#a b" ] do
        let g = Gh(Error "", [])
        Assert.True(Result.isError (fetch g f source None), source)
        Assert.True(Result.isError ((GitHubCli.installer (g.Options f)).Plan f.Env source), source)
        Assert.Empty g.Calls
    Assert.Equal(Error "'ghcli:acme' is not ghcli:owner/repo[#plugin]", fetch (Gh(Error "", [])) f "ghcli:acme" None)

[<Fact>]
let ``a tag that could be an option or has whitespace is rejected without running gh`` () =
    let f = linux ()
    for tag in [ "--repo"; "-v1"; "v 1"; "" ] do
        let g = Gh(Error "", [])
        Assert.Equal(Error $"'{tag}' is not a release tag", fetch g f "ghcli:acme/app-foo" (Some tag))
        Assert.Empty g.Calls

// ---------------------------------------------------------------- fetch

[<Fact>]
let ``fetch views the latest release, downloads the asset and makes it executable`` () =
    let f = linux ()
    let g = Gh(viewOk "v1" [ "app-foo-linux-x64"; "app-foo-osx-arm64" ], [ "app-foo-linux-x64", bytes "binary" ])
    let r = fetch g f "ghcli:acme/app-foo" None
    Assert.Equal(Ok(Fetched.create "/data/plugins/foo/app-foo" "ghcli:acme/app-foo" |> Fetched.withVersion "v1"), r)
    Assert.Equal<string>("binary", f.Content "/data/plugins/foo/app-foo" |> Option.get)
    Assert.True(f.Env.IsExecutable "/data/plugins/foo/app-foo")
    let calls = g.Calls |> List.ofSeq
    Assert.Equal<string * string list>(("gh", viewArgs), calls.[0])
    let dir = g.Dirs |> Seq.exactlyOne
    Assert.Equal<string * string list>(
        ("gh", [ "release"; "download"; "v1"; "--repo"; "acme/app-foo"; "--pattern"; "app-foo-linux-x64"; "--dir"; dir; "--clobber" ]),
        calls.[1]
    )

[<Fact>]
let ``fetch with a pin views and downloads that tag, which is the version`` () =
    let f = linux ()
    let g = Gh(viewOk "v1.2" [ "app-foo-linux-x64" ], [ "app-foo-linux-x64", bytes "b" ])
    let r = fetch g f "ghcli:acme/app-foo" (Some "v1.2")
    Assert.Equal(Ok(Fetched.create "/data/plugins/foo/app-foo" "ghcli:acme/app-foo" |> Fetched.withVersion "v1.2"), r)
    Assert.Equal<string list>([ "release"; "view"; "v1.2"; "--repo"; "acme/app-foo"; "--json"; "tagName,assets" ], snd g.Calls.[0])
    Assert.Equal("v1.2", snd g.Calls.[1] |> List.item 2)

[<Fact>]
let ``fetch chooses the asset for the OS and CPU it runs on`` () =
    let names = [ "app-foo-linux-x64"; "app-foo-linux-arm64"; "app-foo-osx-arm64"; "app-foo-win-x64.zip" ]
    for os, arch, expected in
        [ Os.Linux, Architecture.Arm64, "app-foo-linux-arm64"
          Os.MacOs, Architecture.Arm64, "app-foo-osx-arm64"
          Os.Windows, Architecture.X64, "app-foo-win-x64.zip" ] do
        let f = Fake(os, [])
        let g = Gh(viewOk "v1" names, [ expected, (if expected.EndsWith ".zip" then zipOf [ "app-foo.exe", "win" ] else bytes "x") ])
        let req = { request "ghcli:acme/app-foo" None with FileName = (if os = Os.Windows then "app-foo.exe" else "app-foo") }
        let r = (GitHubCli.installer (g.Options(f, arch))).Fetch f.Env req
        Assert.True(Result.isOk r, expected + ": " + string r)
        Assert.Equal(expected, snd g.Calls.[1] |> List.pairwise |> List.pick (fun (a, b) -> if a = "--pattern" then Some b else None))

[<Fact>]
let ``fetch unpacks a zip and a tar.gz, and takes a plain file as it is`` () =
    for name, content in
        [ "app-foo-linux-x64.tar.gz", tarGzOf [ "LICENSE", "mit"; "app-foo", "plugin" ]
          "app-foo-linux-x64.zip", zipOf [ "bin/app-foo", "plugin"; "README.md", "docs" ]
          "app-foo-linux-x64", bytes "plugin" ] do
        let f = linux ()
        let g = Gh(viewOk "v1" [ name ], [ name, content ])
        Assert.True(Result.isOk (fetch g f "ghcli:acme/app-foo" None), name)
        Assert.Equal<string>("plugin", f.Content "/data/plugins/foo/app-foo" |> Option.get)

[<Fact>]
let ``fetch on Windows writes the .exe`` () =
    let f = Fake(Os.Windows, [])
    let g = Gh(viewOk "v1" [ "app-foo-win-x64.zip" ], [ "app-foo-win-x64.zip", zipOf [ "app-foo.exe", "win" ] ])
    let req = { request "ghcli:acme/app-foo" None with Folder = "C:\\plugins\\foo"; FileName = "app-foo.exe" }
    let r = (GitHubCli.installer (g.Options f)).Fetch f.Env req
    Assert.Equal(Ok(Fetched.create "C:\\plugins\\foo\\app-foo.exe" "ghcli:acme/app-foo" |> Fetched.withVersion "v1"), r)

[<Fact>]
let ``fetch reports no matching asset and several of them`` () =
    let f = linux ()
    match fetch (Gh(viewOk "v1" [ "app-foo-osx-arm64" ], [])) f "ghcli:acme/app-foo" None with
    | Error e -> Assert.Contains("no release asset is for Linux on X64", e)
    | Ok _ -> failwith "expected an error"
    let g = Gh(viewOk "v1" [ "tool-a-linux-x64"; "tool-b-linux-x64" ], [])
    match fetch g f "ghcli:acme/app-foo" None with
    | Error e -> Assert.Contains("more than one release asset", e)
    | Ok _ -> failwith "expected an error"
    Assert.Equal(1, g.Calls.Count)

[<Fact>]
let ``fetch reports a release gh cannot describe`` () =
    let f = linux ()
    Assert.Equal(Error "the release is not valid JSON", fetch (Gh(Ok(ran 0 "not json" ""), [])) f "ghcli:acme/app-foo" None)
    Assert.Equal(Error "the release lists no assets", fetch (Gh(Ok(ran 0 "{}" ""), [])) f "ghcli:acme/app-foo" None)

// ---------------------------------------------------------------- gh is missing or fails

[<Fact>]
let ``fetch says the gh CLI is needed when it cannot be started`` () =
    let f = linux ()
    match fetch (Gh(Error "No such file or directory", [])) f "ghcli:acme/app-foo" None with
    | Error e ->
        Assert.Contains("the gh CLI is needed: https://cli.github.com", e)
        Assert.Contains("No such file or directory", e)
    | Ok _ -> failwith "expected an error"

[<Fact>]
let ``fetch shows the exit code and what gh said when it fails, for example when not logged in`` () =
    let f = linux ()
    let login = "To get started with GitHub CLI, please run:  gh auth login\n"
    match fetch (Gh(Ok(ran 4 "" login), [])) f "ghcli:acme/app-foo" None with
    | Error e ->
        Assert.Contains("'gh release view' failed with exit code 4", e)
        Assert.Contains("gh auth login", e)
    | Ok _ -> failwith "expected an error"
    Assert.Empty f.Writes
    // The same when the download is what fails.
    let g = Gh(viewOk "v1" [ "app-foo-linux-x64" ], [])
    g.Download <- Some(ran 1 "" "HTTP 404: Not Found")
    match fetch g f "ghcli:acme/app-foo" None with
    | Error e -> Assert.Equal("'gh release download' failed with exit code 1: HTTP 404: Not Found", e)
    | Ok _ -> failwith "expected an error"

[<Fact>]
let ``fetch reports a download that left no file`` () =
    let f = linux ()
    match fetch (Gh(viewOk "v1" [ "app-foo-linux-x64" ], [])) f "ghcli:acme/app-foo" None with
    | Error e -> Assert.Contains("gh downloaded no file 'app-foo-linux-x64'", e)
    | Ok _ -> failwith "expected an error"

// ---------------------------------------------------------------- the temp folder

[<Fact>]
let ``the download folder is removed after a success and after each failure`` () =
    let f = linux ()
    let ok = Gh(viewOk "v1" [ "app-foo-linux-x64" ], [ "app-foo-linux-x64", bytes "b" ])
    let failed = Gh(viewOk "v1" [ "app-foo-linux-x64" ], [])
    failed.Download <- Some(ran 1 "" "boom")
    let empty = Gh(viewOk "v1" [ "app-foo-linux-x64" ], [])
    for g in [ ok; failed; empty ] do
        fetch g f "ghcli:acme/app-foo" None |> ignore
        Assert.False(Directory.Exists(g.Dirs |> Seq.exactlyOne))
    // A write that fails comes after the folder is gone.
    let writes = Gh(viewOk "v1" [ "app-foo-linux-x64" ], [ "app-foo-linux-x64", bytes "b" ])
    let o = { writes.Options f with WriteBytes = fun _ _ -> failwith "disk full" }
    Assert.Equal(Error "disk full", (GitHubCli.installer o).Fetch f.Env (request "ghcli:acme/app-foo" None))
    Assert.False(Directory.Exists(writes.Dirs |> Seq.exactlyOne))
    // And a runner that raises.
    let raising = { ok.Options f with Run = fun _ args -> (if args.[1] = "download" then failwith "killed" else viewOk "v1" [ "app-foo-linux-x64" ]) }
    Assert.True(Result.isError ((GitHubCli.installer raising).Fetch f.Env (request "ghcli:acme/app-foo" None)))

// ---------------------------------------------------------------- auth is gh's job

[<Fact>]
let ``no token is read or passed on`` () =
    let f = Fake(Os.Linux, [ "GITHUB_TOKEN", "secret"; "GH_TOKEN", "secret2" ])
    let g = Gh(viewOk "v1" [ "app-foo-linux-x64" ], [ "app-foo-linux-x64", bytes "b" ])
    Assert.True(Result.isOk (fetch g f "ghcli:acme/app-foo" None))
    for _, args in g.Calls do
        Assert.DoesNotContain(args, fun a -> a.Contains "secret")

// ---------------------------------------------------------------- the real runner

[<Fact>]
let ``the real runner reports a program that is not there, an exit code and stderr`` () =
    Assert.True(Result.isError (GitHubCli.defaults.Run "flap-no-such-program" []))
    match GitHubCli.defaults.Run "dotnet" [ "--version" ] with
    | Ok r ->
        Assert.Equal(0, r.ExitCode)
        Assert.NotEqual<string>("", r.Stdout.Trim())
    | Error e -> failwith e
    match GitHubCli.defaults.Run "dotnet" [ "flap-no-such-command" ] with
    | Ok r -> Assert.NotEqual(0, r.ExitCode)
    | Error e -> failwith e

// ---------------------------------------------------------------- through `plugin install` and `upgrade`

let private host (f: Fake) (g: Gh) =
    PluginHostOptions.create "app"
    |> PluginHostOptions.managedDirectory "/data/plugins"
    |> PluginHostOptions.installers [ GitHubCli.installer (g.Options f); GitHub.github; Installer.localFile ]

let private app (o: PluginHostOptions) =
    Command.create "app" |> Command.version "1.0.0" |> App.ofCommand |> Plugins.enable o

[<Fact>]
let ``plugin install ghcli: records the source, pin and the gh installer, and upgrade runs gh again`` () =
    let f = linux ()
    f.Answer("/data/plugins/foo/app-foo", Ok(envelope "app" "foo" "Do foo"))
    let g = Gh(viewOk "v1" [ "app-foo-linux-x64" ], [ "app-foo-linux-x64", bytes "binary" ])
    let o = host f g
    let r = runPlugins f.Env [] [ "plugin"; "install"; "ghcli:acme/app-foo"; "--pin"; "v1" ] (app o)
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("Installed plugin 'foo' from ghcli:acme/app-foo", r.Stdout)
    let entry = Plugins.readIndex f.Env o |> List.exactlyOne
    Assert.Equal("ghcli:acme/app-foo", entry.Source)
    Assert.Equal(Some "v1", entry.Pin)
    Assert.Equal(Some "gh", entry.Installer)
    Assert.Equal(0, (runPlugins f.Env [] [ "plugin"; "upgrade"; "foo" ] (app o)).ExitCode)
    Assert.Equal(2, g.Calls |> Seq.filter (fun (_, a) -> a.[1] = "view" && a.[2] = "v1") |> Seq.length)

[<Fact>]
let ``plugin install ghcli: shows why gh could not install it`` () =
    let f = linux ()
    let g = Gh(Ok(ran 1 "" "release not found"), [])
    let r = runPlugins f.Env [] [ "plugin"; "install"; "ghcli:acme/app-foo" ] (app (host f g))
    Assert.Equal(1, r.ExitCode)
    Assert.Contains("cannot install 'ghcli:acme/app-foo': 'gh release view' failed with exit code 1: release not found", r.Stderr)

[<Fact>]
let ``both installers can be listed: gh: is the HTTP one and ghcli: is the gh one`` () =
    let f = linux ()
    f.Answer("/data/plugins/foo/app-foo", Error "no answer")
    let g = Gh(viewOk "v1" [ "app-foo-linux-x64" ], [ "app-foo-linux-x64", bytes "binary" ])
    let o = host f g
    // `gh:` reaches the HTTP installer, which has no network here.
    let http = runPlugins f.Env [] [ "plugin"; "install"; "gh:acme/app-foo" ] (app o)
    Assert.Equal(1, http.ExitCode)
    Assert.Empty g.Calls
    Assert.Equal(0, (runPlugins f.Env [] [ "plugin"; "install"; "ghcli:acme/app-foo" ] (app o)).ExitCode)
    Assert.Equal(Some "v1", (Plugins.readIndex f.Env o |> List.exactlyOne).Version)
