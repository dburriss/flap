/// The fleet console as a `Flap.Tui` program: pure (init, update, view), so it is tested with `Scripted.run`.
///
/// A menu bar, the tab bar, the active tab's content and a status line. Keys go, in order: to an open dialog, to an
/// open menu, to the menu's own keys (F10, Alt+F/V/H), Alt+letter for a tab, Tab and Shift+Tab between the tab's
/// panes, the program's shortcuts (`q`, `?`, `1`-`5`, `/`, `d`, `m`; not while typing in a field, see
/// `Focus.isShortcut`), and last to the focused pane through its tab (`Overview`, `TableTab`, `DeployTab`,
/// `ManifestTab`, `GuideTab`). The mouse goes to an open dialog or menu, then to whatever is under it.
module Tui.Cli.Console.Ui

open Flap.Console
open Flap.Tui
open Tui.Domain
open Tui.Cli.Console.Model

// ---- menu -----------------------------------------------------------------------------------------------------

let menus: Menu<MenuCommand> list =
    [ MenuBar.menu
          "File"
          [ MenuBar.itemWithHint "Deploy selected" "d" DeploySelected
            MenuBar.itemWithHint "Show manifest" "m" ShowManifest
            MenuBar.separator
            MenuBar.itemWithHint "Quit" "q" QuitApp ]
      MenuBar.menu
          "View"
          [ MenuBar.itemWithHint "Overview" "1" (Go OverviewTab)
            MenuBar.itemWithHint "Table" "2" (Go TableTab)
            MenuBar.itemWithHint "Deploy" "3" (Go DeployTab)
            MenuBar.itemWithHint "Manifest" "4" (Go ManifestTab)
            MenuBar.itemWithHint "Guide" "5" (Go GuideTab)
            MenuBar.separator
            MenuBar.item "Manifest as YAML" (ShowFormat Yaml)
            MenuBar.item "Manifest as JSON" (ShowFormat Json) ]
      MenuBar.menu "Help" [ MenuBar.itemWithHint "Keys" "?" ShowHelp; MenuBar.item "About" ShowAbout ] ]

// ---- help -----------------------------------------------------------------------------------------------------

/// The help text: one key per line, so a narrow dialog wraps a description under itself.
let helpLines (look: Look) : string list =
    let section (title: string) = styled look ThemeElement.Header title
    let key (k: string) (text: string) = "  " + styled look ThemeElement.Accent (k.PadRight 11) + text
    let ud = upDown look
    let lr = leftRight look

    [ section "Anywhere"
      key "q" "quit (Ctrl+C always quits)"
      key "?" "this help"
      key "1-5" "switch tab (or Alt+O, Alt+T, Alt+D, Alt+M, Alt+G, or click a tab)"
      key "Tab" "next pane (Shift+Tab goes back)"
      key "Esc" "back out one level"
      key "F10" "the menu (or Alt+F, Alt+V, Alt+H, or click it)"
      key "d" "deploy the selected service (on Table: the chosen rows)"
      key "m" "show the selected service's manifest"
      key "/" "filter the table"
      ""
      section "Overview"
      key (ud + " j k") "choose a service; the detail follows"
      key "Enter" "go to the detail (Esc comes back)"
      ""
      section "Table"
      key "< >" "sort by the previous or next column (or click a header)"
      key "r" "reverse the sort"
      key "Space" "choose a row; Ctrl+A all, Esc clears"
      key "Enter" "the row's details"
      ""
      section "Deploy"
      key "Tab" "services, version, canary, regions, Deploy, Cancel"
      key "Space" "tick the checkbox or a region"
      key "Enter" "on Deploy: check the request and show the plan"
      key "Esc" "leave a text field"
      ""
      section "Manifest"
      key "f" "switch between YAML and JSON (or click it)"
      key lr "the previous or next service"
      key "PgUp PgDn" "scroll a page (Home, End, the wheel)"
      ""
      section "Guide"
      key (ud + " j k") "scroll the page (PgUp PgDn, Home, End, the wheel)"
      ""
      "The mouse works everywhere: click a tab, a pane, a row, a header, a field, a button or a menu; the wheel scrolls what is under it." ]

let private aboutLines (env: Env) : string list =
    let s = Browse.summary env.Fleet

    [ styled env.Look ThemeElement.Header "Fleet console"
      ""
      "A demo plugin for flap-demo, built with Flap.Tui."
      "The fleet is made up and the same every run: "
      + string s.Total + " services, " + string s.Healthy + " healthy, " + string s.Degraded + " degraded, " + string s.Down + " down."
      ""
      styled env.Look ThemeElement.Muted "Enter or Esc closes." ]

