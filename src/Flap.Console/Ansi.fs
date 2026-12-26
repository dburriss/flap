namespace Flap.Console

/// The colours an exported page draws with: a foreground and background and the 16 ANSI colours, as
/// `#rrggbb`. Terminals draw the 16 colours from their own palette, so an export has to choose one.
type AnsiPalette =
    {
        /// Default text colour.
        Foreground: string
        /// Page background.
        Background: string
        /// The 16 colours in palette order: black, red, green, yellow, blue, magenta, cyan, white, then the
        /// bright variants of the same.
        Colours: string list
    }

/// How `Ansi.toHtml` writes a page.
type AnsiHtmlOptions =
    {
        /// The colours to draw with (see `Ansi.paletteOf` for a theme's).
        Palette: AnsiPalette
        /// Write classes (`b`, `i`, `fg1`, `bg4`...) instead of inline styles for bold, italic and the 16
        /// colours; 256-colour and RGB values stay inline. Needs `Ansi.stylesheet` (a full page has it).
        Classes: bool
        /// The `<title>` of a full page.
        Title: string
    }

/// Converting text with ANSI escape sequences to plain text or HTML. Pure: the input is a string (what a
/// renderer returned, or what a recording `Terminal` captured), the output is a string.
///
/// Supported SGR codes: `0` reset, `1` bold, `2` dim, `3` italic, `4` and `21` underline, `7` reverse,
/// `8` conceal, `9` strike, `22` to `29` to turn them off, `30`-`37` and `90`-`97` foreground, `40`-`47`
/// and `100`-`107` background, `38`/`48` with `5;n` (256 colours) or `2;r;g;b` (24-bit; the `:` forms too),
/// and `39`/`49` for the default colours. Blink (`5`, `6`) and everything else is ignored, as are cursor and
/// erase sequences. OSC 8 hyperlinks become `<a>` (http, https, mailto and file only). Images (sixel in a DCS
/// string, kitty in an APC string) are dropped whole, payload and all.
module Ansi =

    let private hexDigits = "0123456789abcdef"

    let private hex2 (v: int) : string =
        string hexDigits.[(v >>> 4) &&& 15] + string hexDigits.[v &&& 15]

    let private hexOf (r: byte, g: byte, b: byte) : string = "#" + hex2 (int r) + hex2 (int g) + hex2 (int b)

    /// The xterm palette: what most terminals draw by default.
    let xtermPalette : AnsiPalette =
        { Foreground = "#e5e5e5"
          Background = "#000000"
          Colours =
            [ for c in
                  [ Black; Red; Green; Yellow; Blue; Magenta; Cyan; White
                    BrightBlack; BrightRed; BrightGreen; BrightYellow; BrightBlue; BrightMagenta; BrightCyan; BrightWhite ] ->
                  hexOf (Color.toRgb c) ] }

    // The background each named theme is designed for (the same table scripts/gen-theme-docs.fsx draws with).
    let private backgroundOf (t: Theme) : string option =
        match t.Name with
        | "cyberpunk" -> Some "#1a1b26"
        | "winter" -> Some "#2e3440"
        | "vampire" -> Some "#282a36"
        | "coffee" -> Some "#fbf3e8"
        | "sand" -> Some "#fdf6e3"
        | "harvest" -> Some "#fbf1c7"
        | "smiley" -> Some "#ffffff"
        | _ -> None

    /// The palette a theme draws with: the xterm palette with the theme's own colours for red (`Failure`),
    /// green (`Success`), yellow (`Warning`), blue (`Info`), magenta (`Tip`) and cyan (`Accent`) and their
    /// bright variants, `Muted` as bright black, the `Header` colour as the text colour, and the theme's
    /// background. A colour the theme does not set keeps the xterm value, so `Theme.defaultTheme` (which uses
    /// the terminal's own 16 colours) and `Theme.plain` give the xterm palette.
    let paletteOf (theme: Theme) : AnsiPalette =
        let colourOf (e: ThemeElement) : string option =
            (Theme.styleOf e theme).Fg |> Option.map (fun c -> hexOf (Color.toRgb c))

        let overrides =
            [ 1, ThemeElement.Failure
              2, ThemeElement.Success
              3, ThemeElement.Warning
              4, ThemeElement.Info
              5, ThemeElement.Tip
              6, ThemeElement.Accent
              9, ThemeElement.Failure
              10, ThemeElement.Success
              11, ThemeElement.Warning
              12, ThemeElement.Info
              13, ThemeElement.Tip
              14, ThemeElement.Accent
              8, ThemeElement.Muted ]

        let colours =
            xtermPalette.Colours
            |> List.mapi (fun i c ->
                match overrides |> List.tryFind (fun (n, _) -> n = i) with
                | Some(_, e) -> defaultArg (colourOf e) c
                | None -> c)

        let light = theme.Background = Background.Light

        // a theme that uses the terminal's own 16 colours follows the user's palette: there is nothing of its
        // own to draw with, so the export uses xterm's
        if theme.Background = Background.Adaptive then xtermPalette else

        { Foreground = defaultArg (colourOf ThemeElement.Header) (if light then "#1a1a1a" else xtermPalette.Foreground)
          Background = defaultArg (backgroundOf theme) (if light then "#ffffff" else xtermPalette.Background)
          Colours = colours }

    /// Options with the xterm palette, inline styles and the title `Terminal output`.
    let defaultOptions : AnsiHtmlOptions =
        { Palette = xtermPalette
          Classes = false
          Title = "Terminal output" }

    /// Draw with a theme's palette (see `paletteOf`).
    let withTheme (theme: Theme) (o: AnsiHtmlOptions) : AnsiHtmlOptions = { o with Palette = paletteOf theme }

    /// Draw with this palette.
    let withPalette (palette: AnsiPalette) (o: AnsiHtmlOptions) : AnsiHtmlOptions = { o with Palette = palette }

    /// Write classes instead of inline styles (see `AnsiHtmlOptions.Classes`).
    let withClasses (o: AnsiHtmlOptions) : AnsiHtmlOptions = { o with Classes = true }

    /// Set the `<title>` of a full page.
    let withTitle (title: string) (o: AnsiHtmlOptions) : AnsiHtmlOptions = { o with Title = title }

    // ---- scanning ----

    type private Piece =
        | Text of string
        | Sgr of string
        | Link of string // the target; "" closes
        | Other

    // Splits text into text, SGR sequences, hyperlink sequences and other escapes (dropped).
    let private pieces (s: string) : Piece list =
        let n = s.Length
        let acc = ResizeArray<Piece>()
        let text = System.Text.StringBuilder()

        let flush () =
            if text.Length > 0 then
                acc.Add(Text(text.ToString()))
                text.Clear() |> ignore

        let mutable i = 0

        while i < n do
            let c = s.[i]

            if c = '\u001b' && i + 1 < n && s.[i + 1] = '[' then
                flush ()
                let mutable j = i + 2

                while j < n && not (s.[j] >= '@' && s.[j] <= '~') do
                    j <- j + 1

                if j < n then
                    acc.Add(if s.[j] = 'm' then Sgr(s.Substring(i + 2, j - i - 2)) else Other)
                    i <- j + 1
                else
                    i <- n
            elif c = '\u001b' && i + 1 < n && s.[i + 1] = ']' then
                flush ()
                let mutable j = i + 2
                let mutable stop = -1
                let mutable bodyEnd = -1

                while stop < 0 && j < n do
                    if s.[j] = '\u0007' then
                        bodyEnd <- j
                        stop <- j + 1
                    elif s.[j] = '\u001b' && j + 1 < n && s.[j + 1] = '\\' then
                        bodyEnd <- j
                        stop <- j + 2
                    else
                        j <- j + 1

                if stop < 0 then
                    i <- n
                else
                    let body = s.Substring(i + 2, bodyEnd - i - 2)

                    if body.StartsWith("8;", System.StringComparison.Ordinal) then
                        let semi = body.IndexOf(';', 2)
                        acc.Add(if semi < 0 then Other else Link(body.Substring(semi + 1)))
                    else
                        acc.Add Other

                    i <- stop
            elif c = '\u001b' && i + 1 < n && Width.isStringIntroducer s.[i + 1] then
                // a DCS, APC, SOS or PM string (a sixel or kitty image...) is dropped whole, up to `ESC \`
                flush ()
                acc.Add Other
                i <- Width.stringEnd false s (i + 2)
            elif c = '\u001b' then
                flush ()
                // a two-character escape (ESC c, ESC 7...) is dropped whole; a lone ESC on its own
                i <- if i + 1 < n && s.[i + 1] >= '0' && s.[i + 1] <= '~' then i + 2 else i + 1
            elif c = '\n' || c = '\t' || (c >= ' ' && c <> '\u007f') then
                text.Append c |> ignore
                i <- i + 1
            else
                // other control characters (BEL, BS, CR...) have no place in a page
                i <- i + 1

        flush ()
        List.ofSeq acc

    /// Remove every escape sequence (colours, links, cursor movement) and control character except newline and
    /// tab, leaving the visible text. See also `settle`, which applies carriage returns first.
    let toPlain (s: string) : string =
        pieces s
        |> List.choose (fun p ->
            match p with
            | Text t -> Some t
            | _ -> None)
        |> String.concat ""

    /// Apply carriage returns the way a terminal does: in each line, only what follows the last `\r` is left
    /// (`\r\n` is a line break). So the frames of a spinner or progress bar redrawn in place with `\r` settle to
    /// the last frame. Cursor movement (moving up to redraw several lines) is not emulated.
    let settle (s: string) : string =
        s.Replace("\r\n", "\n").Split('\n')
        |> Array.map (fun line ->
            match line.LastIndexOf '\r' with
            | -1 -> line
            | i -> line.Substring(i + 1))
        |> String.concat "\n"

    // ---- SGR state ----

    // A colour as `Default`, a palette index, or RGB.
    type private Col =
        | Def
        | Idx of int
        | Rgb of int * int * int

    type private State =
        { Bold: bool
          Dim: bool
          Italic: bool
          Underline: bool
          Strike: bool
          Reverse: bool
          Hidden: bool
          Fg: Col
          Bg: Col }

    let private plainState =
        { Bold = false
          Dim = false
          Italic = false
          Underline = false
          Strike = false
          Reverse = false
          Hidden = false
          Fg = Def
          Bg = Def }

    let private toInt (s: string) : int =
        if s = "" then 0
        else
            match System.Int32.TryParse s with
            | true, v -> v
            | _ -> -1

    let private clampByte (v: int) = max 0 (min 255 v)

    // Applies one SGR sequence (the text between `ESC [` and `m`) to the state.
    let private applySgr (body: string) (st: State) : State =
        let segments = body.Split(';') |> List.ofArray
        let mutable st = st

        let rec go (segs: string list) =
            match segs with
            | [] -> ()
            | seg :: rest when seg.Contains ":" ->
                // colon form: `38:5:n`, `38:2:r:g:b` or `38:2::r:g:b` is one segment
                let subs = seg.Split(':') |> Array.map toInt |> List.ofArray

                match subs with
                | [ (38 | 48) as which; 5; n ] ->
                    st <- (if which = 38 then { st with Fg = Idx(clampByte n) } else { st with Bg = Idx(clampByte n) })
                | (38 | 48) as which :: 2 :: tail when tail.Length >= 3 ->
                    let rgb = tail |> List.skip (tail.Length - 3)
                    let c = Rgb(clampByte rgb.[0], clampByte rgb.[1], clampByte rgb.[2])
                    st <- (if which = 38 then { st with Fg = c } else { st with Bg = c })
                | _ -> ()

                go rest
            | seg :: rest ->
                let code = toInt seg

                match code with
                | 0 -> st <- plainState
                | 1 -> st <- { st with Bold = true }
                | 2 -> st <- { st with Dim = true }
                | 3 -> st <- { st with Italic = true }
                | 4
                | 21 -> st <- { st with Underline = true }
                | 7 -> st <- { st with Reverse = true }
                | 8 -> st <- { st with Hidden = true }
                | 9 -> st <- { st with Strike = true }
                | 22 -> st <- { st with Bold = false; Dim = false }
                | 23 -> st <- { st with Italic = false }
                | 24 -> st <- { st with Underline = false }
                | 27 -> st <- { st with Reverse = false }
                | 28 -> st <- { st with Hidden = false }
                | 29 -> st <- { st with Strike = false }
                | 39 -> st <- { st with Fg = Def }
                | 49 -> st <- { st with Bg = Def }
                | c when c >= 30 && c <= 37 -> st <- { st with Fg = Idx(c - 30) }
                | c when c >= 90 && c <= 97 -> st <- { st with Fg = Idx(c - 90 + 8) }
                | c when c >= 40 && c <= 47 -> st <- { st with Bg = Idx(c - 40) }
                | c when c >= 100 && c <= 107 -> st <- { st with Bg = Idx(c - 100 + 8) }
                | 38
                | 48 ->
                    let setCol (c: Col) =
                        st <- (if code = 38 then { st with Fg = c } else { st with Bg = c })

                    match rest with
                    | five :: n :: more when five = "5" ->
                        setCol (Idx(clampByte (toInt n)))
                        go more
                    | two :: r :: g :: b :: more when two = "2" ->
                        setCol (Rgb(clampByte (toInt r), clampByte (toInt g), clampByte (toInt b)))
                        go more
                    | _ -> ()
                | _ -> ()

                if code <> 38 && code <> 48 then go rest

        go segments
        st

    // ---- HTML ----

    let private escapeHtml (s: string) : string =
        if s.IndexOfAny [| '&'; '<'; '>'; '"'; '\'' |] < 0 then
            s
        else
            s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;")

    // The target of a link when it is safe to write into an `href`.
    let private safeHref (target: string) : string option =
        match Link.tryUrl target with
        | None -> None
        | Some url ->
            let lower = url.ToLowerInvariant()

            if lower.StartsWith("http://", System.StringComparison.Ordinal)
               || lower.StartsWith("https://", System.StringComparison.Ordinal)
               || lower.StartsWith("mailto:", System.StringComparison.Ordinal)
               || lower.StartsWith("file://", System.StringComparison.Ordinal) then
                Some url
            else
                None

    // An xterm 256-colour index as `#rrggbb`, with 0-15 taken from the palette.
    let private indexHex (palette: AnsiPalette) (n: int) : string =
        if n < 16 then List.item n palette.Colours
        else hexOf (Color.toRgb (Ansi256(byte n)))

    let private colHex (palette: AnsiPalette) (c: Col) : string option =
        match c with
        | Def -> None
        | Idx n -> Some(indexHex palette n)
        | Rgb(r, g, b) -> Some(hexOf (byte r, byte g, byte b))

    // The classes and the inline declarations for a state. `None` when it draws like plain text.
    let private presentation (o: AnsiHtmlOptions) (st: State) : (string list * string list) option =
        let fg, bg =
            if st.Reverse then
                // reverse swaps the colours; a default colour becomes the palette's foreground or background
                (match st.Bg with
                 | Def -> Idx -1
                 | c -> c),
                (match st.Fg with
                 | Def -> Idx -2
                 | c -> c)
            else
                st.Fg, st.Bg

        let classes = ResizeArray<string>()
        let styles = ResizeArray<string>()

        let put (cls: string) (decl: string) =
            if o.Classes then classes.Add cls else styles.Add decl

        if st.Bold then put "b" "font-weight:bold"
        if st.Dim then put "d" "opacity:.6"
        if st.Italic then put "i" "font-style:italic"

        if st.Underline && st.Strike then put "us" "text-decoration:underline line-through"
        elif st.Underline then put "u" "text-decoration:underline"
        elif st.Strike then put "s" "text-decoration:line-through"

        if st.Hidden then put "h" "visibility:hidden"

        let colour (prefix: string) (prop: string) (c: Col) =
            match c with
            | Def -> ()
            | Idx -1 -> styles.Add(prop + ":" + o.Palette.Background) // reversed default background
            | Idx -2 -> styles.Add(prop + ":" + o.Palette.Foreground) // reversed default foreground
            | Idx n when n < 16 -> if o.Classes then classes.Add(prefix + string n) else styles.Add(prop + ":" + indexHex o.Palette n)
            | other ->
                match colHex o.Palette other with
                | Some h -> styles.Add(prop + ":" + h)
                | None -> ()

        colour "fg" "color" fg
        colour "bg" "background" bg

        if classes.Count = 0 && styles.Count = 0 then None else Some(List.ofSeq classes, List.ofSeq styles)

    /// The `<style>` rules for the classes `toHtml` writes when `Classes` is set: the palette's colours as
    /// `.fg0`...`.fg15` and `.bg0`...`.bg15`, and the attributes. A full page (`toHtmlPage`) includes it.
    let stylesheet (o: AnsiHtmlOptions) : string =
        let sb = System.Text.StringBuilder()

        sb.Append("pre.flap-ansi{background:").Append(o.Palette.Background).Append(";color:").Append(o.Palette.Foreground)
          .Append(";font-family:ui-monospace,SFMono-Regular,Menlo,Consolas,monospace;padding:1em;overflow:auto;line-height:1.35}\n")
        |> ignore

        sb.Append(".b{font-weight:bold}.d{opacity:.6}.i{font-style:italic}.u{text-decoration:underline}")
          .Append(".s{text-decoration:line-through}.us{text-decoration:underline line-through}.h{visibility:hidden}\n")
        |> ignore

        o.Palette.Colours
        |> List.iteri (fun i c ->
            sb.Append(".fg").Append(i).Append("{color:").Append(c).Append("}.bg").Append(i).Append("{background:").Append(c).Append("}\n")
            |> ignore)

        sb.ToString()

    /// The text as an HTML snippet: a `<pre class="flap-ansi">` (with the palette's colours inline unless
    /// `Classes` is set) holding `<span>`s for styled runs and `<a>` for hyperlinks. Text is HTML-escaped. A
    /// run of text is one `<span>` with all its attributes (bold, colours...), so styles never nest; a link
    /// wraps the spans inside it. Pure, on any string with escape sequences.
    let toHtml (o: AnsiHtmlOptions) (text: string) : string =
        let sb = System.Text.StringBuilder()

        if o.Classes then
            sb.Append "<pre class=\"flap-ansi\">" |> ignore
        else
            sb.Append("<pre class=\"flap-ansi\" style=\"background:").Append(o.Palette.Background).Append(";color:")
              .Append(o.Palette.Foreground)
              .Append(";font-family:ui-monospace,SFMono-Regular,Menlo,Consolas,monospace;padding:1em;overflow:auto;line-height:1.35\">")
            |> ignore

        let mutable st = plainState
        let mutable link: string option = None // the safe href in effect
        let mutable openLink: string option = None
        let mutable openSpan: string option = None // the key of the span that is open

        let closeSpan () =
            if openSpan.IsSome then sb.Append "</span>" |> ignore
            openSpan <- None

        let closeLink () =
            closeSpan ()
            if openLink.IsSome then sb.Append "</a>" |> ignore
            openLink <- None

        for p in pieces text do
            match p with
            | Sgr body -> st <- applySgr body st
            | Link target -> link <- (if target = "" then None else safeHref target)
            | Other -> ()
            | Text t ->
                if openLink <> link then
                    closeLink ()

                    match link with
                    | Some href -> sb.Append("<a href=\"").Append(escapeHtml href).Append("\">") |> ignore
                    | None -> ()

                    openLink <- link

                let key, tag =
                    match presentation o st with
                    | None -> "", ""
                    | Some(classes, styles) ->
                        let cls = if classes.IsEmpty then "" else " class=\"" + String.concat " " classes + "\""
                        let sty = if styles.IsEmpty then "" else " style=\"" + String.concat ";" styles + "\""
                        cls + sty, "<span" + cls + sty + ">"

                if openSpan <> (if key = "" then None else Some key) then
                    closeSpan ()

                    if key <> "" then
                        sb.Append tag |> ignore
                        openSpan <- Some key

                sb.Append(escapeHtml t) |> ignore

        closeLink ()
        sb.Append "</pre>" |> ignore
        sb.ToString()

    /// The text as a standalone HTML page: `<!doctype html>`, UTF-8, a `<title>` and the page background, with
    /// `toHtml`'s `<pre>` as the body (and the class rules in a `<style>` when `Classes` is set).
    let toHtmlPage (o: AnsiHtmlOptions) (text: string) : string =
        "<!doctype html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n"
        + "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n"
        + "<title>" + escapeHtml o.Title + "</title>\n"
        + "<style>\nbody{margin:0;background:" + o.Palette.Background + "}\n"
        + (if o.Classes then stylesheet o else "pre.flap-ansi{margin:0}\n")
        + "</style>\n</head>\n<body>\n"
        + toHtml o text
        + "\n</body>\n</html>\n"
