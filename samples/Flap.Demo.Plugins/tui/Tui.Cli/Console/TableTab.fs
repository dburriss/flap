/// Tab 2: the fleet as a sortable table with a filter box and several rows to choose. Its layout, keys, mouse and
/// hints, in one place.
module Tui.Cli.Console.TableTab

open Flap.Console
open Flap.Tui
open Tui.Domain
open Tui.Cli.Console.Model

let private query (m: Model) : string = TextInput.text m.Filter

let private shownRows (env: Env) (m: Model) = TableView.rows gridOptions env.Fleet (query m) m.Grid

/// The row under the cursor, if any row is shown.
let current (env: Env) (m: Model) : Service option =
    TableView.current gridOptions env.Fleet (query m) m.Grid |> Option.map snd

/// What `d` deploys from this tab: the chosen rows, or the row under the cursor when none are chosen.
let targets (env: Env) (m: Model) : Service list =
    match TableView.chosen env.Fleet m.Grid with
    | [] -> current env m |> Option.toList
    | chosen -> chosen

let private sortText (look: Look) (m: Model) : string =
    match m.Grid.Sort with
    | Some s ->
        let mark =
            match isAscii look, s.Descending with
            | true, false -> "^"
            | true, true -> "v"
            | false, false -> "▲"
            | false, true -> "▼"

        "sorted by " + Browse.columnName (List.item s.Column Browse.columns) + " " + mark
    | None -> "not sorted"

/// The line under the rows: what is chosen, what is shown, how it is sorted.
let countLine (env: Env) (m: Model) : string =
    let look = env.Look
    let sep = if isAscii look then " | " else " · "
    let chosen = Set.count m.Grid.Chosen
    let shown = List.length (shownRows env m)
    let total = List.length env.Fleet

    let chosenText =
        if chosen = 0 then
            styled look ThemeElement.Muted "none chosen"
        else
            styled look ThemeElement.Accent (string chosen + " chosen")

    chosenText + styled look ThemeElement.Muted (sep + string shown + " of " + string total + " shown" + sep + sortText look m)

/// The tab's content: the filter box, the rows, the count line (when there is room for it).
let region (env: Env) (m: Model) (_: int) (height: int) : Region =
    let look = env.Look
    let gridFocused = m.Focus = Pane.Grid
    let filterFocused = m.Focus = Pane.Filter

    Region.column
        0
        [ Region.leaf "filter" (RegionSize.Fixed 1) (fun w -> frameText (TextInput.view filterOptions look filterFocused w m.Filter))
          Region.leafIn "grid" RegionSize.Fill (fun w h -> frameText (TableView.view gridOptions look gridFocused w h env.Fleet (query m) m.Grid))
          if height >= 5 then
              Region.leaf "count" (RegionSize.Fixed 1) (fun w -> Width.truncate w (countLine env m)) ]

/// The table's page follows its box.
let sized (boxes: (string * RegionBox) list) (m: Model) : Model =
    { m with Grid = TableView.withHeight gridOptions (boxOf "grid" boxes).Height m.Grid }

/// The detail of a row, as a dialog.
let private showRow (env: Env) (s: Service) (m: Model) : Model =
    let sep = if isAscii env.Look then " - " else " · "
    let lines = Overview.detailLines env.Look s
    // the detail's last line names the keys of the Overview; in the dialog, say how to close it
    let lines = List.take (List.length lines - 1) lines @ [ styled env.Look ThemeElement.Muted ("Enter or Esc closes" + sep + "m manifest" + sep + "d deploy") ]
    { openDialog s.Name lines m with Note = s.Name + ": details" }

let private sortNote (env: Env) (m: Model) : Model = { m with Note = sortText env.Look m }

/// The keys of the focused pane (the program's own keys were tried first).
let onKey (env: Env) (p: KeyPress) (m: Model) : Model =
    match m.Focus with
    | Pane.Filter ->
        let u = TextInput.update filterOptions p m.Filter

        match u.Outcome with
        | KeyOutcome.Edited -> { m with Filter = u.State; Grid = TableView.reset m.Grid }
        | KeyOutcome.Submitted
        | KeyOutcome.Cancelled ->
            let shown = List.length (shownRows env m)
            let note = if query m = "" then "filter closed" else "filter \"" + query m + "\": " + string shown + " shown"
            { m with Focus = Pane.Grid; Note = note }
        | _ -> { m with Filter = u.State }
    | _ ->
        let before = m.Grid
        let u = TableView.update gridOptions env.Fleet (query m) p m.Grid
        let m = { m with Grid = u.State }

        match u.Outcome with
        | KeyOutcome.Submitted ->
            match current env m with
            | Some s -> showRow env s m
            | None -> { m with Note = "no row to show" }
        | KeyOutcome.Cancelled when query m <> "" -> { m with Filter = TextInput.empty; Grid = TableView.reset m.Grid; Note = "filter cleared" }
        | KeyOutcome.Cancelled -> { m with Note = "nothing to close (q quits)" }
        | KeyOutcome.Edited when before.Sort <> u.State.Sort -> sortNote env m
        | KeyOutcome.Edited when Set.isEmpty u.State.Chosen && not (Set.isEmpty before.Chosen) -> { m with Note = "choice cleared" }
        | _ -> m

/// A click focuses what it lands on: the filter box, a row (a second click on the row under the cursor opens it),
/// a checkbox (toggles it) or a header (sorts by it). The wheel scrolls the rows.
let onMouse (env: Env) (boxes: (string * RegionBox) list) (e: MouseEvent) (m: Model) : Model =
    let look = env.Look

    match MouseEvent.hit "filter" boxes e with
    | Some local when isPress e ->
        let box = boxOf "filter" boxes
        let u = TextInput.updateMouse filterOptions look box.Width local m.Filter
        { m with Filter = u.State; Focus = Pane.Filter }
    | Some _ -> m
    | None ->
        match MouseEvent.hit "grid" boxes e with
        | Some local ->
            let box = boxOf "grid" boxes
            let before = m.Grid
            let wasFocused = m.Focus = Pane.Grid
            let u = TableView.updateMouse gridOptions look box.Width box.Height env.Fleet (query m) local m.Grid
            let m = { m with Grid = u.State; Focus = (if isPress e then Pane.Grid else m.Focus) }

            match u.Outcome with
            | KeyOutcome.Edited when before.Sort <> u.State.Sort -> sortNote env m
            | KeyOutcome.Moved when isPress e && before.Cursor = u.State.Cursor && wasFocused ->
                match current env m with
                | Some s -> showRow env s m
                | None -> m
            | _ -> m
        | None -> m

/// What the keys do now, for the status line.
let hints (env: Env) (m: Model) : string list =
    match m.Focus with
    | Pane.Filter -> [ "Enter done"; "Esc done" ] @ TextInput.hints filterOptions env.Look
    | _ -> [ "Enter open"; "Space choose"; "< > sort"; "r reverse"; "/ filter"; "d deploy" ]
