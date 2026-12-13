/// Mouse input to `Picker`, `TableView`, `Tabs` and `TextInput`: a click lands on what is drawn under it (checked
/// against the view, in scrolled windows, on headers and footers, past the last row, with wide characters), the
/// wheel, and what is ignored.
module Flap.Tui.Tests.ComponentMouseTests

open Xunit
open Flap.Console
open Flap.Tui

let private plain = { Ask.defaultLook ColourLevel.NoColour with Glyphs = GlyphSet.Ascii }
let private click (column: int) (row: int) = MouseEvent.press MouseButton.Left column row
let private wheelUp = MouseEvent.wheel MouseAction.WheelUp 0 0
let private wheelDown = MouseEvent.wheel MouseAction.WheelDown 0 0

let private notClicks: (string * MouseEvent) list =
    [ "release", MouseEvent.release MouseButton.Left 0 1
      "right", MouseEvent.press MouseButton.Right 0 1
      "middle", MouseEvent.press MouseButton.Middle 0 1
      "shift", { click 0 1 with Shift = true }
      "alt", { click 0 1 with Alt = true }
      "ctrl", { click 0 1 with Ctrl = true } ]

// ---- Picker -----------------------------------------------------------------------------------------------------

let private items = [ for i in 1..20 -> "item " + string i ]
let private picker = Picker.options id

let private pickerAt (cursor: int) = { Picker.empty with Cursor = cursor }

[<Fact>]
let ``Picker: a click moves the cursor to the row drawn there, also in a scrolled window`` () =
    for cursor in [ 0; 3; 10; 19 ] do
        for height in [ 1; 2; 3; 5; 8; 30 ] do
            let state = pickerAt cursor
            let lines = (Picker.view picker plain true 20 height items "" state).Lines
            let rowLines = lines |> List.indexed |> List.filter (fun (_, l) -> l.Contains "item ")

            for r, line in rowLines do
                let u = Picker.updateMouse picker plain 20 height items "" (click 3 r) state
                Assert.Equal(KeyOutcome.Moved, u.Outcome)
                // the pointer is now on the row that was clicked
                let after = (Picker.view picker plain true 20 height items "" u.State).Lines
                Assert.True(after.[r].StartsWith ">", $"cursor {cursor} height {height} row {r}: {after.[r]} (was {line})")

[<Fact>]
let ``Picker: a press past the last row, on the footer or outside is ignored`` () =
    let few = [ "a"; "b"; "c" ]
    let u = Picker.updateMouse picker plain 20 6 few "" (click 0 4) Picker.empty
    Assert.Equal(KeyOutcome.Ignored, u.Outcome)
    Assert.Equal(0, u.State.Cursor)
    // 20 items in 5 rows: 4 rows and the footer on row 4
    Assert.Equal(KeyOutcome.Ignored, (Picker.updateMouse picker plain 20 5 items "" (click 0 4) Picker.empty).Outcome)
    Assert.Equal(KeyOutcome.Moved, (Picker.updateMouse picker plain 20 5 items "" (click 0 3) Picker.empty).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (Picker.updateMouse picker plain 20 5 items "" (click 0 -1) Picker.empty).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (Picker.updateMouse picker plain 20 5 items "" (click -1 0) Picker.empty).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (Picker.updateMouse picker plain 20 0 items "" (click 0 0) Picker.empty).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (Picker.updateMouse picker plain 20 5 [] "" (click 0 0) Picker.empty).Outcome)

[<Fact>]
let ``Picker: a click maps into the filtered rows`` () =
    let u = Picker.updateMouse picker plain 20 5 items "item 1" (click 0 2) Picker.empty
    // the rows are item 1, 10, 11, ...: the third is item 11, which is index 10 in the full list
    Assert.Equal(2, u.State.Cursor)
    Assert.Equal(Some(10, "item 11"), Picker.current picker items "item 1" u.State)

