/// The explorer's program on `Scripted.run`: keys, mouse, resize, quit, and frames pinned as snapshots.
module Flap.Explorer.Tests.UiTests

open Xunit
open Flap.Console
open Flap.Tui
open Flap.Tui.Testing
open Flap.Explorer.Data
open Flap.Explorer.Ui
open Flap.Explorer.Tests.Helpers

let private start = { Filter = ""; Level = None }
let private run (w: int) (h: int) (inputs: Input<unit> list) =
    Scripted.run { ScreenSize = size w h; Mode = Mode.AlternateScreen } (program plain start) (List.map Cue.Send inputs)

let private last (r: ScriptResult<Model, unit>) = List.last r.Frames

[<Fact>]
let ``the first frame: header, tabs, filter, logs with the level list, status`` () =
    let r = run 80 14 []
    verify "ui/first-frame.txt" (frameText (List.head r.Frames))

[<Fact>]
let ``typing in the filter narrows the table and q in the filter is a letter`` () =
    let r = run 80 14 (typed "billing" @ [ key "q" ])
    Assert.False r.Quit
    verify "ui/filtered.txt" (frameText (last r))

[<Fact>]
let ``Escape clears the filter`` () =
    let r = run 80 14 (typed "auth" @ [ press KeyCode.Escape ])
    Assert.Equal("", TextInput.text r.Model.Filter)

[<Fact>]
let ``Tab leaves the filter for the tabs, then the levels, then the table, then the filter`` () =
    let r = run 80 14 [ press KeyCode.Tab; press KeyCode.Tab; press KeyCode.Tab; press KeyCode.Tab ]
    let focuses = r.Frames |> List.length
    Assert.Equal(5, focuses)
    Assert.Equal(Filter, r.Model.Focus)

[<Fact>]
let ``q quits when the focus is not the filter`` () =
    let r = run 80 14 [ press KeyCode.Tab; key "q" ]
    Assert.True r.Quit

[<Fact>]
let ``the number keys switch tabs`` () =
    let r = run 80 14 [ press KeyCode.Tab; key "2" ]
    verify "ui/services.txt" (frameText (last r))

// --- the help overlay ----------------------------------------------------------------------------------------

let private helpOpen = [ press KeyCode.Tab; key "?" ]

[<Fact>]
let ``? opens the help over the screen, which stays visible around it`` () =
    let r = run 80 24 helpOpen
    Assert.True r.Model.Help
    verify "ui/help.txt" (frameText (last r))

[<Fact>]
let ``the help overlay hides the cursor and follows the glyph set and theme`` () =
    let r = run 80 24 helpOpen
    Assert.Equal(None, (last r).Cursor)
    let colour = { Ask.defaultLook ColourLevel.TrueColour with Glyphs = GlyphSet.Ascii }
    let c = Scripted.run { ScreenSize = size 50 18; Mode = Mode.AlternateScreen } (program colour start) (List.map Cue.Send helpOpen)
    verify "ui/help-styled-ascii.txt" ((frameText (last c)).Replace("\u001b", "\\e"))

[<Fact>]
let ``Esc and ? close the help, and nothing else does`` () =
    Assert.False (run 80 24 (helpOpen @ [ press KeyCode.Escape ])).Model.Help
    Assert.False (run 80 24 (helpOpen @ [ key "?" ])).Model.Help
    for other in [ key "q"; key "2"; key "/"; press KeyCode.Tab; press KeyCode.Enter; key "x"; click 5 5; wheelDown 40 10 ] do
        let r = run 80 24 (helpOpen @ [ other ])
        Assert.True r.Model.Help
        Assert.False r.Quit

[<Fact>]
let ``keys are swallowed while the help is open: no quit, no tab switch, no typing, no focus move`` () =
    let before = run 80 24 [ press KeyCode.Tab ]
    let r = run 80 24 (helpOpen @ [ key "q"; key "2"; key "x"; press KeyCode.Tab; press KeyCode.Down ] @ [ press KeyCode.Escape ])
    Assert.False r.Quit
    Assert.Equal(before.Model.Focus, r.Model.Focus)
    Assert.Equal(before.Model.Tabs, r.Model.Tabs)
    Assert.Equal("", TextInput.text r.Model.Filter)
    // and the keys work again once it is closed
    Assert.True (run 80 24 (helpOpen @ [ press KeyCode.Escape; key "q" ])).Quit

