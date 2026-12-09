/// `Tabs`: key sequences against the state, the view as snapshots and as rules (the active tab is always visible
/// and nothing is wider than the width), and a program with a tab bar above a `Picker` and a `TableView` in a
/// `Region` column run with `Scripted.run`.
module Flap.Tui.Tests.TabsTests

open Xunit
open Flap.Console
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

let private tabs = [ "Inbox"; "Sent"; "Drafts"; "Archive"; "Spam" ]
let private options = Tabs.options id
let private key (code: KeyCode) = KeyPress.plain code
let private digit (n: int) = KeyPress.ofChar (string n)

let private feed (o: TabsOptions<string>) (items: string list) (state: Tabs) (presses: KeyPress list) =
    presses
    |> List.fold
        (fun (s, outcomes) p ->
            let u = Tabs.update o items p s
            u.State, outcomes @ [ u.Outcome ])
        (state, [])

// ---- keys -------------------------------------------------------------------------------------------------------

[<Fact>]
let ``Left and Right move one tab and clamp at the ends; a change is Edited, a no-op Moved`` () =
    let s, outcomes = feed options tabs Tabs.empty [ key KeyCode.Left; key KeyCode.Right; key KeyCode.Right ]
    Assert.Equal(2, s.Active)
    Assert.Equal<KeyOutcome list>([ KeyOutcome.Moved; KeyOutcome.Edited; KeyOutcome.Edited ], outcomes)
    let s, outcomes = feed options tabs (Tabs.select 4 Tabs.empty) [ key KeyCode.Right ]
    Assert.Equal(4, s.Active)
    Assert.Equal<KeyOutcome list>([ KeyOutcome.Moved ], outcomes)

[<Fact>]
let ``wrap goes round the ends`` () =
    let w = { options with Wrap = true }
    Assert.Equal(4, (fst (feed w tabs Tabs.empty [ key KeyCode.Left ])).Active)
    Assert.Equal(0, (fst (feed w tabs (Tabs.select 4 Tabs.empty) [ key KeyCode.Right ])).Active)

[<Fact>]
let ``Home and End jump to the ends and never wrap`` () =
    let w = { options with Wrap = true }

    for o in [ options; w ] do
        Assert.Equal(4, (fst (feed o tabs Tabs.empty [ key KeyCode.End; key KeyCode.End ])).Active)
        Assert.Equal(0, (fst (feed o tabs (Tabs.select 3 Tabs.empty) [ key KeyCode.Home ])).Active)

[<Fact>]
let ``number keys jump; one past the last tab is Ignored and the state is unchanged`` () =
    let s, outcomes = feed options tabs Tabs.empty [ digit 3; digit 3; digit 9; digit 1 ]
    Assert.Equal<KeyOutcome list>([ KeyOutcome.Edited; KeyOutcome.Moved; KeyOutcome.Ignored; KeyOutcome.Edited ], outcomes)
    Assert.Equal(0, s.Active)
    Assert.Equal(KeyOutcome.Ignored, (Tabs.update options tabs (digit 0) Tabs.empty).Outcome)
    // off: left to the parent
    let off = { options with NumberKeys = false }
    Assert.Equal(KeyOutcome.Ignored, (Tabs.update off tabs (digit 2) Tabs.empty).Outcome)

[<Fact>]
let ``Tab and Shift+Tab are the parent's unless TabKeys is on, then they follow Wrap`` () =
    let tab = key KeyCode.Tab
    let shiftTab = KeyPress.withShift tab
    Assert.Equal(KeyOutcome.Ignored, (Tabs.update options tabs tab Tabs.empty).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (Tabs.update options tabs shiftTab Tabs.empty).Outcome)
    let t = { options with TabKeys = true }
    Assert.Equal(1, (fst (feed t tabs Tabs.empty [ tab ])).Active)
    Assert.Equal(0, (fst (feed t tabs (Tabs.select 1 Tabs.empty) [ shiftTab ])).Active)
    Assert.Equal(0, (fst (feed t tabs Tabs.empty [ shiftTab ])).Active) // clamped
    Assert.Equal(4, (fst (feed { t with Wrap = true } tabs Tabs.empty [ shiftTab ])).Active)

