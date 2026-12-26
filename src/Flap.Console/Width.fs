namespace Flap.Console

/// Horizontal alignment of text inside a fixed-width cell.
type Align =
    | Left
    | Right
    | Centre

/// Pure, ANSI-aware display-width helpers. Widths are measured in terminal columns, not `String.Length`.
/// Text is split into extended grapheme clusters (UAX #29) and each cluster is one unit: a ZWJ emoji
/// sequence (👩‍💻), a flag (🇳🇱), an emoji with a skin tone or a variation selector, a letter with combining
/// marks and a Hangul syllable are each measured, truncated and wrapped whole. A cluster is two columns when
/// its first character is East Asian Wide or Fullwidth or has emoji presentation (or when VS16, a skin tone or
/// a ZWJ sequence makes it an emoji), zero for control, combining and zero-width characters, and one
/// otherwise. Escape sequences count as 0: CSI colours, OSC hyperlinks (ended by BEL or `ESC \`), and DCS,
/// APC, SOS and PM strings (ended by `ESC \`), which carry sixel and kitty images whole. The
/// tables come from Unicode 17.0.0 (`scripts/gen-width-tables.fsx`). Uses no `System.Globalization`, so it is
/// Native AOT and Fable friendly.
module Width =

    type private Token =
        | Escape of string
        | Glyph of text: string * width: int

    /// Whether East Asian Ambiguous characters (`°`, `±`, box drawing, Greek and Cyrillic letters...) are two
    /// columns wide. False by default, as in most terminals; set it for a terminal configured for East Asian
    /// text (for example a CJK locale in xterm or iTerm2 with "ambiguous characters are double width").
    /// `Terminal.system` and `Terminal.stderr` set it from `FLAP_AMBIGUOUS_WIDE=1`.
    let mutable ambiguousWide = false

    // ---- table lookups: binary search over the generated flat arrays ----

    // `lo, hi` pairs
    let private inPairs (t: int[]) (cp: int) : bool =
        let mutable lo = 0
        let mutable hi = t.Length / 2 - 1
        let mutable found = false

        while not found && lo <= hi do
            let mid = (lo + hi) >>> 1

            if cp < t.[2 * mid] then hi <- mid - 1
            elif cp > t.[2 * mid + 1] then lo <- mid + 1
            else found <- true

        found

    // `lo, hi, class` triples: the class of `cp`, or 0
    let private classIn (t: int[]) (cp: int) : int =
        let mutable lo = 0
        let mutable hi = t.Length / 3 - 1
        let mutable result = 0

        while result = 0 && lo <= hi do
            let mid = (lo + hi) >>> 1

            if cp < t.[3 * mid] then hi <- mid - 1
            elif cp > t.[3 * mid + 1] then lo <- mid + 1
            else result <- t.[3 * mid + 2]

        result

    // Grapheme_Cluster_Break classes, as numbered in WidthData.gcb (0 is Other).
    [<Literal>]
    let private CR = 1

    [<Literal>]
    let private LF = 2

    [<Literal>]
    let private Control = 3

    [<Literal>]
    let private Extend = 4

    [<Literal>]
    let private ZWJ = 5

    [<Literal>]
    let private RI = 6

    [<Literal>]
    let private Prepend = 7

    [<Literal>]
    let private SpacingMark = 8

    [<Literal>]
    let private L = 9

    [<Literal>]
    let private V = 10

    [<Literal>]
    let private T = 11

    [<Literal>]
    let private LV = 12

    [<Literal>]
    let private LVT = 13

    let private gcbOf (cp: int) : int =
        if cp >= 0x20 && cp < 0x7F then 0 else classIn WidthData.gcb cp

    let private isExtPict (cp: int) : bool = cp >= 0xA9 && inPairs WidthData.extPict cp

    // The code point at `i`, reading a surrogate pair as one. A lone surrogate is itself.
    let private cpAt (s: string) (i: int) : int =
        let c = int s.[i]

        if c >= 0xD800 && c <= 0xDBFF && i + 1 < s.Length then
            let d = int s.[i + 1]

            if d >= 0xDC00 && d <= 0xDFFF then
                0x10000 + ((c - 0xD800) <<< 10) + (d - 0xDC00)
            else
                c
        else
            c

    let private cpLen (cp: int) : int = if cp >= 0x10000 then 2 else 1

    // Where the extended grapheme cluster that starts at `i` ends (UAX #29: GB3 to GB13 and GB999).
    let private clusterEnd (s: string) (i: int) : int =
        let n = s.Length
        let first = cpAt s i
        let mutable j = i + cpLen first
        let mutable prev = gcbOf first
        let mutable riCount = if prev = RI then 1 else 0
        // GB11: 1 after an Extended_Pictographic (and Extend*), 2 after its ZWJ
        let mutable pict = if isExtPict first then 1 else 0
        // GB9c: 1 after a conjunct consonant (and Extend/Linker*), 2 once a Linker has been seen
        let mutable conjunct = if first >= 0x900 && classIn WidthData.incb first = 2 then 1 else 0
        let mutable go = true

        while go && j < n do
            let cp = cpAt s j
            let cur = gcbOf cp

            let incb = if cp >= 0x300 then classIn WidthData.incb cp else 0

            let joins =
                if prev = CR && cur = LF then true
                elif prev = Control || prev = CR || prev = LF then false
                elif cur = Control || cur = CR || cur = LF then false
                elif prev = L && (cur = L || cur = V || cur = LV || cur = LVT) then true
                elif (prev = LV || prev = V) && (cur = V || cur = T) then true
                elif (prev = LVT || prev = T) && cur = T then true
                elif cur = Extend || cur = ZWJ || cur = SpacingMark then true
                elif prev = Prepend then true
                elif conjunct = 2 && incb = 2 then true
                elif pict = 2 && isExtPict cp then true
                elif prev = RI && cur = RI && riCount % 2 = 1 then true
                else false

            if not joins then
                go <- false
            else
                riCount <- if cur = RI then riCount + 1 else 0

                pict <-
                    if isExtPict cp then 1
                    elif cur = Extend && pict = 1 then 1
                    elif cur = ZWJ && pict = 1 then 2
                    else 0

                conjunct <-
                    if incb = 2 then 1
                    elif conjunct >= 1 && incb = 1 then 2
                    elif conjunct >= 1 && incb = 3 then conjunct
                    else 0

                prev <- cur
                j <- j + cpLen cp

        j

    // The columns of one code point on its own.
    let private codePointWidth (amb: bool) (cp: int) : int =
        if cp < 32 || (cp >= 0x7F && cp < 0xA0) then 0
        elif cp < 0x300 then
            // fast path: nothing below U+0300 is zero or double width, and only a few are ambiguous
            if amb && cp >= 0xA1 && inPairs WidthData.ambiguous cp then 2 else 1
        elif inPairs WidthData.zero cp then 0
        elif inPairs WidthData.wide cp || inPairs WidthData.emojiPresentation cp then 2
        elif cp >= 0x1F1E6 && cp <= 0x1F1FF then 2 // a regional indicator on its own is drawn as a letter box
        elif amb && inPairs WidthData.ambiguous cp then 2
        else 1

    let private isModifier (cp: int) = cp >= 0x1F3FB && cp <= 0x1F3FF

    // The columns of the cluster s.[i .. j-1].
    let private clusterWidth (amb: bool) (s: string) (i: int) (j: int) : int =
        let first = cpAt s i
        let baseW = codePointWidth amb first
        let firstLen = cpLen first

        if j - i = firstLen then
            baseW
        elif baseW = 0 then
            0
        else
            let mutable vs15 = false
            let mutable vs16 = false
            let mutable modifier = false
            let mutable zwjPict = false
            let mutable k = i + firstLen
            let mutable afterZwj = false

            while k < j do
                let cp = cpAt s k

                if cp = 0xFE0F then vs16 <- true
                elif cp = 0xFE0E then vs15 <- true
                elif isModifier cp then modifier <- true

                if afterZwj && isExtPict cp then zwjPict <- true
                afterZwj <- cp = 0x200D
                k <- k + cpLen cp

            let variation = (vs15 || vs16) && inPairs WidthData.variationBases first

            if variation && vs16 then 2
            elif variation && vs15 then 1
            elif zwjPict || modifier then max baseW 2
            else baseW

    // Where a control string whose body starts at `from` ends: just after `ESC \` (or BEL, when `bel`). One
    // that never ends runs to the end of the text, as a terminal would treat it.
    let internal stringEnd (bel: bool) (s: string) (from: int) : int =
        let n = s.Length
        let mutable j = from
        let mutable stop = -1

        while stop < 0 && j < n do
            if bel && s.[j] = '\u0007' then stop <- j + 1
            elif s.[j] = '\u001b' && j + 1 < n && s.[j + 1] = '\\' then stop <- j + 2
            else j <- j + 1

        if stop < 0 then n else stop

    // Whether `ESC c` starts a control string ended only by `ESC \`: DCS (`P`, which carries sixel images), APC
    // (`_`, kitty images), SOS (`X`) and PM (`^`).
    let internal isStringIntroducer (c: char) = c = 'P' || c = '_' || c = 'X' || c = '^'

    // Where the escape sequence that starts at `i` (`s.[i]` is ESC) ends.
    let private escapeEnd (s: string) (i: int) : int =
        let n = s.Length

        if i + 1 < n && s.[i + 1] = ']' then
            // An OSC sequence (a hyperlink, a title...) ends at BEL or ESC \.
            stringEnd true s (i + 2)
        elif i + 1 < n && isStringIntroducer s.[i + 1] then
            // An image (sixel or kitty) and the like: its payload is not text.
            stringEnd false s (i + 2)
        elif i + 1 < n && s.[i + 1] = '[' then
            let mutable j = i + 2

            while j < n && not (s.[j] >= '@' && s.[j] <= '~') do
                j <- j + 1

            if j < n then j + 1 else n
        else
            i + 1

    // Splits a string into escape sequences (zero width) and grapheme clusters.
    let private tokenise (s: string) : Token list =
        let n = s.Length
        let acc = ResizeArray<Token>()
        let mutable i = 0

        while i < n do
            if s.[i] = '\u001b' then
                let stop = escapeEnd s i
                acc.Add(Escape(s.Substring(i, stop - i)))
                i <- stop
            else
                let stop = clusterEnd s i
                acc.Add(Glyph(s.Substring(i, stop - i), clusterWidth ambiguousWide s i stop))
                i <- stop

        List.ofSeq acc

    /// Remove ANSI escape sequences, leaving only the visible text.
    let stripAnsi (s: string) : string =
        if s.IndexOf '\u001b' < 0 then
            s
        else
            let n = s.Length
            let sb = System.Text.StringBuilder(n)
            let mutable i = 0

            while i < n do
                if s.[i] = '\u001b' then
                    i <- escapeEnd s i
                else
                    let mutable j = i + 1

                    while j < n && s.[j] <> '\u001b' do
                        j <- j + 1

                    sb.Append(s.Substring(i, j - i)) |> ignore
                    i <- j

            sb.ToString()

    /// Like `display`, with East Asian Ambiguous characters one column (`false`) or two (`true`) whatever
    /// `ambiguousWide` says, for a terminal you know or for tests.
    let displayAmbiguous (ambiguous: bool) (s: string) : int =
        let n = s.Length
        let mutable i = 0
        let mutable total = 0

        while i < n do
            let c = int s.[i]

            if c = 0x1B then
                i <- escapeEnd s i
            elif c >= 0x20 && c < 0x7F && (i + 1 >= n || int s.[i + 1] < 0x300) then
                // an ASCII letter followed by something below U+0300 is a cluster of its own
                total <- total + 1
                i <- i + 1
            else
                let stop = clusterEnd s i
                total <- total + clusterWidth ambiguous s i stop
                i <- stop

        total

    /// The number of terminal columns the text occupies. ANSI escape sequences are ignored. Allocation-free:
    /// printable ASCII is counted without segmenting, everything else a cluster at a time.
    let display (s: string) : int = displayAmbiguous ambiguousWide s

    /// Split text into extended grapheme clusters (UAX #29), as strings. An ANSI escape sequence is returned
    /// whole, as an element of its own, and is never split. `String.concat "" (Width.graphemes s) = s`.
    let graphemes (s: string) : string list =
        tokenise s
        |> List.map (fun t ->
            match t with
            | Escape e -> e
            | Glyph(text, _) -> text)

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

    /// The longest start of the text that fits in `maxWidth` columns, cut between grapheme clusters (never
    /// inside a ZWJ sequence, a flag, a character with its combining marks...) and with no ellipsis. Escape
    /// sequences met before the cut are kept. See `truncate` to mark the cut.
    let takeColumns (maxWidth: int) (s: string) : string =
        let sb = System.Text.StringBuilder()
        let mutable used = 0
        let mutable full = false

        for t in tokenise s do
            match t with
            | Escape e -> sb.Append e |> ignore
            | Glyph(text, w) ->
                if not full then
                    if used + w <= maxWidth then
                        sb.Append text |> ignore
                        used <- used + w
                    else
                        full <- true

        sb.ToString()

    /// The longest end of the plain text that fits in `maxWidth` columns, cut between grapheme clusters: for
    /// showing the end of what is being typed. Escape sequences are dropped.
    let takeEndColumns (maxWidth: int) (s: string) : string =
        let mutable used = 0
        let mutable full = false
        let parts = ResizeArray<string>()

        for t in List.rev (tokenise s) do
            match t with
            | Escape _ -> ()
            | Glyph(text, w) ->
                if not full then
                    if used + w <= maxWidth then
                        parts.Insert(0, text)
                        used <- used + w
                    else
                        full <- true

        String.concat "" parts

    /// The part of the text in the columns from `start` (zero-based) for `width` columns: for scrolling a long
    /// line sideways. Cut between grapheme clusters; a wide cluster (CJK, an emoji) that only half fits at either
    /// edge becomes a space, so the result is never wider than `width`. Colour and hyperlink escapes are all kept,
    /// also those before `start` and after the end, so a style or link opened before the cut still applies and
    /// one closed after it is still closed. An image (DCS, APC, SOS, PM) is kept only when it starts inside the
    /// columns. A negative `start` counts as 0; a `width` under 1, or a `start` past the end, gives "". Tabs are
    /// zero width here: expand them first (`expandTabs`).
    let sliceColumns (start: int) (width: int) (s: string) : string =
        let start = max 0 start
        let stop = start + width

        if width < 1 || display s <= start then
            ""
        else
            let sb = System.Text.StringBuilder()
            let mutable col = 0

            for t in tokenise s do
                match t with
                | Escape e ->
                    let image = e.Length >= 2 && isStringIntroducer e.[1]

                    if not image || (col >= start && col < stop) then
                        sb.Append e |> ignore
                | Glyph(text, w) ->
                    if col >= start && col + w <= stop && (w > 0 || col < stop) then
                        sb.Append text |> ignore
                    elif col < stop && col + w > start then
                        sb.Append(String.replicate (min (col + w) stop - max col start) " ") |> ignore

                    col <- col + w

            sb.ToString()

    /// Tabs replaced by spaces up to the next tab stop, every `tabWidth` columns (a `tabWidth` under 1 counts as
    /// 1). Columns are display columns, so wide characters count two and escapes nothing; a line break starts the
    /// count again. Text with no tab is returned as it is.
    let expandTabs (tabWidth: int) (s: string) : string =
        if s.IndexOf '\t' < 0 then
            s
        else
            let tabWidth = max 1 tabWidth
            let sb = System.Text.StringBuilder()
            let mutable col = 0

            for t in tokenise s do
                match t with
                | Escape e -> sb.Append e |> ignore
                | Glyph("\t", _) ->
                    let n = tabWidth - col % tabWidth
                    sb.Append(String.replicate n " ") |> ignore
                    col <- col + n
                | Glyph(text, w) ->
                    sb.Append text |> ignore
                    col <- if text.IndexOf '\n' >= 0 then 0 else col + w

            sb.ToString()

    /// The text without its last grapheme cluster (a whole emoji sequence, a letter and its marks): what
    /// Backspace should delete. The empty string for the empty string.
    let dropLastGrapheme (s: string) : string =
        match List.rev (tokenise s) with
        | [] -> ""
        | last :: rest ->
            let keep = rest |> List.rev |> List.map (fun t -> match t with Escape e -> e | Glyph(text, _) -> text)
            ignore last
            String.concat "" keep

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
