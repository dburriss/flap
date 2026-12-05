namespace Flap.Console

/// Which way the bars of a `BarChart` run.
[<RequireQualifiedAccess>]
type ChartDirection =
    /// One bar per line, labels on the left and values on the right. The default.
    | Horizontal
    /// One column per item, growing up from a baseline, the value above and the label below.
    | Vertical

/// The glyphs a bar is built from. Used qualified: `ChartGlyphs.Ascii`.
[<RequireQualifiedAccess>]
type ChartGlyphs =
    /// `█` and eighths of a cell: `▏▎▍▌▋▊▉` for horizontal bars, `▁▂▃▄▅▆▇` for vertical ones. The default.
    | Blocks
    /// `#`, whole cells only: safe in any log.
    | Ascii
    /// A full cell and the partial cells in order from the smallest, for example `Custom("=", [ "-" ])`. With no
    /// partials a bar is rounded to whole cells. Each glyph should be one column wide.
    | Custom of full: string * partials: string list

/// A bar chart as data: labelled values drawn as bars. Build with `BarChart.create`, draw with
/// `BarChart.render`.
type BarChart =
    { ChartItems: (string * float) list
      /// A line above the chart, if any.
      ChartTitle: string
      ChartDirection: ChartDirection
      /// Where a label sits in the label column (horizontal charts).
      ChartLabelAlign: Align
      /// The value a full bar stands for. `None`, or a value that is not a positive number, uses the largest value.
      ChartMax: float option
      /// How a value is written. `None` is the default format: invariant, at most two decimals, no trailing zeros.
      ChartFormat: (float -> string) option
      ChartGlyphs: ChartGlyphs
      /// Lines of bar in a vertical chart.
      ChartHeight: int
      /// Columns of a bar in a vertical chart.
      ChartBarWidth: int }

/// How the parts of a bar chart are coloured by `BarChart.renderStyled`. `None` leaves a part as it is.
type ChartStyle =
    { /// The look of a bar from its label and value.
      ChartBarLook: string -> float -> TableLook option
      ChartLabelLook: TableLook option
      ChartValueLook: TableLook option
      ChartTitleLook: TableLook option }

module ChartStyle =

    /// No styling.
    let empty : ChartStyle =
        { ChartBarLook = fun _ _ -> None
          ChartLabelLook = None
          ChartValueLook = None
          ChartTitleLook = None }

    /// Bars in the theme's `Accent`, values in `Muted`, the title in `Header`.
    let themed : ChartStyle =
        { ChartBarLook = fun _ _ -> Some(TableLook.Themed ThemeElement.Accent)
          ChartLabelLook = None
          ChartValueLook = Some(TableLook.Themed ThemeElement.Muted)
          ChartTitleLook = Some(TableLook.Themed ThemeElement.Header) }

    /// Every bar with this look.
    let bar (l: TableLook) (s: ChartStyle) : ChartStyle = { s with ChartBarLook = fun _ _ -> Some l }
    /// A look for each bar from its label and value, for example red above a limit.
    let barBy (f: string -> float -> TableLook option) (s: ChartStyle) : ChartStyle = { s with ChartBarLook = f }
    let label (l: TableLook) (s: ChartStyle) : ChartStyle = { s with ChartLabelLook = Some l }
    let value (l: TableLook) (s: ChartStyle) : ChartStyle = { s with ChartValueLook = Some l }
    let title (l: TableLook) (s: ChartStyle) : ChartStyle = { s with ChartTitleLook = Some l }

