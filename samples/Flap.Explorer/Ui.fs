/// The explorer's screen as a `Flap.Tui` program: pure (model, update, view), so it is tested with `Scripted.run`.
/// Tabs on top (Logs, Services), a filter box, then the content: the log table with a level `Picker` beside
/// it or the services table, and a status line of key hints. Tab and Shift+Tab move the focus (`Focus`), the mouse
/// clicks and wheels work, `q` quits, and `?` opens the help as an overlay (`Overlay`) that swallows every key but
/// Esc and `?`.
module Flap.Explorer.Ui

open Flap.Console
open Flap.Tui
open Flap.Explorer.Data

type Screen =
    | LogsTab
    | ServicesTab

let screens = [ LogsTab; ServicesTab ]

type Focus =
    | Filter
    | Bar
    | Levels
    | Table

/// What the UI starts with (from the command line).
type Start = { Filter: string; Level: Level option }

type Model =
    { Tabs: Tabs
      Filter: TextInput
      Focus: Focus
      Levels: Picker
      Logs: TableState
      Services: TableState
      Note: string
      /// The help overlay is open: it takes every key until it is closed.
      Help: bool
      Size: Size }

// --- components' options ---------------------------------------------------------------------------------------

let private logTable =
    Table.empty
    |> Table.column "#"
    |> Table.alignAs 0 Align.Right
    |> Table.column "Time"
    |> Table.column "Level"
    |> Table.column "Service"
    |> Table.column "Message"

let private serviceTable =
    Table.empty
    |> Table.column "Service"
    |> Table.column "Entries"
    |> Table.alignAs 1 Align.Right
    |> Table.column "Errors"
    |> Table.alignAs 2 Align.Right

let private logOptions = TableView.options (TableView.compact logTable) cells
let private serviceOptions = TableView.options (TableView.compact serviceTable) (fun (s: ServiceRow) -> [ s.Service; string s.Total; string s.Errors ])

let private levelItems: Level option list = None :: (Level.all |> List.map Some)
let private levelLabel (l: Level option) = match l with None -> "all" | Some l -> Level.name l
let private levelOptions = { Picker.options levelLabel with ShowPosition = false }

let private screenName (s: Screen) =
    match s with
    | LogsTab -> "Logs"
    | ServicesTab -> "Services"

let private tabOptions: TabsOptions<Screen> =
    { Tabs.options screenName with
        Badge =
            fun s ->
                match s with
                | LogsTab -> Some(string entries.Length)
                | ServicesTab -> Some(string services.Length)
        Rule = true }

let private filterOptions =
    { TextInput.options with
        Prompt = "/ "
        Placeholder = "type to filter, / to come back here" }

let private levelWidth = 10

/// The help text: each entry is the indent its continuation lines hang at, and the text. One key per line, so
/// a narrow terminal wraps a description under itself instead of cutting it.
let private helpEntries =
    [ 0, "Keys"
      0, ""
      13, "  Tab        move the focus (Shift+Tab goes back)"
      13, "  /          go to the filter"
      13, "  Esc        clear the filter"
      13, "  1 2        Logs, Services"
      13, "  ?          this help"
      13, "  Up Down    move in a list or table (j k as well)"
      13, "  PgUp PgDn  a page at a time"
      13, "  Home End   first, last"
      13, "  Enter      Logs: select a row. Services: show its logs"
      13, "  q          quit (Ctrl+C works too)"
      13, "  Esc or ?   close this help"
      0, ""
      0, "The mouse works too: click a tab, the filter, a level or a row; turn the wheel over a list." ]

/// The help text wrapped to `width` columns (text only, no border).
let helpLines (width: int) : string list =
    helpEntries
    |> List.collect (fun (hang, text) -> Width.wrapIndented "" (String.replicate hang " ") width text)

// --- model -------------------------------------------------------------------------------------------------------

let private screenOf (m: Model) : Screen = List.item (Tabs.active screens.Length m.Tabs) screens

