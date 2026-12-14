/// The console on `Scripted.run`: keys, mouse, sizes, and key frames pinned as snapshots.
module Flap.Demo.Tui.Tests.UiTests

open Xunit
open Flap.Console
open Flap.Tui
open Flap.Tui.Testing
open Tui.Domain
open Tui.Cli.Console
open Flap.Demo.Tui.Tests.Helpers

let private statusLine (r: ScriptResult<Model, unit>) = List.last (Testing.lines (last r))

// --- start ---------------------------------------------------------------------------------------------------

[<Fact>]
let ``the first frame: menu, tabs, the list with the detail beside it, the status line`` () =
    let r = run 80 24 []
    verify "ui/overview-80x24.txt" (frameText (last r))

[<Fact>]
let ``focus starts on the content, so q quits at once`` () =
    let r = run 80 24 [ key "q" ]
    Assert.True r.Quit

[<Fact>]
let ``the status line starts with q quit and ? help and has no debug output`` () =
    for w, h in [ 80, 24; 40, 10; 160, 50 ] do
        let line = statusLine (run w h [])
        let hints = line.Substring(line.IndexOf "q quit")
        Assert.StartsWith("q quit  ? help", hints)

    Assert.DoesNotContain("80x24", statusLine (run 80 24 []))

[<Fact>]
let ``j moves the selection and the detail follows`` () =
    let r = run 80 24 [ key "j"; key "j" ]
    Assert.Equal(2, r.Model.Services.Cursor)
    Assert.Contains("Degraded: answering slowly", screen r)

[<Fact>]
let ``Enter on a service focuses the detail and says what it is; Esc goes back`` () =
    let r = run 80 24 [ press KeyCode.Enter ]
    Assert.Equal(Pane.Detail, r.Model.Focus)
    Assert.Contains("web: healthy, 42 ms, 1.4.2", statusLine r)
    Assert.Equal(Pane.Services, (run 80 24 [ press KeyCode.Enter; press KeyCode.Escape ]).Model.Focus)

[<Fact>]
let ``Tab and Shift+Tab move between the panes`` () =
    Assert.Equal(Pane.Detail, (run 80 24 [ press KeyCode.Tab ]).Model.Focus)
    Assert.Equal(Pane.Services, (run 80 24 [ press KeyCode.Tab; press KeyCode.Tab ]).Model.Focus)
    Assert.Equal(Pane.Detail, (run 80 24 [ shiftTab ]).Model.Focus)

// --- tabs ------------------------------------------------------------------------------------------------------

[<Fact>]
let ``1 to 5, Alt+letter and a click switch tabs, with the focus on the new tab's content`` () =
    Assert.Equal(TableTab, Model.tabOf (run 80 24 [ key "2" ]).Model)
    Assert.Equal(Pane.Grid, (run 80 24 [ key "2" ]).Model.Focus)
    Assert.Equal(ManifestTab, Model.tabOf (run 80 24 [ alt "m" ]).Model)
    Assert.Equal(DeployTab, Model.tabOf (run 80 24 [ alt "d" ]).Model)
    Assert.Equal(GuideTab, Model.tabOf (run 80 24 [ key "5" ]).Model)
    Assert.Equal(GuideTab, Model.tabOf (run 80 24 [ alt "g" ]).Model)
    let first = last (run 80 24 [])
    let r = run 80 24 [ clickOn "Manifest" first ]
    Assert.Equal(ManifestTab, Model.tabOf r.Model)
    Assert.Equal(Pane.Doc, r.Model.Focus)

[<Fact>]
let ``a click on the detail focuses it`` () =
    let first = last (run 80 24 [])
    let r = run 80 24 [ clickOn "Region" first ]
    Assert.Equal(Pane.Detail, r.Model.Focus)

// --- table -----------------------------------------------------------------------------------------------------

[<Fact>]
let ``the table: sort with keys, choose with Space, counts under it`` () =
    let r = run 80 24 [ key "2"; key ">"; key ">"; key ">"; key "r"; key " "; key "j"; key " " ]
    Assert.Equal(Some { Column = 2; Descending = true }, r.Model.Grid.Sort)
    Assert.Equal(2, Set.count r.Model.Grid.Chosen)
    verify "ui/table-sorted-chosen.txt" (frameText (last r))

[<Fact>]
let ``a click on a header sorts by it and a second click reverses it`` () =
    let table = last (run 80 24 [ key "2" ])
    let once = run 80 24 [ key "2"; clickOn "Latency" table ]
    Assert.Equal(Some { Column = 3; Descending = false }, once.Model.Grid.Sort)
    let twice = run 80 24 [ key "2"; clickOn "Latency" table; clickOn "Latency" table ]
    Assert.Equal(Some { Column = 3; Descending = true }, twice.Model.Grid.Sort)
    Assert.Contains("inventory", (Testing.lines (last twice)).[6])
    Assert.Contains("sorted by Latency", statusLine twice)

