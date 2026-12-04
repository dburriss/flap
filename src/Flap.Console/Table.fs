namespace Flap.Console

/// How a table is drawn.
type Border =
    /// `+---+` and `|`: safe everywhere, including logs.
    | Ascii
    /// Box-drawing characters: `┌───┐` and `│`.
    | Unicode
    /// No lines; columns are separated by two spaces.
    | NoBorder

/// What a column does with a cell that is wider than the column.
type Overflow =
    /// Cut the cell with `…`. Newlines inside the cell become a space, so the row stays one line.
    | Truncate
    /// Word-wrap the cell onto several lines. `\n` (or `\r\n`) inside the cell starts a new line.
    | Wrap

/// A table column. `MinWidth` and `MaxWidth` bound the column when fitting to a width; `Overflow` says
/// whether cells that do not fit are truncated or wrapped.
type Column =
    { Header: string
      Align: Align
      MinWidth: int
      MaxWidth: int option
      Overflow: Overflow }

/// A table. Cells may contain ANSI-styled text. A row is one line unless it has a cell in a `Wrap` column
/// that wraps or contains a newline.
type Table =
    { Columns: Column list
      Rows: string list list
      Border: Border
      ShowHeader: bool }

/// Pure table building and rendering. No I/O.
///
/// By default cells that do not fit the available width are truncated with `…`, and newlines inside a cell
/// are replaced with a space, so every row is exactly one line. A column set to `Wrap` (see `wrapCol`)
/// wraps its cells instead and honours newlines; its row grows to as many lines as its tallest cell.
module Table =

    /// A table with no columns. Rendering it gives the empty string.
    let empty =
        { Columns = []
          Rows = []
          Border = Unicode
          ShowHeader = true }

    /// Append a left-aligned column with the given header.
    let column (header: string) (t: Table) : Table =
        { t with
            Columns =
                t.Columns
                @ [ { Header = header
                      Align = Left
                      MinWidth = 1
                      MaxWidth = None
                      Overflow = Truncate } ] }

    let private mapCol (i: int) (f: Column -> Column) (t: Table) : Table =
        { t with Columns = t.Columns |> List.mapi (fun j c -> if i = j then f c else c) }

    /// Set the alignment of the column at index `col` (0-based). An out-of-range index changes nothing.
    let alignAs (col: int) (a: Align) (t: Table) : Table = mapCol col (fun c -> { c with Align = a }) t

    /// Cap the width of the column at index `col` (0-based).
    let maxWidth (col: int) (w: int) (t: Table) : Table =
        mapCol col (fun c -> { c with MaxWidth = Some w }) t

    /// Never shrink the column at index `col` (0-based) below `w` columns when fitting.
    let minWidth (col: int) (w: int) (t: Table) : Table = mapCol col (fun c -> { c with MinWidth = w }) t

    /// Choose what the column at index `col` (0-based) does with cells that do not fit: `Truncate` (the
    /// default) or `Wrap`. An out-of-range index changes nothing.
    let overflowAs (col: int) (o: Overflow) (t: Table) : Table =
        mapCol col (fun c -> { c with Overflow = o }) t

    /// Wrap the cells of the column at index `col` (0-based) onto several lines instead of truncating them.
    /// Shorthand for `overflowAs col Wrap`.
    let wrapCol (col: int) (t: Table) : Table = overflowAs col Wrap t

    /// Append a row. Missing cells render empty; extra cells are dropped.
    let row (cells: string list) (t: Table) : Table = { t with Rows = t.Rows @ [ cells ] }

    /// Append several rows.
    let rows (rs: string list list) (t: Table) : Table = { t with Rows = t.Rows @ rs }

    /// Choose the border style.
    let border (b: Border) (t: Table) : Table = { t with Border = b }

    /// Omit the header row.
    let noHeader (t: Table) : Table = { t with ShowHeader = false }

    type private Glyphs =
        { H: string
          V: string
          TL: string
          TM: string
          TR: string
          ML: string
          MM: string
          MR: string
          BL: string
          BM: string
          BR: string }

    let private ascii =
        { H = "-"
          V = "|"
          TL = "+"
          TM = "+"
          TR = "+"
          ML = "+"
          MM = "+"
          MR = "+"
          BL = "+"
          BM = "+"
          BR = "+" }

    let private unicode =
        { H = "─"
          V = "│"
          TL = "┌"
          TM = "┬"
          TR = "┐"
          ML = "├"
          MM = "┼"
          MR = "┤"
          BL = "└"
          BM = "┴"
          BR = "┘" }

    // Shrinks columns widest first, one column at a time, never below `floors`. Only columns marked in
    // `eligible` shrink. Mutates `w`.
    let private shrink (available: int) (floors: int[]) (eligible: bool[]) (w: int[]) : unit =
        let mutable total = Array.sum w
        let mutable canShrink = true

        while total > available && canShrink do
            let mutable best = -1

            for i in 0 .. w.Length - 1 do
                if eligible.[i] && w.[i] > floors.[i] && (best < 0 || w.[i] >= w.[best]) then
                    best <- i

            if best < 0 then
                canShrink <- false
            else
                w.[best] <- w.[best] - 1
                total <- total - 1

    // Fits the columns to `available`. Wrapping a cell costs nothing but height, while cutting one loses
    // text, so wrap columns give up width first, in three passes (widest column first within each):
    //   1. wrap columns shrink to `softFloors` (their longest word, so no word is broken);
    //   2. truncate columns shrink to their `hardFloors` (MinWidth), as in a table without wrap columns;
    //   3. wrap columns shrink to `hardFloors`, breaking long words, only if that is still not enough.
    // A table without wrap columns only does pass 2.
    let private fit
        (available: int)
        (hardFloors: int[])
        (softFloors: int[])
        (isWrap: bool[])
        (natural: int[])
        : int[] =
        let w = Array.copy natural
        let isTruncate = isWrap |> Array.map not
        shrink available softFloors isWrap w
        shrink available hardFloors isTruncate w
        shrink available hardFloors isWrap w
        w

    // A wrap column's longest word is not a floor beyond this many columns: a long URL should not stop the
    // other columns from fitting.
    let private wordFloorCap = 10

    let private oneLine (s: string) = s.Replace("\r", "").Replace("\n", " ")

    // The lines of a wrap cell as the wrapper sees them: tabs are four spaces, `\r\n` is `\n`.
    let private textLines (s: string) : string[] =
        s.Replace("\t", "    ").Split('\n') |> Array.map (fun l -> l.TrimEnd('\r'))

    let private longestLine (s: string) : int =
        textLines s |> Array.map Width.display |> Array.max

    let private longestWord (s: string) : int =
        textLines s
        |> Array.collect (fun l -> (Width.stripAnsi l).Split(' '))
        |> Array.map Width.display
        |> Array.max

    // The lines of one cell at column width `w`. A wrapped cell drops trailing blank lines and is
    // truncated as a last resort, so a character wider than the column can never break the layout.
    let private cellLines (o: Overflow) (w: int) (s: string) : string list =
        match o with
        | Truncate -> [ Width.truncate w s ]
        | Wrap ->
            let ls =
                Width.wrap w s
                |> List.map (Width.truncate w)
                |> List.rev
                |> List.skipWhile (fun l -> l = "")
                |> List.rev

            if ls.IsEmpty then [ "" ] else ls

    /// Render the table to fit within `width` terminal columns. Lines are joined with `\n` (no trailing
    /// newline). If even the narrowest layout does not fit, the table renders at its minimum width.
    ///
    /// Columns start at their natural width (the widest cell or header, capped by `MaxWidth`). If the
    /// table is wider than `width`, wrap columns give up width before truncate columns are cut; see `fit`.
    /// Rows with wrapped cells span several lines: every other cell is padded with blank lines, and
    /// alignment applies to each line.
    let private renderCore (paintBorder: string -> string) (paintHeader: string -> string) (t: Table) (width: int) : string =
        match t.Columns with
        | [] -> ""
        | cols ->
            let n = cols.Length
            let colArr = Array.ofList cols
            let isWrap = colArr |> Array.map (fun c -> c.Overflow = Wrap)

            // Truncate columns see one-line cells; wrap columns keep their newlines.
            let prep (i: int) (s: string) = if isWrap.[i] then s else oneLine s

            let normalise (r: string list) =
                List.init n (fun i ->
                    match List.tryItem i r with
                    | Some c -> prep i c
                    | None -> "")

            let body = t.Rows |> List.map normalise
            let header = cols |> List.mapi (fun i c -> paintHeader (prep i c.Header))

            // The cells that size column i: the header only counts when it is shown.
            let column (i: int) =
                (body |> List.map (fun r -> r.[i])) @ (if t.ShowHeader then [ header.[i] ] else [])

            let measure (i: int) (s: string) =
                if isWrap.[i] then longestLine s else Width.display s

            let natural =
                colArr
                |> Array.mapi (fun i c ->
                    let w = max 1 (List.max (0 :: (column i |> List.map (measure i))))

                    match c.MaxWidth with
                    | Some m -> min w (max 1 m)
                    | None -> w)

            let hardFloors =
                colArr |> Array.mapi (fun i c -> min natural.[i] (max 1 c.MinWidth))

            let softFloors =
                colArr
                |> Array.mapi (fun i c ->
                    if isWrap.[i] then
                        let word = min wordFloorCap (List.max (0 :: (column i |> List.map longestWord)))
                        min natural.[i] (max hardFloors.[i] word)
                    else
                        hardFloors.[i])

            let overhead =
                match t.Border with
                | NoBorder -> 2 * (n - 1)
                | _ -> 3 * n + 1

            let widths = fit (width - overhead) hardFloors softFloors isWrap natural
            let aligns = colArr |> Array.map (fun c -> c.Align)

            // One row as physical lines, each a padded cell per column.
            let rowLines (r: string list) : string list list =
                let perCell = r |> List.mapi (fun i c -> cellLines colArr.[i].Overflow widths.[i] c)
                let height = perCell |> List.map List.length |> List.max

                [ for k in 0 .. height - 1 ->
                      perCell
                      |> List.mapi (fun i ls ->
                          let l =
                              match List.tryItem k ls with
                              | Some l -> l
                              | None -> ""

                          Width.pad aligns.[i] widths.[i] l) ]

            match t.Border with
            | NoBorder ->
                let lines (r: string list) =
                    rowLines r |> List.map (fun cs -> (String.concat "  " cs).TrimEnd(' '))

                (if t.ShowHeader then lines header else []) @ (body |> List.collect lines)
                |> String.concat "\n"
            | b ->
                let g = if b = Unicode then unicode else ascii

                let rule (l: string) (m: string) (r: string) =
                    paintBorder (
                        l
                        + (widths |> Array.toList |> List.map (fun w -> String.replicate (w + 2) g.H) |> String.concat m)
                        + r
                    )

                let v = paintBorder g.V

                let lines (r: string list) =
                    rowLines r
                    |> List.map (fun cs -> v + (cs |> List.map (fun c -> " " + c + " ") |> String.concat v) + v)

                [ rule g.TL g.TM g.TR ]
                @ (if t.ShowHeader then lines header else [])
                @ (if t.ShowHeader && not body.IsEmpty then [ rule g.ML g.MM g.MR ] else [])
                @ (body |> List.collect lines)
                @ [ rule g.BL g.BM g.BR ]
                |> String.concat "\n"

    /// Render the table to fit within `width` terminal columns. Lines are joined with `\n` (no trailing
    /// newline). If even the narrowest layout does not fit, the table renders at its minimum width.
    ///
    /// Columns start at their natural width (the widest cell or header, capped by `MaxWidth`). If the
    /// table is wider than `width`, wrap columns give up width before truncate columns are cut. Rows with
    /// wrapped cells span several lines: every other cell is padded with blank lines, and alignment applies
    /// to each line. See `renderThemed` for a coloured table.
    let render (t: Table) (width: int) : string = renderCore id id t width

    /// Like `render`, with the header row in the theme's `Header` style and the border lines in `Muted`, for a
    /// terminal at `level` (the theme is converted to it). At `NoColour` the result equals `render`. Cells
    /// are left as given, so they may carry their own styling.
    let renderThemed (theme: Theme) (level: ColourLevel) (t: Table) (width: int) : string =
        let d = Theme.downgrade level theme
        let paint (e: ThemeElement) (s: string) = Style.renderAt level (Theme.styleOf e d) s
        renderCore (paint ThemeElement.Muted) (paint ThemeElement.Header) t width
