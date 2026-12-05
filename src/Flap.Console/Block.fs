namespace Flap.Console

/// Vertical alignment of a shorter block next to a taller one.
type VAlign =
    | Top
    | Middle
    | Bottom

/// How many columns a grid has. Used qualified: `GridColumns.Count 3`.
[<RequireQualifiedAccess>]
type GridColumns =
    /// As many as fit in the width, at the widest block's width plus the gap (at least one). The default.
    | Auto
    /// This many, or fewer when the width cannot hold them at one column each.
    | Count of int

/// How the columns of a grid are sized. Used qualified: `GridSizing.Equal`.
[<RequireQualifiedAccess>]
type GridSizing =
    /// Every column as wide as the widest block (or as the width allows). The default.
    | Equal
    /// Each column as wide as its own widest block.
    | Content

/// Options for `Block.grid`. Build from `GridOptions.defaults` and pipe in changes.
type GridOptions =
    { GridColumns: GridColumns
      /// A cap on the number of columns when they are chosen from the width.
      GridMax: int option
      GridSizing: GridSizing
      /// Grow the columns so the grid is exactly as wide as the width given.
      GridFill: bool
      /// Spaces between columns.
      GridGap: int
      /// Empty lines between rows.
      GridRowGap: int
      /// Where a block sits in a row taller than itself.
      GridVAlign: VAlign
      /// Where a block sits in a column wider than itself.
      GridAlign: Align
      /// Word-wrap blocks wider than their column (the default); otherwise cut them with `…`.
      GridWrap: bool }

module GridOptions =

    /// Columns chosen from the width, equal widths, one space between columns, no row gap, tops aligned, left
    /// aligned, wide blocks wrapped.
    let defaults : GridOptions =
        { GridColumns = GridColumns.Auto
          GridMax = None
          GridSizing = GridSizing.Equal
          GridFill = false
          GridGap = 1
          GridRowGap = 0
          GridVAlign = Top
          GridAlign = Left
          GridWrap = true }

    /// Exactly `n` columns (fewer when they would not fit).
    let columns (n: int) (o: GridOptions) : GridOptions = { o with GridColumns = GridColumns.Count(max 1 n) }
    /// At most `n` columns when they are chosen from the width.
    let maxColumns (n: int) (o: GridOptions) : GridOptions = { o with GridMax = Some(max 1 n) }
    /// Every column the same width (the default).
    let equal (o: GridOptions) : GridOptions = { o with GridSizing = GridSizing.Equal }
    /// Each column as wide as its own content.
    let content (o: GridOptions) : GridOptions = { o with GridSizing = GridSizing.Content }
    /// Grow the columns to use all of the width.
    let fill (o: GridOptions) : GridOptions = { o with GridFill = true }
    /// Spaces between columns.
    let gap (n: int) (o: GridOptions) : GridOptions = { o with GridGap = max 0 n }
    /// Empty lines between rows.
    let rowGap (n: int) (o: GridOptions) : GridOptions = { o with GridRowGap = max 0 n }
    let valign (v: VAlign) (o: GridOptions) : GridOptions = { o with GridVAlign = v }
    let align (a: Align) (o: GridOptions) : GridOptions = { o with GridAlign = a }
    /// Cut blocks wider than their column with `…` instead of wrapping them.
    let noWrap (o: GridOptions) : GridOptions = { o with GridWrap = false }

/// A block in a grid and the number of columns it spans. Build with `Block.cell`, `Block.span` or `Block.fullRow`.
type GridCell =
    { CellBlock: string
      CellSpan: int }