[<Fact>]
let ``Picker: the wheel moves the cursor by the step and stops at the ends`` () =
    let down = Picker.updateMouse picker plain 20 5 items "" wheelDown (pickerAt 0)
    Assert.Equal(3, down.State.Cursor)
    Assert.Equal(KeyOutcome.Moved, down.Outcome)
    Assert.Equal(19, (Picker.updateMouse picker plain 20 5 items "" wheelDown (pickerAt 18)).State.Cursor)
    Assert.Equal(7, (Picker.updateMouse picker plain 20 5 items "" wheelUp (pickerAt 10)).State.Cursor)
    let top = Picker.updateMouse picker plain 20 5 items "" wheelUp (pickerAt 1)
    Assert.Equal(0, top.State.Cursor)
    Assert.Equal(KeyOutcome.Moved, top.Outcome)
    Assert.Equal(1, (Picker.updateMouse { picker with WheelStep = 1 } plain 20 5 items "" wheelDown Picker.empty).State.Cursor)
    // no rows: nothing to move, still the list's wheel
    Assert.Equal(0, (Picker.updateMouse picker plain 20 5 [] "" wheelDown Picker.empty).State.Cursor)

[<Fact>]
let ``Picker: other buttons, releases and modified events are ignored and change nothing`` () =
    for name, m in notClicks do
        let u = Picker.updateMouse picker plain 20 5 items "" m (pickerAt 2)
        Assert.True((u.Outcome = KeyOutcome.Ignored && u.State = pickerAt 2), name)

    let u = Picker.updateMouse picker plain 20 5 items "" { wheelDown with Shift = true } (pickerAt 2)
    Assert.Equal(KeyOutcome.Ignored, u.Outcome)

[<Fact>]
let ``Picker: a click off the checkbox does not change the choice in Multi`` () =
    let multi = { picker with Multi = true }

    // the pointer column and the label
    for column in [ 0; 1; 6; 12 ] do
        let u = Picker.updateMouse multi plain 20 5 items "" (click column 2) { Picker.empty with Chosen = set [ 7 ] }
        Assert.Equal(KeyOutcome.Moved, u.Outcome)
        Assert.Equal(2, u.State.Cursor)
        Assert.True((set [ 7 ] = u.State.Chosen))

[<Fact>]
let ``Picker: a click on a checkbox in Multi toggles that row and moves the cursor to it`` () =
    let multi = { picker with Multi = true }

    for look in [ plain; Ask.defaultLook ColourLevel.NoColour ] do
        let lines = (Picker.view multi look true 20 5 items "" Picker.empty).Lines
        let row = lines |> List.findIndex (fun l -> l.EndsWith "item 3")
        // the box is drawn after the pointer column, as wide as the glyph set makes it
        let boxAt = (Width.display (Symbols.glyph look.Glyphs Symbol.Pointer + " "))
        let boxEnd = boxAt + Width.display (Symbols.glyph look.Glyphs Symbol.Unchecked + " ")

        for column in boxAt .. boxEnd - 1 do
            let u = Picker.updateMouse multi look 20 5 items "" (click column row) Picker.empty
            Assert.Equal(KeyOutcome.Edited, u.Outcome)
            Assert.Equal(row, u.State.Cursor)
            Assert.Equal<string list>([ "item 3" ], Picker.chosen items u.State)
            // and again unchecks it
            let again = Picker.updateMouse multi look 20 5 items "" (click column row) u.State
            Assert.Empty(Picker.chosen items again.State)

        // past the box is the label: no toggle
        Assert.Equal(KeyOutcome.Moved, (Picker.updateMouse multi look 20 5 items "" (click boxEnd row) Picker.empty).Outcome)

    // in single choice the same columns only move
    Assert.Equal(KeyOutcome.Moved, (Picker.updateMouse picker plain 20 5 items "" (click 2 2) Picker.empty).Outcome)
    // a filtered list toggles the row's item, not the position
    let u = Picker.updateMouse multi plain 20 5 items "item 1" (click 2 1) Picker.empty
    Assert.Equal<string list>([ "item 10" ], Picker.chosen items u.State)

