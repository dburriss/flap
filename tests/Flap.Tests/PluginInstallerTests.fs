module Flap.Tests.PluginInstallerTests

open System
open System.IO
open Xunit
open Flap
open Flap.Testing
open Flap.Tests.FakePluginEnv

// The installer flow end to end with a made-up tool manager: `tool:Acme.Tool[@feed]` is installed by "the manager"
// at `/tools/<id>/bin/<command>`, not at the conventional `<managed>/<name>/app-<name>`.

let private snapshots = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots", "plugin-installer"))

let private managed = "/data/plugins"
let private defaultFeed = "https://feed/index.json"

let private root (o: PluginHostOptions) =
    Command.create "app"
    |> Command.version "1.0.0"
    |> Command.subcommand (Command.create "build" |> Command.about "Build it" |> Command.handler (fun _ -> 0))
    |> App.ofCommand
    |> Plugins.enable o

let private run = runPlugins

let private verify (name: string) (argv: string list) (r: CliResult) =
    Snapshot.verify snapshots (name + ".cli") (Snapshot.transcript "app" argv r)

/// `tool:Acme.Tool` or `tool:Acme.Tool@https://other/index.json`.
let private parseTool (source: string) : (string * string) option =
    if source.StartsWith "tool:" then
        match source.Substring(5).Split('@', 2) with
        | [| id |] when id <> "" -> Some(id, defaultFeed)
        | [| id; feed |] when id <> "" && feed <> "" -> Some(id, feed)
        | _ -> None
    else
        None

let private toolPath (id: string) = "/tools/" + id.ToLowerInvariant() + "/bin/" + id.ToLowerInvariant()

type private Calls() =
    member val Fetches = Collections.Generic.List<FetchRequest>()
    member val Removed = Collections.Generic.List<InstalledPlugin>()
    member val Installs = ref 0
    member val RemoveError: string option = None with get, set

let private tool (calls: Calls) : Installer =
    let plan (_: PluginEnv) (source: string) =
        match parseTool source with
        | Some(id, feed) -> Ok { Name = id.ToLowerInvariant().Replace('.', '-'); Source = "tool:" + id + "@" + feed }
        | None -> Error "not tool:Id[@feed]"
    let fetch (env: PluginEnv) (req: FetchRequest) =
        calls.Fetches.Add req
        match parseTool req.Source with
        | None -> Error "not tool:Id[@feed]"
        | Some(id, feed) ->
            let path = toolPath id
            env.WriteFile path "tool"
            env.MakeExecutable path
            calls.Installs.Value <- calls.Installs.Value + 1
            let n = (req.State |> List.tryPick (fun (k, v) -> if k = "installs" then Some(int v) else None) |> Option.defaultValue 0) + 1
            Ok(Fetched.create path req.Source |> Fetched.withVersion "2.0.0" |> Fetched.withState [ "feed", feed; "installs", string n ])
    Installer.create "tool" "tool manager" (fun s -> s.StartsWith "tool:") fetch
    |> Installer.withPlan plan
    |> Installer.withUninstall (fun _ p ->
        calls.Removed.Add p
        match calls.RemoveError with
        | Some e -> Error e
        | None -> Ok())

let private hostWith (installers: Installer list) =
    PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory managed |> PluginHostOptions.installers installers

let private newFake () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    f.Answer(toolPath "Acme.Tool", Ok(envelope "app" "acme-tool" "Do acme"))
    f

let private index (f: Fake) (o: PluginHostOptions) = Plugins.readIndex f.Env o

let private install (f: Fake) (o: PluginHostOptions) (args: string list) = run f.Env [] ([ "plugin"; "install" ] @ args) (root o)

// ---------------------------------------------------------------- Plan

[<Fact>]
let ``the installer names a plugin the last-segment rule could not`` () =
    let calls = Calls()
    let o = hostWith [ tool calls ]
    let f = newFake ()
    let argv = [ "plugin"; "install"; "tool:Acme.Tool" ]
    let r = run f.Env [] argv (root o)
    verify "install-planned" argv r
    Assert.Equal(0, r.ExitCode)
    let req = calls.Fetches |> Seq.exactlyOne
    Assert.Equal("tool:Acme.Tool@" + defaultFeed, req.Source)
    Assert.Equal(managed + "/acme-tool", req.Folder)
    Assert.Equal("app-acme-tool", req.FileName)
    Assert.Empty req.State
    let entry = index f o |> List.exactlyOne
    Assert.Equal("acme-tool", entry.Name)
    Assert.Equal(toolPath "Acme.Tool", entry.Path)
    Assert.Equal("tool:Acme.Tool@" + defaultFeed, entry.Source)
    Assert.Equal(Some "tool", entry.Installer)

