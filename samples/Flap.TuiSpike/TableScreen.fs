/// The table screen (`--table`): a `TextInput` filter above a `TableView`, as the list screen is above a `Picker`.
module Flap.TuiSpike.TableScreen

open Flap.Console
open Flap.Tui

type Row = { Id: int; Name: string; Role: string; Note: string }

// The long name is in row 150 and the wide text in every 7th row: the column widths must not change as you scroll.
let rows =
    [ for i in 1..200 ->
          { Id = i
            Name = (if i = 150 then "Bartholomew Featherstonehaugh-Smythe" else "person " + i.ToString("000"))
            Role = (if i % 3 = 0 then "engineer" elif i % 3 = 1 then "designer" else "manager")
            Note = (if i % 7 = 0 then "日本語 wide text" elif i % 11 = 0 then "✔ glyphs" else "plain") } ]

let definition =
    Table.empty
    |> Table.column "Id"
    |> Table.alignAs 0 Align.Right
    |> Table.column "Name"
    |> Table.column "Role"
    |> Table.column "Note"

let tableOptions = TableView.options definition (fun r -> [ r.Id.ToString(); r.Name; r.Role; r.Note ])
let filterOptions = { TextInput.options with Prompt = "/ "; Placeholder = "type to filter, Tab for the table" }
let look = Ask.defaultLook ColourLevel.Colour16

type Model =
    { Filter: TextInput
      FilterFocused: bool
      Table: TableState
      Last: string
      Size: Size }

// The table is the screen less three rows of chrome (header, filter, status).
let private tableHeight (size: Size) = max 1 (size.Height - 3)
let private withPage (size: Size) (t: TableState) = TableView.withPage (TableView.pageOf tableOptions (tableHeight size)) t
let private query (m: Model) = TextInput.text m.Filter

let private isChar (c: string) (e: Event) =
    match e with
    | Event.Key p -> p = KeyPress.ofChar c
    | _ -> false

let program: Program<Model, unit> =
    { Init =
        fun size ->
            { Filter = TextInput.empty
              FilterFocused = true
              Table = withPage size TableView.empty
              Last = "-"
              Size = size },
            Cmd.none
      Update =
        fun input m ->
            let optionsFor (m: Model) = { tableOptions with ViKeys = not m.FilterFocused }
            let updateTable (m: Model) (p: KeyPress) = TableView.update (optionsFor m) rows (query m) p m.Table

            match input with
            | Input.Msg() -> m, Cmd.none
            | Input.Event(Event.Resize s) -> { m with Size = s; Table = withPage s m.Table }, Cmd.none
            | Input.Event(Event.Tick _) -> m, Cmd.none
            | Input.Event(Event.Mouse _) -> m, Cmd.none // not asked for on this screen
            | Input.Event(Event.Paste t) when m.FilterFocused ->
                let u = TextInput.updatePaste filterOptions t m.Filter
                { m with Filter = TextInput.reveal filterOptions look m.Size.Width u.State; Table = TableView.reset m.Table }, Cmd.none
            | Input.Event(Event.Paste _) -> m, Cmd.none
            | Input.Event(Event.Key p) when m.FilterFocused ->
                let u = TextInput.update filterOptions p m.Filter

                match u.Outcome with
                | KeyOutcome.Edited -> { m with Filter = TextInput.reveal filterOptions look m.Size.Width u.State; Table = TableView.reset m.Table }, Cmd.none
                | KeyOutcome.Moved -> { m with Filter = TextInput.reveal filterOptions look m.Size.Width u.State }, Cmd.none
                | KeyOutcome.Cancelled -> { m with Filter = TextInput.clear m.Filter; Table = TableView.reset m.Table }, Cmd.none
                | KeyOutcome.Submitted -> { m with FilterFocused = false }, Cmd.none
                | KeyOutcome.Ignored ->
                    if p = KeyPress.plain KeyCode.Tab then { m with FilterFocused = false }, Cmd.none
                    else { m with Table = (updateTable m p).State }, Cmd.none
            | Input.Event(Event.Key p as e) ->
                if p = KeyPress.plain KeyCode.Tab || isChar "/" e then { m with FilterFocused = true }, Cmd.none
                elif isChar "q" e then m, Cmd.Quit
                else
                    let u = updateTable m p

                    match u.Outcome with
                    | KeyOutcome.Submitted ->
                        let picked =
                            match TableView.current tableOptions rows (query m) u.State with
                            | Some(_, r) -> r.Name
                            | None -> "nothing"

                        { m with Table = u.State; Last = "selected " + picked }, Cmd.none
                    | KeyOutcome.Cancelled -> { m with Filter = TextInput.clear m.Filter; Table = TableView.reset u.State }, Cmd.none
                    | _ -> { m with Table = u.State }, Cmd.none
      View =
        fun size m ->
            let filter = TextInput.view filterOptions look m.FilterFocused size.Width m.Filter
            let header = "\u001b[1;7m" + Width.pad Align.Left size.Width (" Flap TUI table  " + size.Width.ToString() + "x" + size.Height.ToString()) + "\u001b[0m"
            let status w = "\u001b[2m" + Width.pad Align.Left w (Width.truncate w (" " + m.Last + "  page " + m.Table.Page.ToString() + "  Tab, arrows, PgUp/PgDn, Home/End, Enter, Esc, q quits")) + "\u001b[0m"

            let table (w: int) (h: int) =
                String.concat "\n" (TableView.view tableOptions look (not m.FilterFocused) w h rows (query m) m.Table).Lines

            let region =
                Region.column
                    0
                    [ Region.leaf "header" (RegionSize.Fixed 1) (fun _ -> header)
                      Region.leaf "filter" (RegionSize.Fixed 1) (fun _ -> filter.Lines.Head)
                      Region.leafIn "table" RegionSize.Fill table
                      Region.leaf "status" (RegionSize.Fixed 1) status ]

            { Frame.shiftCursor 1 0 filter with Lines = (Region.renderIn region size.Width size.Height).Split('\n') |> List.ofArray }
      Subscribe = fun _ -> [] }
