/// `TableView` sorting: the sort keys and header clicks, the indicator, column widths that do not move, the cursor and
/// the chosen rows following their rows through a sort, the comparison of cells, and a program run with
/// `Scripted.run` that sorts by clicking the header drawn on screen.
module Flap.Tui.Tests.TableSortTests

open Xunit
open Flap.Console
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

type private Row = { Id: int; Name: string; Size: string }

let private rows =
    [ { Id = 3; Name = "cherry"; Size = "1.5" }
      { Id = 10; Name = "apple"; Size = "-2" }
      { Id = 1; Name = "Banana"; Size = "10" }
      { Id = 7; Name = "date"; Size = "n/a" } ]

let private definition =
    Table.empty |> Table.column "Id" |> Table.alignAs 0 Align.Right |> Table.column "Name" |> Table.column "Size"

let private cells (r: Row) = [ string r.Id; r.Name; r.Size ]
let private unsorted = TableView.options (TableView.compact definition) cells
let private options = TableView.sortable unsorted
let private multi = { options with Multi = true }
let private plain = Ask.defaultLook ColourLevel.NoColour
let private ascii = { plain with Glyphs = GlyphSet.Ascii }
let private key (c: string) = KeyPress.ofChar c

let private ids (o: TableViewOptions<Row>) (query: string) (state: TableState) =
    TableView.rows o rows query state |> List.map (fun (_, r) -> r.Id)

let private sorted column descending = { TableView.empty with Sort = Some { Column = column; Descending = descending } }

// ---- order ------------------------------------------------------------------------------------------------------

[<Fact>]
let ``rows are sorted by the sort column: numbers as numbers, text ignoring case, numbers before text`` () =
    Assert.Equal<int list>([ 3; 10; 1; 7 ], ids options "" TableView.empty)
    Assert.Equal<int list>([ 1; 3; 7; 10 ], ids options "" (sorted 0 false))
    Assert.Equal<int list>([ 10; 7; 3; 1 ], ids options "" (sorted 0 true))
    Assert.Equal<int list>([ 10; 1; 3; 7 ], ids options "" (sorted 1 false)) // apple, Banana, cherry, date
    Assert.Equal<int list>([ 10; 3; 1; 7 ], ids options "" (sorted 2 false)) // -2, 1.5, 10, n/a
    // without Compare the sort in the state is not applied
    Assert.Equal<int list>([ 3; 10; 1; 7 ], ids unsorted "" (sorted 0 false))
    // the filter applies first
    Assert.Equal<int list>([ 1; 7; 10 ], ids options "a" (sorted 0 false))

[<Fact>]
let ``compareCells is a total order over styled cells`` () =
    let c = TableView.compareCells (fun (s: string) -> [ s ]) 0
    Assert.True(c "2" "10" < 0)
    Assert.True(c "-3" "1.25" < 0)
    Assert.True(c "9" "a" < 0)
    Assert.True(c "b" "A" > 0)
    Assert.True(c "a" "A" <> 0)
    Assert.Equal(0, c "same" "same")
    Assert.True(c "\u001b[31m2\u001b[0m" " 10 " < 0)
    // a missing cell is empty text
    Assert.True(TableView.compareCells (fun (_: string) -> []) 3 "x" "y" = 0)

// ---- keys -------------------------------------------------------------------------------------------------------

[<Fact>]
let ``the sort keys pick the next and previous column and reverse it; each change is Edited`` () =
    let step (state: TableState) (c: string) = TableView.update options rows "" (key c) state
    let u = step TableView.empty ">"
    Assert.Equal(KeyOutcome.Edited, u.Outcome)
    Assert.Equal(Some { Column = 0; Descending = false }, u.State.Sort)
    Assert.Equal(Some { Column = 1; Descending = false }, (step u.State ">").State.Sort)
    Assert.Equal(Some { Column = 2; Descending = false }, (step u.State "<").State.Sort) // wraps from the first
    Assert.Equal(Some { Column = 0; Descending = true }, (step u.State "r").State.Sort)
    Assert.Equal(Some { Column = 2; Descending = false }, (step TableView.empty "<").State.Sort)
    Assert.Equal(Some { Column = 0; Descending = true }, (step TableView.empty "r").State.Sort)

[<Fact>]
let ``without Compare the sort keys are the parent's`` () =
    for c in [ ">"; "<"; "r" ] do
        let u = TableView.update unsorted rows "" (key c) TableView.empty
        Assert.Equal(KeyOutcome.Ignored, u.Outcome)
        Assert.Equal(None, u.State.Sort)