[<Fact>]
let ``other keys are left to the parent`` () =
    let ctrl c = KeyPress.withCtrl (KeyPress.ofChar c)

    for p in
        [ key KeyCode.Enter
          key KeyCode.Escape
          key KeyCode.Up
          key KeyCode.Down
          key KeyCode.PageDown
          KeyPress.ofChar "x"
          ctrl "c"
          KeyPress.withCtrl (key KeyCode.Left)
          KeyPress.withAlt (key KeyCode.Right) ] do
        let u = Tabs.update options tabs p (Tabs.select 2 Tabs.empty)
        Assert.Equal(KeyOutcome.Ignored, u.Outcome)
        Assert.Equal(2, u.State.Active)

[<Fact>]
let ``a single tab, no tabs, and an index out of range after the labels change`` () =
    let one = [ "Only" ]
    let s, outcomes = feed options one Tabs.empty [ key KeyCode.Left; key KeyCode.Right; key KeyCode.End; digit 1 ]
    Assert.Equal(0, s.Active)
    Assert.True(outcomes |> List.forall ((=) KeyOutcome.Moved))
    Assert.Equal(KeyOutcome.Ignored, (Tabs.update options one (digit 2) Tabs.empty).Outcome)

    let none: string list = []

    for p in [ key KeyCode.Left; key KeyCode.Right; key KeyCode.Home; key KeyCode.End ] do
        let u = Tabs.update { options with Wrap = true } none p Tabs.empty
        Assert.Equal(KeyOutcome.Moved, u.Outcome)
        Assert.Equal(0, u.State.Active)

    Assert.Equal(KeyOutcome.Ignored, (Tabs.update options none (digit 1) Tabs.empty).Outcome)
    Assert.Equal(0, Tabs.active 0 (Tabs.select 3 Tabs.empty))

    // the tabs shrank from 5 to 2 while the fourth was active: it is the last one, and Left goes to the first
    let stale = Tabs.select 3 Tabs.empty
    let two = [ "Inbox"; "Sent" ]
    Assert.Equal(1, Tabs.active 2 stale)
    let u = Tabs.update options two (key KeyCode.Right) stale
    Assert.Equal((1, KeyOutcome.Moved), (u.State.Active, u.Outcome))
    Assert.Equal(0, (Tabs.update options two (key KeyCode.Left) stale).State.Active)

// ---- view -------------------------------------------------------------------------------------------------------

let private plain = Ask.defaultLook ColourLevel.NoColour
let private ascii = { plain with Glyphs = GlyphSet.Ascii }
let private colour = Ask.defaultLook ColourLevel.Colour16

let private section (title: string) (frame: Frame) : string =
    title + "\n" + (frameText frame).Replace("\u001b", "\\e") + "\n"

let private at (i: int) = Tabs.select i Tabs.empty
let private v o look focused w items s = Tabs.view o look focused w items s
let private longTabs = [ for i in 1..12 -> "Tab " + string i ]

