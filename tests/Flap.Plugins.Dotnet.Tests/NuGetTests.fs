module Flap.Plugins.Dotnet.Tests.NuGetTests

open System
open System.Collections.Generic
open Xunit
open Flap
open Flap.Plugins.Dotnet
open Flap.Tests.FakePluginEnv

// ---------------------------------------------------------------- fixtures

let private feed = "https://api.nuget.org/v3/index.json"

let private options : NuGet.Options = { Dotnet = "dotnet"; DefaultFeed = feed }

let private linux () = Fake(Os.Linux, [ "HOME", "/home/u" ])

let private request source pin : FetchRequest =
    { Source = source
      Pin = pin
      Folder = "/data/plugins/acme-tool"
      FileName = "app-acme-tool"
      State = []
      Messages = Messages.english }

let private table (rows: (string * string * string) list) =
    let body = rows |> List.map (fun (p, v, c) -> $"{p,-15} {v,-12} {c}") |> String.concat "\n"
    "Package Id      Version      Commands \n--------------------------------------\n" + body + "\n"

let private toolPath (argv: string list) = argv.[(argv |> List.findIndex ((=) "--tool-path")) + 1]

/// A `dotnet` that is not there: what it was asked, what it installed, and the shims it put in a folder.
type private Dotnet(fake: Fake, command: string) =
    member val Version = "1.2.3" with get, set
    member val Fail: int option = None with get, set
    member val Missing = false with get, set
    member val Installed = Dictionary<string, string>() with get
    member val Asked = List<string list>() with get
    member d.Env: PluginEnv =
        let shim (folder: string) =
            folder.TrimEnd('/', '\\') + (if fake.Env.Os = Os.Windows then "\\" else "/") + command + (if fake.Env.Os = Os.Windows then ".exe" else "")
        { fake.Env with
            Exec =
                fun path args vars ->
                    let argv = match args with Arguments xs -> xs | RawCommandLine l -> [ l ]
                    d.Asked.Add argv
                    if d.Missing then raise (ComponentModel.Win32Exception "No such file or directory")
                    match d.Fail with
                    | Some code -> code
                    | None ->
                        let folder = toolPath argv
                        match argv with
                        | "tool" :: "update" :: _ ->
                            (match argv |> List.tryFindIndex ((=) "--version") with
                             | Some i -> d.Version <- argv.[i + 1]
                             | None -> ())
                            d.Installed.[folder] <- d.Version
                            fake.Exe(shim folder)
                        | "tool" :: "uninstall" :: _ -> d.Installed.Remove folder |> ignore
                        | _ -> ()
                        0
            Capture =
                fun path args vars timeout ->
                    if path = "dotnet" then
                        let argv = match args with Arguments xs -> xs | RawCommandLine l -> [ l ]
                        d.Asked.Add argv
                        let folder = toolPath argv
                        match d.Installed.TryGetValue folder with
                        | true, v -> Ok(table [ "acme.tool", v, command ])
                        | _ -> Ok(table [])
                    else
                        fake.Env.Capture path args vars timeout }

// ---------------------------------------------------------------- the source and plan

[<Fact>]
let ``a source is nuget:Id with an optional feed`` () =
    Assert.Equal(Some("Acme.Tool", None), NuGet.parseSource "nuget:Acme.Tool")
    Assert.Equal(Some("Acme.Tool", Some "https://f/index.json"), NuGet.parseSource "nuget:Acme.Tool@https://f/index.json")
    // the first @ starts the feed, which may have its own
    Assert.Equal(Some("Acme.Tool", Some "https://u@host/v3"), NuGet.parseSource "nuget:Acme.Tool@https://u@host/v3")

[<Fact>]
let ``an empty, spaced or option-like id or feed is not a source`` () =
    for bad in [ "nuget:"; "nuget: "; "nuget:Acme Tool"; "nuget:-x"; "nuget:--version"; "nuget:@feed"; "nuget:Acme@"; "nuget:Acme@-x"
                 "nuget:Acme@a b"; "gh:acme/x"; "Acme.Tool" ] do
        Assert.True((NuGet.parseSource bad).IsNone, bad)

[<Fact>]
let ``the installer is nuget, supports a pin and recognises nuget: only`` () =
    let i = NuGet.installer options
    Assert.Equal("nuget", i.Id)
    Assert.Equal("NuGet package", i.Name)
    Assert.True(i.SupportsPin)
    Assert.True(i.Remove.IsSome)
    Assert.True(i.Recognises "nuget:Acme.Tool")
    Assert.False(i.Recognises "gh:acme/app-foo")
    Assert.False(i.Recognises "./app-foo")

