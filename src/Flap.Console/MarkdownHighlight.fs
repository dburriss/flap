namespace Flap.Console

/// The kinds of piece a Markdown text is split into by `MarkdownHighlight.tokens`. Used qualified:
/// `MarkdownTokenKind.Strong`.
[<RequireQualifiedAccess>]
type MarkdownTokenKind =
    /// The `#`s that open a heading.
    | HeadingMarker
    /// The text of a heading, with its level (1 to 6).
    | Heading of level: int
    /// `*text*` or `_text_`, delimiters included.
    | Emphasis
    /// `**text**` or `__text__` (also `***text***`), delimiters included.
    | Strong
    /// An inline code span, backticks included.
    | Code
    /// A fence line, ```` ``` ```` or `~~~`, with its info string, such as ```` ```json ````.
    | CodeFence
    /// One line of a fenced code block (indentation included).
    | CodeBlock
    /// A `>` that opens a block quote line.
    | QuoteMarker
    /// A bullet (`-`, `*`, `+`) or a number with its `.` or `)`.
    | ListMarker
    /// The text of a link, without the brackets.
    | LinkText
    /// The destination of a link or image, without the parentheses (a title stays with it).
    | LinkDestination
    /// The alt text of an image, without the brackets.
    | Image
    /// A thematic break (`---`, `***`, `___`) or the rule row of a table (`|---|:--:|`).
    | Rule
    /// A `|` in a table row.
    | TablePipe
    /// An inline HTML tag or an autolink such as `<b>`, `</b>` or `<https://x.y>`.
    | Html
    /// A line of YAML front matter, delimiters included.
    | FrontMatter
    /// The brackets and parentheses of a link or image: `[`, `](`, `)`, `![`.
    | Punctuation
    /// Any other text.
    | Text
    /// Spaces, tabs and line breaks.
    | Space

/// How the parts of a Markdown text are coloured by `MarkdownHighlight.renderStyled`. `None` leaves a part as it
/// is; spaces and plain text are never styled.
type MarkdownStyle =
    { MdHeadingLook: TableLook option
      MdHeadingMarkerLook: TableLook option
      MdEmphasisLook: TableLook option
      MdStrongLook: TableLook option
      MdCodeLook: TableLook option
      MdFenceLook: TableLook option
      MdCodeBlockLook: TableLook option
      MdQuoteLook: TableLook option
      MdListMarkerLook: TableLook option
      MdLinkTextLook: TableLook option
      MdLinkDestinationLook: TableLook option
      MdImageLook: TableLook option
      MdRuleLook: TableLook option
      MdTablePipeLook: TableLook option
      MdHtmlLook: TableLook option
      MdFrontMatterLook: TableLook option
      MdPunctuationLook: TableLook option }