[<Fact>]
let ``a feed in the source is part of what is recorded`` () =
    let calls = Calls()
    let o = hostWith [ tool calls ]
    let f = newFake ()
    Assert.Equal(0, (install f o [ "tool:Acme.Tool@https://other/index.json" ]).ExitCode)
    Assert.Equal("tool:Acme.Tool@https://other/index.json", (index f o |> List.exactlyOne).Source)

[<Fact>]
let ``the prefix is stripped from the planned name`` () =
    let calls = Calls()
    let plan (_: PluginEnv) (source: string) = Ok { Name = "app-" + source.Substring 5; Source = source }
    let i = tool calls |> Installer.withPlan plan
    let o = hostWith [ i ]
    let f = newFake ()
    f.Answer(toolPath "foo", Error "no answer")
    Assert.Equal(0, (install f o [ "tool:foo" ]).ExitCode)
    Assert.Equal("foo", (index f o |> List.exactlyOne).Name)

[<Fact>]
let ``a planned name that is a built-in command is refused before anything is fetched`` () =
    let calls = Calls()
    let i = tool calls |> Installer.withPlan (fun _ s -> Ok { Name = "build"; Source = s })
    let f = newFake ()
    let r = install f (hostWith [ i ]) [ "tool:Acme.Tool" ]
    Assert.Equal(1, r.ExitCode)
    Assert.Contains("'build' is a built-in command", r.Stderr)
    Assert.Empty calls.Fetches
    Assert.Empty f.CreatedDirs

[<Fact>]
let ``a planned name that is installed already is refused unless --force`` () =
    let calls = Calls()
    let o = hostWith [ tool calls ]
    let f = newFake ()
    Assert.Equal(0, (install f o [ "tool:Acme.Tool" ]).ExitCode)
    let again = install f o [ "tool:Acme.Tool" ]
    Assert.Equal(1, again.ExitCode)
    Assert.Contains("already installed", again.Stderr)
    Assert.Equal(1, calls.Fetches.Count)
    Assert.Equal(0, (install f o [ "tool:Acme.Tool"; "--force" ]).ExitCode)
    Assert.Equal(2, calls.Fetches.Count)

[<Fact>]
let ``a planned name that is not a valid plugin name is refused`` () =
    let calls = Calls()
    let i = tool calls |> Installer.withPlan (fun _ s -> Ok { Name = "Acme.Tool"; Source = s })
    let f = newFake ()
    let argv = [ "plugin"; "install"; "tool:Acme.Tool" ]
    let r = run f.Env [] argv (root (hostWith [ i ]))
    verify "install-bad-planned-name" argv r
    Assert.Equal(2, r.ExitCode)
    Assert.Empty calls.Fetches

[<Fact>]
let ``a plan that fails is reported like a failed fetch`` () =
    let calls = Calls()
    let f = newFake ()
    let r = install f (hostWith [ tool calls ]) [ "tool:" ]
    Assert.Equal(1, r.ExitCode)
    Assert.Contains("cannot install 'tool:': not tool:Id[@feed]", r.Stderr)
    Assert.Empty f.CreatedDirs

[<Fact>]
let ``--name replaces the planned name`` () =
    let calls = Calls()
    let o = hostWith [ tool calls ]
    let f = newFake ()
    let r = install f o [ "tool:Acme.Tool"; "--name"; "acme" ]
    Assert.Equal(0, r.ExitCode)
    let req = calls.Fetches |> Seq.exactlyOne
    Assert.Equal(managed + "/acme", req.Folder)
    Assert.Equal("app-acme", req.FileName)
    Assert.Equal("acme", (index f o |> List.exactlyOne).Name)

[<Fact>]
let ``--name is checked like any plugin name`` () =
    let calls = Calls()
    let o = hostWith [ tool calls ]
    let f = newFake ()
    let bad = [ "plugin"; "install"; "tool:Acme.Tool"; "--name"; "Not Valid" ]
    let r = run f.Env [] bad (root o)
    verify "install-bad-name" bad r
    Assert.Equal(2, r.ExitCode)
    Assert.Equal(1, (install f o [ "tool:Acme.Tool"; "--name"; "build" ]).ExitCode)
    Assert.Empty calls.Fetches

