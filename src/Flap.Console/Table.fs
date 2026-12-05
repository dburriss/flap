namespace Flap.Console

/// One horizontal rule of a border: the glyphs around a fill glyph that is repeated over each column.
/// `Start + (Fill x column) joined by Join + End`, for example `├`, `─`, `┼` and `┤`.
type Rule =
    { Start: string
      Fill: string
      Join: string
      End: string }

/// How cell text is made safe for the output format.
type Escaping =
    /// Cells are used as given.
    | NoEscape
    /// GitHub-flavoured Markdown: `|` becomes `\|` and a line break becomes `<br>`.
    | MarkdownCell

/// A border as data: the rules drawn above, below and between rows and the glyphs between columns.
/// Build your own, or start from `Border.chars` of a preset and change a field.
type BorderChars =
    { /// The rule above the first row, if any.
      Top: Rule option
      /// The rule between the header and the first row (the alignment row in Markdown).
      HeaderRule: Rule option
      /// The rule between body rows when row separators are on, and above a footer.
      RowRule: Rule option
      /// The rule below the last row, if any.
      Bottom: Rule option
      /// Glyph at the left edge of a row (empty for none).
      VLeft: string
      /// Glyph between two cells of a row. When empty, `Gap` is used instead.
      VSep: string
      /// Glyph at the right edge of a row (empty for none; lines are then right-trimmed).
      VRight: string
      /// Spaces between cells when `VSep` is empty.
      Gap: string
      /// Spaces inside each cell, on each side, unless `Table.padding` says otherwise.
      Pad: int
      /// The `HeaderRule` is a Markdown alignment row (`:---`, `---:`, `:---:`) instead of a drawn rule.
      AlignMarkers: bool
      /// How cell text is escaped.
      Escape: Escaping
      /// Fit the table to the given width. Off for Markdown, which would lose data when cut.
      FitWidth: bool }

/// How a table is drawn.
type Border =
    /// `+---+` and `|`: safe everywhere, including logs.
    | Ascii
    /// Box-drawing characters: `┌───┐` and `│`.
    | Unicode
    /// No lines; columns are separated by two spaces.
    | NoBorder
    /// Any border described as data, including every other preset in the `Border` module.
    | Described of BorderChars

/// What a column does with a cell that is wider than the column.
type Overflow =
    /// Cut the cell with `…`. Newlines inside the cell become a space, so the row stays one line.
    | Truncate
    /// Word-wrap the cell onto several lines. `\n` (or `\r\n`) inside the cell starts a new line.
    | Wrap

/// Where rules are drawn between body rows.
type Separators =
    /// No rules between rows (the default).
    | NoSeparators
    /// A rule between every pair of body rows.
    | EveryRow
    /// A rule after each listed body row (0-based; the last row never gets one).
    | AfterRows of int list

/// Whether the table keeps its natural width or fills the available width.
type Layout =
    /// As wide as the content needs, shrunk to fit (the default).
    | Fit
    /// Grow columns, by their `Grow` weight, until the table is as wide as the width given to `render`.
    | Expand

/// The raw value behind a cell, for structured output (CSV, TSV, JSON, YAML). The display string of a cell
/// is what a terminal table shows; the value is what a program wants.
[<RequireQualifiedAccess>]
type CellValue =
    | Null
    | Bool of bool
    | Int of int64
    | Float of float
    | Text of string

/// Which values structured output (`Table.toRecords`, `toCsv`, `toTsv`) uses.
type ValueSource =
    /// The raw `CellValue` of each cell: what a program wants.
    | RawValues
    /// The display text of each cell, as a terminal table shows it, with ANSI escapes removed.
    | DisplayText

/// A cell with a display string and a raw value.
type Cell = { Text: string; Value: CellValue }

