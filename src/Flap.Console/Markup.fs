namespace Flap.Console

open System.Text

/// A run of text with one resolved `Style` (nesting is already flattened).
type MarkupSpan = { Text: string; Style: Style }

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

/// A small markup language for styled text, mapped onto `Style`: `"[bold red]Error:[/] file [underline]x[/]"`.
/// Pure: string in, string or `Result` out. Tags combine attributes (`bold`, `dim`, `italic`, `underline`,
/// `blink`, `inverse`, `strikethrough`, `hidden`, `overline`), a foreground colour (a name such as `red` or
/// `bright-red`, `#rgb`, `#rrggbb` or `ansi256:N`) and a background (`on` followed by a colour). `[/]` closes
/// the most recent tag and restores the style outside it; `[/bold red]` closes it too, but only when the
/// words match the innermost open tag (in any order and case). `[[` and `]]` are literal brackets.
module Markup =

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

            if lw = "on" then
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
        // Open tags, innermost first: the style outside the tag, its text and where it started.
        let stack: (Style * string * int) list ref = ref []
        let error: MarkupError option ref = ref None
        let i = ref 0
        let n = input.Length

        let flush () =
            if buf.Length > 0 then
                let text = buf.ToString()
                buf.Clear() |> ignore
                let last = spans.Count - 1

                if last >= 0 && spans.[last].Style = cur.Value then
                    spans.[last] <- { spans.[last] with Text = spans.[last].Text + text }
                else
                    spans.Add { Text = text; Style = cur.Value }

        // Report an error: strict mode stops, lenient mode keeps `literal` as text and goes on.
        let fail (err: MarkupError) (literal: string) (next: int) =
            if lenient then
                buf.Append literal |> ignore
                i.Value <- next
            else
                error.Value <- Some err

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
                            | (outer, tag, _) :: rest ->
                                if closer = "" || sameWords closer tag then
                                    flush ()
                                    cur.Value <- outer
                                    stack.Value <- rest
                                    i.Value <- j + 1
                                else
                                    fail (MismatchedClose(tag, closer, i0)) literal (j + 1)
                            | [] -> fail (StrayClose i0) literal (j + 1)
                        elif content.Trim() = "" then
                            fail (EmptyTag i0) literal (j + 1)
                        else
                            match applyWords (words content) cur.Value with
                            | Ok styled ->
                                flush ()
                                stack.Value <- (cur.Value, content.Trim(), i0) :: stack.Value
                                cur.Value <- styled
                                i.Value <- j + 1
                            | Error mk -> fail (mk content i0) literal (j + 1)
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
            | (_, tag, pos) :: _ when not lenient -> Error(UnclosedTag(tag, pos))
            | _ -> Ok(List.ofSeq spans)

    /// Parse markup strictly: the first problem is returned as an error. Use it for fixed strings, to catch
    /// typos in a test. See `parse` for text that must always render.
    let tryParse (input: string) : Result<MarkupSpan list, MarkupError> = run false input

    /// Parse markup leniently; this never fails. Anything invalid (an unknown tag, a bad colour, a stray `[/]`
    /// or bracket) stays in the text exactly as written, and tags left open apply to the end of the text.
    let parse (input: string) : MarkupSpan list =
        match run true input with
        | Ok spans -> spans
        | Error _ -> [ { Text = input; Style = Style.empty } ]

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

    /// Escape text so it is shown literally: `[` becomes `[[` and `]` becomes `]]`. Use it on untrusted text
    /// (file names, user input) before putting it in markup. `strip (escape s) = s` for any `s`.
    let escape (text: string) : string =
        let sb = StringBuilder()

        for c in text do
            if c = '[' then sb.Append "[[" |> ignore
            elif c = ']' then sb.Append "]]" |> ignore
            else sb.Append c |> ignore

        sb.ToString()

    /// Render spans as ANSI text for a terminal at `level`, downgrading colours (see `Style.renderAt`). Plain
    /// text at `NoColour`.
    let renderSpans (level: ColourLevel) (spans: MarkupSpan list) : string =
        spans |> List.map (fun s -> Style.renderAt level s.Style s.Text) |> String.concat ""

    /// Render markup (leniently) as ANSI text for a terminal at `level`. Plain text at `NoColour`.
    let render (level: ColourLevel) (input: string) : string = renderSpans level (parse input)

    /// Like `render`, but an invalid markup string is an error.
    let tryRender (level: ColourLevel) (input: string) : Result<string, MarkupError> =
        tryParse input |> Result.map (renderSpans level)

    /// Word-wrap markup to `width` columns, returning the lines. Renders for `level` first; a style open at a
    /// line break is reset at the end of the line and re-applied on the next one (see `Width.wrap`).
    let wrap (level: ColourLevel) (width: int) (input: string) : string list = Width.wrap width (render level input)

    /// Like `wrap`, with a hanging indent: the first line starts with `initial` and later lines with
    /// `subsequent` (plain text, not markup; see `Width.wrapIndented`).
    let wrapIndented (level: ColourLevel) (initial: string) (subsequent: string) (width: int) (input: string) : string list =
        Width.wrapIndented initial subsequent width (render level input)

    /// The text without tags (leniently parsed; escapes resolved).
    let strip (input: string) : string =
        parse input |> List.map (fun s -> s.Text) |> String.concat ""

    /// The display width of the text, ignoring tags (see `Width.display`).
    let width (input: string) : int = Width.display (strip input)
