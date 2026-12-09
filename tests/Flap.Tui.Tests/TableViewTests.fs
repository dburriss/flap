/// `TableView`: key sequences against the state, the view as snapshots and as rules (stable widths, the selected row,
/// the overhead of borders), and a program with a `TextInput` filter above a table in a `Region` column run with
/// `Scripted.run`.
module Flap.Tui.Tests.TableViewTests

open Xunit
open Flap.Console
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

type private Row = { Id: int; Name: string; Kind: string }

// Row 25 has a much longer name, and some kinds are wide characters, so the widest cells are far from the start.
let private rows =
    [ for i in 1..30 ->
          { Id = i
            Name = (if i = 25 then "a much longer name here" else "name " + string i)
            Kind = (if i % 7 = 0 then "日本語" else "plain") } ]

let private definition =
    Table.empty
    |> Table.column "Id"
    |> Table.alignAs 0 Align.Right
    |> Table.column "Name"
    |> Table.column "Kind"

let private cells (r: Row) = [ string r.Id; r.Name; r.Kind ]
let private options = TableView.options definition cells
let private multi = { options with Multi = true }
let private key (code: KeyCode) = KeyPress.plain code
let private ctrl (c: string) = KeyPress.withCtrl (KeyPress.ofChar c)
let private space = KeyPress.ofChar " "

let private feed (o: TableViewOptions<Row>) (query: string) (state: TableState) (presses: KeyPress list) =
    presses
    |> List.fold
        (fun (s, outcomes) p ->
            let u = TableView.update o rows query p s
            u.State, outcomes @ [ u.Outcome ])
        (state, [])

let private page5 = TableView.withPage 5 TableView.empty

// ---- keys -------------------------------------------------------------------------------------------------------

[<Fact>]
let ``moving and paging are the list's: clamp at the ends, page by the page size`` () =
    let s, outcomes = feed options "" page5 [ key KeyCode.Up; key KeyCode.Down; ctrl "n"; ctrl "n"; ctrl "p" ]
    Assert.Equal(2, s.Cursor)
    Assert.True(outcomes |> List.forall ((=) KeyOutcome.Moved))
    let s, _ = feed options "" page5 [ key KeyCode.PageDown; key KeyCode.PageDown ]
    Assert.Equal(10, s.Cursor)
    Assert.Equal(29, (fst (feed options "" s [ key KeyCode.End; key KeyCode.Down ])).Cursor)
    Assert.Equal(0, (fst (feed options "" s [ key KeyCode.Home ])).Cursor)

[<Fact>]
let ``Left and Right are left to the parent: the table never scrolls sideways`` () =
    let _, outcomes = feed options "" page5 [ key KeyCode.Left; key KeyCode.Right ]
    Assert.Equal<KeyOutcome list>([ KeyOutcome.Ignored; KeyOutcome.Ignored ], outcomes)

[<Fact>]
let ``Enter submits and the parent reads the row; Escape cancels`` () =
    let s, _ = feed options "" page5 [ key KeyCode.Down; key KeyCode.Down ]
    let u = TableView.update options rows "" (key KeyCode.Enter) s
    Assert.Equal(KeyOutcome.Submitted, u.Outcome)
    Assert.Equal(Some 2, TableView.current options rows "" u.State |> Option.map (fun (i, _) -> i))
    Assert.Equal(Some "name 3", TableView.current options rows "" u.State |> Option.map (fun (_, r) -> r.Name))
    Assert.Equal(KeyOutcome.Cancelled, (TableView.update options rows "" (key KeyCode.Escape) s).Outcome)

[<Fact>]
let ``the filter matches any cell and changes the row count; reset puts the cursor on the first row`` () =
    let count query = rows |> Viewport.filter options.Filter <| query |> List.length
    Assert.Equal(30, count "")
    Assert.Equal(4, count "日本語") // 7, 14, 21, 28
    Assert.Equal(1, count "longer name")
    Assert.Equal(0, count "zzz")
    let s, _ = feed options "" page5 [ key KeyCode.End ]
    // 4 rows pass, so a stale cursor of 29 is clamped to the last of them
    Assert.Equal(Some 28, TableView.current options rows "日本語" s |> Option.map fst |> Option.map (fun i -> rows.[i].Id) |> Option.map (fun id -> id))
    Assert.Equal(0, (TableView.reset s).Cursor)