/// Build cells. `Cell.int 1536L |> Cell.withDisplay "1.5 KiB"` shows `1.5 KiB` in a table and `1536` in JSON.
module Cell =
    /// A text cell: the display and the value are the same string.
    let text (s: string) : Cell = { Text = s; Value = CellValue.Text s }

    /// An integer cell, displayed as its digits.
    let int (n: int64) : Cell =
        { Text = n.ToString(System.Globalization.CultureInfo.InvariantCulture)
          Value = CellValue.Int n }

    /// A floating-point cell, displayed with invariant culture.
    let float (f: float) : Cell =
        { Text = f.ToString(System.Globalization.CultureInfo.InvariantCulture)
          Value = CellValue.Float f }

    /// A boolean cell, displayed as `true` or `false`.
    let bool (b: bool) : Cell =
        { Text = (if b then "true" else "false")
          Value = CellValue.Bool b }

    /// A cell with no value (`null` in JSON, empty in CSV), displayed as the given text (often empty).
    let missing (display: string) : Cell =
        { Text = display
          Value = CellValue.Null }

    /// Replace what a terminal table shows, keeping the raw value.
    let withDisplay (display: string) (c: Cell) : Cell = { c with Text = display }

/// A table column. `MinWidth` and `MaxWidth` bound the column when fitting to a width; `Overflow` says
/// whether cells that do not fit are truncated or wrapped. `Key` names the column in JSON and YAML output
/// (the header when `None`). `Grow` is its weight when the table is expanded. `Percent` asks for a share of
/// the available width instead of the content width.
type Column =
    { Header: string
      Align: Align
      MinWidth: int
      MaxWidth: int option
      Overflow: Overflow
      Key: string option
      Grow: int
      Percent: int option }

/// A table. Cells may contain ANSI-styled text. A row is one line unless it has a cell in a `Wrap` column
/// that wraps or contains a newline. `Values` holds the raw value of each cell, row for row, for
/// structured output; a missing value falls back to the cell's text. Build tables with the `Table`
/// functions rather than record literals.
type Table =
    { Columns: Column list
      Rows: string list list
      Border: Border
      ShowHeader: bool
      Values: CellValue list list
      Title: string option
      TitleAlign: Align
      Caption: string option
      CaptionAlign: Align
      Footer: string list option
      Separators: Separators
      Padding: (int * int) option
      Layout: Layout
      /// What marks a cell that was cut to its column: `…`, or `...` after `Table.forGlyphs GlyphSet.Ascii`.
      Ellipsis: string }

