namespace Tui.Cli.Console

open Flap.Console
open Flap.Tui
open Tui.Domain

/// The five screens, one per tab.
type Tab =
    | OverviewTab
    | TableTab
    | DeployTab
    | ManifestTab
    | GuideTab

/// What can have the keyboard focus. Each tab has its own ring of panes (see `Model.ring`).
[<RequireQualifiedAccess>]
type Pane =
    /// Overview: the list of services.
    | Services
    /// Overview: the detail of the service under the cursor.
    | Detail
    /// Table: the rows.
    | Grid
    /// Table: the filter box above the rows.
    | Filter
    /// Deploy: the form.
    | Form
    /// Deploy: the region list beside the form.
    | Regions
    /// Manifest: the document.
    | Doc
    /// Guide: the page.
    | Guide

/// A modal box over the screen: the help, a row's details, a deploy plan, about. It scrolls when it is taller than
/// the screen.
type Dialog =
    { Title: string
      Lines: string list
      /// The column a wrapped line that starts with spaces continues at (the help's descriptions wrap under
      /// themselves).
      Hang: int
      Scroll: DocView }

/// What a menu item does.
type MenuCommand =
    | Go of Tab
    | ShowFormat of ManifestFormat
    | DeploySelected
    | ShowManifest
    | ShowHelp
    | ShowAbout
    | QuitApp

/// What the UI is given: how to draw and the fleet, fixed for the run.
type Env = { Look: Look; Fleet: Service list }

/// What the UI starts with (from the command line).
type Start = { Tab: Tab }

type Model =
    { Size: Size
      Tabs: Tabs
      Focus: Pane
      Menu: MenuBar
      /// Overview's list; its cursor is the selected service everywhere (manifest, `d`, `m`).
      Services: Picker
      Detail: DocView
      Grid: TableState
      Filter: TextInput
      Form: Form
      Regions: Picker
      Doc: DocView
      /// Guide's page; its scroll position.
      Guide: DocView
      Format: ManifestFormat
      Dialog: Dialog option
      /// What the last action did, on the left of the status line.
      Note: string }