[<Fact>]
let ``a choice survives a change of filter and Ctrl+A and Ctrl+D act on the visible rows`` () =
    let s, outcomes = feed multi "" page5 [ space ]
    Assert.Equal<KeyOutcome list>([ KeyOutcome.Edited ], outcomes)
    let s, _ = feed multi "日本語" s [ ctrl "a" ]
    Assert.Equal<int list>([ 1; 7; 14; 21; 28 ], TableView.chosen rows s |> List.map (fun r -> r.Id))
    // the first row is hidden by the filter, and survives it
    let s, _ = feed multi "日本語" s [ ctrl "d" ]
    Assert.Equal<int list>([ 1 ], TableView.chosen rows s |> List.map (fun r -> r.Id))
    Assert.Equal(KeyOutcome.Edited, (TableView.update multi rows "zzz" (key KeyCode.Escape) s).Outcome)

[<Fact>]
let ``an empty table: moves do nothing, single Enter is ignored and nothing throws`` () =
    let none: Row list = []

    for p in [ key KeyCode.Up; key KeyCode.Down; key KeyCode.PageDown; key KeyCode.End; space; ctrl "a" ] do
        let u = TableView.update multi none "" p TableView.empty
        Assert.Equal(0, u.State.Cursor)

    Assert.Equal(KeyOutcome.Ignored, (TableView.update options none "" (key KeyCode.Enter) TableView.empty).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (TableView.update options rows "zzz" (key KeyCode.Enter) TableView.empty).Outcome)

// ---- view -------------------------------------------------------------------------------------------------------

let private plain = Ask.defaultLook ColourLevel.NoColour
let private ascii = { plain with Glyphs = GlyphSet.Ascii }
let private colour = Ask.defaultLook ColourLevel.Colour16

let private section (title: string) (frame: Frame) : string =
    title + "\n" + (frameText frame).Replace("\u001b", "\\e") + "\n"

let private at (cursor: int) = { TableView.empty with Cursor = cursor }
let private v o look focused w h query s = TableView.view o look focused w h rows query s

[<Fact>]
let ``view snapshots`` () =
    let picked = { TableView.empty with Cursor = 2; Chosen = set [ 0; 2; 5 ] }
    let withBorder b = { options with Table = Table.border b definition }
    let noHeader = { options with Table = Table.noHeader definition }
    let short = [ { Id = 1; Name = "日本語のラベル"; Kind = "😀" }; { Id = 2; Name = "short"; Kind = "x" } ]

    let text =
        [ section "start, height 8" (v options plain true 40 8 "" (at 0))
          section "middle" (v options plain true 40 8 "" (at 14))
          section "end" (v options plain true 40 8 "" (at 29))
          section "height 12" (v options plain true 40 12 "" (at 3))
          section "height 5 (header, borders, one row, no footer)" (v options plain true 40 5 "" (at 14))
          section "height 4 (no room for a row: the chrome is dropped)" (v options plain true 40 4 "" (at 14))
          section "height 2" (v options plain true 40 2 "" (at 14))
          section "height 1" (v options plain true 40 1 "" (at 14))
          section "height 0" (v options plain true 40 0 "" (at 0))
          section "fits: no footer" (TableView.view options plain true 40 9 (List.truncate 3 rows) "" (at 1))
          section "no footer option" (v { options with ShowPosition = false } plain true 40 8 "" (at 0))
          section "filtered" (v options plain true 40 8 "日本語" (at 1))
          section "no matches" (v options plain true 40 8 "zzz" (at 0))
          section "no matches, height 3" (v options plain true 40 3 "zzz" (at 0))
          section "no matches, height 1" (v options plain true 40 1 "zzz" (at 0))
          section "no items" (TableView.view options plain true 40 8 [] "" (at 0))
          section "multi" (v multi plain true 40 9 "" picked)
          section "multi, ascii" (v multi ascii true 40 9 "" picked)
          section "single, ascii" (v options ascii true 40 6 "" (at 1))
          section "focused, colour" (v multi colour true 40 6 "" picked)
          section "unfocused, colour" (v multi colour false 40 6 "" picked)
          section "unfocused, no colour keeps the pointer" (v options plain false 40 6 "" (at 1))
          section "rounded border" (v (withBorder Border.rounded) plain true 40 7 "" (at 1))
          section "no border" (v { options with Table = Table.border NoBorder definition } plain true 40 5 "" (at 1))
          section "no header" (v noHeader plain true 40 5 "" (at 1))
          section "narrow, width 22" (v options plain true 22 6 "" (at 1))
          section "narrow, width 12" (v options plain true 12 6 "" (at 1))
          section "wide characters" (TableView.view options plain true 40 6 short "" (at 0))
          section "wide characters, width 16 (cut never splits)" (TableView.view options plain true 16 6 short "" (at 0))
          section "width 3 (multi drops the box)" (v multi plain true 3 6 "" picked)
          section "width 2 (no room for the pointer)" (v options plain true 2 6 "" (at 1))
          section "width 0" (v options plain true 0 6 "" (at 1))
          section "cursor past the end is clamped" (v options plain true 40 6 "日本語" (at 99)) ]
        |> String.concat "\n"

    verify "tui/tableview-view.txt" text