// ---- TableView --------------------------------------------------------------------------------------------------

type private Row = { Id: int; Name: string }

let private rows = [ for i in 1..30 -> { Id = i; Name = "item-" + string i } ]
let private definition = Table.empty |> Table.column "Id" |> Table.column "Name"
let private cells (r: Row) = [ string r.Id; r.Name ]
let private table = TableView.options definition cells

[<Fact>]
let ``TableView: a click lands on the data row drawn there and never on the header, borders or footer`` () =
    for cursor in [ 0; 4; 15; 29 ] do
        for height in [ 1; 2; 3; 4; 5; 6; 10; 40 ] do
            let state = { TableView.empty with Cursor = cursor }
            let lines = (TableView.view table plain true 30 height rows "" state).Lines

            for r in 0 .. height + 1 do
                let u = TableView.updateMouse table plain 30 height rows "" (click 4 r) state
                let isRow = r < lines.Length && lines.[r].Contains "item-"
                let drawn = if r < lines.Length then lines.[r] else "(none)"

                Assert.True((u.Outcome = KeyOutcome.Moved) = isRow, $"cursor {cursor} height {height} row {r}: {drawn}")

                if isRow then
                    let after = (TableView.view table plain true 30 height rows "" u.State).Lines
                    Assert.True(after.[r].StartsWith ">", $"cursor {cursor} height {height} row {r}: {after.[r]}")

[<Fact>]
let ``TableView: the wheel, and what is ignored, are the list's`` () =
    Assert.Equal(3, (TableView.updateMouse table plain 30 8 rows "" wheelDown TableView.empty).State.Cursor)
    Assert.Equal(0, (TableView.updateMouse table plain 30 8 rows "" wheelUp { TableView.empty with Cursor = 2 }).State.Cursor)
    Assert.Equal(5, (TableView.updateMouse { table with WheelStep = 5 } plain 30 8 rows "" wheelDown TableView.empty).State.Cursor)

    for name, m in notClicks do
        let u = TableView.updateMouse table plain 30 8 rows "" m TableView.empty
        Assert.True((u.Outcome = KeyOutcome.Ignored && u.State = TableView.empty), name)

[<Fact>]
let ``TableView: a click maps into the filtered rows`` () =
    let lines = (TableView.view table plain true 30 8 rows "item-2" TableView.empty).Lines
    let r = lines |> List.findIndex (fun l -> l.Contains "item-20")
    let u = TableView.updateMouse table plain 30 8 rows "item-2" (click 4 r) TableView.empty
    Assert.Equal(Some(19, { Id = 20; Name = "item-20" }), TableView.current table rows "item-2" u.State)

// ---- Tabs -------------------------------------------------------------------------------------------------------

let private tabs = [ "Inbox"; "Sent"; "Drafts"; "Archive"; "Spam" ]
let private tabOptions = Tabs.options id
let private tabAt (i: int) = Tabs.select i Tabs.empty

[<Fact>]
let ``Tabs: a click on a tab selects it, wherever the tab is drawn`` () =
    for width in [ 80; 40; 24; 16 ] do
        for active in 0 .. 4 do
            let state = tabAt active
            let line = (Tabs.view tabOptions plain true width tabs state).Lines.Head

            for label in tabs do
                let column = line.IndexOf label

                if column >= 0 then
                    let u = Tabs.updateMouse tabOptions plain tabs width (click column 0) state
                    let expected = List.findIndex ((=) label) tabs
                    Assert.True(u.State.Active = expected, $"width {width} active {active} label {label}: {line}")
                    Assert.Equal((if expected = active then KeyOutcome.Moved else KeyOutcome.Edited), u.Outcome)

