/// The tabs screen (`--tabs`): a `Tabs` bar above the list (`Picker`) and the table (`TableView`), one filter box
/// for both. Tab cycles the focus filter, bar, content: the bar takes Left, Right, Home, End and 1 and 2 only
/// while it has focus, so the content keeps Home and End.
module Flap.TuiSpike.TabsScreen

open Flap.Console
open Flap.Tui
open Flap.TuiSpike.TableScreen

type Screen =
    | ListTab
    | TableTab

let screens = [ ListTab; TableTab ]

let private listItems =
    [ for i in 1..200 -> "item " + i.ToString("000") + (if i % 7 = 0 then "  日本語 wide text" else "  plain row") ]

let private listOptions = Picker.options id

let private tabOptions: TabsOptions<Screen> =
    { Tabs.options (fun s -> match s with ListTab -> "List" | TableTab -> "Table") with
        Badge = fun s -> (match s with ListTab -> Some(string listItems.Length) | TableTab -> Some(string rows.Length))
        Rule = true }

let private filterOptions = { TextInput.options with Prompt = "/ "; Placeholder = "type to filter, Tab changes focus" }

type Focus =
    | Filter
    | Bar
    | Content

type Model =
    { Tabs: Tabs
      Filter: TextInput
      Focus: Focus
      List: Picker
      Table: TableState
      Last: string
      Size: Size }

// Chrome: the header, the bar (`Tabs.height` lines), the filter and the status.
let private contentHeight (size: Size) = max 1 (size.Height - 3 - Tabs.height tabOptions)
let private query (m: Model) = TextInput.text m.Filter

let private sized (size: Size) (m: Model) =
    { m with
        Size = size
        List = Picker.withPage (Picker.pageOf listOptions (contentHeight size)) m.List
        Table = TableView.withPage (TableView.pageOf tableOptions (contentHeight size)) m.Table }

let private reset (m: Model) = { m with List = Picker.reset m.List; Table = TableView.reset m.Table }
let private nextFocus f = match f with Filter -> Bar | Bar -> Content | Content -> Filter

let private onContent (m: Model) (p: KeyPress) : Model =
    match List.item (Tabs.active screens.Length m.Tabs) screens with
    | ListTab ->
        let u = Picker.update { listOptions with ViKeys = m.Focus <> Filter } listItems (query m) p m.List
        let last = if u.Outcome = KeyOutcome.Submitted then "selected a list item" else m.Last
        { m with List = u.State; Last = last }
    | TableTab ->
        let u = TableView.update { tableOptions with ViKeys = m.Focus <> Filter } rows (query m) p m.Table
        let last = if u.Outcome = KeyOutcome.Submitted then "selected a table row" else m.Last
        { m with Table = u.State; Last = last }

let private layout (size: Size) (m: Model) : Region =
    let band (text: string) w = "\u001b[1;7m" + Width.pad Align.Left w (Width.truncate w text) + "\u001b[0m"
    let filter = TextInput.view filterOptions look (m.Focus = Filter) size.Width m.Filter

    let content (w: int) (h: int) =
        match List.item (Tabs.active screens.Length m.Tabs) screens with
        | ListTab -> String.concat "\n" (Picker.view listOptions look (m.Focus = Content) w h listItems (query m) m.List).Lines
        | TableTab -> String.concat "\n" (TableView.view tableOptions look (m.Focus = Content) w h rows (query m) m.Table).Lines

    Region.column
        0
        [ Region.leaf "header" (RegionSize.Fixed 1) (band (" Flap TUI tabs  " + size.Width.ToString() + "x" + size.Height.ToString()))
          Region.leaf "tabs" (RegionSize.Fixed(Tabs.height tabOptions)) (fun w ->
              String.concat "\n" (Tabs.view tabOptions look (m.Focus = Bar) w screens m.Tabs).Lines)
          Region.leaf "filter" (RegionSize.Fixed 1) (fun _ -> filter.Lines.Head)
          Region.leafIn "content" RegionSize.Fill content
          Region.leaf "status" (RegionSize.Fixed 1) (band (" " + m.Last + "  focus " + (match m.Focus with Filter -> "filter" | Bar -> "bar" | Content -> "content") + "  Tab, q quits")) ]