// ---- dialog geometry ------------------------------------------------------------------------------------------

/// Where a dialog is drawn and how: its box (border included), the text area inside, and the document view of its
/// lines (scrolling when they do not fit between the menu bar and the status line).
type private DialogGeometry =
    { Row: int
      Column: int
      Width: int
      Inner: RegionBox
      Options: DocViewOptions
      /// The lines wrapped to the text area (less the scrollbar's column when it scrolls).
      Rows: string list }

// A dialog's lines wrapped to `width`: a line that starts with spaces continues at the dialog's `Hang`.
let private wrapDialog (d: Dialog) (width: int) : string list =
    d.Lines
    |> List.collect (fun line ->
        let plain = Width.stripAnsi line
        let hang = if plain.StartsWith " " && d.Hang < width / 2 then String.replicate d.Hang " " else ""
        if plain.Trim() = "" then [ line ] else Width.wrapIndented "" hang (max 1 width) line)

let private dialogGeometry (size: Size) (d: Dialog) : DialogGeometry =
    let widest = d.Lines |> List.fold (fun w l -> max w (Width.display l)) (Width.display d.Title + 4)
    let width = if size.Width < 24 then max 5 size.Width else max 24 (min (size.Width - 2) (widest + 4))
    let inner = max 1 (width - 4)
    let room = max 1 (size.Height - 4)
    let flat = wrapDialog d inner
    let scrolls = List.length flat > room
    let rowsOf = if scrolls then wrapDialog d (inner - 1) else flat
    let options = { DocView.options with ViKeys = true; Wrap = false; Scrollbar = scrolls }
    let rows = if scrolls then room else max 1 (List.length rowsOf)
    let boxHeight = rows + 2
    let row = max 0 (min (1 + max 0 ((size.Height - 2 - boxHeight) / 2)) (size.Height - boxHeight))
    let column = max 0 ((size.Width - width) / 2)

    { Row = row
      Column = column
      Width = width
      Inner = { Row = row + 1; Column = column + 2; Width = inner; Height = rows }
      Options = options
      Rows = rowsOf }

let private dialogBox (look: Look) (size: Size) (d: Dialog) : int * int * string list =
    let g = dialogGeometry size d
    let body = DocView.view g.Options look true g.Inner.Width g.Inner.Height g.Rows d.Scroll

    let title =
        if g.Options.Scrollbar then
            let p = DocView.position g.Options g.Inner.Width g.Inner.Height g.Rows d.Scroll
            d.Title + " " + string (p.First + 1) + "-" + string (p.First + p.Shown) + "/" + string p.Total
        else
            d.Title

    g.Row, g.Column, Overlay.dialog look title g.Width body.Lines

// ---- layout ---------------------------------------------------------------------------------------------------

let private contentOf (env: Env) (m: Model) (width: int) (height: int) : Region =
    match tabOf m with
    | OverviewTab -> Overview.region env m width height
    | TableTab -> TableTab.region env m width height
    | DeployTab -> DeployTab.region env m width height
    | ManifestTab -> ManifestTab.region env m width height
    | GuideTab -> GuideTab.region env m width height

/// Whether the focus is in a text field, so `q`, digits and letters are text there.
let capturesText (env: Env) (m: Model) : bool =
    m.Focus = Pane.Filter || DeployTab.capturesText env m

/// The status line's hints: the program's two most important first (unless typing in a field, where `q` is a
/// letter), then what the focused pane's keys do, then the rest of the program's.
let hints (env: Env) (m: Model) : string list =
    let look = env.Look

    match m.Dialog with
    | Some _ -> [ "Esc close"; upDown look + " scroll" ]
    | None when MenuBar.isOpen m.Menu -> MenuBar.hints look m.Menu
    | None ->
        let own =
            match tabOf m with
            | OverviewTab -> Overview.hints env m
            | TableTab -> TableTab.hints env m
            | DeployTab -> DeployTab.hints env m
            | ManifestTab -> ManifestTab.hints env m
            | GuideTab -> GuideTab.hints env m

        if capturesText env m then
            own
        else
            StatusLine.merge (StatusLine.merge [ "q quit"; "? help" ] own) [ "Tab pane"; "1-5 tab"; "F10 menu" ]

