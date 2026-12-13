namespace Flap.Tui

open Flap.Console

/// How a document view behaves. The lines are not here: the parent owns them and passes them to `update` and
/// `view`.
type DocViewOptions =
    {
        /// Long lines are word-wrapped (`Width.wrapIndented`, keeping a line's leading spaces as the indent of the
        /// rows it wraps onto, and its styles across the break). Off, a long line is cut with an ellipsis: there is
        /// no sideways scrolling.
        Wrap: bool
        /// Draw a scrollbar in the last column when the document is longer than the view. The column is kept
        /// free whenever this is on, so the wrapping does not change when the bar appears.
        Scrollbar: bool
        /// `j`, `k`, `g` and `G` move like Down, Up, Home and End. The parent turns this on only when no text input
        /// has focus.
        ViKeys: bool
        /// How many rows a turn of the mouse wheel scrolls by.
        WheelStep: int
    }

/// The state of a document view: the first row in view (a row is a line, or a part of a wrapped line). `update`
/// and `view` clamp it to the document, so it is never past the end for long.
type DocView = { Scroll: int }

/// Where a document view is: the first row in view (zero-based), how many rows are shown, and how many rows the
/// document has at that width (wrapped lines count each row).
type DocPosition = { First: int; Shown: int; Total: int }