[<Fact>]
let ``the cursor stays on its row through a sort`` () =
    // the cursor on Banana (id 1), third in the parent's order
    let start = { TableView.empty with Cursor = 2 }
    Assert.Equal(Some 1, TableView.current options rows "" start |> Option.map (fun (_, r) -> r.Id))

    let mutable state = start

    for c in [ ">"; ">"; "r"; "<"; "r" ] do
        state <- (TableView.update options rows "" (key c) state).State
        Assert.Equal(Some 1, TableView.current options rows "" state |> Option.map (fun (_, r) -> r.Id))

[<Fact>]
let ``the chosen rows follow their rows through a sort, not their positions`` () =
    // choose cherry (3) and date (7) in the parent's order
    let s = { TableView.empty with Chosen = set [ 0; 3 ] }
    let chosenIds (state: TableState) = TableView.chosen rows state |> List.map (fun r -> r.Id) |> List.sort

    let mutable state = s

    for c in [ ">"; "r"; ">"; ">"; "r" ] do
        state <- (TableView.update multi rows "" (key c) state).State
        Assert.Equal<int list>([ 3; 7 ], chosenIds state)

    // Space toggles the row under the cursor in the sorted order: sorted by name descending the first is date (7)
    let byName = (TableView.sortBy multi rows "" (Some { Column = 1; Descending = true }) s)
    let byName = { byName with Cursor = 0 }
    let u = TableView.update multi rows "" (key " ") byName
    Assert.Equal<int list>([ 3 ], chosenIds u.State)
    // and Ctrl+A chooses every visible row, keeping a chosen row the filter hides
    let all = TableView.update multi rows "a" (KeyPress.withCtrl (key "a")) { u.State with Cursor = 0 }
    Assert.Equal<int list>([ 1; 3; 7; 10 ], chosenIds all.State) // apple, Banana and date match "a"; cherry was kept
    // Escape clears all of them, also those the filter hides
    let cleared = TableView.update multi rows "zzz" (KeyPress.plain KeyCode.Escape) all.State
    Assert.Equal(KeyOutcome.Edited, cleared.Outcome)
    Assert.Empty(TableView.chosen rows cleared.State)

// ---- view -------------------------------------------------------------------------------------------------------

let private section (title: string) (frame: Frame) : string =
    title + "\n" + (frameText frame).Replace("\u001b", "\\e") + "\n"

[<Fact>]
let ``view snapshots`` () =
    let v o look s = TableView.view o look true 30 7 rows "" s

    let text =
        [ section "sortable, not sorted" (v options plain TableView.empty)
          section "by Id" (v options plain (sorted 0 false))
          section "by Id, descending" (v options plain (sorted 0 true))
          section "by Name" (v options plain (sorted 1 false))
          section "by Size, ascii" (v options ascii (sorted 2 true))
          section "not sortable: no room kept for the mark" (v unsorted plain TableView.empty)
          section "multi, by Name, chosen follow" (v multi plain { (sorted 1 false) with Chosen = set [ 0; 3 ] }) ]
        |> String.concat "\n"

    verify "tui/tableview-sort-view.txt" text

[<Fact>]
let ``the columns do not move when the sort does`` () =
    let header (s: TableState) = (TableView.view options plain true 40 7 rows "" s).Lines.[1] // the rule under the header
    let reference = header TableView.empty

    for column in 0..2 do
        for descending in [ false; true ] do
            Assert.Equal(reference, header (sorted column descending))

    // and the data rows are as wide whatever the sort
    let widths (s: TableState) = (TableView.view options plain true 40 7 rows "" s).Lines |> List.map Width.display |> List.distinct
    Assert.Equal<int list>(widths TableView.empty, widths (sorted 1 true))

// ---- mouse ------------------------------------------------------------------------------------------------------

let private clickOnText (o: TableViewOptions<Row>) (needle: string) (state: TableState) =
    let frame = TableView.view o plain true 30 7 rows "" state

    match find needle frame with
    | Some(c, r) -> TableView.updateMouse o plain 30 7 rows "" (MouseEvent.press MouseButton.Left c r) state
    | None -> failwith (needle + " not in\n" + text frame)

[<Fact>]
let ``a click on a header sorts by it, and again reverses it`` () =
    let u = clickOnText options "Name" TableView.empty
    Assert.Equal(KeyOutcome.Edited, u.Outcome)
    Assert.Equal(Some { Column = 1; Descending = false }, u.State.Sort)
    let again = clickOnText options "Name" u.State
    Assert.Equal(Some { Column = 1; Descending = true }, again.State.Sort)
    Assert.Equal(Some { Column = 2; Descending = false }, (clickOnText options "Size" again.State).State.Sort)
    Assert.Equal(Some { Column = 0; Descending = false }, (clickOnText options "Id" again.State).State.Sort)

