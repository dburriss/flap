namespace Flap.Tui

open System.Text
open Flap.Console

/// How a program owns the terminal.
[<RequireQualifiedAccess>]
type Mode =
    /// The alternate screen: the program has the whole terminal and the shell's screen comes back when it
    /// ends. Rows are addressed absolutely.
    | AlternateScreen
    /// Below the current line, in the normal screen: what the program draws stays in the scrollback when it
    /// ends. Rows are addressed relative to where the UI started, because the terminal scrolls.
    | Inline

/// One step from what is on the terminal to the next frame. Rows are zero-based within the frame.
[<RequireQualifiedAccess>]
type Change =
    /// What was drawn can no longer be trusted (the terminal was resized): erase it and start from a blank
    /// screen (alternate screen) or from the top of the UI (inline, where `rowsAbove` is how many rows up that
    /// is from the cursor).
    | Reset of rowsAbove: int
    /// Inline only: the UI gets one more row, this one, by a newline from its last row, so the terminal scrolls
    /// when it has to. The cursor ends on the new row.
    | Grow of row: int
    /// The row shows this text (never empty).
    | Write of row: int * text: string
    /// The row is blank.
    | Erase of row: int
    /// Every row from this one down is blank.
    | Trim of row: int
    /// Put the terminal cursor here and show it, or hide it (`None`).
    | Place of Cursor option

/// What is on the terminal after the last draw: the frame as clipped to the terminal, and enough to find the
/// way back to it. Start from `Render.initial`.
type RenderState =
    {
        /// The terminal size the lines were laid out for.
        Size: Size
        /// The rows on the terminal, as drawn (clipped to the size).
        Shown: string[]
        /// Where the terminal cursor was placed; `None` when it is hidden.
        Placed: Cursor option
        /// Inline only: the row, relative to the first row of the UI, the terminal cursor is on.
        Row: int
    }