let private levelOf (m: Model) : Level option =
    match Picker.current levelOptions levelItems "" m.Levels with
    | Some(_, l) -> l
    | None -> None

let private query (m: Model) : string = TextInput.text m.Filter

// The entries at the chosen level; the table's own filter then narrows them by the query.
let private visibleLogs (m: Model) : Entry list = matching (levelOf m) "" entries

// --- layout ------------------------------------------------------------------------------------------------------

let private statusLeft (m: Model) : string =
    let focus =
        match m.Focus with
        | _ when m.Help -> "help"
        | Filter -> "filter"
        | Bar -> "tabs"
        | Levels -> "levels"
        | Table -> "table"

    m.Note + "  |  " + focus

// Most important first: the narrowest terminals keep `q quit`.
let private statusHints (m: Model) : string list =
    if m.Help then [ "Esc close"; "? close" ] else [ "q quit"; "? help"; "/ filter"; "Tab focus" ]

/// The whole screen as a `Region` for `screen`: the one place the chrome and the leaves are defined. `View` draws it,
/// and the pages (`sized`) and the mouse read the box of a leaf from it with `Layout`.
let private layoutOf (look: Look) (screen: Screen) (m: Model) : Region =
    let size = m.Size
    let filter = TextInput.view filterOptions look (m.Focus = Filter) size.Width m.Filter
    let lines (f: Frame) = String.concat "\n" f.Lines

    let content: Region =
        match screen with
        | LogsTab ->
            Region.row
                1
                [ Region.leafIn "levels" (RegionSize.Fixed levelWidth) (fun w h -> lines (Picker.view levelOptions look (m.Focus = Levels) w h levelItems "" m.Levels))
                  Region.leafIn "table" RegionSize.Fill (fun w h -> lines (TableView.view logOptions look (m.Focus = Table) w h (visibleLogs m) (query m) m.Logs)) ]
        | ServicesTab ->
            Region.leafIn "table" RegionSize.Fill (fun w h -> lines (TableView.view serviceOptions look (m.Focus = Table) w h services (query m) m.Services))

    Region.column
        0
        [ Region.leaf "header" (RegionSize.Fixed 1) (fun w -> StatusLine.view look ThemeElement.Header w "Flap Explorer" [ string size.Width + "x" + string size.Height ])
          Region.leaf "tabs" (RegionSize.Fixed(Tabs.height tabOptions)) (fun w -> lines (Tabs.view tabOptions look (m.Focus = Bar) w screens m.Tabs))
          Region.leaf "filter" (RegionSize.Fixed 1) (fun _ -> filter.Lines.Head)
          content
          Region.leaf "status" (RegionSize.Fixed 1) (fun w -> StatusLine.view look ThemeElement.Info w (statusLeft m) (statusHints m)) ]

let private layout (look: Look) (m: Model) : Region = layoutOf look (screenOf m) m

let private sized (look: Look) (size: Size) (m: Model) : Model =
    let m = { m with Size = size }
    let height screen name = Layout.heightOf (layoutOf look screen m) name size

    { m with
        Logs = TableView.withHeight logOptions (height LogsTab "table") m.Logs
        Services = TableView.withHeight serviceOptions (height ServicesTab "table") m.Services
        Levels = Picker.withHeight levelOptions (height LogsTab "levels") m.Levels }

let private reset (m: Model) : Model = { m with Logs = TableView.reset m.Logs; Services = TableView.reset m.Services }

let init (look: Look) (start: Start) (size: Size) : Model =
    let levels =
        match start.Level with
        | Some l -> { Picker.empty with Cursor = 1 + (Level.all |> List.findIndex ((=) l)) }
        | None -> Picker.empty

    sized
        look
        size
        { Tabs = Tabs.empty
          Filter = TextInput.init start.Filter
          Focus = Filter
          Levels = levels
          Logs = TableView.empty
          Services = TableView.empty
          Note = "ready"
          Help = false
          Size = size }

