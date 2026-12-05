namespace Flap.Console

/// The kinds of piece a JSON text is split into by `JsonHighlight.tokens`. Used qualified: `JsonTokenKind.Key`.
[<RequireQualifiedAccess>]
type JsonTokenKind =
    /// A string followed by `:`, an object's key (quotes included).
    | Key
    /// Any other string (quotes included), also one that is cut short.
    | String
    | Number
    /// `true` or `false`.
    | Boolean
    | Null
    /// One of `{ } [ ] , :`.
    | Punctuation
    /// Spaces, tabs and line breaks.
    | Space
    /// Anything else (invalid JSON, a word that is not a literal): shown unstyled.
    | Other

/// How the parts of a JSON text are coloured by `JsonHighlight.renderStyled`. `None` leaves a part as it is;
/// spaces and anything unrecognised are never styled.
type JsonStyle =
    { JsonKeyLook: TableLook option
      JsonStringLook: TableLook option
      JsonNumberLook: TableLook option
      JsonBooleanLook: TableLook option
      JsonNullLook: TableLook option
      JsonPunctuationLook: TableLook option }

module JsonStyle =

    /// No styling.
    let empty : JsonStyle =
        { JsonKeyLook = None
          JsonStringLook = None
          JsonNumberLook = None
          JsonBooleanLook = None
          JsonNullLook = None
          JsonPunctuationLook = None }

    /// Keys in the theme's `Info`, strings `Success`, numbers `Warning`, booleans `Placeholder`, null and
    /// punctuation `Muted`. (The default theme has only a few hues, so some of these share one; the named themes
    /// tell them apart.)
    let themed : JsonStyle =
        { JsonKeyLook = Some(TableLook.Themed ThemeElement.Info)
          JsonStringLook = Some(TableLook.Themed ThemeElement.Success)
          JsonNumberLook = Some(TableLook.Themed ThemeElement.Warning)
          JsonBooleanLook = Some(TableLook.Themed ThemeElement.Placeholder)
          JsonNullLook = Some(TableLook.Themed ThemeElement.Muted)
          JsonPunctuationLook = Some(TableLook.Themed ThemeElement.Muted) }

    let keys (l: TableLook) (s: JsonStyle) : JsonStyle = { s with JsonKeyLook = Some l }
    let strings (l: TableLook) (s: JsonStyle) : JsonStyle = { s with JsonStringLook = Some l }
    let numbers (l: TableLook) (s: JsonStyle) : JsonStyle = { s with JsonNumberLook = Some l }
    let booleans (l: TableLook) (s: JsonStyle) : JsonStyle = { s with JsonBooleanLook = Some l }
    let nulls (l: TableLook) (s: JsonStyle) : JsonStyle = { s with JsonNullLook = Some l }
    let punctuation (l: TableLook) (s: JsonStyle) : JsonStyle = { s with JsonPunctuationLook = Some l }