[<Fact>]
let ``--name is the way out of a collision`` () =
    let calls = Calls()
    let o = hostWith [ tool calls ]
    let f = newFake ()
    Assert.Equal(0, (install f o [ "tool:Acme.Tool" ]).ExitCode)
    Assert.Equal(0, (install f o [ "tool:Acme.Tool"; "--name"; "acme2" ]).ExitCode)
    Assert.Equal<string list>([ "acme-tool"; "acme2" ], index f o |> List.map (fun e -> e.Name))

[<Fact>]
let ``without a plan the last path segment names the plugin as before`` () =
    let i = Installer.create "plain" "plain" (fun _ -> true) (fun _ _ -> Error "x")
    let plan = i.Plan (Fake(Os.Linux, []).Env) "/x/y/app-foo.exe"
    Assert.Equal(Ok { Name = "app-foo"; Source = "/x/y/app-foo.exe" }, plan)

// ---------------------------------------------------------------- what the installer reports

[<Fact>]
let ``the installer's version is kept when the plugin does not say one`` () =
    let calls = Calls()
    let o = hostWith [ tool calls ]
    let f = newFake ()
    f.Answer(toolPath "Acme.Tool", Error "no answer")
    install f o [ "tool:Acme.Tool" ] |> ignore
    Assert.Equal(Some "2.0.0", (index f o |> List.exactlyOne).Version)

[<Fact>]
let ``the version the plugin describes wins over the installer's`` () =
    let calls = Calls()
    let o = hostWith [ tool calls ]
    let f = newFake ()
    install f o [ "tool:Acme.Tool" ] |> ignore
    Assert.Equal(Some "1.0.0", (index f o |> List.exactlyOne).Version)

[<Fact>]
let ``state and the installer id round-trip through index.json`` () =
    let calls = Calls()
    let o = hostWith [ tool calls ]
    let f = newFake ()
    install f o [ "tool:Acme.Tool" ] |> ignore
    let entry = index f o |> List.exactlyOne
    Assert.Equal<(string * string) list>([ "feed", defaultFeed; "installs", "1" ], entry.State)
    Assert.Equal(Some "tool", entry.Installer)
    Assert.Contains("\"installer\": \"tool\"", f.Content "/data/plugins/index.json" |> Option.get)

[<Fact>]
let ``an old index without installer or state is still read`` () =
    let f = newFake ()
    f.File(
        managed + "/index.json",
        """{ "indexVersion": 1, "plugins": [ { "name": "foo", "path": "/data/plugins/foo/app-foo", "source": "/src/app-foo" } ] }"""
    )
    let e = index f (hostWith []) |> List.exactlyOne
    Assert.Equal(None, e.Installer)
    Assert.Empty e.State

// ---------------------------------------------------------------- scan

[<Fact>]
let ``a managed plugin whose entry point is not at the conventional name is found, listed, described and run`` () =
    let calls = Calls()
    let o = hostWith [ tool calls ]
    let f = newFake ()
    install f o [ "tool:Acme.Tool" ] |> ignore
    f.Captured.Clear()
    let plugins = Plugins.scan f.Env o
    let p = plugins |> List.exactlyOne
    Assert.Equal("acme-tool", p.Name)
    Assert.Equal(toolPath "Acme.Tool", p.Path)
    Assert.Equal(PluginSource.Managed, p.Source)
    let listed = run f.Env [] [ "plugin"; "list"; "-o"; "json" ] (root o)
    Assert.Contains("\"acme-tool\"", listed.Stdout)
    Assert.Contains("Do acme", (Plugins.discoverWith f.Env o |> List.exactlyOne).Description.Value.Command.About.Value)
    Assert.Empty f.Captured // described from the index, nothing started
    let r = run f.Env [] [ "acme-tool"; "x" ] (root o)
    Assert.Equal(0, r.ExitCode)
    let (path, args, _) = f.Executed |> Seq.exactlyOne
    Assert.Equal(toolPath "Acme.Tool", path)
    // Described from the index with `contractFlag`, so the contract is on the command line before its arguments.
    Assert.Equal<string list>([ "x" ], fst (PluginHost.peel args (fun _ -> None)))

[<Fact>]
let ``an index entry whose file is gone is not listed`` () =
    let calls = Calls()
    let o = hostWith [ tool calls ]
    let f = newFake ()
    install f o [ "tool:Acme.Tool" ] |> ignore
    f.Env.DeleteDirectory "/tools/acme.tool"
    Assert.Empty(Plugins.scan f.Env o)
    Assert.Contains("No plugins found.", (run f.Env [] [ "plugin"; "list" ] (root o)).Stdout)