/// The focus order on a screen (what Tab cycles through).
let private order (s: Screen) : Focus list =
    match s with
    | LogsTab -> [ Filter; Bar; Levels; Table ]
    | ServicesTab -> [ Filter; Bar; Table ]

let private ring (m: Model) : Focus list = order (screenOf m)

let private select (index: int) (m: Model) : Model =
    let m = { m with Tabs = Tabs.select index m.Tabs }
    { m with Focus = Focus.keep (ring m) Bar m.Focus; Note = screenName (screenOf m) }

// --- keys --------------------------------------------------------------------------------------------------------

let private onTable (m: Model) (p: KeyPress) : Model =
    match screenOf m with
    | LogsTab ->
        let u = TableView.update { logOptions with ViKeys = true } (visibleLogs m) (query m) p m.Logs
        let m = { m with Logs = u.State }

        match u.Outcome, TableView.current logOptions (visibleLogs m) (query m) u.State with
        | KeyOutcome.Submitted, Some(_, e) -> { m with Note = "selected #" + string e.Id + " " + e.Service + ": " + e.Message }
        | _ -> m
    | ServicesTab ->
        let u = TableView.update { serviceOptions with ViKeys = true } services (query m) p m.Services
        let m = { m with Services = u.State }

        match u.Outcome, TableView.current serviceOptions services (query m) u.State with
        | KeyOutcome.Submitted, Some(_, s) ->
            // jump to this service's logs
            reset { select 0 m with Filter = TextInput.init s.Service; Note = "logs of " + s.Service }
        | _ -> m

// The program-wide keys. They are tried only when the focus does not capture text (see `Focus.isShortcut`).
let private shortcut (p: KeyPress) (m: Model) : (Model * Cmd<unit>) option =
    if p = KeyPress.ofChar "q" then Some(m, Cmd.Quit)
    elif p = KeyPress.ofChar "/" then Some({ m with Focus = Filter }, Cmd.none)
    elif p = KeyPress.ofChar "?" then Some({ m with Help = true }, Cmd.none)
    elif p = KeyPress.ofChar "1" then Some(select 0 m, Cmd.none)
    elif p = KeyPress.ofChar "2" then Some(select 1 m, Cmd.none)
    else None

// The help overlay is modal: only Esc and ? close it, every other key, the mouse and a paste are swallowed.
let private onHelpKey (p: KeyPress) (m: Model) : Model =
    if p = KeyPress.plain KeyCode.Escape || p = KeyPress.ofChar "?" then { m with Help = false } else m

let private onKey (look: Look) (p: KeyPress) (m: Model) : Model * Cmd<unit> =
    let typed (u: Updated<TextInput>) = { m with Filter = TextInput.reveal filterOptions look m.Size.Width u.State }
    let capturing = m.Focus = Filter

    match Focus.move (ring m) m.Focus p with
    | Some f -> { m with Focus = f }, Cmd.none
    | None ->
        match (if Focus.isShortcut capturing p then shortcut p m else None) with
        | Some r -> r
        | None ->
            match m.Focus with
            | Filter ->
                let u = TextInput.update filterOptions p m.Filter

                match u.Outcome with
                | KeyOutcome.Edited -> reset (typed u), Cmd.none
                | KeyOutcome.Moved -> typed u, Cmd.none
                | KeyOutcome.Cancelled -> reset { m with Filter = TextInput.clear m.Filter }, Cmd.none
                | KeyOutcome.Submitted -> { m with Focus = Focus.next (ring m) Filter |> Option.defaultValue Filter }, Cmd.none
                | KeyOutcome.Ignored -> m, Cmd.none
            | Bar ->
                let u = Tabs.update tabOptions screens p m.Tabs
                (if u.Outcome = KeyOutcome.Edited then select u.State.Active m else m), Cmd.none
            | Levels ->
                let u = Picker.update { levelOptions with ViKeys = true } levelItems "" p m.Levels
                reset { m with Levels = u.State }, Cmd.none
            | Table -> onTable m p, Cmd.none

