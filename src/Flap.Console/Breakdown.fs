namespace Flap.Console

/// How the legend of a `Breakdown` is laid out. Used qualified: `LegendLayout.Flow`.
[<RequireQualifiedAccess>]
type LegendLayout =
    /// One entry per line, with the label, value and percentage in aligned columns. The default.
    | Stacked
    /// Entries side by side in as many columns as fit the width, wrapping onto more lines.
    | Flow
    /// No legend, only the bar.
    | Hidden

/// One stacked bar divided into segments by proportion, with a legend. Build with `Breakdown.create`, draw with
/// `Breakdown.render`.
type Breakdown =
    { BreakdownItems: (string * float) list
      /// A line above the bar, if any.
      BreakdownTitle: string
      /// How a value is written. `None` is the default format: invariant, at most two decimals.
      BreakdownFormat: (float -> string) option
      /// The fill of each segment by position, repeating when there are more segments than glyphs. Each should
      /// be one column wide. Different glyphs tell segments apart without colour.
      BreakdownGlyphs: string list
      /// Draw ASCII only: `~` instead of `…`, `inf` instead of `∞`, `-` for an empty track.
      BreakdownAscii: bool
      BreakdownLegend: LegendLayout }

/// How the parts of a breakdown are coloured by `Breakdown.renderStyled`. `None` leaves a part as it is.
type BreakdownStyle =
    { /// The look of a segment (and its legend swatch) from its position, label and value.
      BreakdownSegmentLook: int -> string -> float -> TableLook option
      BreakdownLabelLook: TableLook option
      BreakdownValueLook: TableLook option
      BreakdownTitleLook: TableLook option }

module BreakdownStyle =

    /// No styling.
    let empty : BreakdownStyle =
        { BreakdownSegmentLook = fun _ _ _ -> None
          BreakdownLabelLook = None
          BreakdownValueLook = None
          BreakdownTitleLook = None }

    let private cycle =
        [ ThemeElement.Accent
          ThemeElement.Success
          ThemeElement.Warning
          ThemeElement.Failure
          ThemeElement.Info
          ThemeElement.Tip ]

    /// Segments take the theme's `Accent`, `Success`, `Warning`, `Failure`, `Info` and `Tip` in turn, values are
    /// `Muted` and the title is `Header`.
    let themed : BreakdownStyle =
        { BreakdownSegmentLook = fun i _ _ -> Some(TableLook.Themed(List.item (i % cycle.Length) cycle))
          BreakdownLabelLook = None
          BreakdownValueLook = Some(TableLook.Themed ThemeElement.Muted)
          BreakdownTitleLook = Some(TableLook.Themed ThemeElement.Header) }

    /// A look for each segment from its position, label and value.
    let segment (f: int -> string -> float -> TableLook option) (s: BreakdownStyle) : BreakdownStyle =
        { s with BreakdownSegmentLook = f }

    let label (l: TableLook) (s: BreakdownStyle) : BreakdownStyle = { s with BreakdownLabelLook = Some l }
    let value (l: TableLook) (s: BreakdownStyle) : BreakdownStyle = { s with BreakdownValueLook = Some l }
    let title (l: TableLook) (s: BreakdownStyle) : BreakdownStyle = { s with BreakdownTitleLook = Some l }