[<Fact>]
let ``view snapshots`` () =
    let badge = { options with Badge = fun t -> if t = "Inbox" then Some "12" elif t = "Spam" then Some "3" else None }
    let rule = { options with Rule = true }
    let wide = [ "日本語"; "ファイル"; "😀 emoji"; "plain" ]

    let text =
        [ section "fits, first active" (v options plain true 60 tabs (at 0))
          section "fits, last active" (v options plain true 60 tabs (at 4))
          section "unfocused, no colour: still bracketed" (v options plain false 60 tabs (at 1))
          section "focused, colour" (v options colour true 60 tabs (at 1))
          section "unfocused, colour" (v options colour false 60 tabs (at 1))
          section "ascii, with rule" (v { rule with Badge = badge.Badge } ascii true 60 tabs (at 0))
          section "unicode, with rule" (v rule plain true 40 tabs (at 2))
          section "badges" (v badge plain true 60 tabs (at 0))
          section "does not fit, active at the start" (v options plain true 30 longTabs (at 0))
          section "does not fit, active in the middle" (v options plain true 30 longTabs (at 6))
          section "does not fit, active at the end" (v options plain true 30 longTabs (at 11))
          section "does not fit, ascii" (v options ascii true 30 longTabs (at 6))
          section "does not fit, colour" (v options colour true 30 longTabs (at 6))
          section "wide characters fit" (v options plain true 60 wide (at 1))
          section "wide characters, width 22 (whole tabs only)" (v options plain true 22 wide (at 1))
          section "wide characters, width 9 (the active tab is cut, never split)" (v options plain true 9 wide (at 1))
          section "long label, width 12" (v options plain true 12 [ "short"; "a very long label indeed"; "x" ] (at 1))
          section "long label with a badge keeps the badge" (v { options with Badge = fun _ -> Some "42" } plain true 14 [ "a very long label indeed" ] (at 0))
          section "width 5" (v options plain true 5 tabs (at 1))
          section "width 4" (v options plain true 4 tabs (at 1))
          section "width 3" (v options plain true 3 tabs (at 1))
          section "width 2" (v options plain true 2 tabs (at 1))
          section "width 1" (v options plain true 1 tabs (at 1))
          section "width 1, ascii" (v options ascii true 1 [ "Inbox" ] (at 0))
          section "width 0" (v options plain true 0 tabs (at 1))
          section "no tabs" (v options plain true 20 [] Tabs.empty)
          section "no tabs, with rule" (v rule plain true 20 [] Tabs.empty)
          section "one tab" (v options plain true 20 [ "Only" ] Tabs.empty)
          section "active past the end is the last tab" (v options plain true 60 tabs (at 99)) ]
        |> String.concat "\n"

    verify "tui/tabs-view.txt" text

[<Fact>]
let ``at every width and active tab the bar fits and shows the active tab`` () =
    let wide = [ "日本語"; "ファイル"; "😀 emoji"; "plain"; "a rather long label"; "z" ]

    for items in [ tabs; longTabs; wide ] do
        for look in [ plain; ascii ] do
            for width in 1..70 do
                for active in 0 .. List.length items - 1 do
                    let f = v options look true width items (at active)
                    let line = f.Lines.Head
                    Assert.True(Width.display line <= width, $"width {width}, active {active}: '{line}'")

                    // with room for brackets (3 columns plus the label's first column) the active tab is the bracketed one
                    if width >= 4 then
                        Assert.True(line.Contains "[", $"width {width}, active {active}: '{line}'")

                    // the active label shows whole when its tab fits at all (marks aside)
                    let label = items.[active]
                    if Width.display label + 2 <= width then
                        Assert.True(line.Contains("[" + label + "]"), $"width {width}, active {active}: '{line}'")

[<Fact>]
let ``the rule is as wide as the bar and height says how many lines`` () =
    let rule = { options with Rule = true }
    Assert.Equal(1, Tabs.height options)
    Assert.Equal(2, Tabs.height rule)
    Assert.Equal(1, (v options plain true 20 tabs Tabs.empty).Lines.Length)
    let f = v rule plain true 20 tabs Tabs.empty
    Assert.Equal(2, f.Lines.Length)
    Assert.Equal(20, Width.display f.Lines.[1])
    Assert.Equal(None, f.Cursor)
    Assert.Equal<string list>([], (v rule plain true 0 tabs Tabs.empty).Lines)

[<Fact>]
let ``activating a tab does not move its neighbours`` () =
    // the bracketed tab is as wide as a padded one: the other tabs stay where they are
    let a = (v options plain true 60 tabs (at 1)).Lines.Head
    let b = (v options plain true 60 tabs (at 2)).Lines.Head
    Assert.Equal(Width.display a, Width.display b)
    Assert.Equal(a.IndexOf "Drafts", b.IndexOf "Drafts")

// ---- a tab bar above a Picker and a TableView in a Region column ---------------------------------------------------

type private Row = { Id: int; Name: string }

let private items = [ for i in 1..12 -> "item " + string i ]
let private rows = [ for i in 1..12 -> { Id = i; Name = "row " + string i } ]
let private pickerOptions = Picker.options id

let private tableOptions =
    TableView.options (Table.empty |> Table.column "Id" |> Table.column "Name") (fun r -> [ string r.Id; r.Name ])

type private Tab =
    | Items
    | Rows
    | Help

let private tabItems = [ Items; Rows; Help ]

