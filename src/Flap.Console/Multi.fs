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

    /// `✔ message` (green) or `✘ message` (red), shortened to `width`.
    let finishedLine (level: ColourLevel) (ok: bool) (message: string) (width: int) : string =
        let style = Style.empty |> Style.fg (if ok then Green else Red)
        let symbol = Style.renderAt level style (if ok then "✔" else "✘")
        symbol + " " + Width.truncate (width - 2) message

    /// Render each task on its own line, each at most `width` columns.
    let render (level: ColourLevel) (tasks: TaskLine list) (width: int) : string list =
        tasks
        |> List.map (fun t ->
            match t.Outcome with
            | Some(ok, message) -> finishedLine level ok message width
            | None -> Line.render level t.Columns t.View width)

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
