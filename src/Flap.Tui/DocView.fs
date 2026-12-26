namespace Flap.Tui

open Flap.Console

/// How a document view behaves. The lines are not here: the parent owns them and passes them to `update` and
/// `view`.
type DocViewOptions =
    {
        /// Long lines are word-wrapped (`Width.wrapIndented`, keeping a line's leading spaces as the indent of the
        /// rows it wraps onto, and its styles across the break). Off, a line is one row and the view scrolls
        /// sideways: Left and Right, the sideways wheel and Shift with the wheel. An ellipsis at either edge says
        /// the line goes on that way.
        Wrap: bool
        /// Draw a scrollbar in the last column when the document is longer than the view. The column is kept
        /// free whenever this is on, so the wrapping does not change when the bar appears.
        Scrollbar: bool
        /// `j`, `k`, `g` and `G` move like Down, Up, Home and End, and `h` and `l` like Left and Right. The parent
        /// turns this on only when no text input has focus.
        ViKeys: bool
        /// How many rows a turn of the mouse wheel scrolls by. A sideways turn scrolls twice as many columns.
        WheelStep: int
        /// Number the lines in a gutter on the left, in the muted colour. The gutter does not scroll sideways, and
        /// a wrapped line is numbered on its first row only. It is left out when it would leave no room for text.
        LineNumbers: bool
        /// Tabs become spaces up to the next tab stop, every `TabWidth` columns (`Width.expandTabs`), before the
        /// lines are wrapped or measured.
        TabWidth: int
    }

/// The state of a document view: the first row in view (a row is a line, or a part of a wrapped line), and with
/// wrapping off the first column in view. `update` and `view` clamp both to the document, so neither is past the
/// end for long.
type DocView = { Scroll: int; Column: int }

/// Where a document view is: the first row in view (zero-based), how many rows are shown, how many rows the
/// document has at that width (wrapped lines count each row), the first column in view (always 0 with wrapping
/// on), and the columns of the widest row.
type DocPosition =
    { First: int
      Shown: int
      Total: int
      Column: int
      Widest: int }