/// A scrollable, read-only view of a document given as lines that are already styled, so any highlighter can feed
/// it (`JsonHighlight`, a `Markup` render, plain text). Pure; compiles under Fable. It follows the component
/// conventions (`Component.fs`). Scrolling depends on how many rows the lines wrap to, which depends on the width,
/// so `update` takes the width and height the view is drawn in, as `view` does (the parent has them from
/// `Layout.box`).
///
/// Keys it handles: Up and Down (and `k`, `j` with `ViKeys`) scroll one row; PageUp and PageDown a page (the height
/// less one row, so a line of context stays); Home and End (`g`, `G`) the top and the bottom. All report `Moved`,
/// also at the ends. Escape is `Cancelled`, for the parent to close the view. Everything else, Enter included, is
/// `Ignored`. Mouse input is `updateMouse`: the wheel scrolls, and a click on the scrollbar jumps there. Not
/// covered: sideways scrolling, search, selecting text, line numbers (put them in the lines).
[<RequireQualifiedAccess>]
module DocView =

    /// Wrapped, with a scrollbar, no vi keys, three rows a wheel turn.
    let options: DocViewOptions =
        { Wrap = true
          Scrollbar = true
          ViKeys = false
          WheelStep = 3 }

    /// At the top.
    let empty: DocView = { Scroll = 0 }

    /// The state with `row` as the first row in view (clamped on the next `update` or `view`).
    let scrollTo (row: int) (_: DocView) : DocView = { Scroll = max 0 row }

    // The columns the text gets: the width less the scrollbar column.
    let private textWidth (options: DocViewOptions) (width: int) : int =
        if options.Scrollbar then max 1 (width - 1) else max 1 width

    // A line wrapped to `width`, keeping its leading spaces as the indent of the rows after the first.
    let private wrapLine (width: int) (line: string) : string list =
        let plain = Width.stripAnsi line

        if plain.Trim() = "" then
            [ line ]
        else
            let hang = plain.Length - plain.TrimStart(' ').Length
            let indent = if hang < width / 2 then String.replicate hang " " else ""
            Width.wrapIndented "" indent width line

    // The rows the lines take at `width`: each line, or each part of a wrapped one. Unwrapped lines are left whole
    // here; `view` cuts them.
    let private rowsOf (options: DocViewOptions) (width: int) (lines: string list) : string list =
        let lines = lines |> List.collect (fun l -> List.ofArray (l.Replace("\r", "").Split('\n')))

        if options.Wrap then
            let w = textWidth options width
            lines |> List.collect (wrapLine w)
        else
            lines

    let private maxScroll (total: int) (height: int) : int = max 0 (total - max 1 height)

    /// Where the view is for a box `width` by `height`: the first row in view, the rows shown and the rows the
    /// document has at that width. For a status line, `3-24/120`, or a percentage with `DocView.percent`.
    let position (options: DocViewOptions) (width: int) (height: int) (lines: string list) (state: DocView) : DocPosition =
        let total = List.length (rowsOf options width lines)
        let first = Viewport.clamp 0 (maxScroll total height) state.Scroll

        { First = first
          Shown = max 0 (min (max 0 height) (total - first))
          Total = total }

    /// How far down the document the view is, 0 to 100: 100 when it all fits or the bottom is in view.
    let percent (position: DocPosition) : int =
        let last = position.Total - position.Shown

        if last <= 0 then 100 else position.First * 100 / last

    // ---- update ---------------------------------------------------------------------------------------------

    let private scrolled (total: int) (height: int) (target: int) : Updated<DocView> =
        { State = { Scroll = Viewport.clamp 0 (maxScroll total height) target }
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
        let total = List.length (rowsOf options width lines)
        let top = Viewport.clamp 0 (maxScroll total height) state.Scroll
        let page = max 1 (height - 1)
        let go = scrolled total height

        match press.Code, press.Ctrl, press.Alt, press.Shift with
        | KeyCode.Up, false, false, false -> go (top - 1)
        | KeyCode.Down, false, false, false -> go (top + 1)
        | KeyCode.PageUp, false, false, false -> go (top - page)
        | KeyCode.PageDown, false, false, false -> go (top + page)
        | KeyCode.Home, false, false, false -> go 0
        | KeyCode.End, false, false, false -> go total
        | KeyCode.Char "k", false, false, false when options.ViKeys -> go (top - 1)
        | KeyCode.Char "j", false, false, false when options.ViKeys -> go (top + 1)
        | KeyCode.Char "g", false, false, false when options.ViKeys -> go 0
        | KeyCode.Char "G", false, false, false when options.ViKeys -> go total
        | KeyCode.Escape, false, false, false -> { State = { Scroll = top }; Outcome = KeyOutcome.Cancelled }
        | _ -> { State = { Scroll = top }; Outcome = KeyOutcome.Ignored }

    // The scrollbar for `total` rows in a view `height` tall scrolled to `top`: the thumb's first row and size.
    let private thumb (total: int) (height: int) (top: int) : int * int =
        let size = max 1 (min height (height * height / max 1 total))
        let last = maxScroll total height
        let at = if last = 0 then 0 else (top * (height - size) + last / 2) / last
        at, size

    /// Give the view a mouse event; `mouse` is relative to the view's top-left cell (see `MouseEvent.within`), and
    /// `width` and `height` are the size it is drawn in. Only plain events act: the wheel scrolls by `WheelStep`
    /// rows, and a left press on the scrollbar scrolls so that row of the bar is where the thumb is (the top row is
    /// the top of the document, the bottom row its end). Both report `Moved`. Everything else is `Ignored`.
    let updateMouse
        (options: DocViewOptions)
        (width: int)
        (height: int)
        (lines: string list)
        (mouse: MouseEvent)
        (state: DocView)
        : Updated<DocView> =
        let total = List.length (rowsOf options width lines)
        let top = Viewport.clamp 0 (maxScroll total height) state.Scroll
        let step = max 1 options.WheelStep
        let ignored = { State = { Scroll = top }; Outcome = KeyOutcome.Ignored }

        if not (MouseEvent.isPlain mouse) then
            ignored
        else
            match mouse.Action with
            | MouseAction.WheelUp -> scrolled total height (top - step)
            | MouseAction.WheelDown -> scrolled total height (top + step)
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
                scrolled total height target
            | _ -> ignored

    // ---- view -----------------------------------------------------------------------------------------------

    let private styled (look: Look) (element: ThemeElement) (text: string) : string =
        Style.renderAt look.Level (Theme.styleOf element look.Theme) text

    /// The rows in view, `width` columns and `height` rows at most, starting at the state's row. Wrapped lines take
    /// several rows; with `Wrap` off a long line is cut with the glyph set's ellipsis. With `Scrollbar`, when the
    /// document is longer than the height, the last column is a track (`│`, `|` in ASCII) with a thumb (`█`, `#`)
    /// whose size and place show the part in view; the thumb is in the accent colour when `focused`, else muted.
    /// The frame has no cursor. A width or height under 1 gives no lines.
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
            let rows = rowsOf options width lines
            let total = List.length rows
            let top = Viewport.clamp 0 (maxScroll total height) state.Scroll
            let window = rows |> List.skip (min top total) |> List.truncate height
            let ellipsis = Symbols.glyph look.Glyphs Symbol.Ellipsis
            let bar = options.Scrollbar && total > height && width >= 2
            let room = if options.Scrollbar && width >= 2 then width - 1 else width

            let fit (row: string) =
                if Width.display row > room then Width.truncateWith ellipsis room row else row

            if not bar then
                window |> List.map fit |> Frame.ofLines
            else
                let at, size = thumb total height top
                let ascii = look.Glyphs = GlyphSet.Ascii
                let track = styled look ThemeElement.Muted (if ascii then "|" else "│")
                let knob = styled look (if focused then ThemeElement.Accent else ThemeElement.Muted) (if ascii then "#" else "█")

                window
                |> List.mapi (fun i row ->
                    let text = fit row
                    // a style the row leaves open would run into the padding and the bar
                    let text = if text.Contains "\u001b[" && not (text.EndsWith "\u001b[0m") then text + "\u001b[0m" else text
                    let padded = text + String.replicate (max 0 (room - Width.display text)) " "
                    padded + (if i >= at && i < at + size then knob else track))
                |> Frame.ofLines

    // ---- hints ----------------------------------------------------------------------------------------------

    /// The key hints for a focused view, most important first, for `StatusLine.view` (see `StatusLine.merge`):
    /// `↑↓ scroll`, `PgUp/PgDn page` and `Home/End`. The arrows follow the look's glyph set.
    let hints (_: DocViewOptions) (look: Look) : string list =
        [ Hint.upDown look + " scroll"; "PgUp/PgDn page"; "Home/End top/end" ]