// The text of the row cells of a line, without the border: `Id Name Kind` separated by the `│` of the border.
let private bodyLines (frame: Frame) = frame.Lines |> List.filter (fun l -> l.Contains "name " || l.Contains "longer")

[<Fact>]
let ``scrolling keeps the column widths: the header and every line are the same width wherever the window is`` () =
    let reference = v options plain true 60 8 "" (at 0)
    let headerOf (f: Frame) = f.Lines |> List.take 3 // top rule, header, rule

    for cursor in 0..29 do
        let f = v options plain true 60 8 "" (at cursor)
        Assert.Equal<string list>(headerOf reference, headerOf f)
        // every line of the table (not the position footer under it) is as wide as the first
        let tableLines = f.Lines |> List.filter (fun (l: string) -> not (l.Contains "/30)"))
        Assert.True(tableLines |> List.forall (fun l -> Width.display l = Width.display f.Lines.Head), "cursor " + string cursor)

    // the long name is in row 25 only: the Name column is wide enough for it from the first window on
    Assert.Contains("a much longer name here", (v options plain true 60 8 "" (at 24)).Lines |> String.concat "\n")
    Assert.True(Width.display (List.head reference.Lines) >= 2 + 23)

    // and filtering does not move them either
    let filtered = v options plain true 60 8 "name 1" (at 0)
    Assert.Equal<string list>(headerOf reference, headerOf filtered)
    let nothing = v options plain true 60 8 "zzz" (at 0)
    Assert.Equal<string list>(headerOf reference, headerOf nothing)

[<Fact>]
let ``the selected row is the one under the cursor at the start, middle and end of the window`` () =
    let accent = Style.renderAt ColourLevel.Colour16 (Theme.styleOf ThemeElement.Accent colour.Theme) "X"
    let opening = accent.Substring(0, accent.IndexOf "X")

    for focused in [ true; false ] do
        for cursor in 0..29 do
            let id = string (cursor + 1)
            let f = v options plain focused 60 8 "" (at cursor)
            let marked = f.Lines |> List.filter (fun l -> l.StartsWith "❯")
            Assert.Equal(1, marked.Length)
            // the row after the pointer starts with its id, right-aligned in a column of width 2
            Assert.True(marked.Head.Split('│').[1].Trim() = id, "cursor " + string cursor + ": " + marked.Head)

    // with colour only the cells of that row are in the accent
    for cursor in [ 0; 3; 4; 5; 14; 25; 28; 29 ] do
        let f = v options colour true 60 8 "" (at cursor)
        let styled = f.Lines |> List.filter (fun l -> l.Contains(opening + string (cursor + 1) + "\u001b"))
        Assert.True(styled |> List.exists (fun l -> l.Contains "❯"), "cursor " + string cursor)

[<Fact>]
let ``the selected row is visible without colour in ASCII too`` () =
    let f = v options ascii true 60 8 "" (at 3)
    Assert.Equal(1, f.Lines |> List.filter (fun (l: string) -> l.StartsWith "> ") |> List.length)
    Assert.True(f.Lines |> List.forall (fun l -> l |> Seq.forall (fun c -> int c < 128)))