[<Fact>]
let ``? is a letter in the filter, and the help opens from the other focuses`` () =
    let typedIt = run 80 24 [ key "?" ]
    Assert.False typedIt.Model.Help
    Assert.Equal("?", TextInput.text typedIt.Model.Filter)
    Assert.True (run 80 24 [ press KeyCode.Tab; press KeyCode.Tab; key "?" ]).Model.Help

[<Fact>]
let ``the help stays open and fits across a resize`` () =
    let r = run 80 24 (helpOpen @ [ Input.Event(Event.Resize(size 40 10)) ])
    Assert.True r.Model.Help
    verify "ui/help-narrow.txt" (frameText (last r))

[<Fact>]
let ``the help overlay fits every terminal size`` () =
    for w in [ 1; 4; 12; 20; 33; 80 ] do
        for h in [ 1; 3; 8; 14 ] do
            let r = run w h helpOpen
            Assert.Equal(h, (last r).Lines.Length)
            Assert.All((last r).Lines, fun l -> Assert.True(Flap.Console.Width.display l <= w))

[<Fact>]
let ``a level chosen in the list filters the table`` () =
    // Tab, Tab: the levels; Down x4: error
    let r = run 80 14 [ press KeyCode.Tab; press KeyCode.Tab; press KeyCode.Down; press KeyCode.Down; press KeyCode.Down; press KeyCode.Down ]
    verify "ui/level-error.txt" (frameText (last r))

[<Fact>]
let ``Enter on a service shows its logs`` () =
    let r = run 80 14 [ press KeyCode.Tab; key "2"; press KeyCode.Tab; press KeyCode.Enter ]
    Assert.Equal<string>("api", TextInput.text r.Model.Filter)
    verify "ui/service-logs.txt" (frameText (last r))

[<Fact>]
let ``Enter on a log row says which one`` () =
    let r = run 80 14 [ press KeyCode.Tab; press KeyCode.Tab; press KeyCode.Tab; press KeyCode.Down; press KeyCode.Enter ]
    Assert.StartsWith("selected #2 ", r.Model.Note)

[<Fact>]
let ``a click on a tab switches to it`` () =
    let r = run 80 14 [ clickOn "Services" (last (run 80 14 [])) ]
    verify "ui/click-services.txt" (frameText (last r))

[<Fact>]
let ``a click on a level, a click on a row and the wheel`` () =
    let first = last (run 80 14 [])
    let r = run 80 14 [ clickOn "info" first; wheelDown 30 6; click 30 8 ]
    verify "ui/mouse-logs.txt" (frameText (last r))

[<Fact>]
let ``a click in the filter focuses it`` () =
    let r = run 80 14 [ press KeyCode.Tab; press KeyCode.Tab; clickOn "type to filter" (last (run 80 14 [])) ]
    Assert.Equal(Filter, r.Model.Focus)

[<Fact>]
let ``a resize keeps the layout inside the screen`` () =
    let r = run 80 14 [ Input.Event(Event.Resize(size 40 8)) ]
    let f = last r
    Assert.Equal(8, f.Lines.Length)
    Assert.All(f.Lines, fun l -> Assert.True(Flap.Console.Width.display l <= 40))
    verify "ui/resized.txt" (frameText f)

[<Fact>]
let ``the program starts from the command line's filter and level`` () =
    let r = Scripted.run { ScreenSize = size 80 14; Mode = Mode.AlternateScreen } (program plain { Filter = "auth"; Level = Some Warn }) []
    Assert.Equal("auth", TextInput.text r.Model.Filter)
    verify "ui/started-from-args.txt" (frameText (List.head r.Frames))