[<Fact>]
let ``the conventional folder still wins when the index does not point at a runnable file`` () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    let o = hostWith []
    f.Exe "/data/plugins/foo/app-foo"
    f.File(
        managed + "/index.json",
        """{ "indexVersion": 1, "plugins": [ { "name": "foo", "path": "/gone/foo", "source": "x" } ] }"""
    )
    Assert.Equal("/data/plugins/foo/app-foo", (Plugins.scan f.Env o |> List.exactlyOne).Path)

[<Fact>]
let ``an index entry shadows a PATH plugin like a conventional managed one`` () =
    let calls = Calls()
    let o = hostWith [ tool calls ] |> PluginHostOptions.searchPath
    let f = newFake ()
    install f o [ "tool:Acme.Tool" ] |> ignore
    f.Exe "/bin/app-acme-tool"
    f.Vars.["PATH"] <- "/bin"
    let p = Plugins.scan f.Env o |> List.exactlyOne
    Assert.Equal(toolPath "Acme.Tool", p.Path)
    Assert.Equal<string list>([ "/bin/app-acme-tool" ], p.Shadowed)

let private winEntry (path: string) =
    $"""{{ "indexVersion": 1, "plugins": [ {{ "name": "foo", "path": "{path.Replace("\\", "\\\\")}", "source": "x" }} ] }}"""

[<Fact>]
let ``on Windows an index path must be an exe, or a script when scripts are on`` () =
    let f = Fake(Os.Windows, [])
    let off = PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "C:\\p"
    let on = off |> PluginHostOptions.windowsScripts
    f.Exe "C:\\tools\\foo.exe"
    f.Exe "C:\\tools\\foo.cmd"
    f.Exe "C:\\tools\\foo.ps1"
    let at (path: string) (o: PluginHostOptions) =
        f.File("C:\\p\\index.json", winEntry path)
        Plugins.scan f.Env o |> List.tryExactlyOne
    Assert.Equal(Some false, at "C:\\tools\\foo.exe" off |> Option.map (fun p -> p.Script))
    Assert.Equal(None, at "C:\\tools\\foo.cmd" off)
    Assert.Equal(Some true, at "C:\\tools\\foo.cmd" on |> Option.map (fun p -> p.Script))
    Assert.Equal(None, at "C:\\tools\\foo.ps1" on)
    // the script a host has not enabled is reported, like a conventional one
    at "C:\\tools\\foo.cmd" off |> ignore
    Assert.Equal<string list>([ "C:\\tools\\foo.cmd" ], Plugins.notEnabled f.Env off)

// ---------------------------------------------------------------- upgrade

[<Fact>]
let ``upgrade gives the installer the recorded source, pin and state`` () =
    let calls = Calls()
    let o = hostWith [ tool calls ]
    let f = newFake ()
    install f o [ "tool:Acme.Tool@https://other/index.json" ] |> ignore
    let r = run f.Env [] [ "plugin"; "upgrade"; "acme-tool" ] (root o)
    Assert.Equal(0, r.ExitCode)
    let second = calls.Fetches.[1]
    Assert.Equal("tool:Acme.Tool@https://other/index.json", second.Source)
    Assert.Equal<(string * string) list>([ "feed", "https://other/index.json"; "installs", "1" ], second.State)
    Assert.Equal<(string * string) list>([ "feed", "https://other/index.json"; "installs", "2" ], (index f o |> List.exactlyOne).State)

[<Fact>]
let ``upgrade uses the installer whose id was recorded, not the first one that recognises the source`` () =
    let a = Installer.create "a" "a" (fun s -> s.StartsWith "same:") (fun _ _ -> Error "a must not run")
    let b =
        Installer.create "b" "b" (fun s -> s.StartsWith "same:") (fun env req ->
            env.WriteFile (req.Folder + "/" + req.FileName) "b"
            env.MakeExecutable (req.Folder + "/" + req.FileName)
            Ok(Fetched.create (req.Folder + "/" + req.FileName) req.Source))
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    f.Answer("/data/plugins/same/app-same", Error "no answer")
    let first = hostWith [ b; a ] // `b` recognises it first when installing
    Assert.Equal(0, (install f first [ "same:thing"; "--name"; "same" ]).ExitCode)
    Assert.Equal(Some "b", (index f first |> List.exactlyOne).Installer)
    // the host lists them the other way round now: `a` would win by `Recognises`
    let swapped = hostWith [ a; b ]
    let up = run f.Env [] [ "plugin"; "upgrade"; "same" ] (root swapped)
    Assert.Equal(0, up.ExitCode)
    Assert.Equal(Some "b", (index f swapped |> List.exactlyOne).Installer)

