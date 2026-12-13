/// A whole program on `Scripted.run`: a tab bar, a filter `TextInput` and a `Picker` or `TableView` in a `Region`
/// column, driven by keys and mouse events together. The parent does the hit test with `Region.place`, moves the
/// focus on a click, and gives the component the event relative to its box.
module Flap.Tui.Tests.MouseProgramTests

open Xunit
open Flap.Console
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

let private plain = { Ask.defaultLook ColourLevel.NoColour with Glyphs = GlyphSet.Ascii }

type private Row = { Id: int; Name: string }

let private items = [ for i in 1..20 -> "item " + string i ]
let private rows = [ for i in 1..20 -> { Id = i; Name = "row " + string i } ]
let private pickerOptions = Picker.options id
let private tableOptions = TableView.options (Table.empty |> Table.column "Id" |> Table.column "Name") (fun r -> [ string r.Id; r.Name ])
let private filterOptions = { TextInput.options with Prompt = "/ " }

type private Tab =
    | Items
    | Rows

let private tabItems = [ Items; Rows ]
let private tabOptions = Tabs.options (fun t -> match t with Items -> "Items" | Rows -> "Rows")

type private Focus =
    | OnTabs
    | OnFilter
    | OnContent

type private Model =
    { Tabs: Tabs
      Filter: TextInput
      List: Picker
      Table: TableState
      Focus: Focus
      Size: Size
      Log: string list }

let private layout (m: Model) =
    Region.column
        0
        [ Region.leaf "tabs" (RegionSize.Fixed 1) (fun w -> String.concat "\n" (Tabs.view tabOptions plain (m.Focus = OnTabs) w tabItems m.Tabs).Lines)
          Region.leaf "filter" (RegionSize.Fixed 1) (fun w -> String.concat "\n" (TextInput.view filterOptions plain (m.Focus = OnFilter) w m.Filter).Lines)
          Region.leafIn "content" RegionSize.Fill (fun w h ->
              let query = TextInput.text m.Filter
              let focused = m.Focus = OnContent

              match List.item (Tabs.active 2 m.Tabs) tabItems with
              | Items -> String.concat "\n" (Picker.view pickerOptions plain focused w h items query m.List).Lines
              | Rows -> String.concat "\n" (TableView.view tableOptions plain focused w h rows query m.Table).Lines) ]

let private contentHeight (s: Size) = max 1 (s.Height - 2)

let private sized (s: Size) (m: Model) =
    { m with
        Size = s
        List = Picker.withPage (Picker.pageOf pickerOptions (contentHeight s)) m.List
        Table = TableView.withPage (TableView.pageOf tableOptions (contentHeight s)) m.Table }

let private log (text: string) (m: Model) = { m with Log = m.Log @ [ text ] }

let private onMouse (e: MouseEvent) (m: Model) : Model =
    let boxes = Region.place (layout m) m.Size.Width m.Size.Height
    let query = TextInput.text m.Filter
    let h = contentHeight m.Size

    match MouseEvent.hit "tabs" boxes e, MouseEvent.hit "filter" boxes e, MouseEvent.hit "content" boxes e with
    | Some local, _, _ ->
        let u = Tabs.updateMouse tabOptions plain tabItems m.Size.Width local m.Tabs
        { m with Tabs = u.State; Focus = (if u.Outcome = KeyOutcome.Ignored then m.Focus else OnTabs) } |> log $"tabs {u.Outcome}"
    | _, Some local, _ ->
        let u = TextInput.updateMouse filterOptions plain m.Size.Width local m.Filter
        { m with Filter = u.State; Focus = OnFilter } |> log $"filter {u.Outcome}"
    | _, _, Some local ->
        match List.item (Tabs.active 2 m.Tabs) tabItems with
        | Items ->
            let u = Picker.updateMouse pickerOptions plain m.Size.Width h items query local m.List
            { m with List = u.State; Focus = OnContent } |> log $"list {u.Outcome}"
        | Rows ->
            let u = TableView.updateMouse tableOptions plain m.Size.Width h rows query local m.Table
            { m with Table = u.State; Focus = OnContent } |> log $"table {u.Outcome}"
    | _ -> m |> log "miss"