// A mouse event: the region it falls in is found with `Region.place`, the focus goes there, and the component gets
// the event relative to its own top-left cell.
let private onMouse (e: MouseEvent) (m: Model) : Model =
    let boxes = Region.place (layout m.Size m) m.Size.Width m.Size.Height
    let what = match e.Action with MouseAction.WheelUp -> "wheel up" | MouseAction.WheelDown -> "wheel down" | _ -> "click"

    match MouseEvent.hit "tabs" boxes e with
    | Some local ->
        let u = Tabs.updateMouse tabOptions look screens m.Size.Width local m.Tabs
        if u.Outcome = KeyOutcome.Ignored then m else { m with Tabs = u.State; Focus = Bar; Last = what + " tab " + string (u.State.Active + 1) }
    | None ->
        match MouseEvent.hit "filter" boxes e with
        | Some local ->
            let u = TextInput.updateMouse filterOptions look m.Size.Width local m.Filter
            if u.Outcome = KeyOutcome.Ignored then m else { m with Filter = TextInput.reveal filterOptions look m.Size.Width u.State; Focus = Filter; Last = what + " filter at " + string (TextInput.cursor u.State) }
        | None ->
            match MouseEvent.hit "content" boxes e with
            | Some local ->
                let h = contentHeight m.Size

                match List.item (Tabs.active screens.Length m.Tabs) screens with
                | ListTab ->
                    let u = Picker.updateMouse listOptions listItems (query m) h local m.List
                    if u.Outcome = KeyOutcome.Ignored then m else { m with List = u.State; Focus = Content; Last = what + " list row " + string (u.State.Cursor + 1) }
                | TableTab ->
                    let u = TableView.updateMouse tableOptions rows (query m) h local m.Table
                    if u.Outcome = KeyOutcome.Ignored then m else { m with Table = u.State; Focus = Content; Last = what + " table row " + string (u.State.Cursor + 1) }
            | None -> m

let program: Program<Model, unit> =
    { Init =
        fun size ->
            sized size { Tabs = Tabs.empty; Filter = TextInput.empty; Focus = Filter; List = Picker.empty; Table = TableView.empty; Last = "-"; Size = size },
            Cmd.none
      Update =
        fun input m ->
            let tab = KeyPress.plain KeyCode.Tab
            let typed (u: Updated<TextInput>) = { m with Filter = TextInput.reveal filterOptions look m.Size.Width u.State }

            match input with
            | Input.Msg() -> m, Cmd.none
            | Input.Event(Event.Resize s) -> sized s m, Cmd.none
            | Input.Event(Event.Mouse e) -> onMouse e m, Cmd.none
            | Input.Event(Event.Tick _) -> m, Cmd.none
            | Input.Event(Event.Paste t) when m.Focus = Filter -> reset (typed (TextInput.updatePaste filterOptions t m.Filter)), Cmd.none
            | Input.Event(Event.Paste _) -> m, Cmd.none
            | Input.Event(Event.Key p) when m.Focus = Filter ->
                let u = TextInput.update filterOptions p m.Filter

                match u.Outcome with
                | KeyOutcome.Edited -> reset (typed u), Cmd.none
                | KeyOutcome.Moved -> typed u, Cmd.none
                | KeyOutcome.Cancelled -> reset { m with Filter = TextInput.clear m.Filter }, Cmd.none
                | KeyOutcome.Submitted -> { m with Focus = Content }, Cmd.none
                | KeyOutcome.Ignored -> (if p = tab then { m with Focus = nextFocus m.Focus } else onContent m p), Cmd.none
            | Input.Event(Event.Key p) ->
                if p = tab then { m with Focus = nextFocus m.Focus }, Cmd.none
                elif p = KeyPress.ofChar "/" then { m with Focus = Filter }, Cmd.none
                elif p = KeyPress.ofChar "q" then m, Cmd.Quit
                elif m.Focus = Bar then
                    let u = Tabs.update tabOptions screens p m.Tabs
                    let last = if u.Outcome = KeyOutcome.Edited then "tab " + string (u.State.Active + 1) else m.Last
                    { m with Tabs = u.State; Last = last }, Cmd.none
                else
                    onContent m p, Cmd.none
      View =
        fun size m ->
            let filter = TextInput.view filterOptions look (m.Focus = Filter) size.Width m.Filter

            // the filter row sits under the header and the bar
            { Frame.shiftCursor (1 + Tabs.height tabOptions) 0 filter with
                Lines = (Region.renderIn (layout size m) size.Width size.Height).Split('\n') |> List.ofArray }
      Subscribe = fun _ -> [] }
