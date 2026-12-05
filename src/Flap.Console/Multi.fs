namespace Flap.Console

/// One task in a block of progress lines.
type TaskLine =
    {
        Columns: LineColumn list
        View: TaskView
        /// Set once the task is finished: whether it succeeded and its final message. The line is then
        /// `✔ message` or `✘ message` instead of the columns.
        Outcome: (bool * string) option
    }

/// Pure rendering of several progress lines at once, and the escape sequences that redraw them in place.
module Multi =

    /// `✔ message` or `✘ message` (`OK message` and `x message` with ASCII glyphs) in the theme's `Success` or `Failure` style,
    /// shortened to `width` (ending in `...` with ASCII glyphs).
    let finishedLineFor (glyphs: GlyphSet) (theme: Theme) (level: ColourLevel) (ok: bool) (message: string) (width: int) : string =
        let symbol =
            Symbols.paint level theme glyphs (if ok then Symbol.Success else Symbol.Failure)

        let mark = Symbols.glyph glyphs (if ok then Symbol.Success else Symbol.Failure)

        symbol + " " + Width.truncateWith (Symbols.glyph glyphs Symbol.Ellipsis) (width - 1 - Width.display mark) message

    /// `✔ message` or `✘ message` in the theme's `Success` or `Failure` style, shortened to `width`.
    let finishedLineThemed (theme: Theme) (level: ColourLevel) (ok: bool) (message: string) (width: int) : string =
        finishedLineFor GlyphSet.Unicode theme level ok message width

    /// `✔ message` (green) or `✘ message` (red), shortened to `width`. See `finishedLineThemed`.
    let finishedLine (level: ColourLevel) (ok: bool) (message: string) (width: int) : string =
        finishedLineThemed Theme.defaultTheme level ok message width

    /// Render each task on its own line, each at most `width` columns, finished tasks in `theme`, drawn with
    /// the glyphs of `glyphs` (see `Line.renderFor`, `finishedLineFor`).
    let renderFor (glyphs: GlyphSet) (theme: Theme) (level: ColourLevel) (tasks: TaskLine list) (width: int) : string list =
        tasks
        |> List.map (fun t ->
            match t.Outcome with
            | Some(ok, message) -> finishedLineFor glyphs theme level ok message width
            | None -> Line.renderFor glyphs level t.Columns t.View width)

    /// Render each task on its own line, each at most `width` columns, finished tasks in `theme`.
    let renderThemed (theme: Theme) (level: ColourLevel) (tasks: TaskLine list) (width: int) : string list =
        renderFor GlyphSet.Unicode theme level tasks width

    /// Render each task on its own line, each at most `width` columns. See `renderThemed`.
    let render (level: ColourLevel) (tasks: TaskLine list) (width: int) : string list =
        renderThemed Theme.defaultTheme level tasks width

    /// Move to the start of a block of `lines` lines (the cursor is just below it) and clear it and everything
    /// under it. Empty when there is no block.
    let erase (lines: int) : string =
        if lines <= 0 then
            ""
        else
            "\r\u001b[" + string lines + "A\u001b[0J"

    /// Draw `lines` in place of a block of `previous` lines. Every line ends in a newline, so the cursor ends
    /// just below the new block.
    let redraw (previous: int) (lines: string list) : string =
        erase previous + (lines |> List.map (fun l -> l + "\n") |> String.concat "")