/// A single stacked bar showing how a whole divides into parts, such as package sizes or time by phase, with a
/// legend of label, value and percentage. Pure: data in, string out, the width passed in.
///
///     Breakdown.create [ "Flap", 412.0; "Flap.Console", 268.0 ] |> Breakdown.render <| 40
///
/// Segments share the width by the largest remainder method (the one `Region` uses), so they add up to exactly
/// the bar's width: no column is lost or added. A non-zero segment gets at least one column when there is room
/// for it (the largest segments give one up). Percentages are shared the same way, so they add up to exactly
/// 100. Zero, negative, NaN and infinite values have no segment but are listed in the legend with `0%`.
module Breakdown =

    let private blocks = [ "█"; "▓"; "▒"; "░"; "▚"; "▞" ]
    let private asciiGlyphs = [ "#"; "="; "+"; "*"; "o"; ":" ]

    /// A breakdown of `items` with `█ ▓ ▒ ░ ▚ ▞` fills, a stacked legend and no title.
    let create (items: (string * float) list) : Breakdown =
        { BreakdownItems = items
          BreakdownTitle = ""
          BreakdownFormat = None
          BreakdownGlyphs = blocks
          BreakdownAscii = false
          BreakdownLegend = LegendLayout.Stacked }

    let title (text: string) (b: Breakdown) : Breakdown = { b with BreakdownTitle = text }
    /// How values are written in the legend, for example `fun v -> string v + " KiB"`.
    let format (f: float -> string) (b: Breakdown) : Breakdown = { b with BreakdownFormat = Some f }
    /// The segment fills by position (repeating). An empty list keeps `█`.
    let glyphs (g: string list) (b: Breakdown) : Breakdown = { b with BreakdownGlyphs = g }
    /// ASCII only: `# = + * o :` fills, `~` for a shortened label, `inf` for infinity.
    let ascii (b: Breakdown) : Breakdown = { b with BreakdownGlyphs = asciiGlyphs; BreakdownAscii = true }
    let legend (l: LegendLayout) (b: Breakdown) : Breakdown = { b with BreakdownLegend = l }
    /// One legend entry per line (the default).
    let legendStacked (b: Breakdown) : Breakdown = { b with BreakdownLegend = LegendLayout.Stacked }
    /// Legend entries side by side, wrapping to the width.
    let legendFlow (b: Breakdown) : Breakdown = { b with BreakdownLegend = LegendLayout.Flow }
    /// Only the bar.
    let noLegend (b: Breakdown) : Breakdown = { b with BreakdownLegend = LegendLayout.Hidden }

    // A whole number weight for each value, in proportion to the largest usable value. A usable value always
    // has a weight of at least 1, so it is never lost; a value that cannot be drawn has none.
    let private weights (items: (string * float) list) : int64 list =
        let values = items |> List.map snd
        let top = values |> List.filter ChartCore.usable |> List.fold max 0.0

        values
        |> List.map (fun v ->
            if ChartCore.usable v && top > 0.0 then
                max 1L (int64 (System.Math.Floor(min 1.0 (v / top) * 1000000000.0 + 0.5)))
            else
                0L)

    /// The columns of each segment in a bar of `width` columns, in the order of `items`. They add up to `width`
    /// when any value can be drawn (and are all 0 otherwise). A segment that can be drawn gets at least one
    /// column when there are enough columns, the largest segments giving theirs up.
    let segmentWidths (items: (string * float) list) (width: int) : int list =
        let ws = weights items
        let cols = Region.largestRemainder width ws |> Array.ofList
        let wa = Array.ofList ws

        // Segments that were rounded away, largest first.
        let lost =
            [ 0 .. cols.Length - 1 ]
            |> List.filter (fun i -> wa.[i] > 0L && cols.[i] = 0)
            |> List.sortBy (fun i -> -wa.[i], i)

        for i in lost do
            let donor =
                [ 0 .. cols.Length - 1 ]
                |> List.filter (fun j -> cols.[j] > 1)
                |> List.sortBy (fun j -> -cols.[j], j)
                |> List.tryHead

            match donor with
            | Some j ->
                cols.[j] <- cols.[j] - 1
                cols.[i] <- 1
            | None -> ()

        List.ofArray cols

    /// The whole percentage of each value, in the order of `items`. They add up to exactly 100 when any value
    /// can be drawn (and are all 0 otherwise).
    let percentages (items: (string * float) list) : int list =
        Region.largestRemainder 100 (weights items)

    type private Paint =
        { Segment: int -> string -> float -> string -> string
          Label: string -> string
          Value: string -> string
          Title: string -> string }

    type private Entry =
        { Index: int
          Raw: string
          Label: string
          Num: float
          ValueText: string
          Percent: string }

    let private draw (paint: Paint) (b: Breakdown) (width: int) : string =
        if width <= 0 then
            ""
        else
            let ascii = b.BreakdownAscii
            let glyphs = if b.BreakdownGlyphs.IsEmpty then [ "█" ] else b.BreakdownGlyphs
            let glyphAt (i: int) = List.item (i % glyphs.Length) glyphs
            let fmt = b.BreakdownFormat |> Option.defaultValue (ChartCore.formatValue ascii)
            let title = ChartCore.oneLine b.BreakdownTitle

            let head = if title = "" then [] else [ paint.Title(ChartCore.cut ascii width title) ]

            match b.BreakdownItems with
            | [] -> String.concat "\n" head
            | items ->
                let cols = segmentWidths items width
                let pcts = percentages items

                let bar =
                    if List.sum cols = 0 then
                        String.replicate width (if ascii then "-" else "░")
                    else
                        items
                        |> List.mapi (fun i (l, v) -> i, l, v, List.item i cols)
                        |> List.filter (fun (_, _, _, c) -> c > 0)
                        |> List.map (fun (i, l, v, c) -> paint.Segment i l v (String.replicate c (glyphAt i)))
                        |> String.concat ""

                let entries =
                    items
                    |> List.mapi (fun i (l, v) ->
                        let p = List.item i pcts

                        { Index = i
                          Raw = l
                          Label = ChartCore.oneLine l
                          Num = v
                          ValueText = fmt v |> ChartCore.oneLine
                          Percent = if p = 0 && ChartCore.usable v then "<1%" else string p + "%" })

                let swatch (e: Entry) =
                    paint.Segment e.Index e.Raw e.Num (glyphAt e.Index + glyphAt e.Index)

                let legend =
                    match b.BreakdownLegend with
                    | LegendLayout.Hidden -> []
                    | LegendLayout.Stacked ->
                        let lw = entries |> List.fold (fun m e -> max m (Width.display e.Label)) 0
                        let vw = entries |> List.fold (fun m e -> max m (Width.display e.ValueText)) 0
                        let pw = entries |> List.fold (fun m e -> max m (Width.display e.Percent)) 0

                        // Keep the percentage and the value while the label can still have a column; then drop the
                        // percentage, then the value, and finally cut the swatch and label to the width.
                        let layout =
                            [ true, true; false, true; false, false ]
                            |> List.tryPick (fun (showPct, showVal) ->
                                let fixedW = 3 + (if showVal then 2 + vw else 0) + (if showPct then 2 + pw else 0)
                                let labelW = min lw (width - fixedW)
                                if labelW >= 1 then Some(labelW, showPct, showVal) else None)

                        entries
                        |> List.map (fun e ->
                            match layout with
                            | Some(labelW, showPct, showVal) ->
                                let label = Width.pad Left labelW (paint.Label(ChartCore.cut ascii labelW e.Label))

                                let value =
                                    if showVal then "  " + Width.pad Right vw (paint.Value e.ValueText) else ""

                                let pct = if showPct then "  " + Width.pad Right pw (paint.Value e.Percent) else ""
                                (swatch e + " " + label + value + pct).TrimEnd(' ')
                            | None -> ChartCore.cut ascii width (swatch e + " " + e.Label))
                    | LegendLayout.Flow ->
                        let blocksOf =
                            entries
                            |> List.map (fun e ->
                                swatch e + " " + paint.Label e.Label + " " + paint.Value e.ValueText + " " + paint.Value e.Percent)

                        let flowed =
                            Block.grid (GridOptions.defaults |> GridOptions.gap 2 |> GridOptions.noWrap) blocksOf width

                        [ if ascii then flowed.Replace("…", "~") else flowed ]

                head @ [ bar ] @ legend |> String.concat "\n"

    let private plain : Paint =
        { Segment = fun _ _ _ s -> s
          Label = id
          Value = id
          Title = id }

    /// Draw the bar and legend in at most `width` columns. A width below 1 gives the empty string, no items the
    /// title alone, and a list with nothing drawable an empty track (`░`, or `-` in ASCII) with `0%` entries.
    /// In a narrow stacked legend a long label is shortened with `…`, then the percentage, then the value are
    /// dropped.
    let render (b: Breakdown) (width: int) : string = draw plain b width

    /// Like `render`, styled for a terminal at `level` (themes are converted to it). Layout is decided on plain
    /// text, so widths are the same at every level and at `NoColour` the result equals `render`.
    let renderStyled (style: BreakdownStyle) (theme: Theme) (level: ColourLevel) (b: Breakdown) (width: int) : string =
        let paint (look: TableLook option) = Looks.paint theme level look

        draw
            { Segment = fun i l v s -> paint (style.BreakdownSegmentLook i l v) s
              Label = paint style.BreakdownLabelLook
              Value = paint style.BreakdownValueLook
              Title = paint style.BreakdownTitleLook }
            b
            width

    /// `renderStyled BreakdownStyle.themed`.
    let renderThemed (theme: Theme) (level: ColourLevel) (b: Breakdown) (width: int) : string =
        renderStyled BreakdownStyle.themed theme level b width