/// The components' options and the small drawing helpers the tabs share.
module Model =

    let tabs = [ OverviewTab; TableTab; DeployTab; ManifestTab; GuideTab ]

    let tabName (t: Tab) : string =
        match t with
        | OverviewTab -> "Overview"
        | TableTab -> "Table"
        | DeployTab -> "Deploy"
        | ManifestTab -> "Manifest"
        | GuideTab -> "Guide"

    /// A tab by the letter Alt opens it with: the first letter of its name.
    let tabByLetter (letter: string) : Tab option =
        tabs |> List.tryFind (fun t -> (tabName t).Substring(0, 1).ToLowerInvariant() = letter.ToLowerInvariant())

    /// The tab bar: no number keys (1-5 are the program's, whatever has the focus), a rule under it when there is
    /// room for one.
    let tabOptions (size: Size) : TabsOptions<Tab> =
        { Tabs.options tabName with
            NumberKeys = false
            Rule = size.Height >= 20 }

    let tabOf (m: Model) : Tab = List.item (Tabs.active tabs.Length m.Tabs) tabs

    /// The panes Tab and Shift+Tab move through on a tab, in screen order.
    let ring (tab: Tab) : Pane list =
        match tab with
        | OverviewTab -> [ Pane.Services; Pane.Detail ]
        | TableTab -> [ Pane.Grid; Pane.Filter ]
        | DeployTab -> [ Pane.Form; Pane.Regions ]
        | ManifestTab -> [ Pane.Doc ]
        | GuideTab -> [ Pane.Guide ]

    // ---- glyphs and colour ----------------------------------------------------------------------------------

    let styled (look: Look) (element: ThemeElement) (text: string) : string =
        if text = "" then text else Style.renderAt look.Level (Theme.styleOf element look.Theme) text

    let isAscii (look: Look) = look.Glyphs = GlyphSet.Ascii

    let statusGlyph (look: Look) (s: Status) : string =
        match s with
        | Healthy -> Symbols.glyph look.Glyphs Symbol.Success
        | Degraded -> Symbols.glyph look.Glyphs Symbol.Warning
        | Down -> Symbols.glyph look.Glyphs Symbol.Failure

    let statusElement (s: Status) : ThemeElement =
        match s with
        | Healthy -> ThemeElement.Success
        | Degraded -> ThemeElement.Warning
        | Down -> ThemeElement.Failure

    let upDown (look: Look) = if isAscii look then "Up/Down" else "↑↓"
    let leftRight (look: Look) = if isAscii look then "Left/Right" else "←→"

    /// A pane's title row: `── Services ─────` in the accent colour when the pane has the focus, muted when not, so
    /// where the keys go shows at a glance (and without colour: the focused title is in brackets).
    let titleLine (look: Look) (focused: bool) (width: int) (title: string) : string =
        let rule = if isAscii look then "-" else "─"
        let label = if focused then "[" + title + "]" else " " + title + " "
        let text = rule + rule + label
        let line = Width.truncate width text + String.replicate (max 0 (width - Width.display text)) rule
        styled look (if focused then ThemeElement.Accent else ThemeElement.Muted) line

    /// A pane: its title row (when the pane is tall enough to spare one) over the body, both named so a click on
    /// either focuses it. The body's leaf is `name`, the title's `name + "-title"`.
    let pane (look: Look) (name: string) (title: string) (focused: bool) (titled: bool) (size: RegionSize) (body: int -> int -> string) : Region =
        if titled then
            Region.column 0 [ Region.leaf (name + "-title") (RegionSize.Fixed 1) (fun w -> titleLine look focused w title); Region.leafIn name RegionSize.Fill body ]
            |> Region.sized size
        else
            Region.leafIn name size body

    let frameText (f: Frame) : string = String.concat "\n" f.Lines

    /// Whether a mouse event is inside a pane, its title row included.
    let hitsPane (name: string) (boxes: (string * RegionBox) list) (e: MouseEvent) : bool =
        boxes |> List.exists (fun (n, b) -> (n = name || n = name + "-title") && MouseEvent.isIn b e)

    let boxOf (name: string) (boxes: (string * RegionBox) list) : RegionBox =
        boxes
        |> List.tryFind (fun (n, _) -> n = name)
        |> Option.map snd
        |> Option.defaultValue { Column = 0; Row = 0; Width = 0; Height = 0 }

    let isPress (e: MouseEvent) =
        match e.Action with
        | MouseAction.Press MouseButton.Left -> MouseEvent.isPlain e
        | _ -> false

    // ---- components' options --------------------------------------------------------------------------------

    /// Overview's service list: a plain label (glyph, name, region) so the cursor row's colour is not broken.
    let serviceOptions (look: Look) : PickerOptions<Service> =
        // the glyphs differ in width in ASCII (`OK`, `!`, `x`): pad them so the names line up
        let glyphWidth = Status.all |> List.map (fun st -> Width.display (statusGlyph look st)) |> List.max
        { Picker.options (fun s -> Width.pad Align.Left glyphWidth (statusGlyph look s.Status) + " " + s.Name.PadRight 10 + " " + s.Region) with
            ViKeys = true }

    let detailOptions: DocViewOptions = { DocView.options with ViKeys = true }

    let private gridTable: Table =
        Browse.columns
        |> List.fold (fun t c -> Table.column (Browse.columnName c) t) Table.empty
        |> Table.alignAs 3 Align.Right

    /// The table: several rows can be chosen, sortable with the domain's order for each column.
    let gridOptions: TableViewOptions<Service> =
        { TableView.options (TableView.compact gridTable) (fun s -> Browse.columns |> List.map (fun c -> Browse.cell c s)) with
            Multi = true
            ViKeys = true
            Compare = Some(fun i a b -> Browse.compareBy (List.item i Browse.columns) a b) }

    let filterOptions: TextInputOptions =
        { TextInput.options with
            Prompt = "/ "
            Placeholder = "press / to filter" }

    let regionOptions: PickerOptions<string> =
        { Picker.options id with
            Multi = true
            ViKeys = true
            ShowPosition = false
            EscClears = false }

    let docOptions: DocViewOptions = { DocView.options with ViKeys = true }

    let formatOptions: TabsOptions<ManifestFormat> =
        { Tabs.options Manifest.formatName with NumberKeys = false }

    let formats = [ Yaml; Json ]

    /// The model with a dialog open over the screen, at its top.
    let openDialog (title: string) (lines: string list) (m: Model) : Model =
        { m with Dialog = Some { Title = title; Lines = lines; Hang = 0; Scroll = DocView.empty } }

    // ---- the selected service -------------------------------------------------------------------------------

    /// The service under Overview's cursor: the one `m`, `d` and the manifest act on.
    let selected (env: Env) (m: Model) : Service =
        match Picker.current (serviceOptions env.Look) env.Fleet "" m.Services with
        | Some(_, s) -> s
        | None -> List.head env.Fleet

    /// Move the selection to a service (by its index in the fleet).
    let select (index: int) (m: Model) : Model =
        { m with
            Services = { m.Services with Cursor = index; Top = None }
            Detail = DocView.empty
            Doc = DocView.empty }