[<Fact>]
let ``a click on a checkbox chooses the row, and d deploys the chosen rows`` () =
    let table = last (run 80 24 [ key "2" ])
    let row = Testing.lines table |> List.findIndex (fun l -> l.Contains "auth")
    let r = run 80 24 [ key "2"; click 2 row; key "d" ]
    Assert.Equal(DeployTab, Model.tabOf r.Model)
    Assert.Equal("auth", Form.textOf "services" r.Model.Form)

[<Fact>]
let ``Enter on a row opens its details; a second click on the cursor row does too`` () =
    let r = run 80 24 [ key "2"; key "j"; press KeyCode.Enter ]
    Assert.Equal(Some "api", r.Model.Dialog |> Option.map (fun d -> d.Title))
    Assert.Contains("Enter or Esc closes", screen r)
    Assert.True (run 80 24 [ key "2"; key "j"; press KeyCode.Enter; press KeyCode.Escape ]).Model.Dialog.IsNone
    let table = last (run 80 24 [ key "2" ])
    let clicked = run 80 24 [ key "2"; clickOn "billing" table; clickOn "billing" table ]
    Assert.Equal(Some "billing", clicked.Model.Dialog |> Option.map (fun d -> d.Title))

[<Fact>]
let ``/ opens the filter, q is a letter there, Esc goes back to the rows`` () =
    let r = run 80 24 ([ key "/" ] @ typed "eq")
    Assert.False r.Quit
    Assert.Equal(Pane.Filter, r.Model.Focus)
    Assert.Equal(TableTab, Model.tabOf r.Model)
    Assert.DoesNotContain("q quit", statusLine r)
    let back = run 80 24 ([ key "/" ] @ typed "eu" @ [ press KeyCode.Escape ])
    Assert.Equal(Pane.Grid, back.Model.Focus)
    Assert.Contains("5 of 12 shown", screen back)
    // Esc on the rows clears the filter, then q quits
    let cleared = run 80 24 ([ key "/" ] @ typed "eu" @ [ press KeyCode.Escape; press KeyCode.Escape; key "q" ])
    Assert.True cleared.Quit

// --- deploy ----------------------------------------------------------------------------------------------------

[<Fact>]
let ``the deploy tab is filled in for the selection with the focus on Deploy; Enter shows the plan`` () =
    let r = run 80 24 [ key "3" ]
    Assert.Equal("deploy", Form.focused r.Model.Form)
    verify "ui/deploy-80x24.txt" (frameText (last r))
    let planned = run 80 24 [ key "3"; press KeyCode.Enter ]
    Assert.Equal(Some "Deploy plan", planned.Model.Dialog |> Option.map (fun d -> d.Title))
    verify "ui/deploy-plan.txt" (frameText (last planned))

[<Fact>]
let ``Tab goes through the fields, the regions, then the buttons; Shift+Tab goes back`` () =
    let tabs n = List.replicate n (press KeyCode.Tab)
    // from Deploy: Cancel, services, version, canary, regions, Deploy
    let r = run 80 24 ([ key "3" ] @ tabs 4)
    Assert.Equal("canary", Form.focused r.Model.Form)
    Assert.Equal(Pane.Regions, (run 80 24 ([ key "3" ] @ tabs 5)).Model.Focus)
    let round = run 80 24 ([ key "3" ] @ tabs 6)
    Assert.Equal((Pane.Form, "deploy"), (round.Model.Focus, Form.focused round.Model.Form))
    Assert.Equal(Pane.Regions, (run 80 24 [ key "3"; shiftTab ]).Model.Focus)

[<Fact>]
let ``a bad request shows the domain's messages by the fields, and they go when fixed`` () =
    // into the version field, replace it with 1.0, untick the region, press Deploy
    let inputs =
        [ key "3"; shiftTab; shiftTab; shiftTab; ctrl "u" ] @ typed "1.0" @ [ press KeyCode.Tab; press KeyCode.Tab; key " "; press KeyCode.Tab; press KeyCode.Enter ]

    let r = run 80 24 inputs
    Assert.True r.Model.Dialog.IsNone
    Assert.Equal("version", Form.focused r.Model.Form)
    Assert.Contains("use major.minor.patch", screen r)
    Assert.Contains("choose at least one region", screen r)
    verify "ui/deploy-invalid.txt" (frameText (last r))
    // a click on a region's box fixes that one at once
    let regionRow = Testing.lines (last r) |> List.findIndex (fun l -> l.Contains "us-east")
    let regionCol = (Testing.lines (last r)).[regionRow].IndexOf "us-east" - 2
    let fixedRegion = run 80 24 (inputs @ [ click regionCol regionRow ])
    Assert.DoesNotContain("choose at least one region", screen fixedRegion)
    Assert.Equal(Pane.Regions, fixedRegion.Model.Focus)