/// The border presets and helpers. Every preset is data (`Border.chars`), so a custom border is one record
/// away: `Described { Border.chars Border.rounded with VSep = "┊" }`.
module Border =

    let private rule (s: string) (f: string) (j: string) (e: string) : Rule option =
        Some { Start = s; Fill = f; Join = j; End = e }

    let private boxed (tl, tm, tr) (ml, mm, mr) (bl, bm, br) (h: string) (v: string) : BorderChars =
        { Top = rule tl h tm tr
          HeaderRule = rule ml h mm mr
          RowRule = rule ml h mm mr
          Bottom = rule bl h bm br
          VLeft = v
          VSep = v
          VRight = v
          Gap = ""
          Pad = 1
          AlignMarkers = false
          Escape = NoEscape
          FitWidth = true }

    let private asciiChars = boxed ("+", "+", "+") ("+", "+", "+") ("+", "+", "+") "-" "|"
    let private unicodeChars = boxed ("┌", "┬", "┐") ("├", "┼", "┤") ("└", "┴", "┘") "─" "│"

    let private noBorderChars =
        { Top = None
          HeaderRule = None
          RowRule = None
          Bottom = None
          VLeft = ""
          VSep = ""
          VRight = ""
          Gap = "  "
          Pad = 0
          AlignMarkers = false
          Escape = NoEscape
          FitWidth = true }

    let private roundedChars =
        boxed ("╭", "┬", "╮") ("├", "┼", "┤") ("╰", "┴", "╯") "─" "│"

    let private heavyChars = boxed ("┏", "┳", "┓") ("┣", "╋", "┫") ("┗", "┻", "┛") "━" "┃"
    let private doubleChars = boxed ("╔", "╦", "╗") ("╠", "╬", "╣") ("╚", "╩", "╝") "═" "║"

    let private minimalChars =
        let header = rule "" "─" "  " ""

        { noBorderChars with
            HeaderRule = header
            RowRule = header }

    let private horizontalChars =
        let r = rule "" "─" "" ""

        { Top = r
          HeaderRule = r
          RowRule = r
          Bottom = r
          VLeft = ""
          VSep = ""
          VRight = ""
          Gap = ""
          Pad = 1
          AlignMarkers = false
          Escape = NoEscape
          FitWidth = true }

    let private markdownChars =
        { Top = None
          HeaderRule = rule "|" "-" "|" "|"
          RowRule = None
          Bottom = None
          VLeft = "|"
          VSep = "|"
          VRight = "|"
          Gap = ""
          Pad = 1
          AlignMarkers = true
          Escape = MarkdownCell
          FitWidth = false }

    /// Rounded corners: `╭───╮`.
    let rounded : Border = Described roundedChars

    /// Heavy lines: `┏━━━┓`.
    let heavy : Border = Described heavyChars

    /// Double lines: `╔═══╗`.
    let double : Border = Described doubleChars

    /// No frame and no column lines, only a rule under the header.
    let minimal : Border = Described minimalChars

    /// Horizontal rules above, below and under the header, with no vertical lines.
    let horizontal : Border = Described horizontalChars

    /// A GitHub-flavoured Markdown pipe table: an alignment row (`:---`, `---:`, `:---:`) under the header,
    /// `|` escaped as `\|` and line breaks as `<br>` in cells. It ignores the width it is rendered at (a
    /// cut table would lose data) and always shows the header. Titles and captions become paragraphs.
    let markdown : Border = Described markdownChars

    /// The characters of a border as data.
    let chars (b: Border) : BorderChars =
        match b with
        | Ascii -> asciiChars
        | Unicode -> unicodeChars
        | NoBorder -> noBorderChars
        | Described c -> c

    // Box-drawing glyphs and the ASCII character that stands in for them.
    let private horizontalGlyphs = "─━═╴╶╸╺╌╍┄┅┈┉"
    let private verticalGlyphs = "│┃║╎╏┆┇┊┋"

    let private junctionGlyphs =
        "┌┍┎┏┐┑┒┓└┕┖┗┘┙┚┛├┝┞┟┠┡┢┣┤┥┦┧┨┩┪┫┬┭┮┯┰┱┲┳┴┵┶┷┸┹┺┻┼┽┾┿╀╁╂╃╄╅╆╇╈╉╊╋╭╮╯╰╒╓╔╕╖╗╘╙╚╛╜╝╞╟╠╡╢╣╤╥╦╧╨╩╪╫╬"

    let private toAsciiChar (c: char) : char =
        if horizontalGlyphs.IndexOf c >= 0 then '-'
        elif verticalGlyphs.IndexOf c >= 0 then '|'
        elif junctionGlyphs.IndexOf c >= 0 then '+'
        else c

    let private asciiString (s: string) : string = String.map toAsciiChar s

    let private asciiRule (r: Rule) : Rule =
        { Start = asciiString r.Start
          Fill = asciiString r.Fill
          Join = asciiString r.Join
          End = asciiString r.End }

    /// The same border drawn with `+`, `-` and `|` only, for terminals and logs that cannot show
    /// box-drawing characters. Works on any custom border.
    let toAscii (b: Border) : Border =
        match b with
        | Ascii
        | NoBorder -> b
        | Unicode -> Ascii
        | Described c ->
            Described
                { c with
                    Top = c.Top |> Option.map asciiRule
                    HeaderRule = c.HeaderRule |> Option.map asciiRule
                    RowRule = c.RowRule |> Option.map asciiRule
                    Bottom = c.Bottom |> Option.map asciiRule
                    VLeft = asciiString c.VLeft
                    VSep = asciiString c.VSep
                    VRight = asciiString c.VRight
                    Gap = asciiString c.Gap }

/// How the parts of a table are coloured by `Table.renderStyled`. Used qualified: `TableLook.Fixed`.
[<RequireQualifiedAccess>]
type TableLook =
    /// A style used as given (converted to the terminal's colour level).
    | Fixed of Style
    /// A semantic element of the theme (converted to the terminal's colour level).
    | Themed of ThemeElement

/// Styles for the parts of a table. Styling never changes widths: layout is decided on plain text and the
/// styles are applied afterwards, to the text of each cell (alignment padding stays unstyled). A cell
/// that carries its own ANSI reset can cancel the outer style from that point on.
///
/// A body cell uses `Cell`, else `Column`; header cells use `Header`; footer cells use `Footer`.
type TableStyle =
    { Header: TableLook option
      Border: TableLook option
      Title: TableLook option
      Caption: TableLook option
      Footer: TableLook option
      /// By column index (0-based), for body cells.
      Column: int -> TableLook option
      /// By body row index, column index and the cell's plain text, like a `StyleFunc`.
      Cell: int -> int -> string -> TableLook option }