module MarkdownStyle =

    /// No styling.
    let empty : MarkdownStyle =
        { MdHeadingLook = None
          MdHeadingMarkerLook = None
          MdEmphasisLook = None
          MdStrongLook = None
          MdCodeLook = None
          MdFenceLook = None
          MdCodeBlockLook = None
          MdQuoteLook = None
          MdListMarkerLook = None
          MdLinkTextLook = None
          MdLinkDestinationLook = None
          MdImageLook = None
          MdRuleLook = None
          MdTablePipeLook = None
          MdHtmlLook = None
          MdFrontMatterLook = None
          MdPunctuationLook = None }

    /// Headings in the theme's `Header`, emphasis `Placeholder`, strong `Accent`, code (inline and fenced) `Success`,
    /// link text `Link`, images `Info`, HTML `Tip`, and the markers (heading `#`s, quote, list, fences, rules,
    /// table pipes, link punctuation and destinations, front matter) `Muted`. (The default theme has only a few
    /// hues, so some of these share one; the named themes tell them apart.)
    let themed : MarkdownStyle =
        { MdHeadingLook = Some(TableLook.Themed ThemeElement.Header)
          MdHeadingMarkerLook = Some(TableLook.Themed ThemeElement.Muted)
          MdEmphasisLook = Some(TableLook.Themed ThemeElement.Placeholder)
          MdStrongLook = Some(TableLook.Themed ThemeElement.Accent)
          MdCodeLook = Some(TableLook.Themed ThemeElement.Success)
          MdFenceLook = Some(TableLook.Themed ThemeElement.Muted)
          MdCodeBlockLook = Some(TableLook.Themed ThemeElement.Success)
          MdQuoteLook = Some(TableLook.Themed ThemeElement.Muted)
          MdListMarkerLook = Some(TableLook.Themed ThemeElement.Muted)
          MdLinkTextLook = Some(TableLook.Themed ThemeElement.Link)
          MdLinkDestinationLook = Some(TableLook.Themed ThemeElement.Muted)
          MdImageLook = Some(TableLook.Themed ThemeElement.Info)
          MdRuleLook = Some(TableLook.Themed ThemeElement.Muted)
          MdTablePipeLook = Some(TableLook.Themed ThemeElement.Muted)
          MdHtmlLook = Some(TableLook.Themed ThemeElement.Tip)
          MdFrontMatterLook = Some(TableLook.Themed ThemeElement.Muted)
          MdPunctuationLook = Some(TableLook.Themed ThemeElement.Muted) }

    let headings (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdHeadingLook = Some l }
    let headingMarkers (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdHeadingMarkerLook = Some l }
    let emphasis (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdEmphasisLook = Some l }
    let strong (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdStrongLook = Some l }
    let code (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdCodeLook = Some l }
    let fences (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdFenceLook = Some l }
    let codeBlocks (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdCodeBlockLook = Some l }
    let quotes (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdQuoteLook = Some l }
    let listMarkers (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdListMarkerLook = Some l }
    let linkTexts (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdLinkTextLook = Some l }
    let linkDestinations (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdLinkDestinationLook = Some l }
    let images (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdImageLook = Some l }
    let rules (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdRuleLook = Some l }
    let tablePipes (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdTablePipeLook = Some l }
    let html (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdHtmlLook = Some l }
    let frontMatter (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdFrontMatterLook = Some l }
    let punctuation (l: TableLook) (s: MarkdownStyle) : MarkdownStyle = { s with MdPunctuationLook = Some l }

