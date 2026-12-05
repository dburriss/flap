namespace Flap.Console

/// A horizontal divider across the width, with an optional title. Build with `Divider.create`, draw with
/// `Divider.render`.
type Divider =
    { DividerTitle: string
      DividerAlign: Align
      /// The glyph is the fill of the border's top rule (`─`, `━`, `═`, `-`), unless `DividerFill` is set.
      DividerBorder: Border
      DividerFill: string option }

/// How a divider is coloured by `Divider.renderStyled`. `None` leaves a part as it is.
type DividerStyle =
    { DividerLine: TableLook option
      DividerText: TableLook option }

module DividerStyle =

    let empty : DividerStyle = { DividerLine = None; DividerText = None }

    /// The line in the theme's `Muted`, the title in its `Header`.
    let themed : DividerStyle =
        { DividerLine = Some(TableLook.Themed ThemeElement.Muted)
          DividerText = Some(TableLook.Themed ThemeElement.Header) }

    let line (l: TableLook) (s: DividerStyle) : DividerStyle = { s with DividerLine = Some l }
    let title (l: TableLook) (s: DividerStyle) : DividerStyle = { s with DividerText = Some l }

/// Horizontal dividers (rules) across the width with an optional title, reusing the border presets for the
/// line glyph. Pure. Named `Divider` because `Rule` is the record that describes one line of a border.
module Divider =

    /// A plain line of `─` with no title.
    let create : Divider =
        { DividerTitle = ""; DividerAlign = Left; DividerBorder = Unicode; DividerFill = None }

    /// A divider with a title, set into the line near its left end (see `titleAlign`).
    let titled (text: string) : Divider = { create with DividerTitle = text }

    let title (text: string) (d: Divider) : Divider = { d with DividerTitle = text }
    let titleAlign (a: Align) (d: Divider) : Divider = { d with DividerAlign = a }
    /// Take the line glyph from a border preset: `Border.heavy` draws `━`, `Border.double` draws `═`.
    let border (b: Border) (d: Divider) : Divider = { d with DividerBorder = b; DividerFill = None }
    /// The same line in ASCII: `-`.
    let ascii (d: Divider) : Divider = { d with DividerBorder = Border.toAscii d.DividerBorder; DividerFill = d.DividerFill |> Option.map (fun g -> if Width.display g = 1 && int g.[0] < 128 then g else "-") }
    /// Draw with a glyph set: `ascii` for `GlyphSet.Ascii`, unchanged for `GlyphSet.Unicode`. Pass `term.Glyphs`.
    let forGlyphs (glyphs: GlyphSet) (d: Divider) : Divider =
        match glyphs with
        | GlyphSet.Unicode -> d
        | GlyphSet.Ascii -> ascii d
    /// Draw the line with this glyph instead, for example `"·"` or `"="`.
    let glyph (g: string) (d: Divider) : Divider = { d with DividerFill = Some g }

    let private fillOf (d: Divider) : string =
        match d.DividerFill with
        | Some g when g <> "" -> g
        | _ ->
            let c = Border.chars d.DividerBorder

            [ c.Top; c.HeaderRule; c.RowRule; c.Bottom ]
            |> List.tryPick id
            |> Option.map (fun r -> r.Fill)
            |> Option.filter (fun f -> f <> "")
            |> Option.defaultValue "─"

    let private draw (line: string -> string) (title: string -> string) (d: Divider) (width: int) : string =
        let rule = { Start = ""; Fill = fillOf d; Join = ""; End = "" }
        Block.titledRuleWith line title rule d.DividerAlign d.DividerTitle (max 0 width)

    /// The divider, exactly `width` columns wide. A title that does not fit is shortened with `…`, and with
    /// no room for one the line is drawn without it.
    let render (d: Divider) (width: int) : string = draw id id d width

    /// Like `render`, styled for a terminal at `level` (themes are converted to it). At `NoColour` the result
    /// equals `render`.
    let renderStyled (style: DividerStyle) (theme: Theme) (level: ColourLevel) (d: Divider) (width: int) : string =
        draw (Looks.paint theme level style.DividerLine) (Looks.paint theme level style.DividerText) d width

    /// `renderStyled DividerStyle.themed`.
    let renderThemed (theme: Theme) (level: ColourLevel) (d: Divider) (width: int) : string =
        renderStyled DividerStyle.themed theme level d width