[<Fact>]
let ``q is a letter in a text field and Esc leaves the field`` () =
    let r = run 80 24 [ key "3"; press KeyCode.Tab; press KeyCode.Tab; key "q" ]
    Assert.False r.Quit
    Assert.Equal("webq", Form.textOf "services" r.Model.Form)
    Assert.StartsWith("Esc leave field", (statusLine r).Substring((statusLine r).IndexOf "Esc"))
    let left = run 80 24 [ key "3"; press KeyCode.Tab; press KeyCode.Tab; press KeyCode.Escape; key "q" ]
    Assert.True left.Quit

[<Fact>]
let ``a click on Cancel resets the form; a click on Deploy plans`` () =
    let edited = last (run 80 24 [ key "3"; press KeyCode.Tab; press KeyCode.Tab; key "x" ])
    let reset = run 80 24 [ key "3"; press KeyCode.Tab; press KeyCode.Tab; key "x"; clickOn "Cancel" edited ]
    Assert.Equal("web", Form.textOf "services" reset.Model.Form)
    Assert.Contains("form reset", statusLine reset)
    let deploy = last (run 80 24 [ key "3" ])
    let planned = run 80 24 [ key "3"; clickOn "[ Deploy ]" deploy ]
    Assert.Equal(Some "Deploy plan", planned.Model.Dialog |> Option.map (fun d -> d.Title))

// --- manifest --------------------------------------------------------------------------------------------------

[<Fact>]
let ``the manifest: f switches to JSON, Right steps to the next service, the wheel scrolls`` () =
    let r = run 80 24 [ key "4"; key "f"; press KeyCode.Right ]
    Assert.Equal(Json, r.Model.Format)
    Assert.Contains("\"name\": \"api\"", screen r)
    let scrolled = run 80 24 [ key "4"; wheelDown 20 10 ]
    Assert.Equal(3, scrolled.Model.Doc.Scroll)
    verify "ui/manifest-yaml.txt" (frameText (last (run 80 24 [ key "4" ])))

[<Fact>]
let ``a click on JSON switches the format; m from the table shows that row's manifest`` () =
    let manifest = last (run 80 24 [ key "4" ])
    Assert.Equal(Json, (run 80 24 [ key "4"; clickOn "JSON" manifest ]).Model.Format)
    let r = run 80 24 [ key "2"; key "j"; key "j"; key "m" ]
    Assert.Equal(ManifestTab, Model.tabOf r.Model)
    Assert.Contains("auth.yaml", screen r)

[<Fact>]
let ``the manifest is highlighted in the theme`` () =
    let winter = envWith { Ask.defaultLook ColourLevel.TrueColour with Theme = Theme.winter }
    let r = runFrom winter { Tab = ManifestTab } 60 12 []
    verify "ui/manifest-winter.txt" (styledText (last r))

// --- guide -----------------------------------------------------------------------------------------------------

[<Fact>]
let ``the guide shows its Markdown, scrolls, and a click or key lands on the page`` () =
    let r = run 80 24 [ key "5" ]
    Assert.Equal(GuideTab, Model.tabOf r.Model)
    Assert.Equal(Pane.Guide, r.Model.Focus)
    Assert.Contains("# The fleet console", screen r)
    Assert.Contains("fleet-console.md", screen r)
    Assert.Equal(0, r.Model.Guide.Scroll)
    Assert.True((run 80 24 [ key "5"; press KeyCode.PageDown ]).Model.Guide.Scroll > 0)
    Assert.Equal(3, (run 80 24 [ key "5"; wheelDown 20 10 ]).Model.Guide.Scroll)
    // the page's scroll does not touch the manifest's
    Assert.Equal(0, (run 80 24 [ key "5"; press KeyCode.PageDown ]).Model.Doc.Scroll)
    verify "ui/guide-80x24.txt" (frameText (last r))

[<Fact>]
let ``the guide is highlighted as Markdown in the theme`` () =
    let winter = envWith { Ask.defaultLook ColourLevel.TrueColour with Theme = Theme.winter }
    let r = runFrom winter { Tab = GuideTab } 60 12 []
    verify "ui/guide-winter.txt" (styledText (last r))

[<Fact>]
let ``the guide names every tab and its keys`` () =
    for tab in Model.tabs do
        Assert.Contains("**" + Model.tabName tab + "**", GuideTab.text)

    for letter in [ "O"; "T"; "D"; "M"; "G" ] do
        Assert.Contains("`" + letter + "`", GuideTab.text)

[<Fact>]
let ``the guide's text is lossless Markdown: it highlights back to itself`` () =
    Assert.Equal(GuideTab.text, Width.stripAnsi (String.concat "\n" (GuideTab.lines { plain with Level = ColourLevel.TrueColour; Theme = Theme.winter })))