let private tabOptions: TabsOptions<Tab> =
    { Tabs.options (fun t ->
          match t with
          | Items -> "Items"
          | Rows -> "Rows"
          | Help -> "Help") with
        Badge = fun t -> (match t with Rows -> Some(string (List.length rows)) | _ -> None)
        Rule = true }

type private Model =
    { Tabs: Tabs
      List: Picker
      Table: TableState
      Size: Size }

// The bar is Tabs.height lines, the content fills the rest.
let private contentHeight (s: Size) = max 1 (s.Height - Tabs.height tabOptions)

let private sized (s: Size) (m: Model) =
    { m with
        Size = s
        List = Picker.withPage (Picker.pageOf pickerOptions (contentHeight s)) m.List
        Table = TableView.withPage (TableView.pageOf tableOptions (contentHeight s)) m.Table }

let private program: Program<Model, unit> =
    { Init = fun s -> sized s { Tabs = Tabs.empty; List = Picker.empty; Table = TableView.empty; Size = s }, Cmd.none
      Update =
        fun input m ->
            match input with
            | Input.Event(Event.Resize s) -> sized s m, Cmd.none
            | Input.Event(Event.Key k) ->
                let u = Tabs.update tabOptions tabItems k m.Tabs

                match u.Outcome with
                | KeyOutcome.Ignored ->
                    // not the bar's: the active tab's content gets it
                    match List.item (Tabs.active 3 m.Tabs) tabItems with
                    | Items -> { m with List = (Picker.update pickerOptions items "" k m.List).State }, Cmd.none
                    | Rows -> { m with Table = (TableView.update tableOptions rows "" k m.Table).State }, Cmd.none
                    | Help -> if k = KeyPress.ofChar "q" then m, Cmd.Quit else m, Cmd.none
                | _ -> { m with Tabs = u.State }, Cmd.none
            | _ -> m, Cmd.none
      View =
        fun size m ->
            let content (w: int) (h: int) =
                match List.item (Tabs.active 3 m.Tabs) tabItems with
                | Items -> String.concat "\n" (Picker.view pickerOptions plain true w h items "" m.List).Lines
                | Rows -> String.concat "\n" (TableView.view tableOptions plain true w h rows "" m.Table).Lines
                | Help -> "keys: Left Right 1-3\nq quits"

            let region =
                Region.column
                    0
                    [ Region.leaf "tabs" (RegionSize.Fixed(Tabs.height tabOptions)) (fun w ->
                          String.concat "\n" (Tabs.view tabOptions plain true w tabItems m.Tabs).Lines)
                      Region.leafIn "content" RegionSize.Fill content ]

            Frame.ofLines ((Region.renderIn region size.Width size.Height).Split('\n') |> List.ofArray)
      Subscribe = fun _ -> [] }

[<Fact>]
let ``a tab bar above a list and a table in a region: switching tabs by key and number shows other content, and a resize keeps both in view`` () =
    let cues =
        [ send (press KeyCode.Down)
          send (press KeyCode.Down)
          send (press KeyCode.Right) // Rows
          send (press KeyCode.Down)
          send (press KeyCode.PageDown)
          send (press KeyCode.Left) // Items: its cursor is where it was left
          send (Testing.key "3") // Help
          send (Input.Event(Event.Resize(size 24 5)))
          send (Testing.key "2") // Rows, in the smaller screen
          send (press KeyCode.PageDown)
          send (Testing.key "1")
          send (Testing.key "7") // no such tab: Ignored, so the content gets it (and ignores it)
          send (press KeyCode.PageDown)
          send (Testing.key "3")
          send (Testing.key "q") ]

    let r = Scripted.run { ScreenSize = size 24 8; Mode = Mode.AlternateScreen } program cues
    verify "tui/tabs-program-frames.txt" (framesText r.Frames)
    Assert.True r.Quit
    Assert.Equal(2, r.Model.Tabs.Active)
    // Down, Down before the resize, then one page of 2 once the content is 3 lines tall: PageDown is the bar's to ignore
    Assert.Equal(4, r.Model.List.Cursor)
    // the bar is the first line of every frame, with the active tab bracketed
    for f in r.Frames do
        Assert.True(f.Lines.Head.Contains "[")