[<Fact>]
let ``pageOf measures the header and border lines rather than assuming them`` () =
    let page border header =
        let t = Table.border border definition
        let t = if header then t else Table.noHeader t
        TableView.pageOf { options with Table = t; ShowPosition = false } 20

    Assert.Equal(16, page Unicode true) // top, header, rule, bottom
    Assert.Equal(18, page Unicode false) // top, bottom
    Assert.Equal(16, page Border.rounded true)
    Assert.Equal(16, page Ascii true)
    Assert.Equal(19, page NoBorder true) // header
    Assert.Equal(20, page NoBorder false)
    Assert.Equal(18, page Border.minimal true) // header, rule... and the rule under the rows is none
    Assert.Equal(16, page Border.horizontal true) // top, header, rule, bottom
    // the footer takes one more when it shows
    Assert.Equal(15, TableView.pageOf options 20)
    // a height that cannot hold the chrome and a row drops the chrome: the whole height
    Assert.Equal(4, TableView.pageOf options 4)
    Assert.Equal(1, TableView.pageOf options 0)

[<Fact>]
let ``compact: no frame, the header and one rule, so more data rows fit than in a boxed table`` () =
    let compact = TableView.options (TableView.compact definition) cells
    Assert.Equal(Border.minimal, (TableView.compact definition).Border)
    // pageOf at 14 rows: boxed 4 chrome + footer = 9 rows, compact 2 chrome + footer = 11 rows
    Assert.Equal(9, TableView.pageOf options 14)
    Assert.Equal(11, TableView.pageOf compact 14)
    Assert.Equal(11, (TableView.withHeight compact 14 TableView.empty).Page)

    // and the view draws exactly that many data rows, the header, one rule and the footer
    for opts, rowsShown in [ options, 9; compact, 11 ] do
        let f = TableView.view opts plain true 40 14 rows "" (at 0)
        Assert.Equal(14, f.Lines.Length)
        Assert.Equal(rowsShown, f.Lines |> List.filter (fun l -> l.Contains "name ") |> List.length)

    let lines = (TableView.view compact plain true 40 14 rows "" (at 0)).Lines
    Assert.Contains("Name", lines.[0])
    Assert.True(lines.[1] |> Seq.forall (fun c -> c = '─' || c = ' '))
    Assert.Equal("(1/30)", lines.[13].Trim())

[<Fact>]
let ``the window is as tall as pageOf says, for every border, with and without a header, at every height`` () =
    for border in [ Unicode; Ascii; NoBorder; Border.rounded; Border.minimal; Border.horizontal ] do
        for header in [ true; false ] do
            for height in 1..12 do
                let t = Table.border border definition
                let o = { options with Table = (if header then t else Table.noHeader t); ShowPosition = false }
                let f = TableView.view o plain true 40 height rows "" (at 14)
                let who = string border + " header " + string header + " h" + string height
                Assert.True(f.Lines.Length <= height, who)
                // the rows shown (the pointer row and the rows around it) are the page
                let shown = f.Lines |> List.filter (fun l -> l.Contains "name ")
                Assert.Equal(min (TableView.pageOf o height) 30, shown.Length)

                if height >= 4 then
                    Assert.Equal(height, f.Lines.Length) // the window fills the height

[<Fact>]
let ``the cursor row is always in the window and no line is wider than the width`` () =
    for height in 1..12 do
        for width in 1..30 do
            for cursor in [ 0; 1; 5; 14; 28; 29 ] do
                let f = v multi plain true width height "" (at cursor)
                let who = "h" + string height + " w" + string width + " c" + string cursor
                Assert.True(f.Lines.Length <= height, who)
                Assert.True(f.Lines |> List.forall (fun l -> Width.display l <= width), who)
                Assert.True(f.Cursor.IsNone, who)

                if width >= 8 then
                    Assert.Equal(1, f.Lines |> List.filter (fun (l: string) -> l.StartsWith "❯") |> List.length)

[<Fact>]
let ``wide characters are measured, not counted`` () =
    let f = v options plain true 60 8 "日本語" (at 0)
    let widths = f.Lines |> List.map Width.display |> List.distinct
    Assert.Equal(1, widths.Length) // every line, with its two-column characters, is the same width