[<Fact>]
let ``an old entry without an installer id upgrades through Recognises`` () =
    let calls = Calls()
    let o = hostWith [ tool calls ]
    let f = newFake ()
    install f o [ "tool:Acme.Tool" ] |> ignore
    // as an older Flap wrote it
    let old = index f o |> List.map (fun e -> { e with Installer = None; State = [] })
    Assert.Equal(Ok(), Plugins.writeIndex f.Env o old)
    let r = run f.Env [] [ "plugin"; "upgrade"; "--all" ] (root o)
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(Some "tool", (index f o |> List.exactlyOne).Installer)

[<Fact>]
let ``upgrade says when the recorded installer is no longer configured`` () =
    let calls = Calls()
    let f = newFake ()
    install f (hostWith [ tool calls ]) [ "tool:Acme.Tool" ] |> ignore
    let r = run f.Env [] [ "plugin"; "upgrade"; "acme-tool" ] (root (hostWith [ Installer.localFile ]))
    Assert.Equal(1, r.ExitCode)
    Assert.Contains("do not know how to install", r.Stderr)

// ---------------------------------------------------------------- remove

[<Fact>]
let ``remove calls the installer first, then deletes the folder and the entry`` () =
    let calls = Calls()
    let o = hostWith [ tool calls ]
    let f = newFake ()
    install f o [ "tool:Acme.Tool" ] |> ignore
    let r = run f.Env [] [ "plugin"; "remove"; "acme-tool" ] (root o)
    Assert.Equal(0, r.ExitCode)
    let p = calls.Removed |> Seq.exactlyOne
    Assert.Equal("acme-tool", p.Name)
    Assert.Equal(managed + "/acme-tool", p.Folder)
    Assert.Equal(toolPath "Acme.Tool", p.Path)
    Assert.Equal(Some "1.0.0", p.Version)
    Assert.Equal<(string * string) list>([ "feed", defaultFeed; "installs", "1" ], p.State)
    Assert.Contains(managed + "/acme-tool", f.DeletedDirs)
    Assert.Empty(index f o)

[<Fact>]
let ``a failing Remove is reported and leaves the plugin installed`` () =
    let calls = Calls()
    calls.RemoveError <- Some "the manager is busy"
    let o = hostWith [ tool calls ]
    let f = newFake ()
    install f o [ "tool:Acme.Tool" ] |> ignore
    let argv = [ "plugin"; "remove"; "acme-tool" ]
    let r = run f.Env [] argv (root o)
    verify "remove-failed" argv r
    Assert.Equal(1, r.ExitCode)
    Assert.Empty f.DeletedDirs
    Assert.Equal(1, (index f o).Length)
    // and a retry works once the installer can
    calls.RemoveError <- None
    Assert.Equal(0, (run f.Env [] argv (root o)).ExitCode)
    Assert.Empty(index f o)

[<Fact>]
let ``remove without a hook only deletes the folder and the entry`` () =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    f.File("/src/app-foo", "x")
    f.Answer("/data/plugins/foo/app-foo", Error "no answer")
    let o = hostWith [ Installer.localFile ]
    install f o [ "/src/app-foo" ] |> ignore
    Assert.Equal(0, (run f.Env [] [ "plugin"; "remove"; "foo" ] (root o)).ExitCode)
    Assert.Empty(index f o)

// ---------------------------------------------------------------- checking the host

[<Fact>]
let ``check reports installers that share an id`` () =
    let a = Installer.create "same" "a" (fun _ -> false) (fun _ _ -> Error "x")
    let b = Installer.create "same" "b" (fun _ -> false) (fun _ _ -> Error "x")
    let problems = App.check (root (hostWith [ a; b ]))
    Assert.Contains(problems, fun p -> p.Contains "more than one installer has the id 'same'")
    Assert.Empty(App.check (root (hostWith [ a ])))

[<Fact>]
let ``check reports an installer without an id`` () =
    let blank = Installer.create "" "a" (fun _ -> false) (fun _ _ -> Error "x")
    Assert.Contains(App.check (root (hostWith [ blank ])), fun p -> p.Contains "an installer has an empty id")
