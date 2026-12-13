namespace Flap.Console

/// The kinds of piece a YAML text is split into by `YamlHighlight.tokens`. Used qualified: `YamlTokenKind.Key`.
[<RequireQualifiedAccess>]
type YamlTokenKind =
    /// A mapping key, plain or quoted (quotes included), without its `:`.
    | Key
    /// Any other string: a plain scalar that is not a number, boolean or null, a quoted scalar (quotes included,
    /// also one that is cut short), or a line of a block scalar.
    | String
    /// An integer, a float, a hex or octal number, `.inf` or `.nan`.
    | Number
    /// `true` or `false` (any case).
    | Boolean
    /// `null` (any case) or `~`.
    | Null
    /// One of `- : ? , [ ] { }`, or a block scalar header such as `|`, `>-` or `|2+`.
    | Punctuation
    /// A `#` comment, up to the end of the line.
    | Comment
    /// An anchor `&name` or an alias `*name`.
    | Anchor
    /// A tag such as `!!str` or `!custom`.
    | Tag
    /// A document marker `---` or `...`, or a `%` directive line.
    | Marker
    /// Spaces, tabs and line breaks.
    | Space
    /// Anything else (reserved characters): shown unstyled.
    | Other

/// How the parts of a YAML text are coloured by `YamlHighlight.renderStyled`. `None` leaves a part as it is;
/// spaces and anything unrecognised are never styled.
type YamlStyle =
    { YamlKeyLook: TableLook option
      YamlStringLook: TableLook option
      YamlNumberLook: TableLook option
      YamlBooleanLook: TableLook option
      YamlNullLook: TableLook option
      YamlPunctuationLook: TableLook option
      YamlCommentLook: TableLook option
      YamlAnchorLook: TableLook option
      YamlTagLook: TableLook option
      YamlMarkerLook: TableLook option }

module YamlStyle =

    /// No styling.
    let empty : YamlStyle =
        { YamlKeyLook = None
          YamlStringLook = None
          YamlNumberLook = None
          YamlBooleanLook = None
          YamlNullLook = None
          YamlPunctuationLook = None
          YamlCommentLook = None
          YamlAnchorLook = None
          YamlTagLook = None
          YamlMarkerLook = None }

    /// Keys in the theme's `Info`, strings `Success`, numbers `Warning`, booleans and anchors `Placeholder`, tags
    /// `Accent`, null, punctuation, comments and document markers `Muted`. (The default theme has only a few
    /// hues, so some of these share one; the named themes tell them apart.)
    let themed : YamlStyle =
        { YamlKeyLook = Some(TableLook.Themed ThemeElement.Info)
          YamlStringLook = Some(TableLook.Themed ThemeElement.Success)
          YamlNumberLook = Some(TableLook.Themed ThemeElement.Warning)
          YamlBooleanLook = Some(TableLook.Themed ThemeElement.Placeholder)
          YamlNullLook = Some(TableLook.Themed ThemeElement.Muted)
          YamlPunctuationLook = Some(TableLook.Themed ThemeElement.Muted)
          YamlCommentLook = Some(TableLook.Themed ThemeElement.Muted)
          YamlAnchorLook = Some(TableLook.Themed ThemeElement.Placeholder)
          YamlTagLook = Some(TableLook.Themed ThemeElement.Accent)
          YamlMarkerLook = Some(TableLook.Themed ThemeElement.Muted) }

    let keys (l: TableLook) (s: YamlStyle) : YamlStyle = { s with YamlKeyLook = Some l }
    let strings (l: TableLook) (s: YamlStyle) : YamlStyle = { s with YamlStringLook = Some l }
    let numbers (l: TableLook) (s: YamlStyle) : YamlStyle = { s with YamlNumberLook = Some l }
    let booleans (l: TableLook) (s: YamlStyle) : YamlStyle = { s with YamlBooleanLook = Some l }
    let nulls (l: TableLook) (s: YamlStyle) : YamlStyle = { s with YamlNullLook = Some l }
    let punctuation (l: TableLook) (s: YamlStyle) : YamlStyle = { s with YamlPunctuationLook = Some l }
    let comments (l: TableLook) (s: YamlStyle) : YamlStyle = { s with YamlCommentLook = Some l }
    let anchors (l: TableLook) (s: YamlStyle) : YamlStyle = { s with YamlAnchorLook = Some l }
    let tags (l: TableLook) (s: YamlStyle) : YamlStyle = { s with YamlTagLook = Some l }
    let markers (l: TableLook) (s: YamlStyle) : YamlStyle = { s with YamlMarkerLook = Some l }

