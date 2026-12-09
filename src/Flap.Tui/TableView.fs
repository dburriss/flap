namespace Flap.Tui

open Flap.Console

/// How a table view behaves and what it shows. The rows are not here: the parent owns them and passes them to
/// `update` and `view`.
type TableViewOptions<'a> =
    {
        /// The table's columns, alignment, widths, border, header and padding. The view owns the rest: it sets the
        /// rows, and clears the title, caption, footer and row separators and makes every column `Truncate`, so a
        /// row is always one line. A parent that wants a title or caption draws it as its own `Region` leaf.
        /// `Border.markdown` is not meaningful here. A boxed border spends 4 lines on chrome; a TUI table is usually
        /// better off with `TableView.compact` (2 lines) or `Border.none` (1).
        Table: Table
        /// The display text of each cell of a row, in column order (missing cells are empty, extra ones dropped).
        Cells: 'a -> string list
        /// What the filter query is matched against (see `Viewport.filter`). `TableView.options` joins all the
        /// cells with a space, so a query matches any cell.
        Filter: 'a -> string
        /// Several rows can be chosen (Space, Ctrl+A, Ctrl+D) instead of one.
        Multi: bool
        /// Up and Down go from one end to the other (see `PickerOptions.Wrap`).
        Wrap: bool
        /// `j` and `k` move like Down and Up. The parent turns this on only when no text input has focus.
        ViKeys: bool
        /// Show `3/120` under the rows when the table is longer than its height.
        ShowPosition: bool
        /// How many rows a turn of the mouse wheel moves the cursor by (see `TableView.updateMouse`).
        WheelStep: int
        /// Multi only: Escape first clears the chosen rows (`Edited`) and reports `Cancelled` only when none are
        /// chosen.
        EscClears: bool
    }

/// The state of a table view. It is a `Picker`: the cursor (an index into the *filtered* rows), the chosen rows
/// (indices into the *original* list) and the page size PageUp and PageDown move by. A table has no state of its
/// own, so the keys and the selection are the list's, unchanged.
type TableState = Picker