/// Helpers shared by the charts (`BarChart`, `Breakdown`, `Sparkline`).
module internal ChartCore =

    let isFinite (v: float) : bool = not (System.Double.IsNaN v || System.Double.IsInfinity v)

    /// A value that can be drawn: finite and above zero. Zero, negative, NaN and infinite values draw nothing.
    let usable (v: float) : bool = isFinite v && v > 0.0

    /// The value a full bar stands for: the given one when it is a positive number, else the largest usable value.
    let scaleMax (given: float option) (values: float list) : float =
        match given with
        | Some m when usable m -> m
        | _ -> values |> List.filter usable |> List.fold max 0.0

    /// How much of a full bar a value is, 0.0 to 1.0.
    let fraction (full: float) (v: float) : float =
        if usable v && full > 0.0 then min 1.0 (v / full) else 0.0

    /// A value in steps of one cell divided into `steps` parts, over `cells` cells. A positive value is never
    /// less than one step, so it never looks like zero.
    let units (steps: int) (cells: int) (full: float) (v: float) : int =
        if not (usable v) then
            0
        else
            let u = int (System.Math.Floor(fraction full v * float (cells * steps) + 0.5))
            max 1 u

    let formatValue (ascii: bool) (v: float) : string =
        if System.Double.IsNaN v then "NaN"
        elif System.Double.IsPositiveInfinity v then (if ascii then "inf" else "∞")
        elif System.Double.IsNegativeInfinity v then (if ascii then "-inf" else "-∞")
        else
            let r = System.Math.Round(v, 2)
            if r = 0.0 then "0" else r.ToString(System.Globalization.CultureInfo.InvariantCulture)

    let oneLine (s: string) : string = s.Replace("\r", "").Replace("\n", " ")

    /// Shorten to `w` columns: with `…`, or with `~` when the output has to be ASCII.
    let cut (ascii: bool) (w: int) (s: string) : string =
        let t = Width.truncate w s

        if ascii && t <> s && t.EndsWith "…" then t.Substring(0, t.Length - 1) + "~" else t

    let spaces (n: int) : string = String.replicate (max 0 n) " "

    /// The full glyph and the partial glyphs (smallest first) for a direction.
    let glyphSet (g: ChartGlyphs) (vertical: bool) : string * string list =
        match g with
        | ChartGlyphs.Blocks ->
            if vertical then "█", [ "▁"; "▂"; "▃"; "▄"; "▅"; "▆"; "▇" ]
            else "█", [ "▏"; "▎"; "▍"; "▌"; "▋"; "▊"; "▉" ]
        | ChartGlyphs.Ascii -> "#", []
        | ChartGlyphs.Custom(full, partials) -> (if full = "" then "#" else full), partials

/// Painters for the parts of a chart; `id` for a plain one.
type internal ChartPaint =
    { PaintBar: string -> float -> string -> string
      PaintLabel: string -> string
      PaintValue: string -> string
      PaintTitle: string -> string }