/// Syntax highlighting for YAML text. Hand-written: no YAML library, no reflection and no dependency on `Flap` or
/// `Flexi.Yaml`, so it is Native AOT and Fable friendly. Pure.
///
///     YamlHighlight.renderThemed theme level "name: flap\ntags: [a, b]\n"
///
/// It is a line scanner, not a parser, and lenient: invalid YAML, tabs, odd indentation, unterminated quotes and
/// empty input never throw, and the text is never changed: the pieces of `tokens` always join back to the input,
/// and stripping the ANSI codes from a rendering gives back the input exactly (unless the input carries ANSI
/// escapes of its own, which `Width.stripAnsi` removes as well). It looks at one line at a time, with two bits of
/// state carried between lines: whether a block scalar (`|`, `>`) is open, and how deeply a flow collection
/// (`[ ]`, `{ }`) is nested. So a quoted scalar ends at the end of its line (a continuation line is read as a
/// plain scalar), and a plain scalar that continues on the next line is read as separate scalars. Nothing
/// recurses, so nesting depth is no limit.
module YamlHighlight =

    let private isBlank (c: char) = c = ' ' || c = '\t'
    let private isFlowChar (c: char) = c = ',' || c = '[' || c = ']' || c = '{' || c = '}'
    let private isDigit (c: char) = c >= '0' && c <= '9'
    let private isHex (c: char) = isDigit c || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')

    // The kind of an unquoted value that is not a key: a number, boolean or null by the YAML 1.2 core schema (and
    // the YAML 1.1 spellings of null and booleans that are common in practice stay plain strings).
    let private classifyPlain (s: string) : YamlTokenKind =
        let allFrom (start: int) (pred: char -> bool) =
            start < s.Length
            && (let mutable ok = true
                for k in start .. s.Length - 1 do
                    if not (pred s.[k]) then ok <- false
                ok)

        // [-+]? ( digits ( . digits? )? | . digits ) ( [eE] [-+]? digits )?
        let isDecimal () =
            let n = s.Length
            let mutable j = if n > 0 && (s.[0] = '-' || s.[0] = '+') then 1 else 0
            let intStart = j

            while j < n && isDigit s.[j] do
                j <- j + 1

            let intDigits = j - intStart
            let mutable fracDigits = 0

            if j < n && s.[j] = '.' then
                j <- j + 1
                let fs = j

                while j < n && isDigit s.[j] do
                    j <- j + 1

                fracDigits <- j - fs

            if intDigits + fracDigits = 0 then
                false
            else
                if j < n && (s.[j] = 'e' || s.[j] = 'E') then
                    let mutable k = j + 1

                    if k < n && (s.[k] = '-' || s.[k] = '+') then
                        k <- k + 1

                    let ds = k

                    while k < n && isDigit s.[k] do
                        k <- k + 1

                    if k > ds then j <- k

                j = n

        match s with
        | ""
        | "~"
        | "null"
        | "Null"
        | "NULL" -> YamlTokenKind.Null
        | "true"
        | "True"
        | "TRUE"
        | "false"
        | "False"
        | "FALSE" -> YamlTokenKind.Boolean
        | ".inf"
        | ".Inf"
        | ".INF"
        | "+.inf"
        | "+.Inf"
        | "+.INF"
        | "-.inf"
        | "-.Inf"
        | "-.INF"
        | ".nan"
        | ".NaN"
        | ".NAN" -> YamlTokenKind.Number
        | _ ->
            if s.Length > 2 && s.[0] = '0' && s.[1] = 'x' && allFrom 2 isHex then YamlTokenKind.Number
            elif s.Length > 2 && s.[0] = '0' && s.[1] = 'o' && allFrom 2 (fun c -> c >= '0' && c <= '7') then YamlTokenKind.Number
            elif isDecimal () then YamlTokenKind.Number
            else YamlTokenKind.String

    /// The pieces of a YAML text, in order. The texts always join back to the input, and none is empty.
    let tokens (text: string) : (YamlTokenKind * string) list =
        let n = text.Length
        let acc = ResizeArray<YamlTokenKind * string>()
        let add (kind: YamlTokenKind) (a: int) (b: int) =
            if b > a then acc.Add((kind, text.Substring(a, b - a)))

        // State carried between lines.
        let mutable inBlock = false
        let mutable blockParent = 0 // content of the open block scalar is indented more than this column
        let mutable flowDepth = 0
        let mutable i = 0

        while i < n do
            // One line: [ls, e) is its text, then at most one line break.
            let ls = i
            let mutable e = i

            while e < n && text.[e] <> '\n' && text.[e] <> '\r' do
                e <- e + 1

            let breakLen = if e >= n then 0 elif text.[e] = '\r' && e + 1 < n && text.[e + 1] = '\n' then 2 else 1

            // A marker (`---` or `...`) at the start of the line, followed by a space or the end of the line.
            let markerAt (p: int) =
                p = ls
                && p + 3 <= e
                && ((text.[p] = '-' && text.[p + 1] = '-' && text.[p + 2] = '-')
                    || (text.[p] = '.' && text.[p + 1] = '.' && text.[p + 2] = '.'))
                && (p + 3 = e || isBlank text.[p + 3])

            // A `:` that separates a key from its value.
            let colonAt (p: int) =
                p < e
                && text.[p] = ':'
                && (p + 1 >= e || isBlank text.[p + 1] || (flowDepth > 0 && isFlowChar text.[p + 1]))

            let mutable p = ls

            while p < e && isBlank text.[p] do
                p <- p + 1

            add YamlTokenKind.Space ls p
            let indent = p - ls

            // Inside a block scalar: blank lines and lines indented more than its parent are its content.
            let mutable scanFrom = p

            if inBlock then
                if p >= e then
                    scanFrom <- e
                elif indent > blockParent && not (markerAt p) then
                    add YamlTokenKind.String p e
                    scanFrom <- e
                else
                    inBlock <- false

            let mutable pos = scanFrom
            // The column of the node being written: a dash or a key. A block scalar's content is indented past it.
            let mutable nodeCol = indent

            while pos < e do
                let c = text.[pos]
                let start = pos

                if isBlank c then
                    while pos < e && isBlank text.[pos] do
                        pos <- pos + 1

                    add YamlTokenKind.Space start pos
                elif c = '#' && (start = ls || isBlank text.[start - 1]) then
                    pos <- e
                    add YamlTokenKind.Comment start pos
                elif markerAt pos then
                    pos <- pos + 3
                    flowDepth <- 0
                    add YamlTokenKind.Marker start pos
                elif c = '%' && start = ls then
                    pos <- e
                    add YamlTokenKind.Marker start pos
                elif c = '[' || c = '{' then
                    flowDepth <- flowDepth + 1
                    pos <- pos + 1
                    add YamlTokenKind.Punctuation start pos
                elif c = ']' || c = '}' then
                    flowDepth <- max 0 (flowDepth - 1)
                    pos <- pos + 1
                    add YamlTokenKind.Punctuation start pos
                elif c = ',' && flowDepth > 0 then
                    pos <- pos + 1
                    add YamlTokenKind.Punctuation start pos
                elif (c = '-' && flowDepth = 0) && (pos + 1 >= e || isBlank text.[pos + 1]) then
                    nodeCol <- pos - ls
                    pos <- pos + 1
                    add YamlTokenKind.Punctuation start pos
                elif c = '?' && (pos + 1 >= e || isBlank text.[pos + 1]) then
                    pos <- pos + 1
                    add YamlTokenKind.Punctuation start pos
                elif colonAt pos || (c = ':' && flowDepth > 0 && pos > ls && (text.[pos - 1] = '"' || text.[pos - 1] = '\'')) then
                    // (in a flow collection a quoted key may be followed straight by its colon, as in JSON)
                    pos <- pos + 1
                    add YamlTokenKind.Punctuation start pos
                elif c = '&' || c = '*' || c = '!' then
                    pos <- pos + 1

                    while pos < e && not (isBlank text.[pos]) && not (flowDepth > 0 && isFlowChar text.[pos]) do
                        pos <- pos + 1

                    add (if c = '!' then YamlTokenKind.Tag else YamlTokenKind.Anchor) start pos
                elif (c = '|' || c = '>') && flowDepth = 0
                     && (let mutable q = pos + 1

                         while q < e && (text.[q] = '+' || text.[q] = '-' || isDigit text.[q]) do
                             q <- q + 1

                         let mutable r = q

                         while r < e && isBlank text.[r] do
                             r <- r + 1

                         r >= e || (text.[r] = '#' && r > q)) then
                    // A block scalar header: the rest of the line is only spaces and perhaps a comment.
                    pos <- pos + 1

                    while pos < e && (text.[pos] = '+' || text.[pos] = '-' || isDigit text.[pos]) do
                        pos <- pos + 1

                    inBlock <- true
                    blockParent <- nodeCol
                    add YamlTokenKind.Punctuation start pos
                elif c = '"' || c = '\'' then
                    pos <- pos + 1
                    let mutable stop = false

                    while not stop && pos < e do
                        let d = text.[pos]

                        if c = '"' && d = '\\' then
                            pos <- (if pos + 1 < e then pos + 2 else pos + 1)
                        elif d = c then
                            if c = '\'' && pos + 1 < e && text.[pos + 1] = '\'' then
                                pos <- pos + 2
                            else
                                pos <- pos + 1
                                stop <- true
                        else
                            pos <- pos + 1

                    let closed = stop
                    let mutable k = pos

                    while k < e && isBlank text.[k] do
                        k <- k + 1

                    let isKey = closed && (colonAt k || (flowDepth > 0 && k < e && text.[k] = ':'))

                    if isKey && flowDepth = 0 then
                        nodeCol <- start - ls

                    add (if isKey then YamlTokenKind.Key else YamlTokenKind.String) start pos
                elif c = '@' || c = '`' then
                    pos <- pos + 1

                    while pos < e && not (isBlank text.[pos]) do
                        pos <- pos + 1

                    add YamlTokenKind.Other start pos
                else
                    // A plain scalar: up to a comment, a `:` separator, a flow indicator in a flow collection, or
                    // the end of the line. Spaces before the end are left for the next round.
                    pos <- pos + 1

                    let mutable stop = false

                    while not stop && pos < e do
                        let d = text.[pos]

                        if colonAt pos then stop <- true
                        elif d = '#' && isBlank text.[pos - 1] then stop <- true
                        elif flowDepth > 0 && isFlowChar d then stop <- true
                        else pos <- pos + 1

                    let mutable endPos = pos

                    while endPos > start + 1 && isBlank text.[endPos - 1] do
                        endPos <- endPos - 1

                    pos <- endPos
                    let mutable k = pos

                    while k < e && isBlank text.[k] do
                        k <- k + 1

                    let isKey = colonAt k

                    if isKey then
                        if flowDepth = 0 then nodeCol <- start - ls
                        add YamlTokenKind.Key start pos
                    else
                        add (classifyPlain (text.Substring(start, pos - start))) start pos

            add YamlTokenKind.Space e (e + breakLen)
            i <- e + breakLen

        List.ofSeq acc

    /// The text with ANSI styles on each kind of piece, as `style` says for a terminal at `level` (themes are
    /// converted to it). Each piece is styled and closed on its own. At `NoColour` the result is the input.
    let renderStyled (style: YamlStyle) (theme: Theme) (level: ColourLevel) (text: string) : string =
        let paint (look: TableLook option) = Looks.paint theme level look
        let key = paint style.YamlKeyLook
        let str = paint style.YamlStringLook
        let num = paint style.YamlNumberLook
        let boolean = paint style.YamlBooleanLook
        let nul = paint style.YamlNullLook
        let punct = paint style.YamlPunctuationLook
        let comment = paint style.YamlCommentLook
        let anchor = paint style.YamlAnchorLook
        let tag = paint style.YamlTagLook
        let marker = paint style.YamlMarkerLook
        let sb = System.Text.StringBuilder()

        for (kind, t) in tokens text do
            let painted =
                match kind with
                | YamlTokenKind.Key -> key t
                | YamlTokenKind.String -> str t
                | YamlTokenKind.Number -> num t
                | YamlTokenKind.Boolean -> boolean t
                | YamlTokenKind.Null -> nul t
                | YamlTokenKind.Punctuation -> punct t
                | YamlTokenKind.Comment -> comment t
                | YamlTokenKind.Anchor -> anchor t
                | YamlTokenKind.Tag -> tag t
                | YamlTokenKind.Marker -> marker t
                | YamlTokenKind.Space
                | YamlTokenKind.Other -> t

            sb.Append painted |> ignore

        sb.ToString()

    /// `renderStyled YamlStyle.themed`.
    let renderThemed (theme: Theme) (level: ColourLevel) (text: string) : string =
        renderStyled YamlStyle.themed theme level text

    /// `renderStyled`, word-wrapped to `width` columns (a line only wraps when it is too wide, and a word longer
    /// than the width is broken by columns). Every line closes its styles and the next opens them again, so
    /// colour never leaks, and the result can be a `Panel`'s content:
    /// `Panel.contentWith (fun w -> YamlHighlight.renderWrapped style theme level w yaml)`. Wrapping drops the
    /// spaces at a break, so unlike `renderStyled` the text is not kept exactly.
    let renderWrapped (style: YamlStyle) (theme: Theme) (level: ColourLevel) (width: int) (text: string) : string =
        Block.fit true width (renderStyled style theme level text)
