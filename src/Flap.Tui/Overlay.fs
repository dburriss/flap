namespace Flap.Tui

open System.Text
open Flap.Console

/// Draws a box over a frame that is already rendered: a modal, a menu or a help overlay. `Region` only places
/// tiles side by side, so this works on the finished lines instead. The box replaces the cells under it, and the
/// rest of each line is cut at the right display columns (a wide character counts as two, an escape sequence as
/// none and is never split), with the line's style put back after the box. Pure; compiles under Fable.
[<RequireQualifiedAccess>]
module Overlay =

    let private esc = '\u001b'
    let private reset = "\u001b[0m"
    let private closeLink = "\u001b]8;;\u001b\\"

    let private isEscape (token: string) = token.Length > 0 && token.[0] = esc
    let private isSgr (e: string) = e.StartsWith "\u001b[" && e.EndsWith "m"
    let private isReset (e: string) = e = reset || e = "\u001b[m"

    // `line` with the `width` columns from `column` replaced by `box` (already exactly `width` columns wide).
    let private cover (column: int) (width: int) (box: string) (line: string) : string =
        let stop = column + width
        let left = StringBuilder()
        let right = StringBuilder()
        // The SGR sequences in force since the last reset, so the right part can be drawn in the same style.
        let style = ResizeArray<string>()
        let mutable col = 0
        let mutable rightStarted = false

        let startRight () =
            if not rightStarted then
                rightStarted <- true

                for s in style do
                    right.Append s |> ignore

        for token in Width.graphemes line do
            if isEscape token then
                if col <= column then
                    left.Append token |> ignore
                elif col >= stop then
                    startRight ()
                    right.Append token |> ignore

                if isSgr token then
                    if isReset token then style.Clear() else style.Add token
            else
                let w = Width.display token
                let first = col
                let last = col + w
                col <- last

                if last <= column then
                    left.Append token |> ignore
                elif first >= stop then
                    startRight ()
                    right.Append token |> ignore
                elif w > 0 then
                    // A wide character cut by an edge of the box: the half that is left becomes spaces.
                    if first < column then
                        left.Append(String.replicate (column - first) " ") |> ignore

                    if last > stop then
                        startRight ()
                        right.Append(String.replicate (last - stop) " ") |> ignore

        let leftText = left.ToString()
        let leftWidth = Width.display leftText
        let padded = leftText + String.replicate (max 0 (column - leftWidth)) " "
        let leftStyled = padded.IndexOf esc >= 0
        // a box that already ends in a reset (a themed panel does) needs no second one
        let boxStyled = box.IndexOf esc >= 0 && not (box.EndsWith reset)

        padded
        + (if padded.Contains "\u001b]8;" then closeLink else "")
        + (if leftStyled then reset else "")
        + box
        + (if boxStyled then reset else "")
        + right.ToString()

    /// `base` with `box` drawn over it, its top left cell at `row` and `column` (zero-based), for a terminal of
    /// `size`. The box is made rectangular (each line padded to the widest), then clipped to the terminal: columns
    /// and rows outside `size` are not drawn, and a negative `row` or `column` is taken as 0. Each covered line of
    /// `base` is cut at the box's edges and keeps its style on both sides; a `base` with fewer lines than the box
    /// reaches gets empty lines. The base is otherwise untouched, so the result has the longer of the two lengths.
    let at (size: Size) (row: int) (column: int) (box: string list) (``base``: string list) : string list =
        let row = max 0 row
        let column = max 0 column
        let room = min (List.length box) (size.Height - row)
        let wide = box |> List.fold (fun m l -> max m (Width.display l)) 0
        let width = min wide (size.Width - column)

        if room <= 0 || width <= 0 then
            ``base``
        else
            let cells =
                box
                |> List.truncate room
                |> List.map (fun l -> Width.pad Align.Left width (Width.takeColumns width l))

            let lines = ``base`` @ List.replicate (max 0 (row + room - List.length ``base``)) ""

            lines
            |> List.mapi (fun i line ->
                if i >= row && i < row + room then
                    cover column width (List.item (i - row) cells) line
                else
                    line)

    /// `at` with the box centred in `size` (the extra row or column goes below and to the right). A box larger than
    /// the terminal is clipped to it.
    let centre (size: Size) (box: string list) (``base``: string list) : string list =
        let height = min (List.length box) size.Height
        let wide = box |> List.fold (fun m l -> max m (Width.display l)) 0
        let width = min wide size.Width
        at size ((size.Height - height) / 2) ((size.Width - width) / 2) box ``base``

    /// A bordered, titled block of `lines` for `at` or `centre`, in the look's theme and glyph set (an ASCII
    /// border with `GlyphSet.Ascii`). As wide as its longest line plus the border and one column of padding, but
    /// never wider than `width`; a line that does not fit is word-wrapped (`Width.wrap`) with its own leading
    /// spaces as the hanging indent, so the box grows taller instead of cutting text. An empty `title` draws no
    /// title.
    let dialog (look: Look) (title: string) (width: int) (lines: string list) : string list =
        // inside the border and its one column of padding each side
        let inner = max 1 (width - 4)

        let fitted =
            lines
            |> List.collect (fun l ->
                let hang = l.Length - l.TrimStart(' ').Length
                Width.wrapIndented "" (String.replicate hang " ") inner l)

        Panel.create (String.concat "\n" fitted)
        |> Panel.title title
        |> Panel.border Border.rounded
        |> Panel.forGlyphs look.Glyphs
        |> Panel.noWrap
        |> Panel.renderThemed look.Theme look.Level
        <| max 1 width
        |> fun s -> s.Split('\n') |> List.ofArray