// --- mouse -------------------------------------------------------------------------------------------------------

let private onMouse (look: Look) (e: MouseEvent) (m: Model) : Model =
    let boxes = Region.place (layout look m) m.Size.Width m.Size.Height
    let region = layout look m
    let levelsH = Layout.heightOf region "levels" m.Size
    let tableH = Layout.heightOf region "table" m.Size

    match MouseEvent.hit "tabs" boxes e with
    | Some local ->
        let u = Tabs.updateMouse tabOptions look screens m.Size.Width local m.Tabs
        if u.Outcome = KeyOutcome.Ignored then m else select u.State.Active { m with Focus = Bar }
    | None ->
        match MouseEvent.hit "filter" boxes e with
        | Some local ->
            let u = TextInput.updateMouse filterOptions look m.Size.Width local m.Filter
            if u.Outcome = KeyOutcome.Ignored then m else { m with Filter = TextInput.reveal filterOptions look m.Size.Width u.State; Focus = Filter }
        | None ->
            match MouseEvent.hit "levels" boxes e with
            | Some local ->
                let u = Picker.updateMouse levelOptions levelItems "" levelsH local m.Levels
                if u.Outcome = KeyOutcome.Ignored then m else reset { m with Levels = u.State; Focus = Levels }
            | None ->
                match MouseEvent.hit "table" boxes e with
                | Some local ->
                    match screenOf m with
                    | LogsTab ->
                        let u = TableView.updateMouse logOptions (visibleLogs m) (query m) tableH local m.Logs
                        if u.Outcome = KeyOutcome.Ignored then m else { m with Logs = u.State; Focus = Table }
                    | ServicesTab ->
                        let u = TableView.updateMouse serviceOptions services (query m) tableH local m.Services
                        if u.Outcome = KeyOutcome.Ignored then m else { m with Services = u.State; Focus = Table }
                | None -> m

// --- program -----------------------------------------------------------------------------------------------------

/// The explorer as a program, drawn with `look` (`Context.Look`: the colour level, theme and glyphs of the run) and
/// starting from `start`.
let program (look: Look) (start: Start) : Program<Model, unit> =

    { Init = fun size -> init look start size, Cmd.none
      Update =
        fun input m ->
            match input with
            | Input.Msg() -> m, Cmd.none
            | Input.Event(Event.Resize s) -> sized look s m, Cmd.none
            | Input.Event(Event.Key p) when m.Help -> onHelpKey p m, Cmd.none
            | Input.Event(Event.Mouse _)
            | Input.Event(Event.Paste _) when m.Help -> m, Cmd.none
            | Input.Event(Event.Mouse e) -> onMouse look e m, Cmd.none
            | Input.Event(Event.Tick _) -> m, Cmd.none
            | Input.Event(Event.Paste t) when m.Focus = Filter ->
                let u = TextInput.updatePaste filterOptions t m.Filter
                reset { m with Filter = TextInput.reveal filterOptions look m.Size.Width u.State }, Cmd.none
            | Input.Event(Event.Paste _) -> m, Cmd.none
            | Input.Event(Event.Key p) -> onKey look p m
      View =
        fun size m ->
            let filter = TextInput.view filterOptions look (m.Focus = Filter) size.Width m.Filter

            let region = layout look { m with Size = size }
            let filterRow = Layout.box region "filter" size |> Option.map (fun b -> b.Row) |> Option.defaultValue 0

            let lines = (Region.renderIn region size.Width size.Height).Split('\n') |> List.ofArray

            if m.Help then
                // a modal: the box goes over the finished screen, and the cursor is hidden behind it
                Frame.ofLines (Overlay.centre size (Overlay.dialog look "Help" (size.Width - 2) (helpLines (size.Width - 6))) lines)
            else
                { Frame.shiftCursor filterRow 0 filter with Lines = lines }
      Subscribe = fun _ -> [] }
