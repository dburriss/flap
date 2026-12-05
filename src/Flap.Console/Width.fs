namespace Flap.Console

/// Horizontal alignment of text inside a fixed-width cell.
type Align =
    | Left
    | Right
    | Centre

/// Pure, ANSI-aware display-width helpers. Widths are measured in terminal columns, not `String.Length`:
/// escape sequences (CSI colours and OSC hyperlinks, ended by BEL or `ESC \`) count as 0, combining and zero-width characters as 0, East Asian wide characters and
/// emoji as 2. Uses no `System.Globalization`, so it is Native AOT and Fable friendly.
module Width =

    type private Token =
        | Escape of string
        | Glyph of text: string * width: int

    let private inRanges (ranges: (int * int) list) (cp: int) =
        ranges |> List.exists (fun (lo, hi) -> cp >= lo && cp <= hi)

    let private zeroWidth =
        [ (0x0300, 0x036F)
          (0x1AB0, 0x1AFF)
          (0x1DC0, 0x1DFF)
          (0x200B, 0x200F)
          (0x2060, 0x2064)
          (0x20D0, 0x20FF)
          (0xFE00, 0xFE0F)
          (0xFE20, 0xFE2F)
          (0xFEFF, 0xFEFF)
          (0xE0100, 0xE01EF) ]

    let private wide =
        [ (0x1100, 0x115F)
          // Emoji with default emoji presentation (Emoji_Presentation=Yes) outside the CJK blocks: terminals
          // draw these two columns wide, e.g. ✅ ⭐ ❌ ⚡ ⌚.
          (0x231A, 0x231B)
          (0x23E9, 0x23EC)
          (0x23F0, 0x23F0)
          (0x23F3, 0x23F3)
          (0x25FD, 0x25FE)
          (0x2614, 0x2615)
          (0x2648, 0x2653)
          (0x267F, 0x267F)
          (0x2693, 0x2693)
          (0x26A1, 0x26A1)
          (0x26AA, 0x26AB)
          (0x26BD, 0x26BE)
          (0x26C4, 0x26C5)
          (0x26CE, 0x26CE)
          (0x26D4, 0x26D4)
          (0x26EA, 0x26EA)
          (0x26F2, 0x26F3)
          (0x26F5, 0x26F5)
          (0x26FA, 0x26FA)
          (0x26FD, 0x26FD)
          (0x2705, 0x2705)
          (0x270A, 0x270B)
          (0x2728, 0x2728)
          (0x274C, 0x274C)
          (0x274E, 0x274E)
          (0x2753, 0x2755)
          (0x2757, 0x2757)
          (0x2795, 0x2797)
          (0x27B0, 0x27B0)
          (0x27BF, 0x27BF)
          (0x2B1B, 0x2B1C)
          (0x2B50, 0x2B50)
          (0x2B55, 0x2B55)
          (0x2E80, 0x303E)
          (0x3041, 0x33FF)
          (0x3400, 0x4DBF)
          (0x4E00, 0x9FFF)
          (0xA000, 0xA4CF)
          (0xAC00, 0xD7A3)
          (0xF900, 0xFAFF)
          (0xFE30, 0xFE6F)
          (0xFF00, 0xFF60)
          (0xFFE0, 0xFFE6)
          (0x1F004, 0x1F004)
          (0x1F0CF, 0x1F0CF)
          (0x1F18E, 0x1F18E)
          (0x1F191, 0x1F19A)
          (0x1F201, 0x1F201)
          (0x1F21A, 0x1F21A)
          (0x1F22F, 0x1F22F)
          (0x1F232, 0x1F236)
          (0x1F238, 0x1F23A)
          (0x1F250, 0x1F251)
          (0x1F300, 0x1F64F)
          (0x1F680, 0x1F6FF)
          (0x1F7E0, 0x1F7EB)
          (0x1F7F0, 0x1F7F0)
          (0x1F900, 0x1F9FF)
          (0x1FA70, 0x1FAF8)
          (0x20000, 0x3FFFD) ]

    let private codePointWidth (cp: int) : int =
        if cp < 32 || (cp >= 0x7F && cp < 0xA0) then 0
        elif cp < 0x300 then 1 // fast path: nothing below U+0300 is zero or double width
        elif inRanges zeroWidth cp then 0
        elif inRanges wide cp then 2
        else 1

    // Splits a string into ANSI CSI escape sequences (zero width) and printable code points.
    let private tokenise (s: string) : Token list =
        let n = s.Length

        let rec go (i: int) (acc: Token list) =
            if i >= n then
                List.rev acc
            else
                let c = s.[i]

                if c = '\u001b' then
                    if i + 1 < n && s.[i + 1] = ']' then
                        // An OSC sequence (a hyperlink, a title...) ends at BEL or ESC \; one that never ends
                        // runs to the end of the text, as a terminal would treat it.
                        let mutable j = i + 2
                        let mutable stop = -1

                        while stop < 0 && j < n do
                            if s.[j] = '\u0007' then stop <- j + 1
                            elif s.[j] = '\u001b' && j + 1 < n && s.[j + 1] = '\\' then stop <- j + 2
                            else j <- j + 1

                        let stop = if stop < 0 then n else stop
                        go stop (Escape(s.Substring(i, stop - i)) :: acc)
                    elif i + 1 < n && s.[i + 1] = '[' then
                        let mutable j = i + 2

                        while j < n && not (s.[j] >= '@' && s.[j] <= '~') do
                            j <- j + 1

                        let stop = if j < n then j + 1 else n
                        go stop (Escape(s.Substring(i, stop - i)) :: acc)
                    else
                        go (i + 1) (Escape "\u001b" :: acc)
                else
                    // Compared as ints: Fable cannot translate surrogate char literals.
                    let isPair =
                        int c >= 0xD800
                        && int c <= 0xDBFF
                        && i + 1 < n
                        && int s.[i + 1] >= 0xDC00
                        && int s.[i + 1] <= 0xDFFF

                    let cp =
                        if isPair then
                            0x10000 + ((int c - 0xD800) <<< 10) + (int s.[i + 1] - 0xDC00)
                        else
                            int c

                    let len = if isPair then 2 else 1
                    go (i + len) (Glyph(s.Substring(i, len), codePointWidth cp) :: acc)

        go 0 []

    /// Remove ANSI escape sequences, leaving only the visible text.
    let stripAnsi (s: string) : string =
        tokenise s
        |> List.map (fun t ->
            match t with
            | Glyph(text, _) -> text
            | Escape _ -> "")
        |> String.concat ""

    /// The number of terminal columns the text occupies. ANSI escape sequences are ignored.
    let display (s: string) : int =
        tokenise s
        |> List.sumBy (fun t ->
            match t with
            | Glyph(_, w) -> w
            | Escape _ -> 0)

    /// Truncate to at most `maxWidth` columns, ending in `ellipsis` when anything was cut. ANSI escapes
    /// are preserved (including trailing resets), so a styled cell never leaks its style. When even the
    /// ellipsis does not fit, the part of it that does is returned.
    let truncateWith (ellipsis: string) (maxWidth: int) (s: string) : string =
        if maxWidth <= 0 then
            ""
        elif display s <= maxWidth then
            s
        else
            let ellipsisWidth = display ellipsis

            if ellipsisWidth > maxWidth then
                let mutable used = 0
                let sb = System.Text.StringBuilder()

                for t in tokenise ellipsis do
                    match t with
                    | Escape _ -> ()
                    | Glyph(text, w) ->
                        if used + w <= maxWidth then
                            sb.Append text |> ignore
                            used <- used + w

                sb.ToString()
            else
                let budget = maxWidth - ellipsisWidth
                let mutable used = 0
                let mutable cut = false
                let sb = System.Text.StringBuilder()

                for t in tokenise s do
                    match t with
                    | Escape e -> sb.Append e |> ignore
                    | Glyph(text, w) ->
                        if not cut then
                            if used + w <= budget then
                                sb.Append text |> ignore
                                used <- used + w
                            else
                                sb.Append ellipsis |> ignore
                                cut <- true

                sb.ToString()

    /// Truncate to at most `maxWidth` columns, ending in `…` when anything was cut. ANSI escapes are
    /// preserved (including trailing resets), so a styled cell never leaks its style. See `truncateWith`.
    let truncate (maxWidth: int) (s: string) : string = truncateWith "…" maxWidth s

    /// Pad with spaces to exactly `width` columns using the given alignment. Text already at least
    /// `width` wide is returned unchanged.
    let pad (align: Align) (width: int) (s: string) : string =
        let gap = width - display s

        if gap <= 0 then
            s
        else
            match align with
            | Left -> s + String.replicate gap " "
            | Right -> String.replicate gap " " + s
            | Centre ->
                let l = gap / 2
                String.replicate l " " + s + String.replicate (gap - l) " "

    // A run of spaces or a word. Escapes belong to the run they appear in.
    type private Segment =
        | Spaces of Token list
        | Word of Token list

    let private tokensWidth (ts: Token list) =
        ts
        |> List.sumBy (fun t ->
            match t with
            | Glyph(_, w) -> w
            | Escape _ -> 0)

    let private isSgr (e: string) = e.Length >= 3 && e.StartsWith "\u001b[" && e.EndsWith "m"
    let private isReset (e: string) = e = "\u001b[0m" || e = "\u001b[m"

    // An OSC 8 hyperlink sequence: `ESC ] 8 ; params ; uri` and a terminator. The target is "" for a close.
    let private linkTarget (e: string) : string option =
        if e.StartsWith("\u001b]8;", System.StringComparison.Ordinal) then
            let semi = e.IndexOf(';', 4)

            if semi < 0 then
                None
            else
                let tail = e.Substring(semi + 1)

                if tail.EndsWith("\u001b\\", System.StringComparison.Ordinal) then Some(tail.Substring(0, tail.Length - 2))
                elif tail.EndsWith("\u0007", System.StringComparison.Ordinal) then Some(tail.Substring(0, tail.Length - 1))
                else Some tail
        else
            None

    let private segments (ts: Token list) : Segment list =
        let acc = ResizeArray<Segment>()
        // None = only escapes so far, Some true = spaces, Some false = a word
        let mutable kind: bool option = None
        let mutable cur: Token list = []

        let flush () =
            if not cur.IsEmpty then
                let toks = List.rev cur
                acc.Add(if kind = Some true then Spaces toks else Word toks)

            cur <- []

        for t in ts do
            match t with
            | Escape _ -> cur <- t :: cur
            | Glyph(" ", _) ->
                if kind <> Some true then
                    (if kind = Some false then flush ())
                    kind <- Some true

                cur <- t :: cur
            | Glyph _ ->
                if kind = Some true then
                    flush ()

                kind <- Some false
                cur <- t :: cur

        flush ()
        List.ofSeq acc

    /// Word-wrap text to `width` columns, returning the lines (without newlines). The first line starts with
    /// `initial` and every later line with `subsequent` (a hanging indent); both count towards `width`.
    /// Breaks at spaces, dropping the spaces at each break; spaces inside a line and a paragraph's leading
    /// indentation are kept. `\n` (or `\r\n`) starts a new paragraph, and tabs become four spaces. A word
    /// longer than the line is broken by columns, never inside a character. ANSI-aware: escapes take no
    /// room, and a style still open at a break is reset at the end of the line and re-applied after the
    /// next line's indent, so indents and padding are never styled. A hyperlink (OSC 8) is zero width too, and
    /// one still open at a break is closed at the end of the line and opened again after the next line's indent,
    /// so every line of a wrapped link stays linked. Pure.
    let wrapIndented (initial: string) (subsequent: string) (width: int) (s: string) : string list =
        let lines = ResizeArray<string>()
        let active = ResizeArray<string>() // SGR sequences in effect since the last reset
        let pre = ResizeArray<string>() // non-SGR escapes seen before the line's first glyph
        let mutable link: string option = None // the OSC 8 sequence that opened the link in effect
        let sb = System.Text.StringBuilder()
        let mutable started = false
        let mutable used = 0

        let indent () = if lines.Count = 0 then initial else subsequent
        let room () = max 1 (width - display (indent ()))

        let start () =
            if not started then
                sb.Append(indent ()) |> ignore

                for a in active do
                    sb.Append a |> ignore

                // a link still open from the previous line is opened again, after the indent
                match link with
                | Some l -> sb.Append l |> ignore
                | None -> ()

                for p in pre do
                    sb.Append p |> ignore

                pre.Clear()
                started <- true

        let escape (e: string) =
            match linkTarget e with
            | Some target ->
                link <- (if target = "" then None else Some e)
                // not yet on a line: `start` writes the link in effect
                if started then sb.Append e |> ignore
            | None ->
                if isSgr e then
                    if isReset e then active.Clear() else active.Add e

                if started then sb.Append e |> ignore
                elif not (isSgr e) then pre.Add e

        let glyph (text: string) (w: int) =
            start ()
            sb.Append text |> ignore
            used <- used + w

        let endLine () =
            // a link open at the break is closed here and opened again on the next line
            if started && link.IsSome then
                sb.Append "\u001b]8;;\u001b\\" |> ignore

            if started && active.Count > 0 then
                sb.Append "\u001b[0m" |> ignore

            lines.Add(if started then sb.ToString() else "")
            sb.Clear() |> ignore
            pre.Clear()
            started <- false
            used <- 0

        let write (ts: Token list) =
            for t in ts do
                match t with
                | Escape e -> escape e
                | Glyph(text, w) -> glyph text w

        let escapesOf (ts: Token list) =
            for t in ts do
                match t with
                | Escape e -> escape e
                | Glyph _ -> ()

        let paragraphs = s.Replace("\t", "    ").Split('\n')

        for para in paragraphs do
            let para = para.TrimEnd('\r')
            let mutable pending: Token list = [] // spaces waiting for the next word
            let mutable atStart = true

            for seg in segments (tokenise para) do
                match seg with
                | Spaces ts when atStart ->
                    // leading indentation of the paragraph: kept, but never past the line
                    for t in ts do
                        match t with
                        | Escape e -> escape e
                        | Glyph(text, w) -> if used + w <= room () then glyph text w
                | Spaces ts -> pending <- pending @ ts
                | Word ts ->
                    let w = tokensWidth ts

                    if w = 0 then
                        // only escapes (e.g. a style opened at the start of a paragraph): no room needed
                        escapesOf ts
                    elif used + tokensWidth pending + w <= room () then
                        write pending
                        write ts
                    else
                        escapesOf pending

                        if started then
                            endLine ()

                        if w <= room () then
                            write ts
                        else
                            for t in ts do
                                match t with
                                | Escape e -> escape e
                                | Glyph(text, gw) ->
                                    if used > 0 && used + gw > room () then
                                        endLine ()

                                    glyph text gw

                    if w > 0 then
                        pending <- []
                        atStart <- false

            escapesOf pending
            endLine ()

        List.ofSeq lines

    /// Word-wrap text to `width` columns, returning the lines. See `wrapIndented`.
    let wrap (width: int) (s: string) : string list = wrapIndented "" "" width s
