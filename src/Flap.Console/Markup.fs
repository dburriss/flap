namespace Flap.Console

open System.Text

/// A run of text with one resolved `Style` (nesting is already flattened). A link's `Style` has its `Link`
/// set. An `[icon=name]` is a span whose `Icon` is the symbol and whose `Text` is its Unicode glyph; rendering
/// replaces it with the glyph of the terminal's `GlyphSet`.
type MarkupSpan =
    { Text: string
      Style: Style
      Icon: Symbol option }

/// Why a markup string is invalid. Each case carries the 0-based character index in the input.
type MarkupError =
    /// A word in a tag that is not an attribute or a colour name, e.g. `[foo]`.
    | UnknownTag of tag: string * position: int
    /// A colour that does not parse: `[#12345]`, `[on reed]`, or `[on]` with no colour.
    | BadColour of text: string * position: int
    /// `[]`.
    | EmptyTag of position: int
    /// A `[` with no closing `]` (or another `[` before it).
    | UnterminatedTag of position: int
    /// A tag that is never closed with `[/]`.
    | UnclosedTag of tag: string * position: int
    /// A `[/]` or `[/words]` with nothing open.
    | StrayClose of position: int
    /// A named close such as `[/bold]` whose words differ from the innermost open tag (`expected`).
    | MismatchedClose of expected: string * found: string * position: int
    /// A lone `]` (a literal one is written `]]`).
    | StrayBracket of position: int
    /// A link whose URL is empty, too long or has a control character (see `Link.tryUrl`): `[link=]`, or the text
    /// of a `[link]...[/]` that is not a safe URL. `text` is that URL.
    | BadLink of text: string * position: int
    /// `[icon=name]` with a name that is not a symbol (see `Symbols.tryName`).
    | UnknownIcon of name: string * position: int

/// How to render markup for a terminal: the colour level, whether it supports hyperlinks, the glyphs for
/// `[icon=...]` and, optionally, a theme that styles links and icons. `MarkupOptions.create level` is the
/// plain case; `Terminal.markupOptions` builds them from a terminal.
type MarkupOptions =
    { MarkupLevel: ColourLevel
      MarkupLinks: bool
      MarkupGlyphs: GlyphSet
      MarkupTheme: Theme option }

/// Building `MarkupOptions`.
module MarkupOptions =

    /// Colours for `level`, no hyperlinks, Unicode glyphs and no theme: what `Markup.render level` does.
    let create (level: ColourLevel) : MarkupOptions =
        { MarkupLevel = level
          MarkupLinks = false
          MarkupGlyphs = GlyphSet.Unicode
          MarkupTheme = None }

    /// Write links as OSC 8 (true) or as `text (url)` (false).
    let withLinks (links: bool) (o: MarkupOptions) : MarkupOptions = { o with MarkupLinks = links }

    /// Draw icons in this glyph set.
    let withGlyphs (glyphs: GlyphSet) (o: MarkupOptions) : MarkupOptions = { o with MarkupGlyphs = glyphs }

    /// Style links and icons with this theme.
    let withTheme (theme: Theme) (o: MarkupOptions) : MarkupOptions = { o with MarkupTheme = Some theme }

