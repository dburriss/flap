module Flap.Demo.Tests.ThemeTests

open Xunit
open Flap
open Flap.Console
open Flap.Testing
open Flap.Tests.FakePluginEnv
open Demo.Domain
open Flap.Demo.Tests.Fakes

[<Fact>]
let ``theme set saves the theme`` () =
    let w = World()
    let r = Cli.run Cli.defaults [ "theme"; "set"; "winter" ] w.App
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(Some "winter", w.Saved.Theme)

[<Fact>]
let ``a settings file that cannot be written is an error`` () =
    let w = World(SaveFails = true)
    let r = Cli.run Cli.defaults [ "theme"; "set"; "winter" ] w.App
    Assert.Equal(1, r.ExitCode)
    Assert.Contains("cannot save the settings: read-only", r.Stderr)

[<Fact>]
let ``the saved theme is the app's theme at startup`` () =
    let w = World(Saved = { Theme = Some "sand" })
    Assert.Equal("sand", w.App.Look.Theme.Name)

let private pluginVars (w: World) (vars: (string * string) list) =
    w.Plugins.Plugin(managed + "/envdump/flap-demo-envdump", Error "no describe")
    let r = runPlugins w.Plugins.Env vars [ "envdump" ] w.App
    Assert.Equal(0, r.ExitCode)
    let _, _, env = w.Plugins.Executed |> Seq.last
    env |> List.tryFind (fun (k, _) -> k = "FLAP_PLUGIN_THEME") |> Option.map snd

[<Fact>]
let ``the saved theme reaches a plugin by name`` () =
    Assert.Equal(Some "winter", pluginVars (World(Saved = { Theme = Some "winter" })) [])

[<Fact>]
let ``FLAP_DEMO_THEME overrides the saved theme for one run, plugins included`` () =
    Assert.Equal(Some "coffee", pluginVars (World(Saved = { Theme = Some "winter" })) [ "FLAP_DEMO_THEME", "coffee" ])

[<Fact>]
let ``theme asks on a terminal, previews the theme under the cursor and saves the answer`` () =
    let w = World(Interactive = true, Keys = [ Key.Down; Key.Enter ])
    let r = Cli.run Cli.defaults [ "theme" ] w.App
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("theme set to cyberpunk\n", r.Stdout)
    Assert.Equal(Some "cyberpunk", w.Saved.Theme)
    // The first frame previews the current theme, the next one the theme the cursor moved to.
    Assert.Contains("default (the terminal's own colours)", w.PromptText)
    Assert.Contains("cyberpunk (dark background)", w.PromptText)

[<Fact>]
let ``Escape cancels the picker and keeps the theme`` () =
    let w = World(Interactive = true, Keys = [ Key.Down; Key.Escape ], Saved = { Theme = Some "sand" })
    let r = Cli.run Cli.defaults [ "theme" ] w.App
    Assert.Equal(130, r.ExitCode)
    Assert.Equal(Some "sand", w.Saved.Theme)

[<Fact>]
let ``theme preview without names lets several be chosen on a terminal`` () =
    let w = World(Interactive = true, Keys = [ Key.Down; Key.Character ' '; Key.Enter ])
    let r = Cli.run Cli.defaults [ "theme"; "preview" ] w.App
    Assert.Equal(0, r.ExitCode)
    Assert.StartsWith("default (", r.Stdout)
    Assert.Contains("\ncyberpunk (dark background)", r.Stdout)

[<Fact>]
let ``theme list paints swatches when stdout is coloured`` () =
    let r = Cli.run (Cli.defaults |> Cli.withColour TrueColour) [ "theme"; "list" ] (World().App)
    Assert.Contains("\u001b[", r.Stdout)
    Assert.Contains("* default", Width.stripAnsi r.Stdout)

[<Fact>]
let ``the preview of a theme is drawn in that theme`` () =
    let lines name = Demo.Cli.ThemePreview.lines (Theme.tryFind name).Value TrueColour GlyphSet.Unicode
    let winter = lines "winter"
    let sand = lines "sand"
    Assert.NotEqual<string list>(winter, sand)
    Assert.Equal(Width.stripAnsi (List.item 1 winter), Width.stripAnsi (List.item 1 sand))