/// Helpers for blocks: multi-line strings that are laid out as a unit (a rendered table, panel or tree).
/// Widths are display columns (ANSI-aware, wide-character aware, see `Width`). Everything here is pure, so it
/// is Native AOT and Fable friendly.
///
/// A block is a plain string with `\n` (or `\r\n`) between lines; the empty string is a block of one empty
/// line. A style should be closed at the end of each line, which `Width.wrap` and every renderer in this
/// package guarantee, because the padding added here is plain spaces.
module Block =

    let private spaces (n: int) : string = String.replicate (max 0 n) " "

    /// The lines of a block, split on `\n` or `\r\n`. The empty string is one empty line.
    let lines (block: string) : string list =
        block.Replace("\r\n", "\n").Split('\n') |> List.ofArray

    /// Lines back into a block.
    let unlines (ls: string list) : string = String.concat "\n" ls

    /// The width of the widest line, in columns.
    let width (block: string) : int =
        lines block |> List.fold (fun m l -> max m (Width.display l)) 0

    /// The number of lines.
    let height (block: string) : int = (lines block).Length

    /// The lines of a block made to fit `w` columns: a line that is too wide is word-wrapped (only then, so
    /// deliberate spacing survives) or, with `wrap` false, cut with `…`.
    let fitLines (wrap: bool) (w: int) (block: string) : string list =
        let w = max 1 w

        lines block
        |> List.collect (fun l ->
            if Width.display l <= w then [ l ]
            elif wrap then Width.wrap w l
            else [ Width.truncate w l ])

    /// `fitLines` as a block.
    let fit (wrap: bool) (w: int) (block: string) : string = fitLines wrap w block |> unlines

    /// Pad every line with spaces to `w` columns, aligned `Left`, `Right` or `Centre`. A line that is already
    /// at least `w` wide is left as it is.
    let padTo (align: Align) (w: int) (block: string) : string =
        lines block |> List.map (Width.pad align w) |> unlines

    /// Pad every line to the width of the widest one, so the block is a rectangle.
    let rectangle (align: Align) (block: string) : string = padTo align (width block) block

    /// Indent each non-empty line by `n` spaces.
    let indent (n: int) (block: string) : string =
        let pre = spaces n
        lines block |> List.map (fun l -> if l = "" then l else pre + l) |> unlines

    /// Space around a block: `top` and `bottom` empty lines, `left` spaces before each non-empty line and,
    /// with a `right` margin, spaces after each line padded to the block's width.
    let margin (top: int) (right: int) (bottom: int) (left: int) (block: string) : string =
        let w = width block
        let pre = spaces left
        let post = spaces right

        let body =
            lines block
            |> List.map (fun l ->
                let padded = if right > 0 then Width.pad Left w l + post else l
                if padded = "" then padded else pre + padded)

        List.replicate (max 0 top) "" @ body @ List.replicate (max 0 bottom) "" |> unlines

    // Place blocks side by side. `widths` gives a column width per block (missing entries and narrower
    // widths fall back to the block's own width); every column but the last is padded so the next one
    // lines up, and trailing spaces are trimmed.
    let private joinColumns (valign: VAlign) (gap: int) (widths: int list) (blocks: string list) : string =
        match blocks with
        | [] -> ""
        | _ ->
            let cols = blocks |> List.map lines
            let height = cols |> List.map List.length |> List.max

            let colWidth (i: int) (ls: string list) =
                let own = ls |> List.fold (fun m l -> max m (Width.display l)) 0

                match List.tryItem i widths with
                | Some w -> max w own
                | None -> own

            let sizes = cols |> List.mapi colWidth

            let placed =
                cols
                |> List.map (fun ls ->
                    let missing = height - ls.Length

                    let above =
                        match valign with
                        | Top -> 0
                        | Middle -> missing / 2
                        | Bottom -> missing

                    List.replicate above "" @ ls @ List.replicate (missing - above) "" |> Array.ofList)

            let last = cols.Length - 1
            let sep = spaces gap

            [ for row in 0 .. height - 1 ->
                  placed
                  |> List.mapi (fun i col -> if i = last then col.[row] else Width.pad Left sizes.[i] col.[row])
                  |> String.concat sep
                  |> fun line -> line.TrimEnd(' ') ]
            |> unlines

    /// Put blocks side by side with `gap` spaces between them. A block shorter than the tallest is padded
    /// with empty lines according to `valign`. Lines have no trailing spaces.
    let joinH (valign: VAlign) (gap: int) (blocks: string list) : string = joinColumns valign gap [] blocks

    /// Stack blocks with `gap` empty lines between them. With `Right` or `Centre` every line is padded to the
    /// widest block's width so they line up; with `Left` lines are left as they are.
    let joinV (align: Align) (gap: int) (blocks: string list) : string =
        match blocks with
        | [] -> ""
        | _ ->
            let w = blocks |> List.map width |> List.max

            let aligned (b: string) =
                match align with
                | Left -> b
                | _ -> padTo align w b

            blocks |> List.map aligned |> String.concat (String.replicate (max 0 gap + 1) "\n")

    /// Columns of fixed `widths`: each block is word-wrapped to its column (ANSI-aware) and the columns are
    /// put side by side with `gap` spaces between them, tops aligned. Blocks beyond the list of widths keep
    /// their own width, unwrapped.
    let columns (widths: int list) (gap: int) (blocks: string list) : string =
        let wrapped =
            blocks
            |> List.mapi (fun i b ->
                match List.tryItem i widths with
                | Some w ->
                    match Width.wrap (max 1 w) b with
                    | [] -> ""
                    | ls -> unlines ls
                | None -> b)

        joinColumns Top gap widths wrapped

    // `n` shared out as evenly as possible over `parts`, the first `n % parts` getting one more.
    let private spread (n: int) (parts: int) : int list =
        [ for i in 0 .. parts - 1 -> n / parts + (if i < n % parts then 1 else 0) ]

    // Rows of (block, first column, columns spanned): cells flow left to right and a cell that does not fit
    // the rest of the row starts a new one. A span is cut to the number of columns.
    let private place (cols: int) (cells: (string * int) list) : (string * int * int) list list =
        let rows = ResizeArray<ResizeArray<string * int * int>>()
        let mutable col = 0

        for (b, sp) in cells do
            let s = min cols (max 1 sp)

            if rows.Count = 0 || col + s > cols then
                rows.Add(ResizeArray())
                col <- 0

            rows.[rows.Count - 1].Add((b, col, s))
            col <- col + s

        rows |> Seq.map List.ofSeq |> List.ofSeq

    // The grid for (block, span) cells in at most `total` columns.
    let private gridCore (o: GridOptions) (cells: (string * int) list) (total: int) : string =
        match cells with
        | [] -> ""
        | _ ->
            let total = max 1 total
            let gap = max 0 o.GridGap
            let singles = cells |> List.filter (fun (_, s) -> s = 1) |> List.map (fst >> width)
            let widest = max 1 (if singles.IsEmpty then cells |> List.map (fst >> width) |> List.max else List.max singles)
            let room = (total + gap) / (1 + gap)

            let cols =
                match o.GridColumns with
                | GridColumns.Count n -> min (max 1 n) room
                | GridColumns.Auto ->
                    // No more columns than cells can fill; a full-row cell needs none of its own.
                    let needed =
                        cells
                        |> List.sumBy (fun (_, s) -> if s = System.Int32.MaxValue then 0 else min s 1000)
                        |> max 1

                    let capped = match o.GridMax with Some m -> min m needed | None -> needed
                    max 1 (min capped ((total + gap) / (widest + gap)) |> min room)

            let avail = max cols (total - gap * (cols - 1))
            let rows = place cols cells

            let widths =
                match o.GridSizing with
                | GridSizing.Equal ->
                    if o.GridFill then spread avail cols
                    else List.replicate cols (max 1 (min widest (avail / cols)))
                | GridSizing.Content ->
                    let natural = Array.create cols 1

                    for row in rows do
                        for (b, c, s) in row do
                            if s = 1 then natural.[c] <- max natural.[c] (width b)

                    let mutable excess = Array.sum natural - avail

                    while excess > 0 do
                        let widest = Array.max natural
                        natural.[Array.findIndex (fun n -> n = widest) natural] <- widest - 1
                        excess <- excess - 1

                    let extra = if o.GridFill then spread (avail - Array.sum natural) cols else List.replicate cols 0
                    List.mapi (fun i e -> natural.[i] + e) extra

            let widths = Array.ofList widths
            let sep = gap

            let renderRow (row: (string * int * int) list) =
                let segs =
                    row
                    |> List.map (fun (b, c, s) ->
                        let w = (Array.sub widths c s |> Array.sum) + sep * (s - 1)
                        let fitted = fit o.GridWrap w b
                        w, (match o.GridAlign with Left -> fitted | a -> padTo a w fitted))

                joinColumns o.GridVAlign sep (List.map fst segs) (List.map snd segs)

            rows |> List.map renderRow |> joinV Left (max 0 o.GridRowGap)

    /// Blocks in rows and columns, drawn in at most `width` columns. Blocks flow left to right, then down.
    /// The number of columns comes from the width (or `GridOptions.columns`); the cells of a column share a
    /// width, the cells of a row share a height, and a block wider than its column is wrapped (or cut with
    /// `noWrap`), so the grid never exceeds `width`. An empty list gives the empty string.
    let grid (options: GridOptions) (blocks: string list) (width: int) : string =
        gridCore options (blocks |> List.map (fun b -> b, 1)) width

    /// A block that takes one column.
    let cell (block: string) : GridCell = { CellBlock = block; CellSpan = 1 }

    /// A block that spans `n` columns (a header across the grid). It is drawn as wide as the columns it covers
    /// and the gaps between them, and starts a new row when the rest of the current one is too short. A span
    /// wider than the grid is cut to the number of columns.
    let span (n: int) (block: string) : GridCell = { CellBlock = block; CellSpan = max 1 n }

    /// A block that takes a whole row, however many columns the grid has.
    let fullRow (block: string) : GridCell = { CellBlock = block; CellSpan = System.Int32.MaxValue }

    /// `grid` for cells that can span columns. Spanning cells do not decide the width of a column, so a wide
    /// header never widens the grid; it is wrapped to the columns it covers. A grid of nothing but spans
    /// takes its column count from the widest.
    let gridCells (options: GridOptions) (cells: GridCell list) (width: int) : string =
        gridCore options (cells |> List.map (fun c -> c.CellBlock, c.CellSpan)) width

    /// A horizontal rule with a title set into it, for example `╭─ Title ───────╮`: `Start`, then fill, the
    /// title with a space on each side, more fill, and `End`, exactly `width` columns wide. `line` paints the
    /// rule's glyphs and `title` paints the title text (the spaces around it are painted as part of the rule).
    /// The title is aligned with `align` and shortened with `…` so at least one fill glyph is left on each
    /// side; with no room for any title, or an empty one, the rule is drawn without it. A fill glyph that is
    /// not one column wide is repeated as often as fits.
    let titledRuleWith
        (line: string -> string)
        (title: string -> string)
        (rule: Rule)
        (align: Align)
        (text: string)
        (w: int)
        : string =
        let edges = Width.display rule.Start + Width.display rule.End
        let inner = max 0 (w - edges)
        let fw = max 1 (Width.display rule.Fill)
        let fill (n: int) = if n <= 0 then "" else line (String.replicate (n / fw) rule.Fill)
        let one = text.Replace("\r", "").Replace("\n", " ")
        let room = inner - 4 * fw
        let label = if one = "" || room <= 0 then "" else Width.truncate room one

        let body =
            if label = "" then
                fill inner
            else
                let tw = Width.display label + 2
                let total = inner - tw
                let leftFill, rightFill =
                    match align with
                    | Left -> fw, total - fw
                    | Right -> total - fw, fw
                    | Centre -> total / 2, total - total / 2

                fill leftFill + line " " + title label + line " " + fill rightFill

        line rule.Start + body + line rule.End

    /// `titledRuleWith id id`: no painting.
    let titledRule (rule: Rule) (align: Align) (text: string) (w: int) : string =
        titledRuleWith id id rule align text w

/// Painting shared by the layout components.
module internal Looks =

    /// A painter for a `TableLook` at a colour level: themes are converted to the level, the empty string is
    /// never painted, and no look leaves text as it is.
    let paint (theme: Theme) (level: ColourLevel) (look: TableLook option) : string -> string =
        let d = Theme.downgrade level theme

        let apply (s: Style) (text: string) = if text = "" then text else Style.renderAt level s text

        match look with
        | None -> id
        | Some(TableLook.Fixed s) -> apply s
        | Some(TableLook.Themed e) -> apply (Theme.styleOf e d)