[<Fact>]
let ``plan names the plugin after the package and fills in the default feed`` () =
    let f = linux ()
    let i = NuGet.installer options
    Assert.Equal(Ok { Name = "acme-tool"; Source = $"nuget:Acme.Tool@{feed}" }, i.Plan f.Env "nuget:Acme.Tool")
    Assert.Equal(Ok { Name = "acme-tool"; Source = "nuget:Acme.Tool@https://f/v3" }, i.Plan f.Env "nuget:Acme.Tool@https://f/v3")
    Assert.Equal(Ok { Name = "plain"; Source = $"nuget:Plain@{feed}" }, i.Plan f.Env "nuget:Plain")

[<Fact>]
let ``plan refuses bad ids`` () =
    let f = linux ()
    let i = NuGet.installer options
    for bad in [ "nuget:"; "nuget:  "; "nuget:-x"; "nuget:a b" ] do
        match i.Plan f.Env bad with
        | Error e -> Assert.Contains($"'{bad}' is not nuget:<PackageId>", e)
        | Ok _ -> failwith ("expected an error for " + bad)

[<Fact>]
let ``the tool list is read below the dashes, with commands split on commas`` () =
    let rows = NuGet.parseToolList "Package Id  Version  Commands \r\n-----\r\nacme.tool  1.0.0  acme, acme2\r\nother  2.0.0-beta.1  other\r\n"
    let expected: NuGet.Listed list =
        [ { Package = "acme.tool"; Version = "1.0.0"; Commands = [ "acme"; "acme2" ] }
          { Package = "other"; Version = "2.0.0-beta.1"; Commands = [ "other" ] } ]
    Assert.Equal<NuGet.Listed list>(expected, rows)
    Assert.Empty(NuGet.parseToolList "")
    Assert.Empty(NuGet.parseToolList "No tools\n")
    Assert.Equal(Some "Acme.Tool", NuGet.chooseCommand "acme.tool" [ "x"; "Acme.Tool" ])
    Assert.Equal(Some "x", NuGet.chooseCommand "acme.tool" [ "x"; "y" ])
    Assert.Equal(None, NuGet.chooseCommand "acme.tool" [])

// ---------------------------------------------------------------- Fetch

[<Fact>]
let ``fetch updates the tool into the folder and finds the shim, whatever its command is called`` () =
    let f = linux ()
    let d = Dotnet(f, "act")
    let r = (NuGet.installer options).Fetch d.Env (request "nuget:Acme.Tool" None)
    Assert.Equal<string list list>(
        [ [ "tool"; "update"; "--tool-path"; "/data/plugins/acme-tool"; "Acme.Tool" ]
          [ "tool"; "list"; "--tool-path"; "/data/plugins/acme-tool" ] ],
        List.ofSeq d.Asked
    )
    let expected =
        Fetched.create "/data/plugins/acme-tool/act" $"nuget:Acme.Tool@{feed}"
        |> Fetched.withVersion "1.2.3"
        |> Fetched.withState [ "feed", feed; "package", "Acme.Tool"; "command", "act" ]
    Assert.Equal(Ok expected, r)

[<Fact>]
let ``fetch passes the pin as --version and a feed other than the default as --add-source`` () =
    let f = linux ()
    let d = Dotnet(f, "act")
    let r = (NuGet.installer options).Fetch d.Env (request "nuget:Acme.Tool@https://f/v3" (Some "1.0.0"))
    Assert.Equal<string list>(
        [ "tool"; "update"; "--tool-path"; "/data/plugins/acme-tool"; "Acme.Tool"; "--version"; "1.0.0"; "--add-source"; "https://f/v3" ],
        d.Asked.[0]
    )
    let fetched = Result.defaultWith failwith r
    Assert.Equal(Some "1.0.0", fetched.Version)
    Assert.Equal("nuget:Acme.Tool@https://f/v3", fetched.Source)
    Assert.Contains(("feed", "https://f/v3"), fetched.State)

[<Fact>]
let ``fetch with the default feed written out does not add it as a source`` () =
    let f = linux ()
    let d = Dotnet(f, "act")
    (NuGet.installer options).Fetch d.Env (request $"nuget:Acme.Tool@{feed}" None) |> ignore
    Assert.DoesNotContain("--add-source", d.Asked.[0])

