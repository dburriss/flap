module Flap.Demo.Tests.DomainTests

open Xunit
open Demo.Domain

let private store () =
    let s = ref Settings.empty
    s, ({ Load = (fun () -> s.Value); Save = (fun x -> s.Value <- x; Ok()) }: SettingsStore)

[<Fact>]
let ``choosing a theme saves its canonical name`` () =
    let s, st = store ()
    Assert.Equal(Ok "winter", ChooseTheme.handle st { Name = " Winter "; Known = [ "default"; "winter" ] })
    Assert.Equal(Some "winter", s.Value.Theme)
    Assert.Equal("winter", ChooseTheme.current st)

[<Fact>]
let ``an unknown theme is refused and nothing is saved`` () =
    let s, st = store ()
    Assert.Equal(Error(UnknownTheme("nope", [ "default" ])), ChooseTheme.handle st { Name = "nope"; Known = [ "default" ] })
    Assert.Equal(None, s.Value.Theme)
    Assert.Equal(ChooseTheme.Fallback, ChooseTheme.current st)

[<Theory>]
[<InlineData("a.json", true)>]
[<InlineData("A.YML", false)>]
[<InlineData("dir/b.yaml", false)>]
let ``the extension says the format`` (path: string, json: bool) =
    Assert.Equal(Some(if json then Json else Yaml), ViewDocument.byExtension path)

[<Theory>]
[<InlineData("README.md")>]
[<InlineData("dir/Notes.MD")>]
[<InlineData("a.markdown")>]
let ``Markdown has its own extensions`` (path: string) = Assert.Equal(Some Markdown, ViewDocument.byExtension path)

[<Fact>]
let ``an extension the demo does not know has no format`` () = Assert.Equal(None, ViewDocument.byExtension "notes.txt")

[<Fact>]
let ``stdin is JSON when it starts with a brace or bracket, else YAML`` () =
    Assert.Equal(Json, ViewDocument.sniff "  {\"a\": 1}")
    Assert.Equal(Json, ViewDocument.sniff "[1]")
    Assert.Equal(Yaml, ViewDocument.sniff "a: 1")
    // a `#` line is a heading in Markdown and a comment in YAML, so Markdown is never guessed
    Assert.Equal(Yaml, ViewDocument.sniff "# Title\n\ntext")

[<Fact>]
let ``the default plugins are tui, prompts and ops, pinned to the release of the set`` () =
    Assert.Equal<string list>([ "tui"; "prompts"; "ops" ], DefaultPlugins.names)
    Assert.Equal("gh:dburriss/flap", DefaultPlugins.prompts.Source)
    Assert.Equal(Some ("flap-demo-v" + DefaultPlugins.Version), DefaultPlugins.prompts.Pin)
    Assert.Equal("ghcli:dburriss/flap", DefaultPlugins.ops.Source)
    Assert.Equal(Some ("flap-demo-v" + DefaultPlugins.Version), DefaultPlugins.ops.Pin)
    Assert.Equal("nuget:Flap.Demo.Tui", DefaultPlugins.tui.Source)
    Assert.Equal(Some DefaultPlugins.Version, DefaultPlugins.tui.Pin)

let private recording () =
    let events = ResizeArray<string>()
    let progress: SetupProgress =
        { Begin = fun ps -> events.Add("begin " + string ps.Length)
          Installing = fun p -> events.Add("installing " + p.Name)
          Installed = fun p -> events.Add("installed " + p.Name)
          Skipped = fun p -> events.Add("skipped " + p.Name)
          Failed = fun p r -> events.Add("failed " + p.Name + ": " + r)
          End = fun () -> events.Add "end" }
    events, progress

[<Fact>]
let ``setup installs what is missing, skips what is there and carries on after a failure`` () =
    let events, progress = recording ()
    let installer: PluginInstaller =
        { Installed = fun () -> [ "tui" ]
          Install = fun p _ -> if p.Name = "prompts" then Error "404" else Ok() }
    let outcomes = SetupDefaults.handle installer progress { Plugins = DefaultPlugins.all; Force = false }
    Assert.Equal<SetupDefaults.Outcome list>(
        [ SetupDefaults.AlreadyInstalled; SetupDefaults.Failed "404"; SetupDefaults.Installed ],
        outcomes |> List.map snd
    )
    Assert.Equal<string list>(
        [ "begin 3"; "skipped tui"; "installing prompts"; "failed prompts: 404"; "installing ops"; "installed ops"; "end" ],
        List.ofSeq events
    )

[<Fact>]
let ``with force setup installs again what is there, and an exception is a failure`` () =
    let _, progress = recording ()
    let forced = ResizeArray<bool>()
    let installer: PluginInstaller =
        { Installed = fun () -> DefaultPlugins.names
          Install = fun p force -> forced.Add force; if p.Name = "ops" then failwith "boom" else Ok() }
    let outcomes = SetupDefaults.handle installer progress { Plugins = DefaultPlugins.all; Force = true }
    Assert.Equal<bool list>([ true; true; true ], List.ofSeq forced)
    Assert.Equal(SetupDefaults.Failed "boom", snd (List.last outcomes))
