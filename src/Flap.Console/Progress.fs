namespace Flap.Console

/// The glyphs of a progress bar. `Fill` and `Empty` should each be one terminal column wide.
type BarStyle =
    { Fill: string
      Empty: string
      Left: string
      Right: string }

/// A progress bar's appearance: an optional label, an optional percentage and its glyphs.
type ProgressBar =
    { Label: string option
      ShowPercent: bool
      Style: BarStyle }

/// Pure progress bar building and rendering. No I/O.
module Progress =

    /// `[████░░░░]`
    let blocks =
        { Fill = "█"
          Empty = "░"
          Left = "["
          Right = "]" }

    /// `[####----]`: safe on any terminal or log.
    let ascii =
        { Fill = "#"
          Empty = "-"
          Left = "["
          Right = "]" }

    /// A bar with no label, a percentage and the `blocks` style.
    let bar =
        { Label = None
          ShowPercent = true
          Style = blocks }

    /// Set the label shown before the bar.
    let withLabel (label: string) (b: ProgressBar) : ProgressBar = { b with Label = Some label }

    /// Show or hide the percentage after the bar.
    let withPercent (show: bool) (b: ProgressBar) : ProgressBar = { b with ShowPercent = show }

    /// Set the glyphs.
    let withStyle (style: BarStyle) (b: ProgressBar) : ProgressBar = { b with Style = style }

    /// Clamp progress to 0.0 to 1.0. NaN counts as 0.0.
    let clamp (progress: float) : float =
        if System.Double.IsNaN progress then 0.0
        elif progress < 0.0 then 0.0
        elif progress > 1.0 then 1.0
        else progress

    /// Progress as a whole percentage, 0 to 100 (clamped, rounded half up).
    let percent (progress: float) : int =
        int (System.Math.Floor(clamp progress * 100.0 + 0.5))

    // The bar is never narrower than this when a label has to be shortened to make room.
    let private minInner = 4

    /// Like `render`, with `ellipsis` (instead of `…`) marking a label that was shortened.
    let renderWith (ellipsis: string) (b: ProgressBar) (progress: float) (width: int) : string =
        let p = clamp progress
        let frame = Width.display b.Style.Left + Width.display b.Style.Right
        let pct = (string (percent p)).PadLeft 3 + "%"
        let suffix = " " + pct

        let draw (inner: int) =
            let filled = int (p * float inner)
            String.replicate filled b.Style.Fill + String.replicate (inner - filled) b.Style.Empty

        let framed (inner: int) = b.Style.Left + draw inner + b.Style.Right

        let label =
            match b.Label with
            | Some l when l <> "" -> Some l
            | _ -> None

        let withLabel =
            match label with
            | Some l ->
                let fixedW = frame + (if b.ShowPercent then suffix.Length else 0)
                let avail = width - fixedW - 1 - minInner

                if avail >= 1 then
                    let text = Width.truncateWith ellipsis avail l
                    let inner = width - fixedW - Width.display text - 1
                    Some(text + " " + framed inner + (if b.ShowPercent then suffix else ""))
                else
                    None
            | None -> None

        match withLabel with
        | Some s -> s
        | None ->
            let sfx = if b.ShowPercent then suffix else ""

            if width - frame - sfx.Length >= 1 then
                framed (width - frame - sfx.Length) + sfx
            elif width - frame >= 1 then
                framed (width - frame)
            else
                draw (max 0 width)

    /// Render a bar for `progress` (clamped to 0.0 to 1.0) in at most `width` columns, e.g.
    /// `Build [████░░░░░░]  42%`. If space is tight the label is shortened first, then dropped, then
    /// the percentage, then the brackets, so the bar itself stays visible. A full bar only appears at 1.0.
    let render (b: ProgressBar) (progress: float) (width: int) : string = renderWith "…" b progress width

    // Printable ASCII only (characters 32 to 126).
    let private isAscii (text: string) = text |> Seq.forall (fun c -> int c >= 32 && int c < 127)

    /// The glyphs for a glyph set: themselves for Unicode; for ASCII, themselves when every glyph is ASCII
    /// already, otherwise `ascii` (`[####----]`).
    let styleFor (glyphs: GlyphSet) (style: BarStyle) : BarStyle =
        match glyphs with
        | GlyphSet.Unicode -> style
        | GlyphSet.Ascii ->
            if isAscii style.Fill && isAscii style.Empty && isAscii style.Left && isAscii style.Right then
                style
            else
                ascii

    /// Like `render` for a glyph set: ASCII glyphs (see `styleFor`) and `...` for a shortened label with
    /// `GlyphSet.Ascii`. With `GlyphSet.Unicode` it is `render`.
    let renderFor (glyphs: GlyphSet) (b: ProgressBar) (progress: float) (width: int) : string =
        renderWith (Symbols.glyph glyphs Symbol.Ellipsis) { b with Style = styleFor glyphs b.Style } progress width

    /// Like `render`, with the filled part in the theme's `Accent` style and the empty part and the brackets in
    /// `Muted`, for a terminal at `level` (the theme is converted to it; plain text at `NoColour`, so the result
    /// then equals `render`). The label and percentage are not styled.
    let renderThemed (theme: Theme) (level: ColourLevel) (b: ProgressBar) (progress: float) (width: int) : string =
        let t = Theme.downgrade level theme
        let paint (e: ThemeElement) (s: string) = Style.renderAt level (Theme.styleOf e t) s

        let styled =
            { b with
                Style =
                    { Fill = paint ThemeElement.Accent b.Style.Fill
                      Empty = paint ThemeElement.Muted b.Style.Empty
                      Left = paint ThemeElement.Muted b.Style.Left
                      Right = paint ThemeElement.Muted b.Style.Right } }

        render styled progress width

    /// An indeterminate ("pulsing") bar for work whose total is unknown: a short block bouncing back and forth,
    /// e.g. `[--##------]`. `tick` is any step counter (it wraps); the result is exactly `width` columns, or the
    /// block alone when there is no room for the brackets. Pure.
    let pulse (style: BarStyle) (tick: int) (width: int) : string =
        let frame = Width.display style.Left + Width.display style.Right

        let draw (inner: int) =
            if inner <= 0 then
                ""
            else
                let block = min 5 (max 1 (inner / 4))
                let travel = inner - block
                let period = 2 * travel

                let step =
                    if period = 0 then 0 else ((tick % period) + period) % period

                let at = if step <= travel then step else period - step
                String.replicate at style.Empty + String.replicate block style.Fill + String.replicate (inner - block - at) style.Empty

        if width - frame >= 1 then
            style.Left + draw (width - frame) + style.Right
        else
            draw (max 0 width)
