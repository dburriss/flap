namespace Flap.Console

/// How wide a panel is. Used qualified: `PanelWidth.Fixed 40`.
[<RequireQualifiedAccess>]
type PanelWidth =
    /// As wide as the content (and title), up to the width available. The default.
    | Content
    /// This many columns including the border, but not wider than the width available.
    | Fixed of int
    /// All of the width available.
    | Fill

/// A box around content, as data. Build with `Panel.create`, draw with `Panel.render`.
type Panel =
    { /// The content as a function of the inner width (the columns inside border and padding), so a table or a
      /// nested panel can be drawn to fit.
      Body: int -> string
      /// Text set into the top border, if any.
      Heading: string
      HeadingAlign: Align
      /// Text set into the bottom border, if any.
      Footing: string
      FootingAlign: Align
      /// The border; its top and bottom rules and its vertical glyphs are used as given.
      Frame: Border
      PadTop: int
      PadRight: int
      PadBottom: int
      PadLeft: int
      MarginTop: int
      MarginRight: int
      MarginBottom: int
      MarginLeft: int
      Sizing: PanelWidth
      /// Word-wrap content wider than the panel (the default); otherwise cut it with `…`.
      Wrapped: bool }

/// How the parts of a panel are coloured by `Panel.renderStyled`. `None` leaves a part as it is.
type PanelStyle =
    { FrameLook: TableLook option
      HeadingLook: TableLook option
      FootingLook: TableLook option }

module PanelStyle =

    /// No styling.
    let empty : PanelStyle =
        { FrameLook = None; HeadingLook = None; FootingLook = None }

    /// The border and footing in the theme's `Muted`, the heading in its `Header`.
    let themed : PanelStyle =
        { FrameLook = Some(TableLook.Themed ThemeElement.Muted)
          HeadingLook = Some(TableLook.Themed ThemeElement.Header)
          FootingLook = Some(TableLook.Themed ThemeElement.Muted) }

    let frame (l: TableLook) (s: PanelStyle) : PanelStyle = { s with FrameLook = Some l }
    let heading (l: TableLook) (s: PanelStyle) : PanelStyle = { s with HeadingLook = Some l }
    let footing (l: TableLook) (s: PanelStyle) : PanelStyle = { s with FootingLook = Some l }