[<Fact>]
let ``fetch on Windows finds the .exe shim`` () =
    let f = Fake(Os.Windows, [])
    let d = Dotnet(f, "act")
    let req = { request "nuget:Acme.Tool" None with Folder = "C:\\plugins\\acme-tool" }
    let fetched = Result.defaultWith failwith ((NuGet.installer options).Fetch d.Env req)
    Assert.Equal("C:\\plugins\\acme-tool\\act.exe", fetched.Path)

[<Fact>]
let ``fetch uses the dotnet it is given`` () =
    let f = linux ()
    let d = Dotnet(f, "act")
    let seen = List<string>()
    let env = { d.Env with Exec = fun p a v -> seen.Add p; d.Env.Exec p a v }
    (NuGet.installer { options with Dotnet = "/opt/dotnet/dotnet" }).Fetch env (request "nuget:Acme.Tool" None) |> ignore
    Assert.Equal<string list>([ "/opt/dotnet/dotnet" ], List.ofSeq seen)

[<Fact>]
let ``fetch reports the exit code of a failed update`` () =
    let f = linux ()
    let d = Dotnet(f, "act", Fail = Some 1)
    match (NuGet.installer options).Fetch d.Env (request "nuget:Acme.Tool" None) with
    | Error e ->
        Assert.Contains("'dotnet tool update' failed with exit code 1", e)
        Assert.Contains("output above", e)
    | Ok _ -> failwith "expected an error"
    Assert.Equal(1, d.Asked.Count)

[<Fact>]
let ``fetch says when dotnet cannot be started`` () =
    let f = linux ()
    let d = Dotnet(f, "act", Missing = true)
    match (NuGet.installer options).Fetch d.Env (request "nuget:Acme.Tool" None) with
    | Error e ->
        Assert.Contains("could not run 'dotnet'", e)
        Assert.Contains("No such file or directory", e)
        Assert.Contains("on the PATH", e)
    | Ok _ -> failwith "expected an error"

[<Fact>]
let ``fetch refuses a bad source and a pin that could be an option, without running anything`` () =
    let f = linux ()
    let d = Dotnet(f, "act")
    let i = NuGet.installer options
    Assert.True(Result.isError (i.Fetch d.Env (request "nuget:-x" None)))
    Assert.Equal(Error "'--source' is not a package version", i.Fetch d.Env (request "nuget:Acme.Tool" (Some "--source")))
    Assert.Equal(Error "'' is not a package version", i.Fetch d.Env (request "nuget:Acme.Tool" (Some "")))
    Assert.Empty d.Asked

[<Fact>]
let ``fetch reports a tool that did not install or left no shim`` () =
    let f = linux ()
    let d = Dotnet(f, "act")
    let noList = { d.Env with Capture = fun _ _ _ _ -> Ok(table []) }
    match (NuGet.installer options).Fetch noList (request "nuget:Acme.Tool" None) with
    | Error e -> Assert.Contains("'Acme.Tool' is not among the tools installed in /data/plugins/acme-tool", e)
    | Ok _ -> failwith "expected an error"
    // a fresh file system: the first attempt left a shim behind
    let noShim =
        { (Dotnet(linux (), "act")).Env with
            Exec = (fun _ _ _ -> 0)
            Capture = (fun _ _ _ _ -> Ok(table [ "acme.tool", "1.0.0", "act" ])) }
    match (NuGet.installer options).Fetch noShim (request "nuget:Acme.Tool" None) with
    | Error e -> Assert.Contains("installed no file /data/plugins/acme-tool/act", e)
    | Ok _ -> failwith "expected an error"
    let listFails = { d.Env with Capture = fun _ _ _ _ -> Error "no answer within 60000 ms" }
    match (NuGet.installer options).Fetch listFails (request "nuget:Acme.Tool" None) with
    | Error e -> Assert.Contains("cannot list the tool installed in /data/plugins/acme-tool: no answer within 60000 ms", e)
    | Ok _ -> failwith "expected an error"

// ---------------------------------------------------------------- Remove

let private installed : InstalledPlugin =
    { Name = "acme-tool"
      Folder = "/data/plugins/acme-tool"
      Path = "/data/plugins/acme-tool/act"
      Source = $"nuget:Acme.Tool@{feed}"
      Version = Some "1.2.3"
      Pin = None
      State = [ "feed", feed; "package", "Acme.Tool"; "command", "act" ] }