let private statusLine (env: Env) (m: Model) (width: int) : string =
    let all = hints env m
    // the note gives way to the hints: it never takes the room of the first two (`q quit` and `? help` always
    // show), and it takes at most a third of the line when the hints want more
    let essential = String.concat "  " (List.truncate 2 all)
    let wanted = Width.display (String.concat "  " all)
    let room = min (width - 4 - Width.display essential) (max (width / 3) (width - 4 - wanted))
    let ellipsis = Symbols.glyph env.Look.Glyphs Symbol.Ellipsis
    let note = if Width.display m.Note > room then Width.truncateWith ellipsis (max 0 room) m.Note else m.Note
    StatusLine.view env.Look ThemeElement.Info width note all

/// The whole screen as a `Region`: the one place the chrome and the panes are placed. `view` draws it, and the
/// mouse and the panes' sizes read the boxes of its leaves (`Region.place`).
let layout (env: Env) (m: Model) : Region =
    let look = env.Look
    let size = m.Size
    let tabOpts = tabOptions size
    let contentHeight = max 0 (size.Height - 2 - Tabs.height tabOpts)

    Region.column
        0
        [ Region.leaf "menu" (RegionSize.Fixed MenuBar.height) (fun w -> frameText (MenuBar.view look w menus m.Menu))
          Region.leaf "tabs" (RegionSize.Fixed(Tabs.height tabOpts)) (fun w -> frameText (Tabs.view tabOpts look true w tabs m.Tabs))
          contentOf env m size.Width contentHeight
          Region.leaf "status" (RegionSize.Fixed 1) (statusLine env m) ]

let private boxes (env: Env) (m: Model) : (string * RegionBox) list =
    Region.place (layout env m) m.Size.Width m.Size.Height

// The pages of the lists and the table follow their boxes (each tab's, whichever is shown).
let private resized (env: Env) (size: Size) (m: Model) : Model =
    let m = { m with Size = size }
    let on (tab: Tab) = boxes env { m with Tabs = Tabs.select (List.findIndex ((=) tab) tabs) m.Tabs }
    m |> Overview.sized env (on OverviewTab) |> TableTab.sized (on TableTab)

// ---- actions --------------------------------------------------------------------------------------------------

/// Show a tab with the focus on its content (Deploy: on the Deploy button, so the program's keys still work).
let private enter (tab: Tab) (m: Model) : Model =
    let m = { m with Tabs = Tabs.select (List.findIndex ((=) tab) tabs) m.Tabs; Focus = List.head (ring tab) }
    if tab = DeployTab then { m with Form = Form.focusOn "deploy" m.Form } else m

let private switchTo (env: Env) (tab: Tab) (m: Model) : Model =
    let note =
        match tab with
        | OverviewTab -> "Overview"
        | TableTab -> "Table: Space chooses rows, d deploys them"
        | DeployTab -> "Deploy: Tab or click a field to change it"
        | ManifestTab -> "manifest of " + (selected env m).Name
        | GuideTab -> "Guide: how to use the console"

    { enter tab m with Note = note }

let private help (env: Env) (m: Model) : Model =
    { m with
        Dialog = Some { Title = "Help"; Lines = helpLines env.Look; Hang = 13; Scroll = DocView.empty }
        Note = "help" }

let private deploy (env: Env) (m: Model) : Model =
    let targets =
        match tabOf m with
        | TableTab -> TableTab.targets env m
        | _ -> [ selected env m ]

    match targets with
    | [] -> { m with Note = "nothing to deploy" }
    | _ ->
        let names = targets |> List.map (fun s -> s.Name) |> String.concat ", "
        { enter DeployTab (DeployTab.prefill env targets m) with Note = "deploy " + names + ": check it and press Deploy" }

let private manifest (env: Env) (m: Model) : Model =
    let m =
        match tabOf m with
        | TableTab ->
            match TableTab.current env m with
            | Some s -> select (List.findIndex ((=) s) env.Fleet) m
            | None -> m
        | _ -> m

    switchTo env ManifestTab m

let private runCommand (env: Env) (command: MenuCommand) (m: Model) : Model * Cmd<unit> =
    match command with
    | Go tab -> switchTo env tab m, Cmd.none
    | ShowFormat f -> { switchTo env ManifestTab m with Format = f; Doc = DocView.empty; Note = "manifest as " + Manifest.formatName f }, Cmd.none
    | DeploySelected -> deploy env m, Cmd.none
    | ShowManifest -> manifest env m, Cmd.none
    | ShowHelp -> help env m, Cmd.none
    | ShowAbout -> { openDialog "About" (aboutLines env) m with Note = "about" }, Cmd.none
    | QuitApp -> m, Cmd.Quit