[<Fact>]
let ``Tabs: a click on a mark goes to the next or previous tab`` () =
    let width = 17
    let state = tabAt 1
    let line = (Tabs.view tabOptions plain false width tabs state).Lines.Head
    Assert.StartsWith("<", line)
    Assert.EndsWith(">", line.TrimEnd())
    Assert.Equal(0, (Tabs.updateMouse tabOptions plain tabs width (click 0 0) state).State.Active)
    Assert.Equal(2, (Tabs.updateMouse tabOptions plain tabs width (click (line.TrimEnd().Length - 1) 0) state).State.Active)

[<Fact>]
let ``Tabs: the rule, empty space and outside the bar are ignored`` () =
    let ruled = { tabOptions with Rule = true }
    let state = tabAt 1
    // "[Inbox]" is not drawn here: Sent is active, so ` Inbox  [Sent] ...`; the bar is 5 tabs of padded width
    let wide = 80
    let line = (Tabs.view ruled plain true wide tabs state).Lines.Head
    Assert.Equal(KeyOutcome.Ignored, (Tabs.updateMouse ruled plain tabs wide (click 2 1) state).Outcome) // the rule
    Assert.Equal(KeyOutcome.Ignored, (Tabs.updateMouse ruled plain tabs wide (click (line.TrimEnd().Length + 2) 0) state).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (Tabs.updateMouse ruled plain tabs wide (click wide 0) state).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (Tabs.updateMouse ruled plain tabs wide (click -1 0) state).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (Tabs.updateMouse ruled plain [] wide (click 1 0) Tabs.empty).Outcome)

[<Fact>]
let ``Tabs: the wheel is Left and Right, with Wrap`` () =
    Assert.Equal(3, (Tabs.updateMouse tabOptions plain tabs 80 wheelDown (tabAt 2)).State.Active)
    Assert.Equal(1, (Tabs.updateMouse tabOptions plain tabs 80 wheelUp (tabAt 2)).State.Active)
    let top = Tabs.updateMouse tabOptions plain tabs 80 wheelUp (tabAt 0)
    Assert.Equal((0, KeyOutcome.Moved), (top.State.Active, top.Outcome))
    let wrap = { tabOptions with Wrap = true }
    Assert.Equal(4, (Tabs.updateMouse wrap plain tabs 80 wheelUp (tabAt 0)).State.Active)

[<Fact>]
let ``Tabs: other buttons, releases and modified events are ignored`` () =
    for name, m in notClicks do
        let u = Tabs.updateMouse tabOptions plain tabs 80 { m with Row = 0; Column = 1 } (tabAt 2)
        Assert.True((u.Outcome = KeyOutcome.Ignored && u.State.Active = 2), name)

[<Fact>]
let ``Tabs: when the active tab alone fills the bar a press on it changes nothing`` () =
    let u = Tabs.updateMouse tabOptions plain tabs 4 (click 1 0) (tabAt 2)
    Assert.Equal((2, KeyOutcome.Moved), (u.State.Active, u.Outcome))

// ---- TextInput --------------------------------------------------------------------------------------------------

let private input = { TextInput.options with Prompt = "> " }

let private cursorColumn (o: TextInputOptions) (width: int) (s: TextInput) =
    (TextInput.view o plain true width s).Cursor |> Option.map (fun c -> c.Column)

[<Fact>]
let ``TextInput: a click puts the cursor where it is drawn, for every column of the text`` () =
    let state = TextInput.init "hello world"

    for column in 2..12 do
        let u = TextInput.updateMouse input plain 30 (click column 0) state
        Assert.Equal(KeyOutcome.Moved, u.Outcome)
        Assert.Equal(Some column, cursorColumn input 30 u.State)
        Assert.Equal("hello world", TextInput.text u.State)

