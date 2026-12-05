namespace Flap.Console

/// A row of values drawn as one glyph each, tall for large values: `▁▃▅█`. Build with `Sparkline.create`, draw
/// with `Sparkline.render`.
type Sparkline =
    { SparkValues: float list
      /// The value that gets the tallest glyph. `None`, or a value that is not a positive number, uses the largest.
      SparkMax: float option
      /// The glyphs from the shortest to the tallest (normally 8). A value of 0 is a space, not the first glyph.
      SparkLevels: string list
      /// What a value that cannot be drawn (negative, NaN, infinite) looks like.
      SparkAbsent: string }

/// How a sparkline is coloured by `Sparkline.renderStyled`. `None` leaves a glyph as it is.
type SparklineStyle =
    { /// The look of the glyph for a value.
      SparkLook: float -> TableLook option }

module SparklineStyle =

    /// No styling.
    let empty : SparklineStyle = { SparkLook = fun _ -> None }
    /// Every glyph in the theme's `Accent`.
    let themed : SparklineStyle = { SparkLook = fun _ -> Some(TableLook.Themed ThemeElement.Accent) }
    /// Every glyph with this look.
    let look (l: TableLook) (_: SparklineStyle) : SparklineStyle = { SparkLook = fun _ -> Some l }
    /// A look for each value, for example red above a limit.
    let lookBy (f: float -> TableLook option) (_: SparklineStyle) : SparklineStyle = { SparkLook = f }

/// Sparklines: a series of values in a single line, one column per value. Pure.
///
///     Sparkline.create [ 1.0; 3.0; 2.0; 8.0; 5.0 ] |> Sparkline.render <| 20   // "▁▃▂█▅"
///
/// Values are scaled from 0 to the largest (or `max`): 0 is a space and any positive value shows at least `▁`.
/// Negative, NaN and infinite values show the absent glyph (`·`). More values than the width keep the latest
/// ones, so a rolling series fits.
module Sparkline =

    let private blocks = [ "▁"; "▂"; "▃"; "▄"; "▅"; "▆"; "▇"; "█" ]
    let private asciiLevels = [ "_"; "."; ":"; "-"; "="; "+"; "*"; "#" ]

    /// A sparkline of `values` with `▁▂▃▄▅▆▇█` glyphs.
    let create (values: float list) : Sparkline =
        { SparkValues = values
          SparkMax = None
          SparkLevels = blocks
          SparkAbsent = "·" }

    /// The value that gets the tallest glyph; a value that is not positive is ignored.
    let max (m: float) (s: Sparkline) : Sparkline = { s with SparkMax = Some m }
    /// Your own glyphs from the shortest to the tallest. An empty list keeps the default.
    let levels (g: string list) (s: Sparkline) : Sparkline =
        { s with SparkLevels = (if g.IsEmpty then blocks else g) }
    /// What a value that cannot be drawn looks like.
    let absent (glyph: string) (s: Sparkline) : Sparkline = { s with SparkAbsent = glyph }
    /// ASCII only: `_.:-=+*#`, and `?` for a value that cannot be drawn.
    let ascii (s: Sparkline) : Sparkline = { s with SparkLevels = asciiLevels; SparkAbsent = "?" }

    let private glyphs (s: Sparkline) (width: int) : (float * string) list =
        let full = ChartCore.scaleMax s.SparkMax s.SparkValues
        let n = s.SparkLevels.Length

        let glyph (v: float) =
            if ChartCore.usable v then
                let level = Operators.max 1 (int (System.Math.Floor(ChartCore.fraction full v * float n + 0.5)))
                List.item (Operators.min n level - 1) s.SparkLevels
            elif v = 0.0 then
                " "
            else
                s.SparkAbsent

        let values = s.SparkValues
        let kept = if values.Length > width then List.skip (values.Length - width) values else values
        kept |> List.map (fun v -> v, glyph v)

    /// Draw the sparkline in at most `width` columns, one per value (the latest ones when there are more). A
    /// width below 1 or no values give the empty string.
    let render (s: Sparkline) (width: int) : string =
        if width <= 0 then "" else glyphs s width |> List.map snd |> String.concat ""

    /// Like `render`, styled for a terminal at `level` (themes are converted to it). Layout is decided on plain
    /// text, so at `NoColour` the result equals `render`.
    let renderStyled (style: SparklineStyle) (theme: Theme) (level: ColourLevel) (s: Sparkline) (width: int) : string =
        if width <= 0 then
            ""
        else
            glyphs s width
            |> List.map (fun (v, g) -> Looks.paint theme level (style.SparkLook v) g)
            |> String.concat ""

    /// `renderStyled SparklineStyle.themed`.
    let renderThemed (theme: Theme) (level: ColourLevel) (s: Sparkline) (width: int) : string =
        renderStyled SparklineStyle.themed theme level s width