// ---- in a program: a TextInput filter above a table in a Region column --------------------------------------------

type private Model =
    { Filter: TextInput
      List: TableState
      Size: Size
      FilterFocused: bool
      Chosen: string option }

let private filterOptions = { TextInput.options with Prompt = "/ " }
let private tableOptions = options
let private heightOfList (s: Size) = max 1 (s.Height - 1) // the filter row

let private program: Program<Model, unit> =
    { Init =
        fun size ->
            { Filter = TextInput.empty
              List = TableView.withPage (TableView.pageOf tableOptions (heightOfList size)) TableView.empty
              Size = size
              FilterFocused = true
              Chosen = None },
            Cmd.none
      Update =
        fun input m ->
            let query = TextInput.text m.Filter

            match input with
            | Input.Event(Event.Resize s) ->
                { m with
                    Size = s
                    List = TableView.withPage (TableView.pageOf tableOptions (heightOfList s)) m.List },
                Cmd.none
            | Input.Event(Event.Key k) when m.FilterFocused ->
                let u = TextInput.update filterOptions k m.Filter

                match u.Outcome with
                | KeyOutcome.Edited -> { m with Filter = u.State; List = TableView.reset m.List }, Cmd.none
                | KeyOutcome.Moved -> { m with Filter = u.State }, Cmd.none
                | KeyOutcome.Ignored when k = KeyPress.plain KeyCode.Tab -> { m with FilterFocused = false }, Cmd.none
                | KeyOutcome.Ignored ->
                    let l = TableView.update tableOptions rows query k m.List
                    { m with List = l.State }, Cmd.none
                | _ -> m, Cmd.none
            | Input.Event(Event.Key k) ->
                let l = TableView.update tableOptions rows query k m.List

                match l.Outcome with
                | KeyOutcome.Submitted ->
                    { m with Chosen = TableView.current tableOptions rows query l.State |> Option.map (fun (_, r) -> r.Name) },
                    Cmd.Quit
                | _ -> { m with List = l.State }, Cmd.none
            | _ -> m, Cmd.none
      View =
        fun size m ->
            let query = TextInput.text m.Filter
            let filter = TextInput.view filterOptions plain m.FilterFocused size.Width m.Filter

            let region =
                Region.column
                    0
                    [ Region.leaf "filter" (RegionSize.Fixed 1) (fun _ -> filter.Lines.Head)
                      Region.leafIn "table" RegionSize.Fill (fun w h ->
                          String.concat "\n" (TableView.view tableOptions plain (not m.FilterFocused) w h rows query m.List).Lines) ]

            { Frame.shiftCursor 1 0 filter with Lines = (Region.renderIn region size.Width size.Height).Split('\n') |> List.ofArray }
      Subscribe = fun _ -> [] }

[<Fact>]
let ``a filter above a table in a region: typing narrows, paging moves, a resize resizes the page and keeps the cursor in view`` () =
    let cues =
        [ send (press KeyCode.Down)
          send (press KeyCode.PageDown) ]
        @ typed "name 2"
        @ [ send (press KeyCode.Down)
            send (Input.Event(Event.Resize(size 40 8)))
            send (press KeyCode.PageDown)
            send (press KeyCode.Tab)
            send (press KeyCode.End)
            send (Input.Event(Event.Resize(size 40 12)))
            send (press KeyCode.Enter) ]

    let r = Scripted.run { ScreenSize = size 40 9; Mode = Mode.AlternateScreen } program cues
    verify "tui/tableview-program-frames.txt" (framesText r.Frames)
    Assert.True r.Quit
    Assert.Equal(Some "name 29", r.Model.Chosen)

    // the page follows the height of the table (the screen less the filter row, then the table's own chrome)
    Assert.Equal(TableView.pageOf tableOptions 11, r.Model.List.Page)

    // the cursor row is on screen in every frame that has rows, and the header never moves or changes width
    let headers = r.Frames |> List.map (fun f -> f.Lines.[2])
    Assert.Equal(1, headers |> List.distinct |> List.length)

    for f in r.Frames do
        if f.Lines |> List.exists (fun l -> l.Contains "name") then
            Assert.True(f.Lines |> List.exists (fun l -> l.StartsWith "❯"))