/// A scrollable, read-only view of a document given as lines that are already styled, so any highlighter can feed
/// it (`JsonHighlight`, a `Markup` render, plain text). Pure; compiles under Fable. It follows the component
/// conventions (`Component.fs`). Scrolling depends on how many rows the lines wrap to, which depends on the width,
/// so `update` takes the width and height the view is drawn in, as `view` does (the parent has them from
/// `Layout.box`).
///
/// The rows are worked out once for a list of lines at a width and kept, so a big document is not wrapped again
/// on every key: pass the same list (the same object) to `update`, `position` and `view` until the text changes.
/// A new list keeps the rows of each line that is the same string (the same object) at the same place, so changing
/// a few lines of a big document wraps only those.
///
/// Keys it handles: Up and Down (and `k`, `j` with `ViKeys`) scroll one row; PageUp and PageDown a page (the height
/// less one row, so a line of context stays); Home and End (`g`, `G`) the top and the bottom. With `Wrap` off, Left
/// and Right (`h`, `l`) scroll half the text's width sideways, up to the widest line. All report `Moved`, also at
/// the ends. Escape is `Cancelled`, for the parent to close the view. Everything else, Enter included, is
/// `Ignored`, and so are Left and Right with `Wrap` on. Mouse input is `updateMouse`: the wheel scrolls, and a click
/// on the scrollbar jumps there. `rowOfLine` and `reveal` let a parent that searches bring a match into view. Not
/// covered: search itself, selecting text.
[<RequireQualifiedAccess>]
module DocView =

    /// Wrapped, with a scrollbar, no vi keys, three rows a wheel turn, no line numbers, tab stops every 8 columns.
    let options: DocViewOptions =
        { Wrap = true
          Scrollbar = true
          ViKeys = false
          WheelStep = 3
          LineNumbers = false
          TabWidth = 8 }

    /// At the top, at the first column.
    let empty: DocView = { Scroll = 0; Column = 0 }

    /// The state with `row` as the first row in view (clamped on the next `update` or `view`).
    let scrollTo (row: int) (state: DocView) : DocView = { state with Scroll = max 0 row }

    /// The state with `column` as the first column in view (clamped on the next `update` or `view`; 0 with `Wrap`
    /// on).
    let scrollToColumn (column: int) (state: DocView) : DocView = { state with Column = max 0 column }

    // ---- layout ---------------------------------------------------------------------------------------------

    // A row: the source line it comes from, whether it is that line's first row, and its text.
    type private Row = { Line: int; First: bool; Text: string }

    // The rows of one of the parent's lines (which may hold line breaks, so several source lines): kept so a line
    // that has not changed is not wrapped again. `Offset` is the source line it started at when it was built; its
    // rows' `Line` count from there.
    type private Part =
        { Input: string
          Offset: int
          Lines: int
          Rows: Row[]
          Widest: int }

    // The rows of a document at a width, and the columns they are drawn in.
    type private Layout =
        { Rows: Row[]
          // the rows of each of the parent's lines, in order
          Parts: Part[]
          // the columns of the widest row
          Widest: int
          // the line-number gutter's columns, its trailing space included; 0 without one
          Gutter: int
          // the columns the text gets
          Text: int }

    // A line wrapped to `width`, keeping its leading spaces as the indent of the rows after the first.
    let private wrapLine (width: int) (line: string) : string list =
        let plain = Width.stripAnsi line

        if plain.Trim() = "" then
            [ line ]
        else
            let hang = plain.Length - plain.TrimStart(' ').Length
            let indent = if hang < width / 2 then String.replicate hang " " else ""

            match Width.wrapIndented "" indent width line with
            | [] -> [ line ]
            | rows -> rows

    // How many source lines a line of the parent's holds: one more than its line breaks.
    let private lineCount (input: string) : int =
        let mutable n = 1
        let mutable at = input.IndexOf '\n'

        while at >= 0 do
            n <- n + 1
            at <- input.IndexOf('\n', at + 1)

        n

    let private part (options: DocViewOptions) (text: int) (offset: int) (input: string) : Part =
        let source = input.Replace("\r", "").Split('\n') |> Array.map (Width.expandTabs options.TabWidth)
        let rows = ResizeArray<Row>(source.Length)
        let mutable widest = 0

        let add (row: Row) =
            rows.Add row
            widest <- max widest (Width.display row.Text)

        source
        |> Array.iteri (fun i line ->
            if options.Wrap then
                wrapLine text line |> List.iteri (fun j r -> add { Line = offset + i; First = (j = 0); Text = r })
            else
                add { Line = offset + i; First = true; Text = line })

        { Input = input
          Offset = offset
          Lines = source.Length
          Rows = rows.ToArray()
          Widest = widest }

    // The layout of `lines` at `width`. A line that is the same string (by reference) at the same place in
    // `previous`, a layout with the same wrapping and tab stops, keeps its rows when they cannot have changed: always
    // without wrapping, and with it when the text has the same columns. So a parent that changes a few lines of a
    // big document, or resizes an unwrapped one, does not wait for all of it to be wrapped again.
    let private build (options: DocViewOptions) (width: int) (previous: Layout option) (lines: string list) : Layout =
        let inputs = Array.ofList lines
        let before = previous |> Option.map (fun l -> l.Parts) |> Option.defaultValue [||]
        let same i = i < before.Length && LanguagePrimitives.PhysicalEquality before.[i].Input inputs.[i]
        let counts = inputs |> Array.mapi (fun i input -> if same i then before.[i].Lines else lineCount input)
        let total = Array.sum counts
        let reserved = if options.Scrollbar && width >= 2 then 1 else 0
        let digits = (string (max 1 total)).Length
        let gutter = if options.LineNumbers && width - reserved - (digits + 1) >= 1 then digits + 1 else 0
        let text = max 1 (width - reserved - gutter)

        let reusable =
            match previous with
            | Some p -> not options.Wrap || p.Text = text
            | None -> false

        let mutable offset = 0

        let parts =
            inputs
            |> Array.mapi (fun i input ->
                let p =
                    if reusable && same i then
                        let old = before.[i]

                        if old.Offset = offset then
                            old
                        else
                            let shift = offset - old.Offset

                            { old with
                                Offset = offset
                                Rows = old.Rows |> Array.map (fun r -> { r with Line = r.Line + shift }) }
                    else
                        part options text offset input

                offset <- offset + counts.[i]
                p)

        { Rows = parts |> Array.collect (fun p -> p.Rows)
          Parts = parts
          Widest = parts |> Array.fold (fun w p -> max w p.Widest) 0
          Gutter = gutter
          Text = text }

    // The last few layouts, so the same lines at the same width are not wrapped again. The lines are matched by
    // reference (a parent passes the same list until the text changes). Each slot is replaced whole, so a reader on
    // another thread sees an old entry or a new one, never half of one.
    type private Entry =
        { Lines: string list
          Width: int
          Wrap: bool
          Scrollbar: bool
          LineNumbers: bool
          TabWidth: int
          Layout: Layout }

    let private cache: Entry option[] = Array.create 4 None
    let mutable private nextSlot = 0

    let private layout (options: DocViewOptions) (width: int) (lines: string list) : Layout =
        let matches (e: Entry) =
            LanguagePrimitives.PhysicalEquality e.Lines lines
            && e.Width = width
            && e.Wrap = options.Wrap
            && e.Scrollbar = options.Scrollbar
            && e.LineNumbers = options.LineNumbers
            && e.TabWidth = options.TabWidth

        match cache |> Array.tryPick (fun slot -> slot |> Option.filter matches) with
        | Some e -> e.Layout
        | None ->
            // the latest layout with the same wrapping and tab stops, whose unchanged lines can keep their rows
            let previous =
                [ for k in 1 .. cache.Length -> cache.[((nextSlot - k) % cache.Length + cache.Length) % cache.Length] ]
                |> List.tryPick (fun slot ->
                    slot |> Option.filter (fun e -> e.Wrap = options.Wrap && e.TabWidth = options.TabWidth))
                |> Option.map (fun e -> e.Layout)

            let built = build options width previous lines
            let slot = nextSlot % cache.Length
            nextSlot <- slot + 1

            cache.[slot] <-
                Some
                    { Lines = lines
                      Width = width
                      Wrap = options.Wrap
                      Scrollbar = options.Scrollbar
                      LineNumbers = options.LineNumbers
                      TabWidth = options.TabWidth
                      Layout = built }

            built

    let private maxScroll (total: int) (height: int) : int = max 0 (total - max 1 height)

    let private maxColumn (options: DocViewOptions) (l: Layout) : int =
        if options.Wrap then 0 else max 0 (l.Widest - l.Text)

    let private clamped (options: DocViewOptions) (l: Layout) (height: int) (state: DocView) : DocView =
        { Scroll = Viewport.clamp 0 (maxScroll l.Rows.Length height) state.Scroll
          Column = Viewport.clamp 0 (maxColumn options l) state.Column }

    /// Where the view is for a box `width` by `height`: the first row in view, the rows shown, the rows the
    /// document has at that width, the first column in view and the widest row's columns. For a status line,
    /// `3-24/120`, or a percentage with `DocView.percent`.
    let position (options: DocViewOptions) (width: int) (height: int) (lines: string list) (state: DocView) : DocPosition =
        let l = layout options width lines
        let s = clamped options l height state
        let total = l.Rows.Length

        { First = s.Scroll
          Shown = max 0 (min (max 0 height) (total - s.Scroll))
          Total = total
          Column = s.Column
          Widest = l.Widest }

    /// How far down the document the view is, 0 to 100: 100 when it all fits or the bottom is in view.
    let percent (position: DocPosition) : int =
        let last = position.Total - position.Shown

        if last <= 0 then 100 else position.First * 100 / last

    /// The first row of line `line` (zero-based, counting the lines after any line breaks inside them are split) at
    /// `width`: where a wrapped document has it. A line past either end gives the first or the last line's row.
    let rowOfLine (options: DocViewOptions) (width: int) (lines: string list) (line: int) : int =
        let rows = (layout options width lines).Rows

        if rows.Length = 0 then
            0
        else
            let line = Viewport.clamp 0 rows.[rows.Length - 1].Line line
            // the first row whose line is at least `line`
            let mutable lo = 0
            let mutable hi = rows.Length - 1

            while lo < hi do
                let mid = (lo + hi) / 2
                if rows.[mid].Line < line then lo <- mid + 1 else hi <- mid

            lo

    /// The state scrolled so line `line` (as for `rowOfLine`) is in view, and with `Wrap` off column `column` of it
    /// too (a display column, after tabs are expanded): what is already in view does not move; otherwise the line
    /// becomes the top row and the column comes to the middle of the text. For bringing a search match into view.
    let reveal
        (options: DocViewOptions)
        (width: int)
        (height: int)
        (lines: string list)
        (line: int)
        (column: int)
        (state: DocView)
        : DocView =
        let l = layout options width lines
        let s = clamped options l height state
        let row = rowOfLine options width lines line
        let scroll = if row >= s.Scroll && row < s.Scroll + max 1 height then s.Scroll else row

        let col =
            if options.Wrap then 0
            elif column >= s.Column && column < s.Column + l.Text then s.Column
            else column - l.Text / 2

        clamped options l height { Scroll = scroll; Column = col }

    // ---- update ---------------------------------------------------------------------------------------------

    let private moved (options: DocViewOptions) (l: Layout) (height: int) (state: DocView) : Updated<DocView> =
        { State = clamped options l height state
          Outcome = KeyOutcome.Moved }

    /// Give the view a key; `width` and `height` are the size it is drawn in. The parent sends keys only to the
    /// view when it has focus.
    let update
        (options: DocViewOptions)
        (width: int)
        (height: int)
        (lines: string list)
        (press: KeyPress)
        (state: DocView)
        : Updated<DocView> =
        let l = layout options width lines
        let s = clamped options l height state
        let total = l.Rows.Length
        let page = max 1 (height - 1)
        let half = max 1 (l.Text / 2)
        let go row = moved options l height { s with Scroll = row }
        let ignored = { State = s; Outcome = KeyOutcome.Ignored }

        let side delta =
            if options.Wrap then ignored else moved options l height { s with Column = s.Column + delta }

        match press.Code, press.Ctrl, press.Alt, press.Shift with
        | KeyCode.Up, false, false, false -> go (s.Scroll - 1)
        | KeyCode.Down, false, false, false -> go (s.Scroll + 1)
        | KeyCode.PageUp, false, false, false -> go (s.Scroll - page)
        | KeyCode.PageDown, false, false, false -> go (s.Scroll + page)
        | KeyCode.Home, false, false, false -> go 0
        | KeyCode.End, false, false, false -> go total
        | KeyCode.Left, false, false, false -> side -half
        | KeyCode.Right, false, false, false -> side half
        | KeyCode.Char "k", false, false, false when options.ViKeys -> go (s.Scroll - 1)
        | KeyCode.Char "j", false, false, false when options.ViKeys -> go (s.Scroll + 1)
        | KeyCode.Char "g", false, false, false when options.ViKeys -> go 0
        | KeyCode.Char "G", false, false, false when options.ViKeys -> go total
        | KeyCode.Char "h", false, false, false when options.ViKeys -> side -half
        | KeyCode.Char "l", false, false, false when options.ViKeys -> side half
        | KeyCode.Escape, false, false, false -> { State = s; Outcome = KeyOutcome.Cancelled }
        | _ -> ignored

    // The scrollbar for `total` rows in a view `height` tall scrolled to `top`: the thumb's first row and size.
    let private thumb (total: int) (height: int) (top: int) : int * int =
        let size = max 1 (min height (height * height / max 1 total))
        let last = maxScroll total height
        let at = if last = 0 then 0 else (top * (height - size) + last / 2) / last
        at, size

    /// Give the view a mouse event; `mouse` is relative to the view's top-left cell (see `MouseEvent.within`), and
    /// `width` and `height` are the size it is drawn in. The wheel scrolls by `WheelStep` rows, and a left press on
    /// the scrollbar scrolls so that row of the bar is where the thumb is (the top row is the top of the document,
    /// the bottom row its end). With `Wrap` off the sideways wheel, and Shift with the wheel (up is left), scroll
    /// twice `WheelStep` columns sideways. All report `Moved`. Everything else is `Ignored`, and so is any other
    /// event with a modifier held.
    let updateMouse
        (options: DocViewOptions)
        (width: int)
        (height: int)
        (lines: string list)
        (mouse: MouseEvent)
        (state: DocView)
        : Updated<DocView> =
        let l = layout options width lines
        let s = clamped options l height state
        let total = l.Rows.Length
        let step = max 1 options.WheelStep
        let ignored = { State = s; Outcome = KeyOutcome.Ignored }
        let go row = moved options l height { s with Scroll = row }

        let side delta =
            if options.Wrap then ignored else moved options l height { s with Column = s.Column + delta }

        let shiftOnly = mouse.Shift && not mouse.Alt && not mouse.Ctrl

        match mouse.Action with
        | MouseAction.WheelUp when shiftOnly -> side (-2 * step)
        | MouseAction.WheelDown when shiftOnly -> side (2 * step)
        | _ when not (MouseEvent.isPlain mouse) -> ignored
        | MouseAction.WheelUp -> go (s.Scroll - step)
        | MouseAction.WheelDown -> go (s.Scroll + step)
        | MouseAction.WheelLeft -> side (-2 * step)
        | MouseAction.WheelRight -> side (2 * step)
        | MouseAction.Press MouseButton.Left when
            options.Scrollbar
            && total > height
            && height >= 1
            && mouse.Column = width - 1
            && mouse.Row >= 0
            && mouse.Row < height
            ->
            let last = maxScroll total height
            let target = if height <= 1 then 0 else (mouse.Row * last + (height - 1) / 2) / (height - 1)
            go target
        | _ -> ignored

    // ---- view -----------------------------------------------------------------------------------------------

    let private styled (look: Look) (element: ThemeElement) (text: string) : string =
        Style.renderAt look.Level (Theme.styleOf element look.Theme) text

    // A style the text leaves open would run into what follows it.
    let private closed (text: string) : string =
        if text.Contains "\u001b[" && not (text.EndsWith("\u001b[0m", System.StringComparison.Ordinal)) then
            text + "\u001b[0m"
        else
            text

    /// The rows in view, `width` columns and `height` rows at most, starting at the state's row. Wrapped lines take
    /// several rows. With `Wrap` off each line is shown from the state's column, and an ellipsis (the glyph set's,
    /// muted) at the left or right edge says the line goes on that way; colours and links carry into the part shown,
    /// and half of a wide character at an edge is a space. With `LineNumbers` the gutter on the left numbers each
    /// line's first row. With `Scrollbar`, when the document is longer than the height, the last column is a track
    /// (`│`, `|` in ASCII) with a thumb (`█`, `#`) whose size and place show the part in view; the thumb is in the
    /// accent colour when `focused`, else muted. The frame has no cursor. A width or height under 1 gives no lines.
    let view
        (options: DocViewOptions)
        (look: Look)
        (focused: bool)
        (width: int)
        (height: int)
        (lines: string list)
        (state: DocView)
        : Frame =
        if width < 1 || height < 1 then
            Frame.ofLines []
        else
            let l = layout options width lines
            let s = clamped options l height state
            let total = l.Rows.Length
            let window = Array.sub l.Rows (min s.Scroll total) (max 0 (min height (total - s.Scroll)))
            let ellipsis = Symbols.glyph look.Glyphs Symbol.Ellipsis
            let mark = styled look ThemeElement.Muted ellipsis
            let bar = options.Scrollbar && total > height && width >= 2
            let room = l.Gutter + l.Text

            let text (row: Row) =
                let t = row.Text
                let w = Width.display t

                if options.Wrap then
                    if w > l.Text then Width.truncateWith ellipsis l.Text t else t
                else
                    let left = s.Column > 0 && w > 0
                    let right = w > s.Column + l.Text

                    if not left && not right then
                        t
                    else
                        let a = if left then 1 else 0
                        let inner = l.Text - a - (if right then 1 else 0)

                        if inner < 0 then
                            mark
                        else
                            let body = if inner > 0 then closed (Width.sliceColumns (s.Column + a) inner t) else ""
                            (if left then mark else "") + body + (if right then mark else "")

            let gutter (row: Row) =
                if l.Gutter = 0 then ""
                elif row.First then styled look ThemeElement.Muted ((string (row.Line + 1)).PadLeft(l.Gutter - 1)) + " "
                else String.replicate l.Gutter " "

            if not bar then
                window |> Array.map (fun row -> gutter row + text row) |> List.ofArray |> Frame.ofLines
            else
                let at, size = thumb total height s.Scroll
                let ascii = look.Glyphs = GlyphSet.Ascii
                let track = styled look ThemeElement.Muted (if ascii then "|" else "│")
                let knob = styled look (if focused then ThemeElement.Accent else ThemeElement.Muted) (if ascii then "#" else "█")

                window
                |> Array.mapi (fun i row ->
                    let line = closed (gutter row + text row)
                    let padded = line + String.replicate (max 0 (room - Width.display line)) " "
                    padded + (if i >= at && i < at + size then knob else track))
                |> List.ofArray
                |> Frame.ofLines

    // ---- hints ----------------------------------------------------------------------------------------------

    /// The key hints for a focused view, most important first, for `StatusLine.view` (see `StatusLine.merge`):
    /// `↑↓ scroll`, `←→ sideways` (with `Wrap` off), `PgUp/PgDn page` and `Home/End`. The arrows follow the look's
    /// glyph set.
    let hints (options: DocViewOptions) (look: Look) : string list =
        [ yield Hint.upDown look + " scroll"
          if not options.Wrap then
              yield Hint.leftRight look + " sideways"
          yield "PgUp/PgDn page"
          yield "Home/End top/end" ]