/// A scrollable, selectable table of rows, with an optional filter query. Pure; compiles under Fable. It follows
/// the component conventions (`Component.fs`) and reuses `Picker` for the state, the keys and the selection:
/// see `Picker` for the keys (Up, Down, Ctrl+P, Ctrl+N, PageUp, PageDown, Home, End, Enter, Escape, and for
/// `Multi` Space, Ctrl+A and Ctrl+D). Left and Right are `Ignored`: a table wider than its width is truncated
/// column by column, never scrolled sideways. The parent owns the rows and the query (typically from a
/// `TextInput` it also owns) and passes both in; after the query changes it calls `TableView.reset`, and when the
/// height is known or changes it calls `TableView.withPage (TableView.pageOf options height)`.
///
/// Column widths are decided from *all* the rows given, not from the rows in view, so they do not change when
/// you scroll or filter. That costs one pass over the rows (measuring each cell) per `view`, about 25 ms for
/// 100 000 rows of five cells; only the visible window is laid out. A parent with a very large table can cap a
/// column with `Table.maxWidth`. Sorting is the parent's: sort the list before passing it (the chosen rows are
/// positions in that list, so sort while nothing is chosen). Not covered: sideways scrolling, sorting, wrapped
/// rows, a title, caption or totals row inside the component, highlighting the matched text, clicking a checkbox. Mouse input is `updateMouse`.
[<RequireQualifiedAccess>]
module TableView =

    /// The table with the chrome a TUI can afford: no frame, the header in the theme's `Header` style and one rule
    /// under it (`Border.minimal`), so the table spends 2 lines above its rows instead of the 4 a boxed border
    /// takes (top border, header, rule, bottom border). The rule keeps the header distinct without colour. Pass
    /// the result to `options`: `TableView.options (TableView.compact table) cells`. The columns, alignment and
    /// widths are the table's own; `Border.none` (1 line, header only) is one `Table.border` away.
    let compact (table: Table) : Table = table |> Table.border Border.minimal

    /// Single choice, clamped at the ends, no vi keys, with a position footer, Escape always cancels. The filter
    /// matches any cell.
    let options (table: Table) (cells: 'a -> string list) : TableViewOptions<'a> =
        { Table = table
          Cells = cells
          Filter = fun item -> cells item |> List.map Width.stripAnsi |> String.concat " "
          Multi = false
          Wrap = false
          ViKeys = false
          ShowPosition = true
          WheelStep = 3
          EscClears = true }

    /// Nothing chosen, the cursor on the first row, a page of 10 until the parent sets one.
    let empty: TableState = Picker.empty

    /// The state with the cursor on the first row: call it when the filter query changed.
    let reset (state: TableState) : TableState = Picker.reset state

    /// The state with this page size (at least 1).
    let withPage (page: int) (state: TableState) : TableState = Picker.withPage page state

    /// The state with nothing chosen.
    let clearChosen (state: TableState) : TableState = Picker.clearChosen state

    let private pickerOptions (options: TableViewOptions<'a>) : PickerOptions<'a> =
        { Label = options.Filter
          Multi = options.Multi
          Wrap = options.Wrap
          ViKeys = options.ViKeys
          ShowPosition = options.ShowPosition
          WheelStep = options.WheelStep
          EscClears = options.EscClears }

    /// The row under the cursor, as its index in the full list and the item, or `None` when no row is shown.
    let current (options: TableViewOptions<'a>) (items: 'a list) (query: string) (state: TableState) : (int * 'a) option =
        Picker.current (pickerOptions options) items query state

    /// The chosen rows, in list order (also those the query hides).
    let chosen (items: 'a list) (state: TableState) : 'a list = Picker.chosen items state

    /// Give the table a key. The parent sends keys only to the table when it has focus.
    let update
        (options: TableViewOptions<'a>)
        (items: 'a list)
        (query: string)
        (press: KeyPress)
        (state: TableState)
        : Updated<TableState> =
        Picker.update (pickerOptions options) items query press state

    // ---- layout ---------------------------------------------------------------------------------------------

    // The table as the view draws it: no rows, no title, caption, footer or separators, one line per row.
    let private core (table: Table) : Table =
        { table with
            Rows = []
            Values = []
            Title = None
            Caption = None
            Footer = None
            Separators = NoSeparators
            Columns = table.Columns |> List.map (fun c -> { c with Overflow = Truncate }) }

    // The lines above and below the body rows, measured rather than worked out per border: two one-row tables
    // that differ only in their cell text differ only on the row's line. With no title or caption the count does
    // not depend on the width.
    let private chrome (table: Table) : int * int =
        let n = List.length table.Columns

        if n = 0 then
            0, 0
        else
            let probe (text: string) =
                (Table.render { table with Rows = [ List.replicate n text ] } 80).Split('\n')

            let a = probe "a"
            let b = probe "b"

            let before =
                Array.zip a b
                |> Array.tryFindIndex (fun (x, y) -> x <> y)
                |> Option.defaultValue 0

            before, max 0 (a.Length - before - 1)

    let private oneLine (s: string) : string = s.Replace("\r", "").Replace("\n", " ")

    // One row holding, for each column, its widest cell over all the items. Laid out with the visible rows it
    // gives every column the width it has for the whole list; the view then drops its line.
    let private ruler (n: int) (cells: 'a -> string list) (items: 'a list) : string list =
        let best = Array.create n ""
        let widths = Array.create n -1

        for item in items do
            let mutable i = 0

            for cell in List.truncate n (cells item) do
                let text = oneLine cell
                let w = Width.display text

                if w > widths.[i] then
                    widths.[i] <- w
                    best.[i] <- text

                i <- i + 1

        List.ofArray best

    /// The rows a table `height` tall pages by: the height less the header and border lines (measured from the
    /// table), and less one for the position footer when that is shown and there is room. When the height cannot
    /// hold the header and border lines and one row, `view` drops them and the page is the whole height. `view`
    /// uses the same rule, so `withPage (TableView.pageOf options height)` keeps paging in step with it
    /// whenever the table is longer than its height.
    let pageOf (options: TableViewOptions<'a>) (height: int) : int =
        let before, after = chrome (core options.Table)
        let room = height - before - after

        if room < 1 then max 1 height
        elif options.ShowPosition && room >= 2 then room - 1
        else room

    /// The state paging by what a table `height` tall shows: `withPage (pageOf options height)`. Pass the height of
    /// the table's own box (`Layout.heightOf`), so the page and the drawing come from the one layout.
    let withHeight (options: TableViewOptions<'a>) (height: int) (state: TableState) : TableState =
        withPage (pageOf options height) state

    // The layout of a table `height` tall with `count` rows and the cursor at `cursor`: whether the header and
    // borders show, the lines above the rows, whether the position footer shows, how many rows the window holds
    // and the first row in it. `view` and `updateMouse` both use it, so a click lands on the row drawn there.
    let private geometry (table: Table) (height: int) (count: int) (cursor: int) (top: int option) (showPosition: bool) =
        let before, after = chrome table
        let room = height - before - after
        let showChrome = room >= 1
        let showFooter = showChrome && showPosition && count > room && room >= 2
        let page = if showChrome then (if showFooter then room - 1 else room) else height

        let start =
            match top with
            | Some t when t >= 0 && t <= count - page && cursor >= t && cursor < t + page -> t
            | _ -> Viewport.windowStart count page cursor

        showChrome, before, showFooter, page, start

    /// Give the table a mouse event; `mouse` is relative to the table's top-left cell (see `MouseEvent.within`)
    /// and `height` is the number of lines it is drawn in (as given to `view`). Only plain events act, as in
    /// `Picker.updateMouse`: a left press on a row moves the cursor to it (`Moved`), and the wheel moves the cursor
    /// by `WheelStep` rows, stopping at the ends. A press on the header, a border, the position footer, past the
    /// last row or outside the table is `Ignored`, and so are other buttons, releases and modified events.
    let updateMouse
        (options: TableViewOptions<'a>)
        (items: 'a list)
        (query: string)
        (height: int)
        (mouse: MouseEvent)
        (state: TableState)
        : Updated<TableState> =
        match mouse.Action with
        | MouseAction.Press MouseButton.Left when MouseEvent.isPlain mouse ->
            let count = List.length (Viewport.filter options.Filter items query)
            let cursor = if count = 0 then 0 else Viewport.clamp 0 (count - 1) state.Cursor
            let table = core options.Table

            if height < 1 || List.isEmpty table.Columns then
                { State = { state with Cursor = cursor }; Outcome = KeyOutcome.Ignored }
            else
                let showChrome, before, _, page, start = geometry table height count cursor state.Top options.ShowPosition
                let k = mouse.Row - (if showChrome then before else 0)
                let shown = max 0 (min page (count - start))

                if mouse.Column >= 0 && k >= 0 && k < shown then
                    { State = { state with Cursor = start + k; Top = Some start }; Outcome = KeyOutcome.Moved }
                else
                    { State = { state with Cursor = cursor }; Outcome = KeyOutcome.Ignored }
        | _ -> Picker.updateMouse (pickerOptions options) items query height mouse state

    // ---- view -----------------------------------------------------------------------------------------------

    let private styled (look: Look) (element: ThemeElement) (text: string) : string =
        if text = "" then
            text
        else
            Style.renderAt look.Level (Theme.styleOf element look.Theme) text

    /// The table drawn in `width` columns and `height` rows at most: the header and borders, the window of rows
    /// that keeps the cursor in view, then the position footer when it applies. The header and borders are
    /// dropped when the height cannot hold them and one row, so the cursor row stays visible down to height 1.
    /// The cursor row starts with the pointer (`❯`, `>` in ASCII) and its cells are in the accent colour when
    /// `focused`; unfocused it keeps the pointer but is muted, so the position shows without colour too. In
    /// `Multi` each row has a checked or unchecked box. When the width is short the box goes first, then the
    /// pointer. The border is `+`, `-` and `|` and cut cells end in `...` with an ASCII `Look`. Columns that do
    /// not fit are shrunk by `Table`; a line still too wide is cut with an ellipsis. With no rows it draws the
    /// header and borders and `no matches` (or `no items`) under them. The frame never has a terminal cursor. A
    /// width or height under 1 gives no lines.
    let view
        (options: TableViewOptions<'a>)
        (look: Look)
        (focused: bool)
        (width: int)
        (height: int)
        (items: 'a list)
        (query: string)
        (state: TableState)
        : Frame =
        if width < 1 || height < 1 || List.isEmpty options.Table.Columns then
            Frame.ofLines []
        else
            let rows = Viewport.filter options.Filter items query
            let count = List.length rows
            let table = Table.forGlyphs look.Glyphs (core options.Table)
            let n = List.length table.Columns
            let cursor = if count = 0 then 0 else Viewport.clamp 0 (count - 1) state.Cursor
            let showChrome, before, showFooter, page, start = geometry table height count cursor state.Top options.ShowPosition
            let window = rows |> List.skip start |> List.truncate page
            let shown = List.length window

            let pointer = Symbols.glyph look.Glyphs Symbol.Pointer + " "
            let checkedBox = Symbols.glyph look.Glyphs Symbol.Checked + " "
            let uncheckedBox = Symbols.glyph look.Glyphs Symbol.Unchecked + " "
            let pointerWidth = Width.display pointer
            let boxWidth = max (Width.display checkedBox) (Width.display uncheckedBox)
            let showPointer = width >= pointerWidth + 1
            let showBox = options.Multi && showPointer && width >= pointerWidth + boxWidth + 1
            let gutter = (if showPointer then pointerWidth else 0) + (if showBox then boxWidth else 0)
            let blank = String.replicate gutter " "
            let cursorElement = if focused then ThemeElement.Accent else ThemeElement.Muted

            // The ruler is body row 0 of the table that is laid out, so the cursor row is one more than its place
            // in the window.
            let selected = cursor - start + 1

            let style =
                TableStyle.themed
                |> TableStyle.cell (fun row _ _ ->
                    if count > 0 && row = selected then Some(TableLook.Themed cursorElement) else None)

            let laidOut =
                { table with Rows = ruler n options.Cells items :: (window |> List.map (fun (_, item) -> options.Cells item)) }

            let text = Table.renderStyled style look.Theme look.Level laidOut (width - gutter)

            let windowArr = Array.ofList window

            let rowPrefix (k: int) : string =
                let index, _ = windowArr.[k]
                let isChosen = state.Chosen.Contains index
                let box = if isChosen then checkedBox else uncheckedBox

                if start + k = cursor then
                    styled look cursorElement ((if showPointer then pointer else "") + (if showBox then box else ""))
                else
                    (if showPointer then String.replicate pointerWidth " " else "")
                    + (if showBox then (if isChosen then styled look ThemeElement.Accent box else box) else "")

            let body =
                text.Split('\n')
                |> List.ofArray
                |> List.indexed
                |> List.choose (fun (i, line) ->
                    if i = before then None // the ruler
                    elif i < before then (if showChrome then Some(blank + line) else None)
                    elif i <= before + shown then Some(rowPrefix (i - before - 1) + line)
                    elif showChrome then Some(blank + line)
                    else None)

            let note =
                if count = 0 then
                    [ styled
                          look
                          ThemeElement.Muted
                          (blank + (if List.isEmpty items then "no items" else "no matches")) ]
                elif showFooter then
                    [ styled look ThemeElement.Muted (blank + "(" + string (cursor + 1) + "/" + string count + ")") ]
                else
                    []

            let ellipsis = Symbols.glyph look.Glyphs Symbol.Ellipsis

            // No lines when there is no room for the header and borders and the note: only the note.
            let lines =
                if count = 0 && not showChrome then note else body @ note

            lines
            |> List.truncate height
            |> List.map (fun l -> if Width.display l > width then Width.truncateWith ellipsis width l else l)
            |> Frame.ofLines