[<Fact>]
let ``TextInput: the prompt gives the start, and past the end gives the end`` () =
    let state = TextInput.init "hello"
    Assert.Equal(0, TextInput.cursor (TextInput.updateMouse input plain 30 (click 0 0) state).State)
    Assert.Equal(0, TextInput.cursor (TextInput.updateMouse input plain 30 (click 1 0) state).State)
    Assert.Equal(5, TextInput.cursor (TextInput.updateMouse input plain 30 (click 20 0) state).State)
    // nothing typed: the cursor stays at 0
    Assert.Equal(0, TextInput.cursor (TextInput.updateMouse input plain 30 (click 9 0) TextInput.empty).State)

[<Fact>]
let ``TextInput: either cell of a wide character is that character`` () =
    let state = TextInput.init "日本語a"
    // prompt is 2 columns; the characters are 2 wide each, then `a`
    let expected = [ 2, 0; 3, 0; 4, 1; 5, 1; 6, 2; 7, 2; 8, 3; 9, 4 ]

    for column, index in expected do
        let u = TextInput.updateMouse input plain 30 (click column 0) state
        Assert.True(TextInput.cursor u.State = index, $"column {column}")

[<Fact>]
let ``TextInput: in a window scrolled along long text the click is on what is in view`` () =
    let text = String.replicate 4 "0123456789"
    let state = { TextInput.init text with Start = 0 }
    let width = 12 // prompt 2, 10 columns of text
    let scrolled = TextInput.reveal input plain width state
    Assert.True(scrolled.Start > 0)

    for column in 2..10 do
        let u = TextInput.updateMouse input plain width (click column 0) scrolled
        let index = TextInput.cursor u.State
        // the character at that column of the window is the one clicked
        Assert.Equal(text.[index], text.[scrolled.Start + column - 2])
        Assert.Equal(scrolled.Start + column - 2, index)

[<Fact>]
let ``TextInput: a masked input counts the masks, a silent one ignores the click`` () =
    let masked = { input with Echo = EchoMode.Masked '•' }
    let state = TextInput.init "secret"
    Assert.Equal(3, TextInput.cursor (TextInput.updateMouse masked plain 30 (click 5 0) state).State)
    let silent = { input with Echo = EchoMode.Silent }
    Assert.Equal(KeyOutcome.Ignored, (TextInput.updateMouse silent plain 30 (click 5 0) state).Outcome)

[<Fact>]
let ``TextInput: only a plain left press on its row acts`` () =
    let state = TextInput.init "hello"

    for name, m in notClicks do
        let u = TextInput.updateMouse input plain 30 { m with Row = 0; Column = 4 } state
        Assert.True((u.Outcome = KeyOutcome.Ignored && u.State = state), name)

    for m in [ wheelUp; wheelDown; click 4 1; click 4 -1; click -1 0; click 30 0 ] do
        Assert.Equal(KeyOutcome.Ignored, (TextInput.updateMouse input plain 30 m state).Outcome)

[<Fact>]
let ``Picker and TableView: a click keeps the window, and a key or the wheel gives it back to the cursor`` () =
    let state = pickerAt 10
    let clicked = (Picker.updateMouse picker plain 20 6 items "" (click 0 3) state).State
    Assert.True(clicked.Top.IsSome)
    // a second click in the same window does not move it either
    let again = Picker.updateMouse picker plain 20 6 items "" (click 0 0) clicked
    Assert.Equal(clicked.Top, again.State.Top)
    // a key is the old behaviour: the window follows the cursor
    let keyed = (Picker.update picker items "" (KeyPress.plain KeyCode.Down) clicked).State
    Assert.Equal(None, keyed.Top)
    Assert.Equal(None, (Picker.updateMouse picker plain 20 6 items "" wheelDown clicked).State.Top)
    Assert.Equal(None, (Picker.reset clicked).Top)
    let t = (TableView.updateMouse table plain 30 8 rows "" (click 4 3) { TableView.empty with Cursor = 15 }).State
    Assert.True(t.Top.IsSome)
    Assert.Equal(None, (TableView.update table rows "" (KeyPress.plain KeyCode.Down) t).State.Top)