/// Syntax highlighting for Markdown text. Hand-written: no Markdown library, no reflection and no dependency on
/// `Flap`, so it is Native AOT and Fable friendly. Pure.
///
///     MarkdownHighlight.renderThemed theme level "# Title\n\nSome **bold** text and `code`.\n"
///
/// It is a line scanner, not a parser, and lenient: invalid or half-typed Markdown (an unclosed `**`, a fence
/// that never ends, a link cut short) and empty input never throw, and the text is never changed: the pieces of
/// `tokens` always join back to the input, and stripping the ANSI codes from a rendering gives back the input
/// exactly (unless the input carries ANSI escapes of its own, which `Width.stripAnsi` removes as well).
/// Two bits of state are carried between lines: whether a fenced code block is open, and whether the document
/// started with front matter. Inline markup (emphasis, strong, code spans, links, images, HTML tags) is found
/// within one line only, and one level deep: an emphasis inside a strong span is part of the strong span. Not
/// covered: setext headings (`Title` over `=====`), indented code blocks, reference links and their definitions,
/// strikethrough, and nested block quotes inside lists. Nothing recurses and every search is cached, so nesting
/// depth and line length are no limit.
module MarkdownHighlight =

    let private isBlank (c: char) = c = ' ' || c = '\t'
    let private isDigit (c: char) = c >= '0' && c <= '9'

    // The first index at or after `s` (and before `e`) for which `valid` holds, or -1. The answer is remembered,
    // so a run of searches that all fail, or all end at the same place, scans the line only once.
    let private finder (e: int) (valid: int -> bool) : int -> int =
        let cachedFrom = ref System.Int32.MaxValue
        let cachedResult = ref (-1)

        fun (s: int) ->
            if s >= cachedFrom.Value && (cachedResult.Value < 0 || s <= cachedResult.Value) then
                cachedResult.Value
            else
                let mutable j = s

                while j < e && not (valid j) do
                    j <- j + 1

                cachedFrom.Value <- s
                cachedResult.Value <- (if j < e then j else -1)
                cachedResult.Value

    // The end (exclusive) of the code span whose opening run of `n` backticks ends at `q`, or -1. `fail` remembers
    // the places a search of each length failed from, so unmatched runs do not rescan the line.
    let private codeClose
        (text: string)
        (e: int)
        (q: int)
        (n: int)
        (fail: System.Collections.Generic.Dictionary<int, int>)
        : int =
        let mutable known = 0

        if fail.TryGetValue(n, &known) && known <= q then
            -1
        else
            let mutable k = q
            let mutable found = -1

            while found < 0 && k < e do
                if text.[k] = '`' then
                    let mutable r = k

                    while r < e && text.[r] = '`' do
                        r <- r + 1

                    if r - k = n then found <- r else k <- r
                else
                    k <- k + 1

            if found < 0 then fail.[n] <- q
            found

    // Inline markup in [lo, e) of one line, added through `add kind start stop`. Covers every character.
    let private inlineScan
        (text: string)
        (add: MarkdownTokenKind -> int -> int -> unit)
        (fail: System.Collections.Generic.Dictionary<int, int>)
        (lo: int)
        (e: int)
        (tableLine: bool)
        : unit =
        let nonBlank (k: int) = k >= lo && k < e && not (isBlank text.[k])
        let closeBracket = finder e (fun j -> text.[j] = ']')
        let closeParen = finder e (fun j -> text.[j] = ')')
        let closeAngle = finder e (fun j -> text.[j] = '>')

        // A closing single delimiter: after a non-space, not part of a longer run, and for `_` not inside a word.
        let single (c: char) =
            finder e (fun j ->
                text.[j] = c
                && nonBlank (j - 1)
                && text.[j - 1] <> c
                && (j + 1 >= e || text.[j + 1] <> c)
                && (c <> '_' || j + 1 >= e || not (System.Char.IsLetterOrDigit text.[j + 1])))

        // A closing double delimiter.
        let double (c: char) =
            finder e (fun j ->
                text.[j] = c
                && j + 1 < e
                && text.[j + 1] = c
                && nonBlank (j - 1)
                && (c <> '_' || j + 2 >= e || not (System.Char.IsLetterOrDigit text.[j + 2])))

        let singleStar = single '*'
        let singleUnder = single '_'
        let doubleStar = double '*'
        let doubleUnder = double '_'
        let textStart = ref (-1)

        let flush (upTo: int) =
            if textStart.Value >= 0 then
                add MarkdownTokenKind.Text textStart.Value upTo
                textStart.Value <- -1

        let startText (k: int) =
            if textStart.Value < 0 then textStart.Value <- k

        let emit (kind: MarkdownTokenKind) (a: int) (b: int) =
            flush a
            add kind a b

        let mutable i = lo

        while i < e do
            let c = text.[i]

            if isBlank c then
                flush i
                let s = i

                while i < e && isBlank text.[i] do
                    i <- i + 1

                add MarkdownTokenKind.Space s i
            elif c = '\\' && i + 1 < e then
                startText i
                i <- i + 2
            elif c = '`' then
                let mutable q = i

                while q < e && text.[q] = '`' do
                    q <- q + 1

                let stop = codeClose text e q (q - i) fail

                if stop >= 0 then
                    emit MarkdownTokenKind.Code i stop
                    i <- stop
                else
                    startText i
                    i <- q
            elif c = '*' || c = '_' then
                let mutable q = i

                while q < e && text.[q] = c do
                    q <- q + 1

                let r = q - i
                // `_` does not open inside a word.
                let intraword = c = '_' && i > lo && System.Char.IsLetterOrDigit text.[i - 1]
                let canOpen = r <= 3 && q < e && not (isBlank text.[q]) && not intraword

                let stop =
                    if not canOpen then
                        -1
                    elif r = 1 then
                        let j = (if c = '*' then singleStar else singleUnder) q
                        if j >= 0 then j + 1 else -1
                    else
                        let j = (if c = '*' then doubleStar else doubleUnder) q

                        if j < 0 then -1
                        elif r = 3 && j + 2 < e && text.[j + 2] = c then j + 3
                        else j + 2

                if stop >= 0 then
                    emit (if r = 1 then MarkdownTokenKind.Emphasis else MarkdownTokenKind.Strong) i stop
                    i <- stop
                else
                    startText i
                    i <- q
            elif c = '[' || (c = '!' && i + 1 < e && text.[i + 1] = '[') then
                let img = c = '!'
                let inner = if img then i + 2 else i + 1
                let j = closeBracket inner
                let k = if j >= 0 && j + 1 < e && text.[j + 1] = '(' then closeParen (j + 2) else -1

                if k >= 0 then
                    flush i
                    add MarkdownTokenKind.Punctuation i inner
                    add (if img then MarkdownTokenKind.Image else MarkdownTokenKind.LinkText) inner j
                    add MarkdownTokenKind.Punctuation j (j + 2)
                    add MarkdownTokenKind.LinkDestination (j + 2) k
                    add MarkdownTokenKind.Punctuation k (k + 1)
                    i <- k + 1
                else
                    startText i
                    i <- i + 1
            elif c = '<' && i + 1 < e && (System.Char.IsLetter text.[i + 1] || text.[i + 1] = '/' || text.[i + 1] = '!') then
                let j = closeAngle (i + 1)

                if j >= 0 then
                    emit MarkdownTokenKind.Html i (j + 1)
                    i <- j + 1
                else
                    startText i
                    i <- i + 1
            elif c = '|' && tableLine then
                emit MarkdownTokenKind.TablePipe i (i + 1)
                i <- i + 1
            else
                startText i
                i <- i + 1

        flush e

    // The end of a list marker that starts at `q` (`-`, `*`, `+`, or digits with `.` or `)`), followed by a blank
    // or the end of the line; -1 if there is none.
    let private listMarkerEnd (text: string) (q: int) (e: int) : int =
        let c = text.[q]

        if (c = '-' || c = '*' || c = '+') && (q + 1 >= e || isBlank text.[q + 1]) then
            q + 1
        elif isDigit c then
            let mutable k = q

            while k < e && isDigit text.[k] do
                k <- k + 1

            if k - q <= 9 && k < e && (text.[k] = '.' || text.[k] = ')') && (k + 1 >= e || isBlank text.[k + 1]) then
                k + 1
            else
                -1
        else
            -1

    // Whether [q, t) is a thematic break (three or more of one of `- * _`, with blanks) or the rule row of a table
    // (only `| : -` and blanks, with at least one of each of `|` and `-`).
    let private isRule (text: string) (q: int) (t: int) : bool =
        let c = text.[q]
        let mutable marks = 0
        let mutable same = c = '-' || c = '*' || c = '_'
        let mutable pipes = 0
        let mutable dashes = 0
        let mutable tableChars = true

        for k in q .. t - 1 do
            let d = text.[k]

            if d = c then marks <- marks + 1
            elif not (isBlank d) then same <- false

            if d = '|' then pipes <- pipes + 1
            elif d = '-' then dashes <- dashes + 1
            elif d <> ':' && not (isBlank d) then tableChars <- false

        (same && marks >= 3) || (tableChars && pipes > 0 && dashes > 0)

    // Whether the content [s, e) of a line looks like a table row: it starts or ends with `|`, or has ` | `.
    let private isTableLine (text: string) (s: int) (e: int) : bool =
        let mutable t = e

        while t > s && isBlank text.[t - 1] do
            t <- t - 1

        if t <= s then
            false
        elif text.[s] = '|' || text.[t - 1] = '|' then
            true
        else
            let mutable found = false

            for k in s + 1 .. t - 2 do
                if text.[k] = '|' && isBlank text.[k - 1] && isBlank text.[k + 1] then found <- true

            found

    let private isFrontDelimiter (text: string) (ls: int) (e: int) : bool =
        let mutable t = e

        while t > ls && isBlank text.[t - 1] do
            t <- t - 1

        t - ls = 3 && ((text.[ls] = '-' && text.[ls + 1] = '-' && text.[ls + 2] = '-') || (text.[ls] = '.' && text.[ls + 1] = '.' && text.[ls + 2] = '.'))

    // Whether a line after the first closes front matter. Only asked once, for a first line of `---`.
    let private frontMatterCloses (text: string) (firstEnd: int) : bool =
        let n = text.Length
        let mutable i = firstEnd
        let mutable found = false

        while not found && i < n do
            while i < n && (text.[i] = '\n' || text.[i] = '\r') do
                i <- i + 1

            let ls = i

            while i < n && text.[i] <> '\n' && text.[i] <> '\r' do
                i <- i + 1

            if i > ls && isFrontDelimiter text ls i then found <- true

        found

    /// The pieces of a Markdown text, in order. The texts always join back to the input, and none is empty.
    let tokens (text: string) : (MarkdownTokenKind * string) list =
        let n = text.Length
        let acc = ResizeArray<MarkdownTokenKind * string>()

        let add (kind: MarkdownTokenKind) (a: int) (b: int) =
            if b > a then acc.Add((kind, text.Substring(a, b - a)))

        let fail = System.Collections.Generic.Dictionary<int, int>()

        // State carried between lines.
        let mutable fenceChar = '`'
        let mutable fenceLen = 0 // > 0 while a fenced code block is open
        let mutable inFront = false
        let mutable i = 0

        while i < n do
            // One line: [ls, e) is its text, then at most one line break.
            let ls = i
            let mutable e = i

            while e < n && text.[e] <> '\n' && text.[e] <> '\r' do
                e <- e + 1

            let breakLen = if e >= n then 0 elif text.[e] = '\r' && e + 1 < n && text.[e + 1] = '\n' then 2 else 1

            let mutable p = ls

            while p < e && isBlank text.[p] do
                p <- p + 1

            if fenceLen > 0 then
                // Inside a fenced code block: a line of the same fence character, at least as long, closes it.
                let mutable q = p

                while q < e && text.[q] = fenceChar do
                    q <- q + 1

                let mutable r = q

                while r < e && isBlank text.[r] do
                    r <- r + 1

                if q - p >= fenceLen && r >= e then
                    add MarkdownTokenKind.Space ls p
                    add MarkdownTokenKind.CodeFence p q
                    add MarkdownTokenKind.Space q e
                    fenceLen <- 0
                else
                    add MarkdownTokenKind.CodeBlock ls e
            elif inFront then
                add MarkdownTokenKind.FrontMatter ls e

                if isFrontDelimiter text ls e then inFront <- false
            elif ls = 0 && isFrontDelimiter text ls e && text.[0] = '-' && frontMatterCloses text e then
                add MarkdownTokenKind.FrontMatter ls e
                inFront <- true
            else
                add MarkdownTokenKind.Space ls p
                let mutable q = p
                let mutable quoted = false

                while q < e && text.[q] = '>' do
                    quoted <- true
                    add MarkdownTokenKind.QuoteMarker q (q + 1)
                    q <- q + 1
                    let b = q

                    while q < e && isBlank text.[q] do
                        q <- q + 1

                    add MarkdownTokenKind.Space b q

                if q < e then
                    let c = text.[q]
                    let mutable runEnd = q

                    while runEnd < e && text.[runEnd] = c do
                        runEnd <- runEnd + 1

                    let run = runEnd - q
                    let mutable t = e

                    while t > q && isBlank text.[t - 1] do
                        t <- t - 1

                    if c = '#' && run <= 6 && (runEnd >= e || isBlank text.[runEnd]) then
                        add MarkdownTokenKind.HeadingMarker q runEnd
                        let mutable s = runEnd

                        while s < e && isBlank text.[s] do
                            s <- s + 1

                        add MarkdownTokenKind.Space runEnd s
                        add (MarkdownTokenKind.Heading run) s t
                        add MarkdownTokenKind.Space (max s t) e
                    elif
                        not quoted
                        && (c = '`' || c = '~')
                        && run >= 3
                        && (c = '~'
                            || (let mutable clean = true

                                for k in runEnd .. e - 1 do
                                    if text.[k] = '`' then clean <- false

                                clean))
                    then
                        add MarkdownTokenKind.CodeFence q e
                        fenceChar <- c
                        fenceLen <- run
                    elif isRule text q t then
                        add MarkdownTokenKind.Rule q t
                        add MarkdownTokenKind.Space t e
                    else
                        let mutable s = q
                        let marker = listMarkerEnd text q e

                        if marker > 0 then
                            add MarkdownTokenKind.ListMarker q marker
                            s <- marker

                            while s < e && isBlank text.[s] do
                                s <- s + 1

                            add MarkdownTokenKind.Space marker s

                        fail.Clear()
                        inlineScan text add fail s e (isTableLine text s e)

            add MarkdownTokenKind.Space e (e + breakLen)
            i <- e + breakLen

        List.ofSeq acc

    /// The text with ANSI styles on each kind of piece, as `style` says for a terminal at `level` (themes are
    /// converted to it). Each piece is styled and closed on its own. At `NoColour` the result is the input.
    let renderStyled (style: MarkdownStyle) (theme: Theme) (level: ColourLevel) (text: string) : string =
        let paint (look: TableLook option) = Looks.paint theme level look
        let heading = paint style.MdHeadingLook
        let headingMarker = paint style.MdHeadingMarkerLook
        let emphasis = paint style.MdEmphasisLook
        let strong = paint style.MdStrongLook
        let code = paint style.MdCodeLook
        let fence = paint style.MdFenceLook
        let codeBlock = paint style.MdCodeBlockLook
        let quote = paint style.MdQuoteLook
        let listMarker = paint style.MdListMarkerLook
        let linkText = paint style.MdLinkTextLook
        let linkDestination = paint style.MdLinkDestinationLook
        let image = paint style.MdImageLook
        let rule = paint style.MdRuleLook
        let tablePipe = paint style.MdTablePipeLook
        let html = paint style.MdHtmlLook
        let frontMatter = paint style.MdFrontMatterLook
        let punctuation = paint style.MdPunctuationLook
        let sb = System.Text.StringBuilder()

        for (kind, t) in tokens text do
            let painted =
                match kind with
                | MarkdownTokenKind.HeadingMarker -> headingMarker t
                | MarkdownTokenKind.Heading _ -> heading t
                | MarkdownTokenKind.Emphasis -> emphasis t
                | MarkdownTokenKind.Strong -> strong t
                | MarkdownTokenKind.Code -> code t
                | MarkdownTokenKind.CodeFence -> fence t
                | MarkdownTokenKind.CodeBlock -> codeBlock t
                | MarkdownTokenKind.QuoteMarker -> quote t
                | MarkdownTokenKind.ListMarker -> listMarker t
                | MarkdownTokenKind.LinkText -> linkText t
                | MarkdownTokenKind.LinkDestination -> linkDestination t
                | MarkdownTokenKind.Image -> image t
                | MarkdownTokenKind.Rule -> rule t
                | MarkdownTokenKind.TablePipe -> tablePipe t
                | MarkdownTokenKind.Html -> html t
                | MarkdownTokenKind.FrontMatter -> frontMatter t
                | MarkdownTokenKind.Punctuation -> punctuation t
                | MarkdownTokenKind.Text
                | MarkdownTokenKind.Space -> t

            sb.Append painted |> ignore

        sb.ToString()

    /// `renderStyled MarkdownStyle.themed`.
    let renderThemed (theme: Theme) (level: ColourLevel) (text: string) : string =
        renderStyled MarkdownStyle.themed theme level text

    /// `renderStyled`, word-wrapped to `width` columns (a line only wraps when it is too wide, and a word longer
    /// than the width is broken by columns). Every line closes its styles and the next opens them again, so
    /// colour never leaks, and the result can be a `Panel`'s content or the lines of a `DocView`. Wrapping drops
    /// the spaces at a break, so unlike `renderStyled` the text is not kept exactly.
    let renderWrapped (style: MarkdownStyle) (theme: Theme) (level: ColourLevel) (width: int) (text: string) : string =
        Block.fit true width (renderStyled style theme level text)