// ---- keys -----------------------------------------------------------------------------------------------------

// The program-wide keys, tried only when the focus does not capture text (see `Focus.isShortcut`).
let private shortcut (env: Env) (p: KeyPress) (m: Model) : (Model * Cmd<unit>) option =
    let tabAt (i: int) = List.item i tabs

    match p.Code with
    | KeyCode.Char c when not p.Ctrl && not p.Alt ->
        match c with
        | "q" -> Some(m, Cmd.Quit)
        | "?" -> Some(help env m, Cmd.none)
        | "1"
        | "2"
        | "3"
        | "4"
        | "5" -> Some(switchTo env (tabAt (int c.[0] - int '1')) m, Cmd.none)
        | "/" -> Some({ enter TableTab m with Focus = Pane.Filter; Note = "type to filter, Enter or Esc to go back to the rows" }, Cmd.none)
        | "d" when tabOf m <> DeployTab -> Some(deploy env m, Cmd.none)
        | "m" -> Some(manifest env m, Cmd.none)
        | _ -> None
    | _ -> None

let private onDialogKey (env: Env) (p: KeyPress) (m: Model) (d: Dialog) : Model =
    let closes =
        p = KeyPress.plain KeyCode.Escape
        || p = KeyPress.plain KeyCode.Enter
        || p = KeyPress.ofChar "q"
        || (p = KeyPress.ofChar "?" && d.Title = "Help")

    if closes then
        { m with Dialog = None }
    else
        let g = dialogGeometry m.Size d
        let u = DocView.update g.Options g.Inner.Width g.Inner.Height g.Rows p d.Scroll
        { m with Dialog = Some { d with Scroll = u.State } }

let private onPaneKey (env: Env) (p: KeyPress) (m: Model) : Model =
    let b = boxes env m

    match tabOf m with
    | OverviewTab -> Overview.onKey env b p m
    | TableTab -> TableTab.onKey env p m
    | DeployTab -> DeployTab.onKey env b p m
    | ManifestTab -> ManifestTab.onKey env b p m
    | GuideTab -> GuideTab.onKey env b p m

let onKey (env: Env) (p: KeyPress) (m: Model) : Model * Cmd<unit> =
    match m.Dialog with
    | Some d -> onDialogKey env p m d, Cmd.none
    | None when MenuBar.isOpen m.Menu ->
        let u = MenuBar.update menus p m.Menu
        let m = { m with Menu = u.State }

        match u.Outcome, MenuBar.current menus u.State with
        | KeyOutcome.Submitted, Some command -> runCommand env command m
        | _ -> m, Cmd.none
    | None ->
        let opened = MenuBar.update menus p m.Menu

        if opened.Outcome <> KeyOutcome.Ignored then
            { m with Menu = opened.State }, Cmd.none
        else
            match p.Code with
            | KeyCode.Char c when p.Alt && not p.Ctrl && (tabByLetter c).IsSome -> switchTo env (tabByLetter c).Value m, Cmd.none
            | _ ->
                // Deploy moves its own focus: the regions list sits between the form's fields and its buttons
                let moved = if tabOf m = DeployTab then None else Focus.move (ring (tabOf m)) m.Focus p

                match moved with
                | Some pane -> { m with Focus = pane }, Cmd.none
                | None ->
                    match (if Focus.isShortcut (capturesText env m) p then shortcut env p m else None) with
                    | Some r -> r
                    | None -> onPaneKey env p m, Cmd.none

// ---- mouse ----------------------------------------------------------------------------------------------------

let private onDialogMouse (e: MouseEvent) (m: Model) (d: Dialog) : Model =
    let g = dialogGeometry m.Size d
    let outer = { Row = g.Row; Column = g.Column; Width = g.Width; Height = g.Inner.Height + 2 }

    match e.Action with
    | MouseAction.WheelUp
    | MouseAction.WheelDown ->
        let local = { e with Row = 0; Column = 0 }
        let u = DocView.updateMouse g.Options g.Inner.Width g.Inner.Height g.Rows local d.Scroll
        { m with Dialog = Some { d with Scroll = u.State } }
    | MouseAction.Press MouseButton.Left when not (MouseEvent.isIn outer e) -> { m with Dialog = None }
    | _ ->
        match MouseEvent.within g.Inner e with
        | Some local ->
            let u = DocView.updateMouse g.Options g.Inner.Width g.Inner.Height g.Rows local d.Scroll
            { m with Dialog = Some { d with Scroll = u.State } }
        | None -> m