/// Bar charts of labelled values, horizontal or vertical, drawn to the width given. Bars are scaled to the
/// largest value (or `max`) and use eighths of a cell, so they show differences smaller than a column. Pure:
/// data in, string out, the width passed in.
///
///     BarChart.create [ "Build", 8.4; "Test", 5.1 ] |> BarChart.title "Seconds" |> BarChart.render <| 40
///
/// Values that cannot be drawn as a bar (zero, negative, NaN, infinite) give an empty bar and are still written
/// in the value column. A value above `max` fills the bar. A positive value is never less than the smallest
/// glyph, so it does not look like zero.
module BarChart =

    /// A horizontal chart of `items` with the `Blocks` glyphs and no title.
    let create (items: (string * float) list) : BarChart =
        { ChartItems = items
          ChartTitle = ""
          ChartDirection = ChartDirection.Horizontal
          ChartLabelAlign = Left
          ChartMax = None
          ChartFormat = None
          ChartGlyphs = ChartGlyphs.Blocks
          ChartHeight = 8
          ChartBarWidth = 3 }

    let title (text: string) (c: BarChart) : BarChart = { c with ChartTitle = text }
    /// One bar per line (the default).
    let horizontal (c: BarChart) : BarChart = { c with ChartDirection = ChartDirection.Horizontal }
    /// One column per item, growing up.
    let vertical (c: BarChart) : BarChart = { c with ChartDirection = ChartDirection.Vertical }
    /// Lines of bar in a vertical chart (at least 1; the default is 8).
    let height (n: int) (c: BarChart) : BarChart = { c with ChartHeight = max 1 n }
    /// Columns of a bar in a vertical chart (at least 1; the default is 3).
    let barWidth (n: int) (c: BarChart) : BarChart = { c with ChartBarWidth = max 1 n }
    /// Labels aligned `Left` (the default) or `Right`.
    let labelAlign (a: Align) (c: BarChart) : BarChart = { c with ChartLabelAlign = a }
    let labelsLeft (c: BarChart) : BarChart = { c with ChartLabelAlign = Left }
    let labelsRight (c: BarChart) : BarChart = { c with ChartLabelAlign = Right }
    /// The value a full bar stands for; a value that is not positive is ignored.
    let max (m: float) (c: BarChart) : BarChart = { c with ChartMax = Some m }
    /// How values are written, for example `fun v -> string v + "s"`.
    let format (f: float -> string) (c: BarChart) : BarChart = { c with ChartFormat = Some f }
    let glyphs (g: ChartGlyphs) (c: BarChart) : BarChart = { c with ChartGlyphs = g }
    /// `#` bars and ASCII text (`~` instead of `…`, `inf` instead of `∞`).
    let ascii (c: BarChart) : BarChart = { c with ChartGlyphs = ChartGlyphs.Ascii }

    let private isAscii (c: BarChart) : bool =
        match c.ChartGlyphs with
        | ChartGlyphs.Ascii -> true
        | _ -> false

    // The bar for a value in `cells` cells.
    let private barCells (full: string, partials: string list) (cells: int) (maxv: float) (v: float) : string =
        let steps = partials.Length + 1
        let u = ChartCore.units steps cells maxv v
        let n = u / steps
        let rem = u % steps
        String.replicate n full + (if rem > 0 then List.item (rem - 1) partials else "")

    let private horizontalLines (paint: ChartPaint) (c: BarChart) (maxv: float) (w: int) : string list =
        let ascii = isAscii c
        let glyphs = ChartCore.glyphSet c.ChartGlyphs false
        let fmt = c.ChartFormat |> Option.defaultValue (ChartCore.formatValue ascii)

        let rows =
            c.ChartItems
            |> List.map (fun (l, v) -> l, ChartCore.oneLine l, v, fmt v |> ChartCore.oneLine)

        let lw = rows |> List.fold (fun m (_, l, _, _) -> Operators.max m (Width.display l)) 0
        let vw = rows |> List.fold (fun m (_, _, _, t) -> Operators.max m (Width.display t)) 0
        let minBar = 8

        // The label column, the bar and whether the value is kept, from the most to the least room. The label
        // gives way first (down to 4 columns, so the bar keeps 8 when it can), then the bar (down to 1), then
        // the value is dropped, then the bar, and the label is cut to the width.
        let labelW, barW, showValue =
            let labelW0 = Operators.min lw (Operators.max (Operators.min lw 4) (w - vw - 2 - minBar))
            let bar0 = w - labelW0 - vw - 2

            if bar0 >= 1 then
                labelW0, bar0, true
            else
                let labelW1 = Operators.min labelW0 (w - vw - 2 - 1)

                if labelW1 >= 1 then
                    labelW1, 1, true
                else
                    let labelW2 = Operators.min lw (w - 2)
                    if labelW2 >= 1 then labelW2, w - labelW2 - 1, false else Operators.min lw w, 0, false

        rows
        |> List.map (fun (raw, label, v, text) ->
            let l = Width.pad c.ChartLabelAlign labelW (paint.PaintLabel(ChartCore.cut ascii labelW label))

            if barW <= 0 then
                l
            else
                let bar = barCells glyphs barW maxv v
                let b = paint.PaintBar raw v bar + ChartCore.spaces (barW - Width.display bar)

                if showValue then l + " " + b + " " + Width.pad Right vw (paint.PaintValue text)
                else l + " " + b)

    let private verticalLines (paint: ChartPaint) (c: BarChart) (maxv: float) (w: int) : string list =
        let ascii = isAscii c
        let glyphs = ChartCore.glyphSet c.ChartGlyphs true
        let full, partials = glyphs
        let steps = partials.Length + 1
        let fmt = c.ChartFormat |> Option.defaultValue (ChartCore.formatValue ascii)
        let gap = 1
        // As many columns as fit at one cell each; the rest of the items are left out.
        let k = Operators.min c.ChartItems.Length ((w + gap) / (1 + gap))
        let items = c.ChartItems |> List.truncate k

        let rows =
            items |> List.map (fun (l, v) -> l, ChartCore.oneLine l, v, fmt v |> ChartCore.oneLine)

        let avail = (w - gap * (k - 1)) / k
        let wide = rows |> List.fold (fun m (_, l, _, t) -> Operators.max m (Operators.max (Width.display l) (Width.display t))) 0
        let cw = Operators.max 1 (Operators.min avail (Operators.max wide (Operators.max 1 c.ChartBarWidth)))
        let bw = Operators.min cw (Operators.max 1 c.ChartBarWidth)
        let h = Operators.max 1 c.ChartHeight
        let join (cells: string list) = (String.concat (ChartCore.spaces gap) cells).TrimEnd(' ')

        let centred (text: string) = Width.pad Centre cw text

        let valueRow =
            rows |> List.map (fun (_, _, _, t) -> centred (paint.PaintValue(ChartCore.cut ascii cw t))) |> join

        let labelRow =
            rows |> List.map (fun (_, l, _, _) -> centred (paint.PaintLabel(ChartCore.cut ascii cw l))) |> join

        let barRow (r: int) =
            rows
            |> List.map (fun (raw, _, v, _) ->
                let level = ChartCore.units steps h maxv v - (h - 1 - r) * steps

                if level <= 0 then
                    ChartCore.spaces cw
                else
                    let glyph = if level >= steps then full else List.item (level - 1) partials
                    centred (paint.PaintBar raw v (String.replicate bw glyph)))
            |> join

        [ valueRow ] @ [ for r in 0 .. h - 1 -> barRow r ] @ [ labelRow ]

    let private draw (paint: ChartPaint) (c: BarChart) (width: int) : string =
        if width <= 0 then
            ""
        else
            let ascii = isAscii c
            let title = ChartCore.oneLine c.ChartTitle

            let head =
                if title = "" then [] else [ paint.PaintTitle(ChartCore.cut ascii width title) ]

            let body =
                match c.ChartItems with
                | [] -> []
                | items ->
                    let maxv = ChartCore.scaleMax c.ChartMax (items |> List.map snd)

                    match c.ChartDirection with
                    | ChartDirection.Horizontal -> horizontalLines paint c maxv width
                    | ChartDirection.Vertical -> verticalLines paint c maxv width

            head @ body |> String.concat "\n"

    let private plainPaint : ChartPaint =
        { PaintBar = fun _ _ s -> s
          PaintLabel = id
          PaintValue = id
          PaintTitle = id }

    /// Draw the chart in at most `width` columns. Horizontal: a label column (long labels are shortened with `…`
    /// so the bar keeps at least 8 columns when there is room), the bars, and a right-aligned value column; with
    /// very little room the bar shrinks, then the values are dropped. Vertical: columns of equal width, with items
    /// that do not fit at one column each left out. Never wider than `width`; a width below 1 gives the empty
    /// string. No items gives the title alone.
    let render (c: BarChart) (width: int) : string = draw plainPaint c width

    /// Like `render`, styled for a terminal at `level` (themes are converted to it). Layout is decided on plain
    /// text, so widths are the same at every level and at `NoColour` the result equals `render`.
    let renderStyled (style: ChartStyle) (theme: Theme) (level: ColourLevel) (c: BarChart) (width: int) : string =
        let paint (look: TableLook option) = Looks.paint theme level look

        draw
            { PaintBar = fun label v s -> paint (style.ChartBarLook label v) s
              PaintLabel = paint style.ChartLabelLook
              PaintValue = paint style.ChartValueLook
              PaintTitle = paint style.ChartTitleLook }
            c
            width

    /// `renderStyled ChartStyle.themed`.
    let renderThemed (theme: Theme) (level: ColourLevel) (c: BarChart) (width: int) : string =
        renderStyled ChartStyle.themed theme level c width