/// Build a `TableStyle`.
module TableStyle =
    /// No styling at all.
    let empty : TableStyle =
        { Header = None
          Border = None
          Title = None
          Caption = None
          Footer = None
          Column = fun _ -> None
          Cell = fun _ _ _ -> None }

    /// The header in the theme's `Header` style and the border lines in `Muted`: what `Table.renderThemed` uses.
    let themed : TableStyle =
        { empty with
            Header = Some(TableLook.Themed ThemeElement.Header)
            Border = Some(TableLook.Themed ThemeElement.Muted) }

    /// Style the header row.
    let header (l: TableLook) (s: TableStyle) : TableStyle = { s with Header = Some l }

    /// Style the border lines.
    let border (l: TableLook) (s: TableStyle) : TableStyle = { s with Border = Some l }

    /// Style the title.
    let title (l: TableLook) (s: TableStyle) : TableStyle = { s with Title = Some l }

    /// Style the caption.
    let caption (l: TableLook) (s: TableStyle) : TableStyle = { s with Caption = Some l }

    /// Style the footer row.
    let footer (l: TableLook) (s: TableStyle) : TableStyle = { s with Footer = Some l }

    /// Style the body cells of one column (0-based).
    let column (col: int) (l: TableLook) (s: TableStyle) : TableStyle =
        let previous = s.Column
        { s with Column = fun i -> if i = col then Some l else previous i }

    /// Style body cells by `row -> col -> text`. It wins over `column`.
    let cell (f: int -> int -> string -> TableLook option) (s: TableStyle) : TableStyle = { s with Cell = f }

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
          ShowHeader = true
          Values = []
          Title = None
          TitleAlign = Centre
          Caption = None
          CaptionAlign = Centre
          Footer = None
          Separators = NoSeparators
          Padding = None
          Layout = Fit
          Ellipsis = "…" }

    /// Append a left-aligned column with the given header.
    let column (header: string) (t: Table) : Table =
        { t with
            Columns =
                t.Columns
                @ [ { Header = header
                      Align = Left
                      MinWidth = 1
                      MaxWidth = None
                      Overflow = Truncate
                      Key = None
                      Grow = 1
                      Percent = None } ] }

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

    /// Name the column at index `col` (0-based) in JSON and YAML output, instead of its header.
    let key (col: int) (k: string) (t: Table) : Table = mapCol col (fun c -> { c with Key = Some k }) t

    /// Set the weight of the column at index `col` (0-based) when the table is expanded (default 1; 0 keeps
    /// the column at its width).
    let grow (col: int) (weight: int) (t: Table) : Table =
        mapCol col (fun c -> { c with Grow = max 0 weight }) t

    /// Give the column at index `col` (0-based) `pct` percent of the available width (1 to 100) instead of
    /// its content width. `MinWidth`, `MaxWidth` and fitting still apply.
    let widthPct (col: int) (pct: int) (t: Table) : Table =
        mapCol col (fun c -> { c with Percent = Some(max 1 (min 100 pct)) }) t

    /// Append a row. Missing cells render empty; extra cells are dropped. The raw value of each cell is its text.
    let row (cells: string list) (t: Table) : Table =
        { t with
            Rows = t.Rows @ [ cells ]
            Values = t.Values @ [ cells |> List.map CellValue.Text ] }

    /// Append several rows.
    let rows (rs: string list list) (t: Table) : Table = rs |> List.fold (fun acc r -> row r acc) t

    /// Append a row of cells that carry a raw value as well as a display string.
    let rowOf (cells: Cell list) (t: Table) : Table =
        { t with
            Rows = t.Rows @ [ cells |> List.map (fun c -> c.Text) ]
            Values = t.Values @ [ cells |> List.map (fun c -> c.Value) ] }

    /// Choose the border style.
    let border (b: Border) (t: Table) : Table = { t with Border = b }

    /// Draw with a glyph set: with `GlyphSet.Ascii` the border becomes `+`, `-` and `|` (`Border.toAscii`) and
    /// a cell cut to its column ends in `...`. With `GlyphSet.Unicode` the table is unchanged. Pass
    /// `term.Glyphs`.
    let forGlyphs (glyphs: GlyphSet) (t: Table) : Table =
        match glyphs with
        | GlyphSet.Unicode -> t
        | GlyphSet.Ascii -> { t with Border = Border.toAscii t.Border; Ellipsis = Symbols.glyph glyphs Symbol.Ellipsis }

    /// Omit the header row.
    let noHeader (t: Table) : Table = { t with ShowHeader = false }

    /// Draw rules between body rows: after every row or after chosen ones.
    let separators (s: Separators) (t: Table) : Table = { t with Separators = s }

    /// Add a footer row (for totals), below the body and set off by a rule. It is not part of structured output.
    let footer (cells: string list) (t: Table) : Table = { t with Footer = Some cells }

    /// Add a title above the table, wrapped to and aligned within the table's width (centred by default).
    let title (text: string) (t: Table) : Table = { t with Title = Some text }

    /// Add a caption below the table, wrapped to and aligned within the table's width (centred by default).
    let caption (text: string) (t: Table) : Table = { t with Caption = Some text }

    /// Align the title within the table's width.
    let titleAlign (a: Align) (t: Table) : Table = { t with TitleAlign = a }

    /// Align the caption within the table's width.
    let captionAlign (a: Align) (t: Table) : Table = { t with CaptionAlign = a }

    /// Spaces inside each cell, on the left and on the right (the border's default otherwise: 1 and 1 for
    /// ruled borders, 0 and 0 for `NoBorder` and `Border.minimal`).
    let padding (left: int) (right: int) (t: Table) : Table =
        { t with Padding = Some(max 0 left, max 0 right) }

    /// Make the table as wide as the width given to `render`, growing columns by their weight (`grow`)
    /// within their `MaxWidth`.
    let expand (t: Table) : Table = { t with Layout = Expand }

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

    // Hands out the width left over (`available` minus the widths) to columns with a `Grow` weight, in
    // proportion to the weights, never past a column's `MaxWidth`. Mutates `w`.
    let private growColumns (available: int) (cols: Column[]) (w: int[]) : unit =
        let room (i: int) =
            match cols.[i].MaxWidth with
            | Some m -> max 0 (max 1 m - w.[i])
            | None -> System.Int32.MaxValue

        let mutable extra = available - Array.sum w
        let mutable progress = true

        while extra > 0 && progress do
            let eligible = [ for i in 0 .. w.Length - 1 do if cols.[i].Grow > 0 && room i > 0 then yield i ]

            if eligible.IsEmpty then
                progress <- false
            else
                let totalWeight = eligible |> List.sumBy (fun i -> int64 cols.[i].Grow)
                let mutable given = 0

                for i in eligible do
                    let share = int (int64 extra * int64 cols.[i].Grow / totalWeight)
                    let share = min (room i) share
                    w.[i] <- w.[i] + share
                    given <- given + share

                if given = 0 then
                    // Fewer spare columns than weight: one column at a time, left to right.
                    for i in eligible do
                        if given < extra && room i > 0 then
                            w.[i] <- w.[i] + 1
                            given <- given + 1

                extra <- extra - given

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
    let private cellLines (ell: string) (o: Overflow) (w: int) (s: string) : string list =
        match o with
        | Truncate -> [ Width.truncateWith ell w s ]
        | Wrap ->
            let ls =
                Width.wrap w s
                |> List.map (Width.truncateWith ell w)
                |> List.rev
                |> List.skipWhile (fun l -> l = "")
                |> List.rev

            if ls.IsEmpty then [ "" ] else ls

    // What to paint with: one function per part of the table. `Cell` takes the body row, the column and
    // the cell's plain text.
    type private Paints =
        { Border: string -> string
          Header: string -> string
          Title: string -> string
          Caption: string -> string
          Footer: string -> string
          Cell: int -> int -> string -> string -> string }

    let private noPaint : Paints =
        { Border = id
          Header = id
          Title = id
          Caption = id
          Footer = id
          Cell = fun _ _ _ s -> s }

    let private paintText (paint: string -> string) (s: string) = if s = "" then s else paint s

    // One line of a title or caption, aligned within `width`. Only the text is painted.
    let private alignLine (a: Align) (width: int) (paint: string -> string) (s: string) : string =
        let gap = max 0 (width - Width.display s)

        match a with
        | Left -> paintText paint s
        | Right -> String.replicate gap " " + paintText paint s
        | Centre -> String.replicate (gap / 2) " " + paintText paint s

    // The alignment-row cell of a Markdown table: `:---`, `---:` or `:---:`, exactly `w` columns wide.
    let private marker (fill: string) (a: Align) (w: int) : string =
        match a with
        | Left -> ":" + String.replicate (w - 1) fill
        | Right -> String.replicate (w - 1) fill + ":"
        | Centre -> ":" + String.replicate (w - 2) fill + ":"

    let private escapeCell (e: Escaping) (s: string) : string =
        match e with
        | NoEscape -> s
        | MarkdownCell ->
            s.Replace("|", "\\|").Replace("\r\n", "<br>").Replace("\n", "<br>").Replace("\r", "<br>")

    let private renderCore (paints: Paints) (t: Table) (width: int) : string =
        match t.Columns with
        | [] -> ""
        | cols ->
            let b = Border.chars t.Border
            let n = cols.Length

            // A border that cannot fit the width (Markdown) also cannot truncate, wrap or share out percentages.
            let colArr =
                cols
                |> List.map (fun c ->
                    if b.FitWidth then
                        c
                    else
                        { c with
                            Overflow = Truncate
                            MaxWidth = None
                            Percent = None })
                |> Array.ofList

            let isWrap = colArr |> Array.map (fun c -> c.Overflow = Wrap)

            // Truncate columns see one-line cells; wrap columns keep their newlines.
            let prep (i: int) (s: string) =
                let s = escapeCell b.Escape s
                if isWrap.[i] then s else oneLine s

            let normalise (r: string list) =
                List.init n (fun i ->
                    match List.tryItem i r with
                    | Some c -> prep i c
                    | None -> "")

            let showHeader = t.ShowHeader || b.AlignMarkers
            let body = t.Rows |> List.map normalise
            let footer = t.Footer |> Option.map normalise
            let header = cols |> List.mapi (fun i c -> paints.Header (prep i c.Header))

            // The cells that size column i: the header only counts when it is shown.
            let column (i: int) =
                (body |> List.map (fun r -> r.[i]))
                @ (match footer with
                   | Some f -> [ f.[i] ]
                   | None -> [])
                @ (if showHeader then [ header.[i] ] else [])

            let measure (i: int) (s: string) =
                if isWrap.[i] then longestLine s else Width.display s

            let padL, padR =
                match t.Padding with
                | Some(l, r) -> l, r
                | None -> b.Pad, b.Pad

            let sepWidth = Width.display (if b.VSep <> "" then b.VSep else b.Gap)

            let overhead =
                n * (padL + padR) + (n - 1) * sepWidth + Width.display b.VLeft + Width.display b.VRight

            let available = width - overhead
            let minWidthOf = if b.AlignMarkers then 3 else 1

            let natural =
                colArr
                |> Array.mapi (fun i c ->
                    let w =
                        match c.Percent with
                        | Some p -> max 1 (int (int64 available * int64 p / 100L))
                        | None -> max minWidthOf (List.max (0 :: (column i |> List.map (measure i))))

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

            let widths =
                if b.FitWidth then
                    let w = fit available hardFloors softFloors isWrap natural

                    if t.Layout = Expand then
                        growColumns available colArr w

                    w
                else
                    natural

            let aligns = colArr |> Array.map (fun c -> c.Align)

            // One row as physical lines, each a padded cell per column. `paint` styles the text of cell i.
            let rowLines (paint: int -> string -> string) (r: string list) : string list list =
                let perCell =
                    r
                    |> List.mapi (fun i c ->
                        cellLines t.Ellipsis colArr.[i].Overflow widths.[i] c
                        |> List.map (fun l -> if l = "" then l else paint i l))

                let height = perCell |> List.map List.length |> List.max

                [ for k in 0 .. height - 1 ->
                      perCell
                      |> List.mapi (fun i ls ->
                          let l =
                              match List.tryItem k ls with
                              | Some l -> l
                              | None -> ""

                          Width.pad aligns.[i] widths.[i] l) ]

            let pl = String.replicate padL " "
            let pr = String.replicate padR " "
            let glyph (s: string) = paintText paints.Border s
            let between = if b.VSep <> "" then glyph b.VSep else b.Gap

            let line (cs: string list) : string =
                let s =
                    glyph b.VLeft
                    + (cs |> List.map (fun c -> pl + c + pr) |> String.concat between)
                    + glyph b.VRight

                if b.VRight = "" then s.TrimEnd(' ') else s

            let rule (r: Rule) : string =
                paints.Border (
                    r.Start
                    + (widths
                       |> Array.toList
                       |> List.map (fun w -> String.replicate (w + padL + padR) r.Fill)
                       |> String.concat r.Join)
                    + r.End
                )

            // The Markdown alignment row.
            let alignRow (r: Rule) : string =
                paints.Border (
                    r.Start
                    + (List.init n (fun i -> pl + marker r.Fill aligns.[i] widths.[i] + pr) |> String.concat r.Join)
                    + r.End
                )

            let headerRule =
                b.HeaderRule
                |> Option.map (fun r -> if b.AlignMarkers then alignRow r else rule r)
                |> Option.toList

            let rowRule = b.RowRule |> Option.map rule |> Option.toList

            let footerRule =
                if b.AlignMarkers then
                    []
                else
                    (match b.RowRule with
                     | Some r -> Some r
                     | None -> b.HeaderRule)
                    |> Option.map rule
                    |> Option.toList

            let separatorAfter (i: int) =
                i < body.Length - 1
                && (match t.Separators with
                    | NoSeparators -> false
                    | EveryRow -> true
                    | AfterRows xs -> List.contains i xs)

            let bodyLines =
                body
                |> List.mapi (fun i r ->
                    let ls =
                        rowLines (fun c l -> paints.Cell i c (Width.stripAnsi (List.item c r)) l) r
                        |> List.map line

                    if separatorAfter i then ls @ rowRule else ls)
                |> List.concat

            let footerLines =
                match footer with
                | Some f -> footerRule @ (rowLines (fun _ l -> paints.Footer l) f |> List.map line)
                | None -> []

            let lines =
                (b.Top |> Option.map rule |> Option.toList)
                @ (if showHeader then rowLines (fun _ l -> l) header |> List.map line else [])
                @ (if showHeader && (b.AlignMarkers || not body.IsEmpty || footer.IsSome) then
                       headerRule
                   else
                       [])
                @ bodyLines
                @ footerLines
                @ (b.Bottom |> Option.map rule |> Option.toList)

            let tableWidth =
                match lines with
                | [] -> 0
                | _ -> lines |> List.map Width.display |> List.max

            let aligned (a: Align) (paint: string -> string) (text: string) : string list =
                if tableWidth <= 0 then
                    []
                else
                    Width.wrap tableWidth text |> List.map (alignLine a tableWidth paint)

            if b.AlignMarkers then
                // Markdown has no frame to align within: the title and caption are paragraphs.
                let para (mark: string) (paint: string -> string) (text: string) =
                    paintText paint (mark + escapeCell b.Escape (oneLine text) + mark)

                (match t.Title with
                 | Some s -> [ para "**" paints.Title s; "" ]
                 | None -> [])
                @ lines
                @ (match t.Caption with
                   | Some s -> [ ""; para "*" paints.Caption s ]
                   | None -> [])
                |> String.concat "\n"
            else
                (match t.Title with
                 | Some s -> aligned t.TitleAlign paints.Title s
                 | None -> [])
                @ lines
                @ (match t.Caption with
                   | Some s -> aligned t.CaptionAlign paints.Caption s
                   | None -> [])
                |> String.concat "\n"

    /// Render the table to fit within `width` terminal columns. Lines are joined with `\n` (no trailing
    /// newline). If even the narrowest layout does not fit, the table renders at its minimum width.
    ///
    /// Columns start at their natural width (the widest cell or header, capped by `MaxWidth`). If the
    /// table is wider than `width`, wrap columns give up width before truncate columns are cut. Rows with
    /// wrapped cells span several lines: every other cell is padded with blank lines, and alignment applies
    /// to each line. Rendering never adds colour; see `renderThemed` and `renderStyled`.
    let render (t: Table) (width: int) : string = renderCore noPaint t width

    /// Like `render`, with every part of the table styled by `style` (see `TableStyle`), for a terminal at
    /// `level` (themes and styles are converted to it). At `NoColour` the result equals `render`, and widths
    /// are the same at every level because styles are applied after layout.
    let renderStyled (style: TableStyle) (theme: Theme) (level: ColourLevel) (t: Table) (width: int) : string =
        let d = Theme.downgrade level theme

        let resolve (l: TableLook option) : string -> string =
            match l with
            | None -> id
            | Some(TableLook.Fixed s) -> Style.renderAt level s
            | Some(TableLook.Themed e) -> Style.renderAt level (Theme.styleOf e d)

        let paints : Paints =
            { Border = resolve style.Border
              Header = resolve style.Header
              Title = resolve style.Title
              Caption = resolve style.Caption
              Footer = resolve style.Footer
              Cell =
                fun r c plain s ->
                    match style.Cell r c plain with
                    | Some l -> resolve (Some l) s
                    | None -> resolve (style.Column c) s }

        renderCore paints t width

    /// Like `render`, with the header row in the theme's `Header` style and the border lines in `Muted`, for a
    /// terminal at `level` (the theme is converted to it). At `NoColour` the result equals `render`. Cells
    /// are left as given, so they may carry their own styling. Shorthand for
    /// `renderStyled TableStyle.themed`.
    let renderThemed (theme: Theme) (level: ColourLevel) (t: Table) (width: int) : string =
        renderStyled TableStyle.themed theme level t width

    // Structured output ignores styling: escapes are removed from text.
    let private clean (v: CellValue) : CellValue =
        match v with
        | CellValue.Text s -> CellValue.Text(Width.stripAnsi s)
        | v -> v

    let private columnKeys (t: Table) : string list =
        t.Columns
        |> List.map (fun c ->
            match c.Key with
            | Some k -> k
            | None -> Width.stripAnsi c.Header)

    /// The rows as records: each row a list of `(key, value)` in column order. A column's key is its `Key`,
    /// else its header (ANSI escapes removed). The footer is not included.
    let toRecords (source: ValueSource) (t: Table) : (string * CellValue) list list =
        let keys = columnKeys t

        t.Rows
        |> List.mapi (fun r cells ->
            keys
            |> List.mapi (fun i k ->
                let display =
                    match List.tryItem i cells with
                    | Some s -> s
                    | None -> ""

                let value =
                    match source with
                    | DisplayText -> CellValue.Text display
                    | RawValues ->
                        match List.tryItem r t.Values |> Option.bind (List.tryItem i) with
                        | Some v -> v
                        | None -> CellValue.Text display

                k, clean value))

    // The text of a value in CSV and TSV: numbers in invariant culture, null empty.
    let private valueText (v: CellValue) : string =
        match v with
        | CellValue.Null -> ""
        | CellValue.Bool b -> if b then "true" else "false"
        | CellValue.Int n -> n.ToString(System.Globalization.CultureInfo.InvariantCulture)
        | CellValue.Float f -> f.ToString(System.Globalization.CultureInfo.InvariantCulture)
        | CellValue.Text s -> s

    /// CSV (RFC 4180): a header row of keys, then one line per row, fields separated by commas. A field that
    /// contains a comma, a double quote or a line break is quoted, with quotes doubled. Lines end with `\n`
    /// (RFC 4180 says CRLF; most readers accept both) and the last has no line ending. Null is empty.
    let toCsv (source: ValueSource) (t: Table) : string =
        match t.Columns with
        | [] -> ""
        | _ ->
            let field (s: string) =
                if s.IndexOfAny([| ','; '"'; '\r'; '\n' |]) >= 0 then
                    "\"" + s.Replace("\"", "\"\"") + "\""
                else
                    s

            (columnKeys t |> List.map field)
            :: (toRecords source t |> List.map (fun r -> r |> List.map (fun (_, v) -> field (valueText v))))
            |> List.map (String.concat ",")
            |> String.concat "\n"

    /// TSV: like CSV with tabs between fields. There is no quoting, so a backslash, tab, line feed or
    /// carriage return inside a field is written as `\\`, `\t`, `\n` or `\r`.
    let toTsv (source: ValueSource) (t: Table) : string =
        match t.Columns with
        | [] -> ""
        | _ ->
            let field (s: string) =
                s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", "\\r")

            (columnKeys t |> List.map field)
            :: (toRecords source t |> List.map (fun r -> r |> List.map (fun (_, v) -> field (valueText v))))
            |> List.map (String.concat "\t")
            |> String.concat "\n"