[<Fact>]
let ``remove uninstalls the tool from the folder`` () =
    let f = linux ()
    let d = Dotnet(f, "act")
    let r = (NuGet.installer options).Remove.Value d.Env installed
    Assert.Equal(Ok(), r)
    Assert.Equal<string list list>([ [ "tool"; "uninstall"; "--tool-path"; "/data/plugins/acme-tool"; "Acme.Tool" ] ], List.ofSeq d.Asked)

[<Fact>]
let ``remove falls back to the recorded source and reports a failure`` () =
    let f = linux ()
    let d = Dotnet(f, "act")
    (NuGet.installer options).Remove.Value d.Env { installed with State = [] } |> ignore
    Assert.Equal("Acme.Tool", List.last d.Asked.[0])
    let failing = Dotnet(f, "act", Fail = Some 3)
    match (NuGet.installer options).Remove.Value failing.Env installed with
    | Error e -> Assert.Contains("'dotnet tool uninstall' failed with exit code 3", e)
    | Ok _ -> failwith "expected an error"

// ---------------------------------------------------------------- through `plugin install`, `upgrade` and `remove`

let private host () =
    PluginHostOptions.create "app"
    |> PluginHostOptions.managedDirectory "/data/plugins"
    |> PluginHostOptions.installers [ NuGet.installer options; Installer.localFile ]

let private app (o: PluginHostOptions) =
    Command.create "app" |> Command.version "1.0.0" |> App.ofCommand |> Plugins.enable o

[<Fact>]
let ``install, upgrade and remove a nuget plugin end to end`` () =
    let f = linux ()
    let d = Dotnet(f, "act")
    let shim = "/data/plugins/acme-tool/act"
    f.Answer(shim, Ok(envelope "app" "acme-tool" "Acme tool"))
    let o = host ()
    let run args = runPlugins d.Env [] ("plugin" :: args) (app o)

    let i = run [ "install"; "nuget:Acme.Tool"; "--pin"; "1.0.0" ]
    Assert.Equal(0, i.ExitCode)
    Assert.Contains("Installed plugin 'acme-tool' from nuget:Acme.Tool", i.Stdout)
    let entry = Plugins.readIndex d.Env o |> List.exactlyOne
    Assert.Equal($"nuget:Acme.Tool@{feed}", entry.Source)
    Assert.Equal(Some "1.0.0", entry.Pin)
    Assert.Equal(Some "nuget", entry.Installer)
    Assert.Equal(shim, entry.Path)
    Assert.Contains(("package", "Acme.Tool"), entry.State)
    Assert.Contains(("command", "act"), entry.State)

    // upgrade re-runs the update with the recorded source and pin
    d.Asked.Clear()
    Assert.Equal(0, (run [ "upgrade"; "acme-tool" ]).ExitCode)
    Assert.Equal<string list>([ "tool"; "update"; "--tool-path"; "/data/plugins/acme-tool"; "Acme.Tool"; "--version"; "1.0.0" ], d.Asked.[0])

    d.Asked.Clear()
    let r = run [ "remove"; "acme-tool" ]
    Assert.Equal(0, r.ExitCode)
    Assert.Equal<string list>([ "tool"; "uninstall"; "--tool-path"; "/data/plugins/acme-tool"; "Acme.Tool" ], d.Asked.[0])
    Assert.Empty d.Installed
    Assert.Empty(Plugins.readIndex d.Env o)
    Assert.False(f.Exists shim)

[<Fact>]
let ``plugin install nuget shows why dotnet failed and installs nothing`` () =
    let f = linux ()
    let d = Dotnet(f, "act", Fail = Some 1)
    let o = host ()
    let r = runPlugins d.Env [] [ "plugin"; "install"; "nuget:Acme.Tool" ] (app o)
    Assert.Equal(1, r.ExitCode)
    Assert.Contains("cannot install 'nuget:Acme.Tool", r.Stderr)
    Assert.Contains("'dotnet tool update' failed with exit code 1", r.Stderr)
    Assert.Empty(Plugins.readIndex d.Env o)

[<Fact>]
let ``--name overrides the planned name`` () =
    let f = linux ()
    let d = Dotnet(f, "act")
    f.Answer("/data/plugins/tool/act", Ok(envelope "app" "tool" "Tool"))
    let o = host ()
    let r = runPlugins d.Env [] [ "plugin"; "install"; "nuget:Acme.Tool"; "--name"; "tool" ] (app o)
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("tool", (Plugins.readIndex d.Env o |> List.exactlyOne).Name)