/// Turns frames into the text that updates a terminal, for both modes. Pure: it returns strings and never
/// writes. Only the lines that changed are written (a line diff), and the cursor is moved the cheap way for the
/// mode: absolute moves in the alternate screen, relative moves inline.
///
/// Lines are cut to the terminal's width (measured with `Width.display`, so wide characters count as two) and
/// to its height; an inline frame can never be taller than the terminal because the rows that scrolled off
/// cannot be reached again. Each line is written after a reset of the text attributes, so styles do not leak
/// from one line to the next. The terminal is assumed to be in raw mode, where a newline does not return the
/// carriage, so every line break is a `\r\n`.
[<RequireQualifiedAccess>]
module Render =

    let private csi = "\u001b["

    /// Nothing drawn yet, for a terminal of this size (the cursor hidden, as `enter` leaves it).
    let initial (size: Size) : RenderState =
        { Size = size
          Shown = [||]
          Placed = None
          Row = 0 }

    /// The text that sets the terminal up: the alternate screen cleared, or nothing but a hidden cursor inline.
    let enter (mode: Mode) : string =
        match mode with
        | Mode.AlternateScreen -> "\u001b[?1049h\u001b[?25l\u001b[2J\u001b[H"
        | Mode.Inline -> "\u001b[?25l"

    /// The text that hands the terminal back: the screen the shell had (alternate screen), or the cursor on a
    /// fresh line below the UI, which stays in the scrollback (inline). The cursor is shown again.
    let leave (mode: Mode) (state: RenderState) : string =
        match mode with
        | Mode.AlternateScreen -> "\u001b[0m\u001b[?25h\u001b[?1049l"
        | Mode.Inline ->
            let bottom = max 1 state.Shown.Length - 1
            let down = bottom - state.Row
            let moveDown = if down > 0 then csi + string down + "B" else ""
            let newLine = if state.Shown.Length = 0 then "\r" else "\r\n"
            moveDown + newLine + "\u001b[0m\u001b[?25h"

    /// The lines of a frame as they will be shown: newlines split, cut to the width, at most the height; and the
    /// cursor moved to a place that exists.
    let clip (mode: Mode) (size: Size) (frame: Frame) : string[] * Cursor option =
        let width = max 1 size.Width
        let height = max 1 size.Height

        let split (line: string) : string list =
            if line.IndexOf '\n' >= 0 then
                List.ofArray (line.Replace("\r\n", "\n").Split '\n')
            else
                [ line ]

        let lines =
            frame.Lines
            |> List.collect split
            |> List.truncate height
            |> List.map (fun l -> Width.truncateWith "" width l)
            |> Array.ofList

        let lastRow =
            match mode with
            | Mode.AlternateScreen -> height - 1
            | Mode.Inline -> max 1 lines.Length - 1

        let cursor =
            frame.Cursor
            |> Option.map (fun c ->
                { Row = max 0 (min lastRow c.Row)
                  Column = max 0 (min (width - 1) c.Column) })

        lines, cursor

    let private lineAt (lines: string[]) (row: int) : string =
        if row < lines.Length then lines.[row] else ""

    // How many terminal rows a line takes once the terminal is `width` wide and wraps it.
    let private wrappedRows (width: int) (line: string) : int =
        if width <= 0 then 1 else max 1 ((Width.display line + width - 1) / width)

    // Inline: where the cursor row is after a resize. A terminal that got narrower wraps the old lines, so the
    // rows above the cursor are counted again at the new width. Best effort: how a terminal reflows is its own
    // business, and the column the cursor was in is not known.
    let private rowAfterResize (before: RenderState) (size: Size) : int =
        if before.Size.Width = size.Width then
            before.Row
        else
            let rows = [ 0 .. before.Row - 1 ] |> List.sumBy (fun i -> wrappedRows size.Width (lineAt before.Shown i))
            rows

    /// The changes that take the terminal from `before` to `frame`: only the rows that differ, nothing at all
    /// when nothing does. A change of size redraws everything.
    let diff (mode: Mode) (size: Size) (before: RenderState) (frame: Frame) : Change list =
        let lines, cursor = clip mode size frame
        let reset = before.Size <> size
        let previous = if reset then [||] else before.Shown
        let changes = ResizeArray<Change>()

        if reset then
            changes.Add(
                Change.Reset(
                    match mode with
                    | Mode.AlternateScreen -> 0
                    | Mode.Inline -> rowAfterResize before size
                )
            )

        let rowsOf (l: string[]) =
            match mode with
            | Mode.AlternateScreen -> l.Length
            | Mode.Inline -> max 1 l.Length

        let nextRows = rowsOf lines
        let previousRows = rowsOf previous

        for row in 0 .. nextRows - 1 do
            if mode = Mode.Inline && row >= previousRows then
                changes.Add(Change.Grow row)

            let next = lineAt lines row

            if next <> lineAt previous row then
                changes.Add(if next = "" then Change.Erase row else Change.Write(row, next))

        if previousRows > nextRows then
            changes.Add(Change.Trim nextRows)

        if changes.Count > 0 || cursor <> before.Placed then
            changes.Add(Change.Place cursor)

        List.ofSeq changes

    // The text for the changes and the row the terminal cursor ends on (inline; 0 in the alternate screen).
    let private emit (mode: Mode) (before: RenderState) (changes: Change list) : string * int =
        let sb = StringBuilder()
        let inline_ = (mode = Mode.Inline)
        let mutable at = before.Row
        let mutable bottom = max 1 before.Shown.Length - 1
        let mutable shown = before.Placed.IsSome
        // whether the cursor is known to be in the first column (after a newline or a carriage return)
        let mutable lineStart = false

        let moveTo (row: int) =
            if row > at then sb.Append(csi).Append(string (row - at)).Append("B") |> ignore
            elif row < at then sb.Append(csi).Append(string (at - row)).Append("A") |> ignore
            at <- row

        let absolute (row: int) (column: int) =
            sb.Append(csi).Append(string (row + 1)).Append(";").Append(string (column + 1)).Append("H") |> ignore

        // draw nothing with the cursor showing: it would jump about while the rows are written
        if not changes.IsEmpty && shown && (changes |> List.exists (fun c -> match c with Change.Place _ -> false | _ -> true)) then
            sb.Append(csi).Append("?25l") |> ignore
            shown <- false

        for change in changes do
            match change with
            | Change.Reset up ->
                if inline_ then
                    if up > 0 then sb.Append(csi).Append(string up).Append("A") |> ignore
                    sb.Append("\r").Append(csi).Append("J") |> ignore
                    at <- 0
                    bottom <- 0
                    lineStart <- true
                else
                    sb.Append(csi).Append("2J").Append(csi).Append("H") |> ignore
            | Change.Grow row ->
                moveTo bottom
                sb.Append("\r\n") |> ignore
                at <- row
                bottom <- row
                lineStart <- true
            | Change.Write(row, text) ->
                if inline_ then
                    moveTo row
                    if not lineStart then sb.Append("\r") |> ignore
                else
                    absolute row 0

                lineStart <- false
                sb.Append(csi).Append("0m").Append(csi).Append("2K").Append(text).Append(csi).Append("0m") |> ignore
            | Change.Erase row ->
                if inline_ then moveTo row else absolute row 0
                sb.Append(csi).Append("2K") |> ignore
            | Change.Trim row ->
                if inline_ then
                    moveTo row
                    sb.Append("\r") |> ignore
                    lineStart <- true
                    bottom <- row - 1
                else
                    absolute row 0

                sb.Append(csi).Append("J") |> ignore
            | Change.Place(Some c) ->
                if inline_ then
                    moveTo c.Row
                    sb.Append(csi).Append(string (c.Column + 1)).Append("G") |> ignore
                    lineStart <- false
                else
                    absolute c.Row c.Column
                if not shown then sb.Append(csi).Append("?25h") |> ignore
                shown <- true
            | Change.Place None ->
                if shown then sb.Append(csi).Append("?25l") |> ignore
                shown <- false
                // inline: after a Trim the cursor is below the UI; step back onto its last row
                if inline_ && at > bottom then moveTo bottom

        sb.ToString(), (if inline_ then at else 0)

    /// The text that carries out `changes` (from `diff` with the same `before`), starting from where `before`
    /// left the cursor.
    let toString (mode: Mode) (before: RenderState) (changes: Change list) : string = fst (emit mode before changes)

    /// Draw `frame`: the text to write, and the state to pass to the next draw. The text is empty when nothing
    /// changed.
    let draw (mode: Mode) (size: Size) (before: RenderState) (frame: Frame) : string * RenderState =
        let changes = diff mode size before frame
        let lines, cursor = clip mode size frame
        let text, row = emit mode before changes

        text,
        { Size = size
          Shown = lines
          Placed = cursor
          Row = row }

    /// Write `text` above the UI (`Cmd.Print`): the UI is erased, the text written so it stays in the
    /// scrollback, and the state is the empty one, so the next `draw` puts the whole UI back below the text.
    /// The alternate screen has no scrollback, so nothing is written and the state is unchanged.
    let print (mode: Mode) (before: RenderState) (text: string) : string * RenderState =
        match mode with
        | Mode.AlternateScreen -> "", before
        | Mode.Inline ->
            let sb = StringBuilder()
            if before.Placed.IsSome then sb.Append(csi).Append("?25l") |> ignore
            if before.Row > 0 then sb.Append(csi).Append(string before.Row).Append("A") |> ignore
            sb.Append("\r").Append(csi).Append("J") |> ignore

            let body = if text.EndsWith "\n" then text.Substring(0, text.Length - 1) else text

            for line in body.Replace("\r\n", "\n").Split '\n' do
                sb.Append(line).Append(csi).Append("0m\r\n") |> ignore

            sb.ToString(),
            { before with
                Shown = [||]
                Placed = None
                Row = 0 }