// --- menu ------------------------------------------------------------------------------------------------------

[<Fact>]
let ``F10 opens the menu; Enter runs the item`` () =
    let opened = run 80 24 [ press (KeyCode.F 10) ]
    Assert.True(MenuBar.isOpen opened.Model.Menu)
    Assert.StartsWith("Enter choose", (statusLine opened).Substring((statusLine opened).IndexOf "Enter"))
    let r = run 80 24 [ press (KeyCode.F 10); press KeyCode.Enter ]
    Assert.Equal(DeployTab, Model.tabOf r.Model)

[<Fact>]
let ``the menu works with the mouse: click View, then Table`` () =
    let first = last (run 80 24 [])
    let opened = last (run 80 24 [ clickOn "View" first ])
    // the dropdown's Table, under the tab bar's
    let row, line = Testing.lines opened |> List.indexed |> List.find (fun (i, l) -> i > 1 && l.Contains "Table")
    let r = run 80 24 [ clickOn "View" first; click (line.IndexOf "Table") row ]
    Assert.Equal(TableTab, Model.tabOf r.Model)

// --- help ------------------------------------------------------------------------------------------------------

[<Fact>]
let ``? opens the help; Esc closes it`` () =
    let r = run 80 24 [ key "?" ]
    Assert.Equal(Some "Help", r.Model.Dialog |> Option.map (fun d -> d.Title))
    verify "ui/help-80x24.txt" (frameText (last r))
    Assert.True (run 80 24 [ key "?"; press KeyCode.Escape ]).Model.Dialog.IsNone
    Assert.False (run 80 24 [ key "?"; key "2" ]).Quit

[<Fact>]
let ``the help scrolls on a short terminal, by keys and the wheel`` () =
    let r = run 40 10 [ key "?" ]
    Assert.Contains("Help 1-6/", screen r)
    verify "ui/help-40x10.txt" (frameText (last r))
    let paged = run 40 10 [ key "?"; press KeyCode.PageDown ]
    Assert.Contains("Help 6-11/", screen paged)
    let wheeled = run 40 10 [ key "?"; wheelDown 20 5 ]
    Assert.Contains("Help 4-9/", screen wheeled)
    let ended = run 40 10 [ key "?"; press KeyCode.End ]
    Assert.Contains("Help 60-65/65", screen ended)

// --- sizes and glyphs ------------------------------------------------------------------------------------------

[<Fact>]
let ``small and large terminals, and a resize, keep every part on screen`` () =
    verify "ui/overview-40x10.txt" (frameText (last (run 40 10 [])))
    verify "ui/deploy-40x10-ascii.txt" (frameText (last (runFrom (envWith { plain with Glyphs = GlyphSet.Ascii }) { Tab = DeployTab } 40 10 [])))
    let big = run 160 50 []
    Assert.Equal(50, (last big).Lines.Length)
    let resized = run 80 24 [ resize 40 10; key "2" ]
    Assert.Equal(10, (last resized).Lines.Length)
    Assert.Contains("q quit", statusLine resized)

[<Fact>]
let ``the guide fits every terminal size and glyph set, and the status line keeps its first two hints`` () =
    for glyphs in [ GlyphSet.Unicode; GlyphSet.Ascii ] do
        for w, h in [ 20, 6; 40, 10; 80, 24; 160, 50 ] do
            let r = runFrom (envWith { plain with Glyphs = glyphs }) { Tab = GuideTab } w h [ key "j"; press KeyCode.End ]
            Assert.Equal(h, (last r).Lines.Length)
            Assert.True((last r).Lines |> List.forall (fun l -> Width.display l <= w), sprintf "%dx%d too wide" w h)

    let line = statusLine (run 40 10 [ key "5" ])
    Assert.StartsWith("q quit  ? help", line.Substring(line.IndexOf "q quit"))

[<Fact>]
let ``the themed first frame in ASCII`` () =
    let e = envWith { Ask.defaultLook ColourLevel.TrueColour with Theme = Theme.winter; Glyphs = GlyphSet.Ascii }
    verify "ui/overview-winter-ascii.txt" (styledText (last (runFrom e { Tab = OverviewTab } 60 14 [])))

[<Fact>]
let ``Ctrl+C is the loop's: the program never sees it`` () =
    // `Tui.options` quits on Ctrl+C before the update runs (exit code 130, see TuiCommand); the program has no
    // binding for it, so a Ctrl+C that did arrive changes nothing
    let r = run 80 24 [ ctrl "c" ]
    Assert.False r.Quit
    Assert.True Tui.Cli.ConsoleCli.options.CtrlCQuits
    Assert.Equal(MouseMode.Buttons, Tui.Cli.ConsoleCli.options.Mouse)