let onMouse (env: Env) (e: MouseEvent) (m: Model) : Model * Cmd<unit> =
    let look = env.Look

    match m.Dialog with
    | Some d -> onDialogMouse e m d, Cmd.none
    | None ->
        let b = boxes env m
        let menuWidth = m.Size.Width

        if MenuBar.isOpen m.Menu || (MouseEvent.hit "menu" b e).IsSome then
            let u = MenuBar.updateMouse look menuWidth menus e m.Menu
            let m = { m with Menu = u.State }

            match u.Outcome, MenuBar.current menus u.State with
            | KeyOutcome.Submitted, Some command -> runCommand env command m
            | _ -> m, Cmd.none
        else
            match MouseEvent.hit "tabs" b e with
            | Some local ->
                let u = Tabs.updateMouse (tabOptions m.Size) look tabs m.Size.Width local m.Tabs

                if u.Outcome = KeyOutcome.Edited then
                    switchTo env (List.item u.State.Active tabs) m, Cmd.none
                else
                    m, Cmd.none
            | None ->
                match tabOf m with
                | OverviewTab -> Overview.onMouse env b e m, Cmd.none
                | TableTab -> TableTab.onMouse env b e m, Cmd.none
                | DeployTab -> DeployTab.onMouse env b e m, Cmd.none
                | ManifestTab -> ManifestTab.onMouse env b e m, Cmd.none
                | GuideTab -> GuideTab.onMouse env b e m, Cmd.none

// ---- paste ----------------------------------------------------------------------------------------------------

let private onPaste (env: Env) (text: string) (m: Model) : Model =
    match m.Focus with
    | Pane.Filter when m.Dialog.IsNone && not (MenuBar.isOpen m.Menu) ->
        let u = TextInput.updatePaste filterOptions text m.Filter
        { m with Filter = u.State; Grid = TableView.reset m.Grid }
    | Pane.Form when m.Dialog.IsNone && not (MenuBar.isOpen m.Menu) ->
        let u = Form.updatePaste (DeployTab.formOptions env (DeployTab.regionsOf m)) text m.Form
        { m with Form = u.State }
    | _ -> m

// ---- program --------------------------------------------------------------------------------------------------

/// The first model: the selection on the first service, the deploy form filled in for it, the start tab shown.
let init (env: Env) (start: Start) (size: Size) : Model =
    let s = Browse.summary env.Fleet

    let note =
        string s.Total + " services: " + string s.Healthy + " healthy, " + string s.Degraded + " degraded, " + string s.Down + " down"

    { Size = size
      Tabs = Tabs.empty
      Focus = Pane.Services
      Menu = MenuBar.empty
      Services = Picker.empty
      Detail = DocView.empty
      Grid = TableView.empty
      Filter = TextInput.empty
      Form = Form.init (DeployTab.formOptions env [])
      Regions = Picker.empty
      Doc = DocView.empty
      Guide = DocView.empty
      Format = Yaml
      Dialog = None
      Note = note }
    |> DeployTab.prefill env (List.truncate 1 env.Fleet)
    |> enter start.Tab
    |> resized env size

let view (env: Env) (size: Size) (m: Model) : Frame =
    let m = { m with Size = size }
    let b = boxes env m
    let lines = (Region.renderIn (layout env m) size.Width size.Height).Split('\n') |> List.ofArray
    let lines = MenuBar.overlay env.Look size 0 menus m.Menu lines

    match m.Dialog with
    | Some d ->
        let row, column, box = dialogBox env.Look size d
        Frame.ofLines (Overlay.at size row column box lines)
    | None when MenuBar.isOpen m.Menu -> Frame.ofLines lines
    | None ->
        let cursor =
            match m.Focus with
            | Pane.Filter ->
                let box = boxOf "filter" b
                (TextInput.view filterOptions env.Look true box.Width m.Filter).Cursor
                |> Option.map (fun c -> { Row = c.Row + box.Row; Column = c.Column + box.Column })
            | Pane.Form -> DeployTab.cursor env b m
            | _ -> None

        { Lines = lines; Cursor = cursor }

/// The console as a program, drawn with `env.Look`.
let program (env: Env) (start: Start) : Program<Model, unit> =
    Program.ofEvents
        (fun size -> init env start size, Cmd.none)
        (fun ev m ->
            match ev with
            | Event.Resize s -> resized env s m, Cmd.none
            | Event.Key p -> onKey env p m
            | Event.Mouse e -> onMouse env e m
            | Event.Paste text -> onPaste env text m, Cmd.none
            | Event.Tick _ -> m, Cmd.none)
        (view env)