/// Boxes around rendered content: padding, margin, a title in the top border, a subtitle in the bottom one,
/// any border preset, fixed or fit-to-content width. Pure: data in, string out, the width passed in.
///
///     Panel.create "hello" |> Panel.title "Greeting" |> Panel.border Border.rounded |> Panel.render <| 30
module Panel =

    /// A panel around `text`: `Border.Unicode`, one column of padding left and right, no margin, as wide as
    /// the content.
    let create (text: string) : Panel =
        { Body = fun _ -> text
          Heading = ""
          HeadingAlign = Left
          Footing = ""
          FootingAlign = Left
          Frame = Unicode
          PadTop = 0
          PadRight = 1
          PadBottom = 0
          PadLeft = 1
          MarginTop = 0
          MarginRight = 0
          MarginBottom = 0
          MarginLeft = 0
          Sizing = PanelWidth.Content
          Wrapped = true }

    /// A panel whose content is drawn for the inner width it is given: `Panel.contentWith (fun w -> Table.render t w)`.
    /// Nest a panel by drawing the inner one in the function.
    let contentWith (body: int -> string) : Panel = { create "" with Body = body }

    /// Text in the top border, aligned `Left`, `Centre` or `Right` (see `titleAlign`; left by default).
    let title (text: string) (p: Panel) : Panel = { p with Heading = text }
    let titleAlign (a: Align) (p: Panel) : Panel = { p with HeadingAlign = a }
    /// Text in the bottom border.
    let subtitle (text: string) (p: Panel) : Panel = { p with Footing = text }
    let subtitleAlign (a: Align) (p: Panel) : Panel = { p with FootingAlign = a }
    /// Any border: a preset (`Border.rounded`), `Border.chars` with a change, or `Border.toAscii` of one.
    let border (b: Border) (p: Panel) : Panel = { p with Frame = b }
    /// The same border drawn with `+`, `-` and `|`.
    let ascii (p: Panel) : Panel = { p with Frame = Border.toAscii p.Frame }
    /// Spaces inside the border: `vertical` lines above and below, `horizontal` columns each side.
    let padding (vertical: int) (horizontal: int) (p: Panel) : Panel =
        { p with
            PadTop = max 0 vertical
            PadBottom = max 0 vertical
            PadLeft = max 0 horizontal
            PadRight = max 0 horizontal }
    /// Padding for each side: top, right, bottom, left.
    let paddingEach (top: int) (right: int) (bottom: int) (left: int) (p: Panel) : Panel =
        { p with PadTop = max 0 top; PadRight = max 0 right; PadBottom = max 0 bottom; PadLeft = max 0 left }
    /// Space outside the border: `vertical` lines above and below, `horizontal` columns each side.
    let margin (vertical: int) (horizontal: int) (p: Panel) : Panel =
        { p with
            MarginTop = max 0 vertical
            MarginBottom = max 0 vertical
            MarginLeft = max 0 horizontal
            MarginRight = max 0 horizontal }
    /// Margin for each side: top, right, bottom, left.
    let marginEach (top: int) (right: int) (bottom: int) (left: int) (p: Panel) : Panel =
        { p with MarginTop = max 0 top; MarginRight = max 0 right; MarginBottom = max 0 bottom; MarginLeft = max 0 left }
    /// A fixed width including the border (never wider than the width available).
    let width (n: int) (p: Panel) : Panel = { p with Sizing = PanelWidth.Fixed n }
    /// As wide as the content (the default).
    let fit (p: Panel) : Panel = { p with Sizing = PanelWidth.Content }
    /// All of the width available.
    let expand (p: Panel) : Panel = { p with Sizing = PanelWidth.Fill }
    /// Cut lines wider than the panel with `…` instead of wrapping them.
    let noWrap (p: Panel) : Panel = { p with Wrapped = false }

    let private spaces (n: int) = String.replicate (max 0 n) " "

    // Make one line fit `w` columns: wrap it (only if too wide, so deliberate spacing survives) or cut it.
    let private fitLine (wrap: bool) (w: int) (line: string) : string list =
        if Width.display line <= w then [ line ]
        elif wrap then Width.wrap w line
        else [ Width.truncate w line ]

    let private fitBlock (wrap: bool) (w: int) (block: string) : string list =
        Block.lines block |> List.collect (fitLine wrap w)

    let private renderCore (frame: string -> string) (head: string -> string) (foot: string -> string) (p: Panel) (width: int) : string =
        let c = Border.chars p.Frame
        let vl = c.VLeft
        let vr = c.VRight
        let chrome = Width.display vl + Width.display vr + p.PadLeft + p.PadRight
        let avail = max 1 (width - p.MarginLeft - p.MarginRight)
        let heading = p.Heading.Replace("\r", "").Replace("\n", " ")
        let footing = p.Footing.Replace("\r", "").Replace("\n", " ")
        let edgeWidth (r: Rule option) =
            match r with
            | Some r -> Width.display r.Start + Width.display r.End
            | None -> 0

        // Room for a title: one fill glyph and a space on each side, between the corners.
        let titleNeed =
            (max (Width.display heading) (Width.display footing)) + 4 + max (edgeWidth c.Top) (edgeWidth c.Bottom)

        let lines, total =
            match p.Sizing with
            | PanelWidth.Content ->
                let maxInner = max 1 (avail - chrome)
                let ls = fitBlock p.Wrapped maxInner (p.Body maxInner)
                let natural = ls |> List.fold (fun m l -> max m (Width.display l)) 0
                ls, min avail (max (natural + chrome) (if heading = "" && footing = "" then 0 else titleNeed))
            | PanelWidth.Fixed n ->
                let t = min avail (max 1 n)
                let inner = max 1 (t - chrome)
                fitBlock p.Wrapped inner (p.Body inner), t
            | PanelWidth.Fill ->
                let inner = max 1 (avail - chrome)
                fitBlock p.Wrapped inner (p.Body inner), avail

        // Empty content needs no room; anything else keeps at least one column, so a tiny width overflows
        // rather than cutting it.
        let inner = max (if lines |> List.forall (fun l -> l = "") then 0 else 1) (total - chrome)
        let total = inner + chrome
        let row (text: string) =
            let line = frame vl + spaces p.PadLeft + Width.pad Left inner text + spaces p.PadRight + frame vr
            if vr = "" then line.TrimEnd(' ') else line

        // A border with no top (or bottom) rule has no line to set the text in: it goes on a line of its own.
        let edge (rule: Rule option) (align: Align) (text: string) (paintText: string -> string) =
            match rule with
            | Some r -> [ Block.titledRuleWith frame paintText r align text total ]
            | None when text <> "" -> [ (Width.pad align total (Width.truncate total text |> paintText)).TrimEnd(' ') ]
            | None -> []

        let body =
            List.replicate p.PadTop (row "") @ (lines |> List.map row) @ List.replicate p.PadBottom (row "")

        let all =
            edge c.Top p.HeadingAlign heading head @ body @ edge c.Bottom p.FootingAlign footing foot

        all
        |> String.concat "\n"
        |> Block.margin p.MarginTop p.MarginRight p.MarginBottom p.MarginLeft

    /// Draw the panel in at most `width` columns (the margin is part of it). Layout is decided on plain
    /// text. Content wider than the inner width is wrapped (or cut with `noWrap`), a title that does not fit
    /// is shortened with `…`, and a panel never exceeds `width` unless it cannot be drawn narrower.
    let render (p: Panel) (width: int) : string =
        renderCore id id id p width

    /// Like `render`, with the border, heading and footing styled by `style` for a terminal at `level` (themes
    /// are converted to it). Content keeps whatever styling it carries. At `NoColour` the result equals
    /// `render`, and widths are the same at every level.
    let renderStyled (style: PanelStyle) (theme: Theme) (level: ColourLevel) (p: Panel) (width: int) : string =
        renderCore
            (Looks.paint theme level style.FrameLook)
            (Looks.paint theme level style.HeadingLook)
            (Looks.paint theme level style.FootingLook)
            p
            width

    /// `renderStyled PanelStyle.themed`.
    let renderThemed (theme: Theme) (level: ColourLevel) (p: Panel) (width: int) : string =
        renderStyled PanelStyle.themed theme level p width