let private onKey (k: KeyPress) (m: Model) : Model * Cmd<unit> =
    let query = TextInput.text m.Filter

    match m.Focus with
    | OnFilter ->
        let u = TextInput.update filterOptions k m.Filter

        match u.Outcome with
        | KeyOutcome.Edited -> { m with Filter = u.State; List = Picker.reset m.List; Table = TableView.reset m.Table }, Cmd.none
        | KeyOutcome.Moved -> { m with Filter = u.State }, Cmd.none
        | KeyOutcome.Cancelled -> m, Cmd.Quit
        | _ -> m, Cmd.none
    | OnTabs ->
        let u = Tabs.update tabOptions tabItems k m.Tabs
        { m with Tabs = u.State }, Cmd.none
    | OnContent ->
        match List.item (Tabs.active 2 m.Tabs) tabItems with
        | Items -> { m with List = (Picker.update pickerOptions items query k m.List).State }, Cmd.none
        | Rows -> { m with Table = (TableView.update tableOptions rows query k m.Table).State }, Cmd.none

let private program: Program<Model, unit> =
    { Init =
        fun s ->
            sized s { Tabs = Tabs.empty; Filter = TextInput.empty; List = Picker.empty; Table = TableView.empty; Focus = OnContent; Size = s; Log = [] }, Cmd.none
      Update =
        fun input m ->
            match input with
            | Input.Event(Event.Resize s) -> sized s m, Cmd.none
            | Input.Event(Event.Mouse e) -> onMouse e m, Cmd.none
            | Input.Event(Event.Key k) -> onKey k m
            | _ -> m, Cmd.none
      View = fun s m -> Frame.ofLines ((Region.renderIn (layout m) s.Width s.Height).Split('\n') |> List.ofArray)
      Subscribe = fun _ -> [] }

let private mouse (e: MouseEvent) : Cue<unit> = send (Input.Event(Event.Mouse e))
let private left (c: int) (r: int) = mouse (MouseEvent.press MouseButton.Left c r)
let private wheel (a: MouseAction) (c: int) (r: int) = mouse (MouseEvent.wheel a c r)

// The screen row of the line holding `text` in what a table view of 8 lines shows for a cursor (below the 2 lines
// of the tab bar and the filter).
let private tableRow (cursor: int) (query: string) (text: string) : int =
    let state = { TableView.empty with Cursor = cursor }
    let lines = (TableView.view tableOptions plain true 30 8 rows query state).Lines
    match lines |> List.tryFindIndex (fun l -> l.Contains text) with
    | Some i -> 2 + i
    | None -> failwith ("no '" + text + "' in: " + String.concat " / " lines)

[<Fact>]
let ``keys and mouse together: click a tab, wheel and click the table, click the filter and type, click a row again``  () =
    let width = 30
    let tabsLine = (Tabs.view tabOptions plain true width tabItems Tabs.empty).Lines.Head
    let rowsTab = tabsLine.IndexOf "Rows"
    let itemsTab = tabsLine.IndexOf "Items"

    let cues =
        [ left (rowsTab + 1) 0 // the Rows tab: Edited
          wheel MouseAction.WheelDown 5 5 // the table's cursor moves by 3
          left 5 (tableRow 3 "" "row 3") // click a row above the cursor: the cursor is row 3 (index 2), and the window stays
          press KeyCode.Down |> send // focus is on the content now: one more row
          left 3 1 // the filter field: focus moves there
          key "1" |> send // typed into the filter, not the table: the table's cursor resets
          key "0" |> send
          left (itemsTab + 1) 0 // the Items tab: Edited; focus on the bar
          press KeyCode.Right |> send // the bar has focus: on to Rows
          left 4 5 // back on the table, filtered to "row 10": its one data row is at screen row 5
          left 4 2 // the table's top border: ignored, though the click still focuses the content
          left 0 20 // off the screen: a miss
          left 3 1 // the filter again
          press KeyCode.Escape |> send ] // Cancelled: quit

    let r = Scripted.run { ScreenSize = size width 10; Mode = Mode.AlternateScreen } program cues
    verify "tui/mouse-program-frames.txt" (framesText r.Frames)
    Assert.True r.Quit
    Assert.Equal(1, Tabs.active 2 r.Model.Tabs)
    Assert.Equal("10", TextInput.text r.Model.Filter)
    Assert.Equal(Focus.OnFilter, r.Model.Focus)

    Assert.Equal<string list>(
        [ "tabs Edited"
          "table Moved"
          "table Moved"
          "filter Moved"
          "tabs Edited"
          "table Moved"
          "table Ignored"
          "miss"
          "filter Moved" ],
        r.Model.Log
    )
    // the click put the cursor on index 2, Down made it 3; typing then reset it
    Assert.Equal(0, r.Model.Table.Cursor)
    Assert.Equal(0, r.Model.List.Cursor)
