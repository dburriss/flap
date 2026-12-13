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
        /// How two rows compare when the table is sorted by a column: given the column's index, a comparison of
        /// two rows (negative, zero or positive, as `compare`). `None` (the default) is a table that cannot be
        /// sorted: the sort keys are `Ignored` and a click on the header does nothing. `TableView.sortable` sets
        /// one that compares the cells' text (numbers as numbers).
        Compare: (int -> 'a -> 'a -> int) option
    }

/// The column a table is sorted by (an index into the table's columns) and the direction.
type TableSort = { Column: int; Descending: bool }

/// The state of a table view: the cursor (an index into the rows as shown, filtered and sorted), the chosen rows
/// (indices into the parent's *original* list, so a choice survives a change of filter and of sort), the page size
/// PageUp and PageDown move by, the window a click left alone (`Top`, as in `Picker`) and the sort. The keys and
/// the selection are `Picker`'s; the table only adds the sort.
type TableState =
    { Cursor: int
      Chosen: Set<int>
      Page: int
      Top: int option
      /// The column the rows are sorted by, or `None` for the parent's order.
      Sort: TableSort option }

/// A scrollable, selectable table of rows, with an optional filter query. Pure; compiles under Fable. It follows
/// the component conventions (`Component.fs`) and reuses `Picker` for the state, the keys and the selection:
/// see `Picker` for the keys (Up, Down, Ctrl+P, Ctrl+N, PageUp, PageDown, Home, End, Enter, Escape, and for
/// `Multi` Space, Ctrl+A and Ctrl+D). Left and Right are `Ignored`: a table wider than its width is truncated
/// column by column, never scrolled sideways. The parent owns the rows and the query (typically from a
/// `TextInput` it also owns) and passes both in; after the query changes it calls `TableView.reset`, and when the
/// height is known or changes it calls `TableView.withPage (TableView.pageOf options height)`.
///
/// Sorting is the table's when `Compare` is set (`TableView.sortable`): `>` and `<` sort by the next and previous
/// column (ascending), `r` reverses the direction, and a click on a column's header sorts by it, or reverses it
/// when it is already the sort column. All report `Edited`. The header of the sort column ends in `▲` or `▼`
/// (`^` or `v` in ASCII), and every header has room for the mark, so the columns do not move when the sort does.
/// The parent's list is never reordered: the chosen rows stay indices into it, so a choice follows its row through
/// any sort, and the cursor stays on the row it was on. Without `Compare` those keys are `Ignored`.
///
/// Column widths are decided from *all* the rows given, not from the rows in view, so they do not change when
/// you scroll, filter or sort. That costs one pass over the rows (measuring each cell) per `view`, about 25 ms for
/// 100 000 rows of five cells; only the visible window is laid out. A parent with a very large table can cap a
/// column with `Table.maxWidth`. Not covered: sideways scrolling, sorting by several columns, wrapped rows, a
/// title, caption or totals row inside the component, highlighting the matched text. Mouse input is
/// `updateMouse`.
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
          EscClears = true
          Compare = None }

    // A number at the start of a cell, `-12`, `3.5`, `+7`: digits with an optional sign and fraction, nothing else.
    let private number (s: string) : float option =
        let n = s.Length
        let mutable i = 0
        let negative = n > 0 && s.[0] = '-'

        if n > 0 && (s.[0] = '-' || s.[0] = '+') then
            i <- 1

        let digitsStart = i
        let mutable value = 0.0

        while i < n && s.[i] >= '0' && s.[i] <= '9' do
            value <- value * 10.0 + float (int s.[i] - int '0')
            i <- i + 1

        let whole = i > digitsStart

        if i < n && s.[i] = '.' then
            i <- i + 1
            let mutable scale = 0.1

            while i < n && s.[i] >= '0' && s.[i] <= '9' do
                value <- value + scale * float (int s.[i] - int '0')
                scale <- scale / 10.0
                i <- i + 1

        if whole && i = n then Some(if negative then -value else value) else None

    /// A comparison of two rows by the text of one of their cells (`Cells`, styles removed, trimmed): two numbers
    /// (`-12`, `3.5`) compare as numbers, numbers come before text, and text compares ignoring case (then by case,
    /// so the order is total). The comparison `TableView.sortable` sets.
    let compareCells (cells: 'a -> string list) : int -> 'a -> 'a -> int =
        fun column a b ->
            let text (row: 'a) =
                (cells row |> List.tryItem column |> Option.defaultValue "" |> Width.stripAnsi).Trim()

            let x = text a
            let y = text b

            match number x, number y with
            | Some p, Some q -> compare p q
            | Some _, None -> -1
            | None, Some _ -> 1
            | None, None ->
                match compare (x.ToLowerInvariant()) (y.ToLowerInvariant()) with
                | 0 -> compare x y
                | c -> c

    /// The options with sorting on, comparing the cells' text (`compareCells`). Set `Compare` for another order.
    let sortable (options: TableViewOptions<'a>) : TableViewOptions<'a> =
        { options with Compare = Some(compareCells options.Cells) }

    /// Nothing chosen, the cursor on the first row, a page of 10 until the parent sets one, not sorted.
    let empty: TableState =
        { Cursor = 0
          Chosen = Set.empty
          Page = 10
          Top = None
          Sort = None }

    /// The state with the cursor on the first row: call it when the filter query changed.
    let reset (state: TableState) : TableState = { state with Cursor = 0; Top = None }

    /// The state with this page size (at least 1).
    let withPage (page: int) (state: TableState) : TableState = { state with Page = max 1 page }

    /// The state with nothing chosen.
    let clearChosen (state: TableState) : TableState = { state with Chosen = Set.empty }

    // The rows as shown: those that pass the query (in `Viewport.filter`'s order), then sorted when a sort is set
    // and the options can compare. Each keeps its index in the parent's list. `List.sortWith` is stable, so equal
    // rows keep their order in both directions.
    let private rowsOf (options: TableViewOptions<'a>) (items: 'a list) (query: string) (sort: TableSort option) : (int * 'a) list =
        let filtered = Viewport.filter options.Filter items query

        match sort, options.Compare with
        | Some s, Some compareBy when s.Column >= 0 && s.Column < List.length options.Table.Columns ->
            let c = compareBy s.Column
            filtered |> List.sortWith (fun (_, a) (_, b) -> if s.Descending then c b a else c a b)
        | _ -> filtered

    /// The rows in the order the table shows them (filtered by `query`, then sorted by the state's sort), each with
    /// its index in `items`.
    let rows (options: TableViewOptions<'a>) (items: 'a list) (query: string) (state: TableState) : (int * 'a) list =
        rowsOf options items query state.Sort

    // The keys and the selection are `Picker`'s, run over the rows as shown with an empty query. The picker's
    // chosen set is then positions in those rows; it is mapped to and from the indices into the parent's list,
    // keeping the chosen rows the query hides.
    let private pickerOptions (options: TableViewOptions<'a>) : PickerOptions<int * 'a> =
        { Label = fun _ -> ""
          Multi = options.Multi
          Wrap = options.Wrap
          ViKeys = options.ViKeys
          ShowPosition = options.ShowPosition
          WheelStep = options.WheelStep
          EscClears = options.EscClears }

    let private toPicker (shown: (int * 'a) list) (state: TableState) : Picker =
        let chosen =
            if Set.isEmpty state.Chosen then
                Set.empty
            else
                shown
                |> List.mapi (fun position (index, _) -> position, index)
                |> List.filter (fun (_, index) -> state.Chosen.Contains index)
                |> List.map fst
                |> Set.ofList

        { Cursor = state.Cursor
          Chosen = chosen
          Page = state.Page
          Top = state.Top }

    let private ofPicker (shown: (int * 'a) list) (state: TableState) (picker: Picker) : TableState =
        let chosen =
            if Set.isEmpty state.Chosen && Set.isEmpty picker.Chosen then
                Set.empty
            else
                let byPosition = Array.ofList shown
                let visible = shown |> List.map fst |> Set.ofList
                Set.union (Set.difference state.Chosen visible) (picker.Chosen |> Set.map (fun p -> fst byPosition.[p]))

        { state with
            Cursor = picker.Cursor
            Chosen = chosen
            Page = picker.Page
            Top = picker.Top }

    /// The row under the cursor, as its index in the full list and the item, or `None` when no row is shown.
    let current (options: TableViewOptions<'a>) (items: 'a list) (query: string) (state: TableState) : (int * 'a) option =
        let shown = rowsOf options items query state.Sort
        Picker.current (pickerOptions options) shown "" (toPicker shown state) |> Option.map snd

    /// The chosen rows, in list order (also those the query hides).
    let chosen (items: 'a list) (state: TableState) : 'a list =
        items
        |> List.mapi (fun i item -> i, item)
        |> List.filter (fun (i, _) -> state.Chosen.Contains i)
        |> List.map snd

    /// The state sorted by `sort` (`None` for the parent's order), with the cursor kept on the row it was on (or
    /// the first row when that row is not shown). The chosen rows are untouched: they are indices into the parent's
    /// list, which a sort does not change.
    let sortBy
        (options: TableViewOptions<'a>)
        (items: 'a list)
        (query: string)
        (sort: TableSort option)
        (state: TableState)
        : TableState =
        let before = rowsOf options items query state.Sort
        let count = List.length before
        let current = if count = 0 then None else List.tryItem (Viewport.clamp 0 (count - 1) state.Cursor) before |> Option.map fst
        let after = rowsOf options items query sort

        let cursor =
            match current with
            | Some index -> after |> List.tryFindIndex (fun (i, _) -> i = index) |> Option.defaultValue 0
            | None -> 0

        { state with Sort = sort; Cursor = cursor; Top = None }

    // What a sort key or a header click asks for, from the current sort.
    let private nextSort (columns: int) (sort: TableSort option) : TableSort option =
        match sort with
        | None -> Some { Column = 0; Descending = false }
        | Some s -> Some { Column = (s.Column + 1) % columns; Descending = false }

    let private previousSort (columns: int) (sort: TableSort option) : TableSort option =
        match sort with
        | None -> Some { Column = columns - 1; Descending = false }
        | Some s -> Some { Column = (s.Column + columns - 1) % columns; Descending = false }

    let private reverseSort (sort: TableSort option) : TableSort option =
        match sort with
        | None -> Some { Column = 0; Descending = true }
        | Some s -> Some { s with Descending = not s.Descending }

    // A click on the header of `column`: sort by it, or reverse it when it is already the sort column.
    let private clickSort (column: int) (sort: TableSort option) : TableSort option =
        match sort with
        | Some s when s.Column = column -> Some { s with Descending = not s.Descending }
        | _ -> Some { Column = column; Descending = false }

    let private resorted options items query (sort: TableSort option) (state: TableState) : Updated<TableState> =
        if sort = state.Sort then
            { State = state; Outcome = KeyOutcome.Moved }
        else
            { State = sortBy options items query sort state; Outcome = KeyOutcome.Edited }

    /// Give the table a key. The parent sends keys only to the table when it has focus.
    let update
        (options: TableViewOptions<'a>)
        (items: 'a list)
        (query: string)
        (press: KeyPress)
        (state: TableState)
        : Updated<TableState> =
        let columns = List.length options.Table.Columns
        let plainChar = not press.Ctrl && not press.Alt

        match press.Code with
        | KeyCode.Char ">" when plainChar && options.Compare.IsSome && columns > 0 ->
            resorted options items query (nextSort columns state.Sort) state
        | KeyCode.Char "<" when plainChar && options.Compare.IsSome && columns > 0 ->
            resorted options items query (previousSort columns state.Sort) state
        | KeyCode.Char "r" when plainChar && options.Compare.IsSome && columns > 0 ->
            resorted options items query (reverseSort state.Sort) state
        | KeyCode.Escape when
            not press.Ctrl && not press.Alt && not press.Shift
            && options.Multi && options.EscClears && not (Set.isEmpty state.Chosen)
            ->
            // also the chosen rows the query hides, which the picker below does not see
            { State = { state with Chosen = Set.empty; Top = None }; Outcome = KeyOutcome.Edited }
        | _ ->
            let shown = rowsOf options items query state.Sort
            let u = Picker.update (pickerOptions options) shown "" press (toPicker shown state)
            { State = ofPicker shown state u.State; Outcome = u.Outcome }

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

    // The line the header is on, measured the same way: two tables that differ only in their header text. `None`
    // with no header.
    let private headerLine (table: Table) : int option =
        let n = List.length table.Columns

        if n = 0 || not table.ShowHeader then
            None
        else
            let probe (text: string) =
                let columns = table.Columns |> List.map (fun c -> { c with Header = text })
                (Table.render { table with Columns = columns; Rows = [ List.replicate n "x" ] } 80).Split('\n')

            Array.zip (probe "a") (probe "b") |> Array.tryFindIndex (fun (x, y) -> x <> y)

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

    // The sort mark after a header, and its width (the room every header keeps for it).
    let private sortMark (look: Look) (descending: bool) : string =
        match look.Glyphs, descending with
        | GlyphSet.Ascii, false -> " ^"
        | GlyphSet.Ascii, true -> " v"
        | _, false -> " ▲"
        | _, true -> " ▼"

    // The table to lay out (glyphs, the sort mark on the sorted column's header) and the ruler row that fixes the
    // column widths, with room for the mark on every header when the table can be sorted.
    let private laidOut (options: TableViewOptions<'a>) (look: Look) (items: 'a list) (sort: TableSort option) : Table * string list =
        let table = Table.forGlyphs look.Glyphs (core options.Table)
        let n = List.length table.Columns
        let best = ruler n options.Cells items

        if options.Compare.IsNone then
            table, best
        else
            let markWidth = Width.display (sortMark look false)

            let columns =
                table.Columns
                |> List.mapi (fun i c ->
                    match sort with
                    | Some s when s.Column = i -> { c with Header = c.Header + sortMark look s.Descending }
                    | _ -> c)

            let reserved =
                List.map2
                    (fun (c: Column) (cell: string) ->
                        let room = Width.display c.Header + markWidth
                        if Width.display cell >= room then cell else String.replicate room "x")
                    table.Columns
                    best

            { table with Columns = columns }, reserved

    // The display column each column's content starts at, in a table laid out as `table` with `ruler` and `width`
    // columns: the ruler row is drawn with a letter per column (as wide as its cell, so the widths are the same),
    // and the first cell of each letter is where that column starts. `None` for a column with no letter (past the
    // 52nd, or cut away).
    let private columnStarts (table: Table) (ruler: string list) (width: int) (before: int) : int option list =
        let marker (i: int) =
            if i < 26 then Some(string (char (int 'A' + i)))
            elif i < 52 then Some(string (char (int 'a' + i - 26)))
            else None

        let fill =
            ruler
            |> List.mapi (fun i cell ->
                match marker i with
                | Some m -> String.replicate (max 1 (Width.display cell)) m
                | None -> cell)

        let lines = (Table.render { table with Rows = [ fill ] } width).Split('\n')
        let line = if before < lines.Length then Width.stripAnsi lines.[before] else ""

        let firsts = System.Collections.Generic.Dictionary<string, int>()
        let mutable col = 0

        for g in Width.graphemes line do
            if not (firsts.ContainsKey g) then
                firsts.[g] <- col

            col <- col + Width.display g

        ruler
        |> List.mapi (fun i _ ->
            match marker i with
            | Some m ->
                match firsts.TryGetValue m with
                | true, c -> Some c
                | _ -> None
            | None -> None)

    /// Give the table a mouse event; `mouse` is relative to the table's top-left cell (see `MouseEvent.within`),
    /// and `look`, `width` and `height` are what it is drawn with (as given to `view`). Only plain events act, as in
    /// `Picker.updateMouse`: a left press on a row moves the cursor to it (`Moved`); in `Multi` a press on the row's
    /// checkbox also toggles it (`Edited`); with `Compare` set, a press on a column's header sorts by that column,
    /// or reverses the sort when it is already the sort column (`Edited`); and the wheel moves the cursor by
    /// `WheelStep` rows, stopping at the ends. A press on a border, the position footer, past the last row or
    /// outside the table is `Ignored`, and so are the header of a table that cannot be sorted, other buttons,
    /// releases and modified events.
    let updateMouse
        (options: TableViewOptions<'a>)
        (look: Look)
        (width: int)
        (height: int)
        (items: 'a list)
        (query: string)
        (mouse: MouseEvent)
        (state: TableState)
        : Updated<TableState> =
        let shown = rowsOf options items query state.Sort

        match mouse.Action with
        | MouseAction.Press MouseButton.Left when MouseEvent.isPlain mouse ->
            let count = List.length shown
            let cursor = if count = 0 then 0 else Viewport.clamp 0 (count - 1) state.Cursor
            let table = core options.Table
            let ignored = { State = { state with Cursor = cursor }; Outcome = KeyOutcome.Ignored }

            if height < 1 || width < 1 || List.isEmpty table.Columns || mouse.Column < 0 || mouse.Column >= width then
                ignored
            else
                let showChrome, before, _, page, start = geometry table height count cursor state.Top options.ShowPosition
                let k = mouse.Row - (if showChrome then before else 0)
                let visible = max 0 (min page (count - start))
                let showPointer, pointerWidth, showBox, boxWidth = Picker.gutter look width options.Multi

                if k >= 0 && k < visible then
                    let moved = { state with Cursor = start + k; Top = Some start }

                    if showBox && mouse.Column >= pointerWidth && mouse.Column < pointerWidth + boxWidth then
                        let index, _ = List.item (start + k) shown
                        { State = { moved with Chosen = Picker.toggle index state.Chosen }; Outcome = KeyOutcome.Edited }
                    else
                        { State = moved; Outcome = KeyOutcome.Moved }
                elif showChrome && options.Compare.IsSome && headerLine table = Some mouse.Row then
                    let gutterWidth = (if showPointer then pointerWidth else 0) + (if showBox then boxWidth else 0)
                    let x = mouse.Column - gutterWidth
                    let drawn, rulerRow = laidOut options look items state.Sort
                    let starts = columnStarts drawn rulerRow (width - gutterWidth) before

                    // the last column that starts at or before the click; a click left of the first is the first
                    let column =
                        starts
                        |> List.indexed
                        |> List.choose (fun (i, c) -> c |> Option.map (fun c -> i, c))
                        |> List.fold (fun found (i, c) -> if c <= x || Option.isNone found then Some i else found) None

                    match column with
                    | Some c when x >= 0 -> resorted options items query (clickSort c state.Sort) state
                    | _ -> ignored
                else
                    ignored
        | _ ->
            let u = Picker.updateMouse (pickerOptions options) look width height shown "" mouse (toPicker shown state)
            { State = ofPicker shown state u.State; Outcome = u.Outcome }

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
    /// not fit are shrunk by `Table`; a line still too wide is cut with an ellipsis. With a sort, the sort column's
    /// header ends in `▲` or `▼` (`^` or `v` in ASCII). With no rows it draws the header and borders and
    /// `no matches` (or `no items`) under them. The frame never has a terminal cursor. A width or height under 1
    /// gives no lines.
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
            let rows = rowsOf options items query state.Sort
            let count = List.length rows
            let table, rulerRow = laidOut options look items state.Sort
            let cursor = if count = 0 then 0 else Viewport.clamp 0 (count - 1) state.Cursor
            let showChrome, before, showFooter, page, start = geometry table height count cursor state.Top options.ShowPosition
            let window = rows |> List.skip start |> List.truncate page
            let shown = List.length window

            let pointer = Symbols.glyph look.Glyphs Symbol.Pointer + " "
            let checkedBox = Symbols.glyph look.Glyphs Symbol.Checked + " "
            let uncheckedBox = Symbols.glyph look.Glyphs Symbol.Unchecked + " "
            let showPointer, pointerWidth, showBox, _ = Picker.gutter look width options.Multi
            let boxWidth = max (Width.display checkedBox) (Width.display uncheckedBox)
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

            let laid =
                { table with Rows = rulerRow :: (window |> List.map (fun (_, item) -> options.Cells item)) }

            let text = Table.renderStyled style look.Theme look.Level laid (width - gutter)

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

    // ---- hints ----------------------------------------------------------------------------------------------

    /// The key hints for a focused table, most important first, for `StatusLine.view` (see `StatusLine.merge`):
    /// the list's (`Picker.hints`), then `< > sort` and `r reverse` when the table can be sorted.
    let hints (options: TableViewOptions<'a>) (look: Look) : string list =
        let list = Picker.hints (pickerOptions options) look
        if options.Compare.IsSome then list @ [ "< > sort"; "r reverse" ] else list