[<Fact>]
let ``every cell of a header row sorts by the column under it`` () =
    let frame = TableView.view options plain true 30 7 rows "" TableView.empty
    let headerLine = (lines frame).[0]
    let nameAt = headerLine.IndexOf "Name"
    let sizeAt = headerLine.IndexOf "Size"

    for x in 2 .. 29 do
        let u = TableView.updateMouse options plain 30 7 rows "" (MouseEvent.press MouseButton.Left x 0) TableView.empty
        let expected = if x < nameAt then 0 elif x < sizeAt then 1 else 2
        Assert.Equal(Some expected, u.State.Sort |> Option.map (fun s -> s.Column))

    // the pointer column left of the table is not a header
    Assert.Equal(KeyOutcome.Ignored, (TableView.updateMouse options plain 30 7 rows "" (MouseEvent.press MouseButton.Left 0 0) TableView.empty).Outcome)

[<Fact>]
let ``a header click on a table that cannot be sorted, or on the rule, is ignored`` () =
    Assert.Equal(KeyOutcome.Ignored, (clickOnText unsorted "Name" TableView.empty).Outcome)
    let rule = TableView.updateMouse options plain 30 7 rows "" (MouseEvent.press MouseButton.Left 10 1) TableView.empty
    Assert.Equal(KeyOutcome.Ignored, rule.Outcome)

[<Fact>]
let ``with a boxed border the header is found where it is drawn`` () =
    let boxed = TableView.sortable (TableView.options definition cells)
    let frame = TableView.view boxed plain true 40 9 rows "" TableView.empty

    match find "Size" frame with
    | Some(c, r) ->
        Assert.Equal(1, r) // under the top border
        let u = TableView.updateMouse boxed plain 40 9 rows "" (MouseEvent.press MouseButton.Left c r) TableView.empty
        Assert.Equal(Some { Column = 2; Descending = false }, u.State.Sort)
    | None -> failwith (text frame)

[<Fact>]
let ``a click on a checkbox toggles that row; on the rest of the row it only moves`` () =
    let frame = TableView.view multi plain true 30 7 rows "" TableView.empty
    let row = (lines frame) |> List.findIndex (fun l -> l.Contains "apple")
    // the pointer column is 2 wide, the box after it
    let onBox = TableView.updateMouse multi plain 30 7 rows "" (MouseEvent.press MouseButton.Left 2 row) TableView.empty
    Assert.Equal(KeyOutcome.Edited, onBox.Outcome)
    Assert.Equal<int list>([ 10 ], TableView.chosen rows onBox.State |> List.map (fun r -> r.Id))
    let onText = TableView.updateMouse multi plain 30 7 rows "" (MouseEvent.press MouseButton.Left 12 row) TableView.empty
    Assert.Equal(KeyOutcome.Moved, onText.Outcome)
    Assert.Empty(TableView.chosen rows onText.State)

// ---- in a program -----------------------------------------------------------------------------------------------

type private Model = { Table: TableState; Size: Size }

let private program: Program<Model, unit> =
    Program.ofEvents
        (fun size -> { Table = TableView.withHeight options size.Height TableView.empty; Size = size }, Cmd.none)
        (fun e m ->
            match e with
            | Event.Key k ->
                let u = TableView.update options rows "" k m.Table

                match u.Outcome with
                | KeyOutcome.Cancelled -> m, Cmd.Quit
                | _ -> { m with Table = u.State }, Cmd.none
            | Event.Mouse mouse ->
                { m with Table = (TableView.updateMouse options plain m.Size.Width m.Size.Height rows "" mouse m.Table).State }, Cmd.none
            | _ -> m, Cmd.none)
        (fun size m -> TableView.view options plain true size.Width size.Height rows "" m.Table)

[<Fact>]
let ``a table program sorted by a key and by clicks on the header drawn on screen`` () =
    let run cues = Scripted.run { ScreenSize = size 30 7; Mode = Mode.AlternateScreen } program cues
    let first = List.last (run []).Frames
    let cues = [ send (press KeyCode.Down); send (key ">" |> fun k -> Input.Event(Event.Key k)) ]
    let afterKey = List.last (run cues).Frames
    let cues = cues @ [ send (clickOn "Name" afterKey) ]
    let afterClick = List.last (run cues).Frames
    let cues = cues @ [ send (clickOn "Name" afterClick); send (press KeyCode.Escape) ]
    let r = run cues

    verify "tui/tableview-sort-program-frames.txt" (framesText r.Frames)
    Assert.True r.Quit
    Assert.Equal(Some { Column = 1; Descending = true }, r.Model.Table.Sort)
    // the cursor was put on apple (10) by Down, and stayed on it through every sort
    Assert.Equal(Some 10, TableView.current options rows "" r.Model.Table |> Option.map (fun (_, row) -> row.Id))
    Assert.Contains("Id", text first)