/// Syntax highlighting for JSON text, and a pretty-printer. Hand-written: no `System.Text.Json`, no reflection and
/// no dependency on `Flap` or `Flexi.Json`, so it is Native AOT and Fable friendly. Pure.
///
///     JsonHighlight.renderThemed theme level """{"name":"flap","n":[1,2.5]}"""
///
/// It is lenient: invalid or truncated JSON, strings with escapes and unicode, huge numbers, deep nesting and
/// empty input never throw, and the text is never changed: the pieces of `tokens` always join back to the
/// input, and stripping the ANSI codes from a rendering gives back the input exactly (unless the input
/// carries ANSI escapes of its own, which `Width.stripAnsi` removes as well). A string ends at its closing
/// quote, at a line break or at the end of the text, so a missing quote does not swallow the rest of the
/// document. Nothing recurses, so nesting depth is no limit.
module JsonHighlight =

    let private isDigit (c: char) = c >= '0' && c <= '9'
    let private isWord (c: char) = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c = '_'
    let private isSpace (c: char) = c = ' ' || c = '\t' || c = '\r' || c = '\n'
    let private isPunct (c: char) = c = '{' || c = '}' || c = '[' || c = ']' || c = ',' || c = ':'
    let private isNumberChar (c: char) = isDigit c || c = '.' || c = 'e' || c = 'E' || c = '+' || c = '-'

    // A character that starts a token of its own kind; a run of anything else is `Other`.
    let private startsToken (c: char) =
        isSpace c || c = '"' || isPunct c || isDigit c || c = '-' || isWord c

    /// The pieces of a JSON text, in order. The texts always join back to the input, and none is empty.
    let tokens (text: string) : (JsonTokenKind * string) list =
        let n = text.Length
        let acc = ResizeArray<JsonTokenKind * string>()
        let mutable i = 0

        // Whether a `:` follows the position, after any spaces.
        let colonFollows (from: int) =
            let mutable j = from

            while j < n && isSpace text.[j] do
                j <- j + 1

            j < n && text.[j] = ':'

        while i < n do
            let c = text.[i]
            let start = i

            if isSpace c then
                while i < n && isSpace text.[i] do
                    i <- i + 1

                acc.Add((JsonTokenKind.Space, text.Substring(start, i - start)))
            elif c = '"' then
                i <- i + 1
                let mutable closed = false
                let mutable stop = false

                while not stop && i < n do
                    let d = text.[i]

                    if d = '\\' then
                        // An escape takes the next character, but never a line break.
                        i <- (if i + 1 < n && text.[i + 1] <> '\n' && text.[i + 1] <> '\r' then i + 2 else i + 1)
                    elif d = '"' then
                        i <- i + 1
                        closed <- true
                        stop <- true
                    elif d = '\n' || d = '\r' then
                        stop <- true
                    else
                        i <- i + 1

                let kind = if closed && colonFollows i then JsonTokenKind.Key else JsonTokenKind.String
                acc.Add((kind, text.Substring(start, i - start)))
            elif isPunct c then
                i <- i + 1
                acc.Add((JsonTokenKind.Punctuation, string c))
            elif isDigit c || c = '-' then
                i <- i + 1

                while i < n && isNumberChar text.[i] do
                    i <- i + 1

                acc.Add((JsonTokenKind.Number, text.Substring(start, i - start)))
            elif isWord c then
                while i < n && (isWord text.[i] || isDigit text.[i]) do
                    i <- i + 1

                let word = text.Substring(start, i - start)

                let kind =
                    match word with
                    | "true"
                    | "false" -> JsonTokenKind.Boolean
                    | "null" -> JsonTokenKind.Null
                    | _ -> JsonTokenKind.Other

                acc.Add((kind, word))
            else
                i <- i + 1

                while i < n && not (startsToken text.[i]) do
                    i <- i + 1

                acc.Add((JsonTokenKind.Other, text.Substring(start, i - start)))

        List.ofSeq acc

    /// The text with ANSI styles on keys, strings, numbers, booleans, null and punctuation, as `style` says for a
    /// terminal at `level` (themes are converted to it). Each piece is styled and closed on its own. At `NoColour`
    /// the result is the input.
    let renderStyled (style: JsonStyle) (theme: Theme) (level: ColourLevel) (text: string) : string =
        let paint (look: TableLook option) = Looks.paint theme level look
        let key = paint style.JsonKeyLook
        let str = paint style.JsonStringLook
        let num = paint style.JsonNumberLook
        let boolean = paint style.JsonBooleanLook
        let nul = paint style.JsonNullLook
        let punct = paint style.JsonPunctuationLook
        let sb = System.Text.StringBuilder()

        for (kind, t) in tokens text do
            let painted =
                match kind with
                | JsonTokenKind.Key -> key t
                | JsonTokenKind.String -> str t
                | JsonTokenKind.Number -> num t
                | JsonTokenKind.Boolean -> boolean t
                | JsonTokenKind.Null -> nul t
                | JsonTokenKind.Punctuation -> punct t
                | JsonTokenKind.Space
                | JsonTokenKind.Other -> t

            sb.Append painted |> ignore

        sb.ToString()

    /// `renderStyled JsonStyle.themed`.
    let renderThemed (theme: Theme) (level: ColourLevel) (text: string) : string =
        renderStyled JsonStyle.themed theme level text

    /// `renderStyled`, word-wrapped to `width` columns (a line only wraps when it is too wide, and a string longer
    /// than the width is broken by columns). Every line closes its styles and the next opens them again, so
    /// colour never leaks, and the result can be a `Panel`'s content:
    /// `Panel.contentWith (fun w -> JsonHighlight.renderWrapped style theme level w json)`. Wrapping drops the
    /// spaces at a break, so unlike `renderStyled` the text is not kept exactly.
    let renderWrapped (style: JsonStyle) (theme: Theme) (level: ColourLevel) (width: int) (text: string) : string =
        Block.fit true width (renderStyled style theme level text)

    // Indentation stops growing at this depth, so a pathologically deep document cannot use unbounded memory.
    let private maxIndentDepth = 64

    /// The text laid out with `indent` spaces per level: a line break after `{`, `[` and `,`, `": "` after a key,
    /// one value per line, and empty `{}` and `[]` kept on one line. Whitespace between pieces is replaced;
    /// strings, numbers and every other piece are copied as they are. Lenient like the highlighter: invalid or
    /// truncated input is laid out as well as it can be, a stray closer never goes below depth 0, and nothing
    /// throws. Indentation stops growing at 64 levels. An indent below 0 counts as 0.
    let pretty (indent: int) (text: string) : string =
        let step = max 0 indent

        let pieces =
            tokens text
            |> List.filter (fun (k, _) -> k <> JsonTokenKind.Space)
            |> Array.ofList

        let sb = System.Text.StringBuilder()
        let mutable depth = 0
        let mutable lineStart = true
        let mutable afterValue = false
        let mutable i = 0

        let newline () =
            sb.Append "\n" |> ignore
            lineStart <- true
            afterValue <- false

        let indentation (d: int) =
            if lineStart then
                if step > 0 && d > 0 then sb.Append(String.replicate (step * min d maxIndentDepth) " ") |> ignore
                lineStart <- false

        while i < pieces.Length do
            let kind, t = pieces.[i]

            match kind with
            | JsonTokenKind.Punctuation ->
                match t with
                | "{"
                | "[" ->
                    indentation depth
                    sb.Append t |> ignore
                    let closer = if t = "{" then "}" else "]"

                    if i + 1 < pieces.Length && snd pieces.[i + 1] = closer then
                        sb.Append closer |> ignore
                        i <- i + 1
                        afterValue <- true
                    else
                        depth <- depth + 1
                        newline ()
                | "}"
                | "]" ->
                    depth <- max 0 (depth - 1)
                    if not lineStart then newline ()
                    indentation depth
                    sb.Append t |> ignore
                    afterValue <- true
                | "," ->
                    sb.Append t |> ignore
                    newline ()
                | _ ->
                    // ":"
                    sb.Append ": " |> ignore
                    afterValue <- false
            | _ ->
                indentation depth
                if afterValue then sb.Append " " |> ignore
                sb.Append t |> ignore
                afterValue <- true

            i <- i + 1

        // A trailing comma leaves a line break with nothing after it.
        sb.ToString().TrimEnd('\n')