[<Fact>]
let ``every frame at every width and height fits the screen`` () =
    for w in [ 12; 20; 33; 80 ] do
        for h in [ 5; 8; 14 ] do
            let r = run w h [ press KeyCode.Tab; key "2"; key "1" ]
            for f in r.Frames do
                Assert.Equal(h, f.Lines.Length)
                Assert.All(f.Lines, fun l -> Assert.True(Flap.Console.Width.display l <= w))

let private shiftTab : Input<unit> = Input.Event(Event.Key(KeyPress.withShift (KeyPress.plain KeyCode.Tab)))

[<Fact>]
let ``Shift+Tab goes back round the ring`` () =
    let r = run 80 14 [ shiftTab ]
    Assert.Equal(Table, r.Model.Focus)
    let r = run 80 14 [ shiftTab; shiftTab; shiftTab; shiftTab ]
    Assert.Equal(Filter, r.Model.Focus)

[<Fact>]
let ``Shift+Tab on a screen without levels skips them`` () =
    let r = run 80 14 [ press KeyCode.Tab; key "2"; press KeyCode.Tab; shiftTab; shiftTab ]
    Assert.Equal(Filter, r.Model.Focus)

[<Fact>]
let ``the shortcut keys are letters while the filter has the focus and shortcuts after Shift+Tab leaves it`` () =
    let r = run 80 14 (typed "q/12?")
    Assert.False r.Quit
    Assert.Equal("q/12?", TextInput.text r.Model.Filter)
    Assert.Equal(LogsTab, List.item (Tabs.active screens.Length r.Model.Tabs) screens)
    let r = run 80 14 [ shiftTab; key "q" ]
    Assert.True r.Quit

[<Fact>]
let ``a tab switch that hides the focused list moves the focus to the tabs`` () =
    let r = run 80 14 [ press KeyCode.Tab; press KeyCode.Tab; key "2" ]
    Assert.Equal(Bar, r.Model.Focus)

// A data row of the log table in a frame line: its "#" cell (the number before the time), with its column.
let private rowId (line: string) : (int * int) option =
    let m = System.Text.RegularExpressions.Regex.Match(line, @"(\d+)\s+\d\d:\d\d:\d\d")
    if m.Success then Some(int m.Groups.[1].Value, m.Groups.[1].Index) else None

[<Fact>]
let ``the compact table shows more data rows: 6 at 14 rows where the boxed one showed 4`` () =
    let r = run 80 14 []
    let shown = (last r).Lines |> List.filter (fun l -> (rowId l).IsSome)
    Assert.Equal(6, shown.Length)
    Assert.Equal(6, r.Model.Logs.Page)

[<Fact>]
let ``view and mouse agree on the table's box at every height: a click lands on the row drawn there`` () =
    for h in 8..30 do
        // Tab x3: the table; End: the cursor on the last row, so the window is the last page
        let r = run 80 h ([ press KeyCode.Tab; press KeyCode.Tab; press KeyCode.Tab; press KeyCode.End ])
        let frame = last r
        let rows = frame.Lines |> List.mapi (fun i l -> i, rowId l) |> List.choose (fun (i, id) -> id |> Option.map (fun (id, column) -> i, id, column))
        Assert.NotEmpty rows
        // the page the model pages by is the number of rows the view draws
        Assert.Equal(rows.Length, r.Model.Logs.Page)

        for line, id, column in rows do
            let clicked = run 80 h ([ press KeyCode.Tab; press KeyCode.Tab; press KeyCode.Tab; press KeyCode.End; click column line ])
            Assert.True((id - 1 = clicked.Model.Logs.Cursor), $"height {h}: clicked row {line} showing #{id}, cursor is {clicked.Model.Logs.Cursor}")

[<Fact>]
let ``the help overlay never exceeds the terminal width and keeps every key at any width`` () =
    for w in 20 .. 100 do
        let r = run w 40 helpOpen
        Assert.True r.Model.Help
        let f = last r
        Assert.All(f.Lines, fun l -> Assert.True(Width.display l <= w, $"width {w}: [{l}]"))
        if w >= 40 then Assert.Contains("Shift+Tab", String.concat "\n" f.Lines)