/// A small markup language for styled text, mapped onto `Style`: `"[bold red]Error:[/] file [underline]x[/]"`.
/// Pure: string in, string or `Result` out. Tags combine attributes (`bold`, `dim`, `italic`, `underline`,
/// `blink`, `inverse`, `strikethrough`, `hidden`, `overline`), a foreground colour (a name such as `red` or
/// `bright-red`, `#rgb`, `#rrggbb` or `ansi256:N`) and a background (`on` followed by a colour). `[/]` closes
/// the most recent tag and restores the style outside it; `[/bold red]` closes it too, but only when the
/// words match the innermost open tag (in any order and case). `[[` and `]]` are literal brackets.
///
/// `[link=https://example.com]docs[/]` makes a hyperlink (OSC 8 where the terminal supports it, otherwise
/// `docs (https://example.com)`); `[link]https://example.com[/]` uses its own text as the URL, and a link can
/// be combined with styles (`[bold link=...]`). An unsafe URL is an error in `tryParse` and stays literal
/// text in `parse`, without its control characters. `[icon=success]` draws a symbol (see `Symbols`) in the
/// glyphs of the terminal, styled by the theme when `renderWith` is given one.
module Markup =

    // Stands in for the URL of an open `[link]` until its text is known.
    let private pendingLink = "\u0000"


    let private isSpace (c: char) = c = ' ' || c = '\t'

    let private words (s: string) : string list =
        let out = ResizeArray<string>()
        let cur = StringBuilder()

        for c in s do
            if isSpace c then
                if cur.Length > 0 then
                    out.Add(cur.ToString())
                    cur.Clear() |> ignore
            else
                cur.Append c |> ignore

        if cur.Length > 0 then
            out.Add(cur.ToString())

        List.ofSeq out

    let private startsWith (prefix: string) (s: string) =
        s.StartsWith(prefix, System.StringComparison.Ordinal)

    // A colour word in markup: `#hex`, `ansi256:N` or a name. Bare hex is not accepted.
    let private colourOf (word: string) : Color option =
        if startsWith "#" word then Color.tryHex word
        elif startsWith "ansi256:" word then Color.tryParse word
        else Color.tryName word

    let private attribute (word: string) : (Style -> Style) option =
        match word with
        | "bold" -> Some Style.bold
        | "dim" -> Some Style.dim
        | "italic" -> Some Style.italic
        | "underline" -> Some Style.underline
        | "blink" -> Some Style.blink
        | "inverse" -> Some Style.inverse
        | "strikethrough" -> Some Style.strikethrough
        | "hidden" -> Some Style.hidden
        | "overline" -> Some Style.overline
        | _ -> None

    // Apply the words of one tag to the current style. Errors have no position yet.
    let rec private applyWords (ws: string list) (style: Style) : Result<Style, string -> int -> MarkupError> =
        match ws with
        | [] -> Ok style
        | w :: rest ->
            let lw = w.ToLowerInvariant()

            if startsWith "link=" lw then
                let url = w.Substring 5

                match Link.tryUrl url with
                | Some u -> applyWords rest (Style.link u style)
                | None -> Error(fun _ pos -> BadLink(url, pos))
            elif lw = "on" then
                match rest with
                | c :: rest2 ->
                    match colourOf (c.ToLowerInvariant()) with
                    | Some col -> applyWords rest2 (Style.bg col style)
                    | None -> Error(fun _ pos -> BadColour("on " + c, pos))
                | [] -> Error(fun _ pos -> BadColour("on", pos))
            else
                match attribute lw with
                | Some f -> applyWords rest (f style)
                | None ->
                    if startsWith "#" lw || startsWith "ansi256:" lw then
                        match colourOf lw with
                        | Some col -> applyWords rest (Style.fg col style)
                        | None -> Error(fun _ pos -> BadColour(w, pos))
                    else
                        match Color.tryName lw with
                        | Some col -> applyWords rest (Style.fg col style)
                        | None -> Error(fun _ pos -> UnknownTag(w, pos))

    // Whether two tags have the same words, ignoring order, case and spacing.
    let private sameWords (a: string) (b: string) : bool =
        let norm (s: string) = words s |> List.map (fun w -> w.ToLowerInvariant()) |> List.sort
        norm a = norm b

    let private run (lenient: bool) (input: string) : Result<MarkupSpan list, MarkupError> =
        let spans = ResizeArray<MarkupSpan>()
        let buf = StringBuilder()
        let cur = ref Style.empty
        // Open tags, innermost first: the style outside the tag, its text, where it started and, for a `[link]`,
        // the index of its first span (otherwise -1).
        let stack: (Style * string * int * int) list ref = ref []
        let error: MarkupError option ref = ref None
        let i = ref 0
        let n = input.Length

        let flush () =
            if buf.Length > 0 then
                let text = buf.ToString()
                buf.Clear() |> ignore
                let last = spans.Count - 1

                if last >= 0 && spans.[last].Style = cur.Value && spans.[last].Icon.IsNone then
                    spans.[last] <- { spans.[last] with Text = spans.[last].Text + text }
                else
                    spans.Add { Text = text; Style = cur.Value; Icon = None }

        // Report an error: strict mode stops, lenient mode keeps `literal` as text and goes on.
        let fail (err: MarkupError) (literal: string) (next: int) =
            if lenient then
                buf.Append literal |> ignore
                i.Value <- next
            else
                error.Value <- Some err

        // A `[link]` has been closed: its text is its URL. Strict mode reports an unsafe one, lenient mode
        // leaves the text unlinked.
        let resolveLink (start: int) (pos: int) =
            let text = String.concat "" [ for k in start .. spans.Count - 1 -> spans.[k].Text ]

            match Link.tryUrl text with
            | Some url ->
                for k in start .. spans.Count - 1 do
                    if spans.[k].Style.Link = Some pendingLink then
                        spans.[k] <- { spans.[k] with Style = { spans.[k].Style with Link = Some url } }
            | None ->
                for k in start .. spans.Count - 1 do
                    if spans.[k].Style.Link = Some pendingLink then
                        spans.[k] <- { spans.[k] with Style = { spans.[k].Style with Link = None } }

                if not lenient then
                    error.Value <- Some(BadLink(text, pos))

        while i.Value < n && error.Value.IsNone do
            let i0 = i.Value
            let c = input.[i0]

            if c = '[' then
                if i0 + 1 < n && input.[i0 + 1] = '[' then
                    buf.Append '[' |> ignore
                    i.Value <- i0 + 2
                else
                    let mutable j = i0 + 1

                    while j < n && input.[j] <> ']' && input.[j] <> '[' do
                        j <- j + 1

                    if j >= n || input.[j] = '[' then
                        fail (UnterminatedTag i0) "[" (i0 + 1)
                    else
                        let content = input.Substring(i0 + 1, j - i0 - 1)
                        let literal = input.Substring(i0, j - i0 + 1)

                        if content.Length > 0 && content.[0] = '/' then
                            let closer = content.Substring(1).Trim()

                            match stack.Value with
                            | (outer, tag, tagPos, linkStart) :: rest ->
                                if closer = "" || sameWords closer tag then
                                    flush ()
                                    cur.Value <- outer
                                    stack.Value <- rest
                                    i.Value <- j + 1

                                    if linkStart >= 0 then
                                        resolveLink linkStart tagPos
                                else
                                    fail (MismatchedClose(tag, closer, i0)) literal (j + 1)
                            | [] -> fail (StrayClose i0) literal (j + 1)
                        elif content.Trim() = "" then
                            fail (EmptyTag i0) literal (j + 1)
                        elif startsWith "icon=" (content.Trim().ToLowerInvariant()) then
                            let name = content.Trim().Substring 5

                            match Symbols.tryName name with
                            | Some sym ->
                                flush ()
                                spans.Add { Text = Symbols.glyph GlyphSet.Unicode sym; Style = cur.Value; Icon = Some sym }
                                i.Value <- j + 1
                            | None -> fail (UnknownIcon(name, i0)) literal (j + 1)
                        else
                            // a bare `link` word: the tag's text is the URL (known at the close)
                            let ws = words content
                            let bare = ws |> List.exists (fun w -> w.ToLowerInvariant() = "link")
                            let ws = if bare then ws |> List.filter (fun w -> w.ToLowerInvariant() <> "link") else ws

                            match applyWords ws cur.Value with
                            | Ok styled ->
                                flush ()
                                let linkStart = if bare then spans.Count else -1
                                stack.Value <- (cur.Value, content.Trim(), i0, linkStart) :: stack.Value
                                cur.Value <- (if bare then { styled with Link = Some pendingLink } else styled)
                                i.Value <- j + 1
                            | Error mk ->
                                let err = mk content i0

                                match err with
                                | BadLink _ -> fail err (Link.sanitiseText literal) (j + 1)
                                | _ -> fail err literal (j + 1)
            elif c = ']' then
                if i0 + 1 < n && input.[i0 + 1] = ']' then
                    buf.Append ']' |> ignore
                    i.Value <- i0 + 2
                else
                    fail (StrayBracket i0) "]" (i0 + 1)
            else
                buf.Append c |> ignore
                i.Value <- i0 + 1

        match error.Value with
        | Some e -> Error e
        | None ->
            flush ()

            match stack.Value with
            | (_, tag, pos, _) :: _ when not lenient -> Error(UnclosedTag(tag, pos))
            | open' ->
                // lenient: a `[link]` left open runs to the end of the text
                for (_, _, pos, linkStart) in open' do
                    if linkStart >= 0 then
                        resolveLink linkStart pos

                Ok(List.ofSeq spans)

    /// Parse markup strictly: the first problem is returned as an error. Use it for fixed strings, to catch
    /// typos in a test. See `parse` for text that must always render.
    let tryParse (input: string) : Result<MarkupSpan list, MarkupError> = run false input

    /// Parse markup leniently; this never fails. Anything invalid (an unknown tag, a bad colour, a stray `[/]`
    /// or bracket) stays in the text exactly as written, and tags left open apply to the end of the text.
    let parse (input: string) : MarkupSpan list =
        match run true input with
        | Ok spans -> spans
        | Error _ -> [ { Text = input; Style = Style.empty; Icon = None } ]

    /// A short description of an error, with its position, e.g. `unknown tag 'foo' at 5`.
    let describe (e: MarkupError) : string =
        match e with
        | UnknownTag(t, p) -> "unknown tag '" + t + "' at " + string p
        | BadColour(t, p) -> "bad colour '" + t + "' at " + string p
        | EmptyTag p -> "empty tag at " + string p
        | UnterminatedTag p -> "unterminated tag at " + string p
        | UnclosedTag(t, p) -> "tag '" + t + "' at " + string p + " is never closed"
        | StrayClose p -> "[/] at " + string p + " closes nothing"
        | MismatchedClose(expected, found, p) ->
            "[/" + found + "] at " + string p + " does not match the open tag '" + expected + "'"
        | StrayBracket p -> "stray ']' at " + string p + " (write ']]' for a literal bracket)"
        | BadLink(t, p) -> "bad link '" + Link.sanitiseText t + "' at " + string p + " (a URL needs text and no control characters)"
        | UnknownIcon(n, p) -> "unknown icon '" + Link.sanitiseText n + "' at " + string p

    /// Escape text so it is shown literally: `[` becomes `[[` and `]` becomes `]]`. Use it on untrusted text
    /// (file names, user input) before putting it in markup. `strip (escape s) = s` for any `s`.
    let escape (text: string) : string =
        let sb = StringBuilder()

        for c in text do
            if c = '[' then sb.Append "[[" |> ignore
            elif c = ']' then sb.Append "]]" |> ignore
            else sb.Append c |> ignore

        sb.ToString()

    /// Escape a link target and text for markup: `link "https://x/?a[0]" "docs"` is `[link=https://x/?a%5B0%5D]docs[/]`.
    /// A URL that is not safe (see `Link.tryUrl`) gives just the escaped text, and control characters in the
    /// text are removed, so untrusted input cannot add tags or escape sequences.
    let link (url: string) (text: string) : string =
        let shown = escape (Link.sanitiseText text)

        match Link.tryUrl url with
        | Some u -> "[link=" + u.Replace("[", "%5B").Replace("]", "%5D") + "]" + shown + "[/]"
        | None -> shown

    // `over` on top of `under`: a colour of `over` wins, attributes add up, and the link is `over`'s.
    let private overlay (under: Style) (over: Style) : Style =
        { Fg = (match over.Fg with | Some _ -> over.Fg | None -> under.Fg)
          Bg = (match over.Bg with | Some _ -> over.Bg | None -> under.Bg)
          Bold = under.Bold || over.Bold
          Underline = under.Underline || over.Underline
          Dim = under.Dim || over.Dim
          Italic = under.Italic || over.Italic
          Inverse = under.Inverse || over.Inverse
          Strikethrough = under.Strikethrough || over.Strikethrough
          Hidden = under.Hidden || over.Hidden
          Blink = under.Blink || over.Blink
          Overline = under.Overline || over.Overline
          Link = over.Link }

    /// Render spans as ANSI text with the options: colours downgraded to the level; a link as OSC 8 when
    /// `MarkupLinks` is true, otherwise as its text followed by ` (url)` once (not repeated when the text is the
    /// URL); an icon in the glyph set. With a theme, a link starts from the theme's `Link` style and an icon
    /// from its symbol's role, and the tags around them are applied on top.
    let renderSpansWith (options: MarkupOptions) (spans: MarkupSpan list) : string =
        let level = options.MarkupLevel
        let theme = options.MarkupTheme |> Option.map (Theme.downgrade level)

        let prepared =
            spans
            |> List.map (fun sp ->
                let linked = sp.Style.Link |> Option.bind Link.tryUrl

                // the text of a link never carries control characters, so it cannot end the link early
                let text =
                    match sp.Icon with
                    | Some sym -> Symbols.glyph options.MarkupGlyphs sym
                    | None -> if linked.IsSome then Link.sanitiseText sp.Text else sp.Text

                let style =
                    match theme with
                    | None -> sp.Style
                    | Some t ->
                        let withRole =
                            match sp.Icon |> Option.bind Symbols.role with
                            | Some element -> overlay (Theme.styleOf element t) sp.Style
                            | None -> sp.Style

                        if linked.IsSome then overlay (Theme.styleOf ThemeElement.Link t) withRole else withRole

                linked, { style with Link = None }, text)

        // consecutive spans of one link are written as one link
        let out = System.Text.StringBuilder()
        let mutable i = 0
        let arr = List.toArray prepared

        while i < arr.Length do
            let (url, style, text) = arr.[i]

            match url with
            | None ->
                out.Append(Style.renderAt level style text) |> ignore
                i <- i + 1
            | Some u ->
                let mutable j = i
                let plain = System.Text.StringBuilder()
                let body = System.Text.StringBuilder()

                let sameLink (k: int) =
                    let (u2, _, _) = arr.[k]
                    u2 = Some u

                while j < arr.Length && sameLink j do
                    let (_, st, tx) = arr.[j]
                    body.Append(Style.renderAt level st tx) |> ignore
                    plain.Append tx |> ignore
                    j <- j + 1

                if options.MarkupLinks then
                    out.Append(Link.openSeq u).Append(body.ToString()).Append(Link.closeSeq) |> ignore
                else
                    out.Append(body.ToString()) |> ignore

                    if plain.ToString() <> u then
                        out.Append(" (").Append(u).Append(")") |> ignore

                i <- j

        out.ToString()

    /// Render spans as ANSI text for a terminal at `level`, downgrading colours (see `Style.renderAt`). Plain
    /// text at `NoColour`. A link is written as `text (url)` and an icon as its Unicode glyph, with no theme;
    /// see `renderSpansWith`.
    let renderSpans (level: ColourLevel) (spans: MarkupSpan list) : string =
        renderSpansWith (MarkupOptions.create level) spans

    /// Render markup (leniently) as ANSI text for a terminal at `level`. Plain text at `NoColour`.
    let render (level: ColourLevel) (input: string) : string = renderSpans level (parse input)

    /// Like `render`, but an invalid markup string is an error.
    let tryRender (level: ColourLevel) (input: string) : Result<string, MarkupError> =
        tryParse input |> Result.map (renderSpans level)

    /// Render markup (leniently) with `options` (see `renderSpansWith`).
    let renderWith (options: MarkupOptions) (input: string) : string = renderSpansWith options (parse input)

    /// Like `renderWith`, but an invalid markup string is an error.
    let tryRenderWith (options: MarkupOptions) (input: string) : Result<string, MarkupError> =
        tryParse input |> Result.map (renderSpansWith options)

    /// Word-wrap markup to `width` columns, returning the lines. Renders for `level` first; a style open at a
    /// line break is reset at the end of the line and re-applied on the next one (see `Width.wrap`).
    let wrap (level: ColourLevel) (width: int) (input: string) : string list = Width.wrap width (render level input)

    /// Like `wrap`, with a hanging indent: the first line starts with `initial` and later lines with
    /// `subsequent` (plain text, not markup; see `Width.wrapIndented`).
    let wrapIndented (level: ColourLevel) (initial: string) (subsequent: string) (width: int) (input: string) : string list =
        Width.wrapIndented initial subsequent width (render level input)

    /// Like `wrap`, rendered with `options`: a link that wraps stays linked on every line.
    let wrapWith (options: MarkupOptions) (width: int) (input: string) : string list =
        Width.wrap width (renderWith options input)

    /// Like `wrapIndented`, rendered with `options`.
    let wrapIndentedWith (options: MarkupOptions) (initial: string) (subsequent: string) (width: int) (input: string) : string list =
        Width.wrapIndented initial subsequent width (renderWith options input)

    /// The text without tags (leniently parsed; escapes resolved).
    let strip (input: string) : string =
        parse input |> List.map (fun s -> s.Text) |> String.concat ""

    /// The display width of the text, ignoring tags (see `Width.display`).
    let width (input: string) : int = Width.display (strip input)
