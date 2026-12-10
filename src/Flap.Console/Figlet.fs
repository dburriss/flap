namespace Flap.Console

/// A FIGlet font: the data of an `.flf` file. Build one with `Figlet.parse`, or use a bundled one
/// (`Figlet.standard`, `Figlet.small`, `Figlet.mini`, `Figlet.forTheme`).
type FigletFont =
    { /// A name for the font (the bundled fonts use their FIGlet names, `Figlet.parse` leaves it empty).
      FontName: string
      /// The number of lines of every glyph.
      FontHeight: int
      /// The number of lines from the top to the baseline (the rest are descenders).
      FontBaseline: int
      /// The longest line of any glyph, plus a margin, as the font declares it.
      FontMaxLength: int
      /// The character that prints as a space but is never smushed.
      FontHardblank: char
      /// The header's old layout: -1 full width, 0 fitting, above 0 smushing with rules 1 to 5 (bits 1 to 16).
      FontOldLayout: int
      /// The full layout bits, derived from the old layout when the header has none: bits 1, 2, 4, 8, 16 and
      /// 32 are the horizontal smushing rules 1 to 6, 64 is horizontal fitting and 128 is horizontal smushing.
      /// Neither 64 nor 128 means full width. Vertical bits (256 and up) are kept but not used.
      FontFullLayout: int
      /// The print direction the font asks for. Rendering is always left to right.
      FontRightToLeft: bool
      /// The comment lines of the file (authors and licence), joined with `\n`.
      FontComments: string
      /// The glyphs by code point, each as `FontHeight` rows of equal width, the hardblank still in place.
      FontGlyphs: Map<int, string list> }

/// How glyphs are brought together horizontally. Used qualified: `FigletMode.Smushing`.
[<RequireQualifiedAccess>]
type FigletMode =
    /// The font's own layout (its full layout bits). The default.
    | FontDefault
    /// Full width: glyphs keep their full width and do not touch.
    | FullWidth
    /// Fitting (kerning): glyphs are moved together until they touch.
    | Fitting
    /// Smushing: glyphs are moved together and overlap by one column where the font's rules (1 to 6) allow it,
    /// or by the universal rule (the later character wins) when the font has none.
    | Smushing

/// Options for `Figlet.renderWith` and `Figlet.renderInWith`. Build from `FigletOptions.defaults` and pipe in changes.
type FigletOptions =
    { FigletMode: FigletMode
      /// Where a banner sits in the width given to `renderIn`.
      FigletAlign: Align
      /// ASCII only: a font with non-ASCII glyphs is replaced by `Figlet.standard`.
      FigletAscii: bool }

module FigletOptions =

    /// The font's own layout, left aligned, any glyphs.
    let defaults : FigletOptions =
        { FigletMode = FigletMode.FontDefault
          FigletAlign = Left
          FigletAscii = false }

    /// Full width: no fitting.
    let fullWidth (o: FigletOptions) : FigletOptions = { o with FigletMode = FigletMode.FullWidth }
    /// Fitting (kerning).
    let fitting (o: FigletOptions) : FigletOptions = { o with FigletMode = FigletMode.Fitting }
    /// Smushing, with the rules of the font.
    let smushing (o: FigletOptions) : FigletOptions = { o with FigletMode = FigletMode.Smushing }
    /// The font's own layout (the default).
    let fontLayout (o: FigletOptions) : FigletOptions = { o with FigletMode = FigletMode.FontDefault }
    /// Where a banner sits in the width: `Left`, `Centre` or `Right`.
    let align (a: Align) (o: FigletOptions) : FigletOptions = { o with FigletAlign = a }
    /// ASCII only: a font with non-ASCII glyphs is replaced by `Figlet.standard`.
    let ascii (o: FigletOptions) : FigletOptions = { o with FigletAscii = true }

/// How a banner is coloured by `Figlet.renderStyled`. `None` leaves the text as it is. A `Themed` look uses the
/// theme's style for the element without its underline (an underline under every line of a banner is not wanted);
/// a `Fixed` look is used as given.
type FigletStyle =
    { /// The look of the letters.
      FigletText: TableLook option
      /// A second look the letters fade to from the top line to the bottom one (the look of the first line is
      /// `FigletText`). Used only when both looks have a foreground colour and the terminal shows more than 16
      /// colours; otherwise the text is the colour of `FigletText`.
      FigletGradient: TableLook option }

module FigletStyle =

    /// No styling.
    let empty : FigletStyle = { FigletText = None; FigletGradient = None }

    /// The letters in the theme's `Header` colour (without its underline).
    let themed : FigletStyle =
        { FigletText = Some(TableLook.Themed ThemeElement.Header)
          FigletGradient = None }

    /// `Header` fading to `Accent` from the top line to the bottom one.
    let themedGradient : FigletStyle =
        { themed with FigletGradient = Some(TableLook.Themed ThemeElement.Accent) }

    /// The letters with this look.
    let look (l: TableLook) (s: FigletStyle) : FigletStyle = { s with FigletText = Some l }
    /// The letters fade to this look from the top line to the bottom one.
    let gradient (l: TableLook) (s: FigletStyle) : FigletStyle = { s with FigletGradient = Some l }

/// FIGlet fonts and text drawn from them in large letters. Pure.
module Figlet =

    let private tryInt (s: string) : int option =
        let s = s.Trim()
        let neg = s.StartsWith("-", System.StringComparison.Ordinal)
        let digits = if neg then s.Substring 1 else s

        if digits = "" || not (digits |> Seq.forall (fun c -> c >= '0' && c <= '9')) || digits.Length > 9 then
            None
        else
            let v = digits |> Seq.fold (fun acc c -> acc * 10 + (int c - int '0')) 0
            Some(if neg then -v else v)

    // A character code of a tagged glyph: decimal, 0x hex or leading-0 octal, as FIGlet reads them.
    let private tryCode (s: string) : int option =
        let hexValue (c: char) =
            if c >= '0' && c <= '9' then Some(int c - int '0')
            elif c >= 'a' && c <= 'f' then Some(int c - int 'a' + 10)
            elif c >= 'A' && c <= 'F' then Some(int c - int 'A' + 10)
            else None

        let radix (digits: string) (r: int) =
            if digits = "" || digits.Length > 8 then
                None
            else
                digits
                |> Seq.fold
                    (fun acc c ->
                        match acc, hexValue c with
                        | Some a, Some d when d < r -> Some(a * r + d)
                        | _ -> None)
                    (Some 0)

        let neg = s.StartsWith("-", System.StringComparison.Ordinal)
        let body = if neg then s.Substring 1 else s

        let value =
            if body.StartsWith("0x", System.StringComparison.OrdinalIgnoreCase) then radix (body.Substring 2) 16
            elif body.Length > 1 && body.StartsWith("0", System.StringComparison.Ordinal) then radix (body.Substring 1) 8
            else radix body 10

        value |> Option.map (fun v -> if neg then -v else v)

    // The code points of the glyphs that follow the header, in the order a font file lists them.
    let private requiredCodes : int list =
        [ 32..126 ] @ [ 196; 214; 220; 228; 246; 252; 223 ]

    // One row of a glyph: whitespace after the end mark goes, then the run of end marks at the end of the row.
    let private cleanRow (line: string) : string =
        let t = line.TrimEnd(' ', '\t', '\r')

        if t = "" then
            ""
        else
            let mark = t.[t.Length - 1]
            let mutable stop = t.Length

            while stop > 0 && t.[stop - 1] = mark do
                stop <- stop - 1

            t.Substring(0, stop)

    let private evenRows (rows: string list) : string list =
        let w = rows |> List.fold (fun m r -> max m r.Length) 0
        rows |> List.map (fun r -> r.PadRight w)

    let private fullLayoutOf (old: int) (full: int option) : int =
        match full with
        | Some f -> f
        | None -> if old < 0 then 0 elif old = 0 then 64 else (old &&& 63) ||| 128

    let private badHeader =
        "not a FIGlet font: the first line must be a header such as 'flf2a$ 6 5 16 15 10' (signature 'flf2a', the hardblank, then height, baseline, maximum length, old layout and comment lines)"

    /// Read the text of an `.flf` file. The first line is the header (`flf2a$ height baseline maxLength
    /// oldLayout commentLines [printDirection [fullLayout [codetagCount]]]`, the character after `flf2a` is the
    /// hardblank), then the comment lines, then the glyphs for code points 32 to 126 and the seven German
    /// characters (196, 214, 220, 228, 246, 252, 223), then glyphs tagged with their code. Each glyph row ends
    /// with an end mark (`@`), doubled on a glyph's last row.
    ///
    /// Lenient: CRLF, trailing spaces, a byte order mark and a file that stops early are accepted; a glyph
    /// that is missing is simply not in the font (drawing falls back, see `render`). Only a bad header is an
    /// error. Pure.
    let parse (flf: string) : Result<FigletFont, string> =
        let text = (if flf.StartsWith("﻿", System.StringComparison.Ordinal) then flf.Substring 1 else flf)
        let lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')

        let header = if lines.Length > 0 then lines.[0].TrimEnd() else ""

        if not (header.StartsWith("flf2a", System.StringComparison.Ordinal)) || header.Length < 6 then
            Error badHeader
        else
            let tokens =
                header.Split([| ' '; '\t' |], System.StringSplitOptions.RemoveEmptyEntries)
                |> Array.map tryInt

            // The first token is "flf2a" plus the hardblank, so its number is None: the others are the numbers.
            let numbers = tokens |> Array.skip 1
            let hardblank = header.[5]

            let count = numbers |> Array.takeWhile Option.isSome |> Array.length

            if hardblank = ' ' || count < 5 then
                Error badHeader
            else
                let n i = (numbers.[i]).Value
                let height = n 0

                if height < 1 || height > 1000 then
                    Error badHeader
                else
                    let old = n 3
                    let commentCount = max 0 (n 4)
                    let rtl = count > 5 && n 5 = 1
                    let full = if count > 6 then Some(n 6) else None
                    let comments = lines |> Array.skip 1 |> Array.truncate commentCount |> Array.map (fun l -> l.TrimEnd())
                    let body = lines |> Array.skip (min lines.Length (1 + commentCount))

                    let readGlyph (at: int) : (string list * int) option =
                        if at + height <= body.Length then
                            Some(body.[at .. at + height - 1] |> Array.map cleanRow |> List.ofArray |> evenRows, at + height)
                        else
                            None

                    // The glyphs for the required codes, in order, until the file runs out.
                    let rec required (codes: int list) (at: int) (acc: (int * string list) list) =
                        match codes with
                        | [] -> List.rev acc, at
                        | code :: rest ->
                            match readGlyph at with
                            | Some(rows, next) -> required rest next ((code, rows) :: acc)
                            | None -> List.rev acc, body.Length

                    // Tagged glyphs: a line starting with the code (and maybe a name), then the rows.
                    let rec tagged (at: int) (acc: (int * string list) list) =
                        if at >= body.Length then
                            List.rev acc
                        elif body.[at].Trim() = "" then
                            tagged (at + 1) acc
                        else
                            let first =
                                body.[at].Trim().Split([| ' '; '\t' |], System.StringSplitOptions.RemoveEmptyEntries)
                                |> Array.tryHead

                            match first |> Option.bind tryCode with
                            | None -> List.rev acc
                            | Some code ->
                                match readGlyph (at + 1) with
                                | Some(rows, next) -> tagged next (if code >= 0 then (code, rows) :: acc else acc)
                                | None -> List.rev acc

                    let basic, next = required requiredCodes 0 []
                    let extra = tagged next []

                    Ok
                        { FontName = ""
                          FontHeight = height
                          FontBaseline = n 1
                          FontMaxLength = n 2
                          FontHardblank = hardblank
                          FontOldLayout = old
                          FontFullLayout = fullLayoutOf old full
                          FontRightToLeft = rtl
                          FontComments = String.concat "\n" comments
                          FontGlyphs = (basic @ extra) |> Map.ofList }

    /// Whether every glyph is ASCII (the hardblank, which prints as a space, does not count).
    let isAscii (font: FigletFont) : bool =
        font.FontGlyphs
        |> Map.forall (fun _ rows -> rows |> List.forall (fun r -> r |> Seq.forall (fun c -> int c < 128 || c = font.FontHardblank)))

    // The bundled fonts are parsed once. A font that failed to parse (it cannot: the tests parse each one) would be
    // empty rather than an exception.
    let private load (name: string) (text: string) : FigletFont =
        match parse text with
        | Ok f -> { f with FontName = name }
        | Error _ ->
            { FontName = name
              FontHeight = 1
              FontBaseline = 1
              FontMaxLength = 1
              FontHardblank = '$'
              FontOldLayout = -1
              FontFullLayout = 0
              FontRightToLeft = false
              FontComments = ""
              FontGlyphs = Map.empty }

    /// `standard`: the plain, heavy font of FIGlet, 6 lines high. The font for the `default` theme and for any
    /// theme that is not built in.
    let standard : FigletFont = load "standard" FigletData.standard
    /// `small`: a compact version of `standard`, 5 lines high, for narrow widths.
    let small : FigletFont = load "small" FigletData.small
    /// `mini`: the smallest, 4 lines high.
    let mini : FigletFont = load "mini" FigletData.mini
    /// `digital`: letters in `+-+` boxes, 3 lines high. The font for `cyberpunk`.
    let digital : FigletFont = load "digital" FigletData.digital
    /// `lean`: jagged, slanted strokes, 8 lines high. The font for `vampire`.
    let lean : FigletFont = load "lean" FigletData.lean
    /// `big`: clean, open letters, 8 lines high. The font for `winter`.
    let big : FigletFont = load "big" FigletData.big
    /// `script`: soft, joined letters, 7 lines high. The font for `coffee`.
    let script : FigletFont = load "script" FigletData.script
    /// `slant`: calm slanted letters, 6 lines high. The font for `sand`.
    let slant : FigletFont = load "slant" FigletData.slant
    /// `banner`: solid `#` blocks, 8 lines high. The font for `harvest`.
    let banner : FigletFont = load "banner" FigletData.banner

    /// Every bundled font, by name: `standard`, `small`, `mini`, `digital`, `lean`, `big`, `script`, `slant`, `banner`.
    let bundled : FigletFont list =
        [ standard; small; mini; digital; lean; big; script; slant; banner ]

    /// A bundled font by name, ignoring case.
    let tryFindFont (name: string) : FigletFont option =
        let n = name.Trim().ToLowerInvariant()
        bundled |> List.tryFind (fun f -> f.FontName = n)

    /// The font that suits a built-in theme, found by the theme's `Name` (ignoring case, like `Theme.tryFind`):
    /// `default` `standard`, `cyberpunk` `digital`, `winter` `big`, `vampire` `lean`, `coffee` `script`, `sand`
    /// `slant`, `harvest` `banner`, `smiley` `small`. A custom theme, or a name that is not built in, gets `standard`; it never
    /// throws. Pair a custom theme with a font of your own by passing the font to `renderThemedWith`.
    let forTheme (theme: Theme) : FigletFont =
        match theme.Name.Trim().ToLowerInvariant() with
        | "cyberpunk" -> digital
        | "winter" -> big
        | "vampire" -> lean
        | "coffee" -> script
        | "sand" -> slant
        | "harvest" -> banner
        | "smiley" -> small
        | _ -> standard

    // ---- layout ---------------------------------------------------------------------------------------

    // The layout as FIGlet's own "smush mode": bits 1 to 32 are rules 1 to 6, 64 fitting, 128 smushing, 0 full width.
    let private layoutBits (font: FigletFont) (mode: FigletMode) : int =
        match mode with
        | FigletMode.FontDefault -> font.FontFullLayout &&& 255
        | FigletMode.FullWidth -> 0
        | FigletMode.Fitting -> 64
        | FigletMode.Smushing -> 128 ||| (font.FontFullLayout &&& 63)

    let private hierarchy (c: char) : int =
        match c with
        | '|' -> 1
        | '/' | '\\' -> 2
        | '[' | ']' -> 3
        | '{' | '}' -> 4
        | '(' | ')' -> 5
        | '<' | '>' -> 6
        | _ -> 0

    // What two touching characters become when they are smushed, or None when they cannot overlap. The rules are
    // those of FIGlet: spaces give way, glyphs of width 1 never overlap, then universal smushing (no rule bits)
    // or rule 6 (hardblanks) and rules 1 to 5.
    let private smushPair (bits: int) (hardblank: char) (prevWidth: int) (curWidth: int) (l: char) (r: char) : char option =
        if l = ' ' then Some r
        elif r = ' ' then Some l
        elif prevWidth < 2 || curWidth < 2 then None
        elif bits &&& 128 = 0 then None
        elif bits &&& 63 = 0 then
            if l = hardblank then Some r
            elif r = hardblank then Some l
            else Some r
        elif bits &&& 32 <> 0 && l = hardblank && r = hardblank then
            Some l
        elif l = hardblank || r = hardblank then
            None
        else
            let rule1 = if bits &&& 1 <> 0 && l = r then Some l else None

            let rule2 () =
                if bits &&& 2 = 0 then None
                elif l = '_' && "|/\\[]{}()<>".IndexOf r >= 0 then Some r
                elif r = '_' && "|/\\[]{}()<>".IndexOf l >= 0 then Some l
                else None

            let rule3 () =
                if bits &&& 4 = 0 then None
                else
                    let cl, cr = hierarchy l, hierarchy r
                    if cl > 0 && cr > 0 && cl <> cr then Some(if cl < cr then r else l) else None

            let rule4 () =
                if bits &&& 8 = 0 then None
                else
                    match l, r with
                    | '[', ']' | ']', '[' | '{', '}' | '}', '{' | '(', ')' | ')', '(' -> Some '|'
                    | _ -> None

            let rule5 () =
                if bits &&& 16 = 0 then None
                else
                    match l, r with
                    | '/', '\\' -> Some '|'
                    | '\\', '/' -> Some 'Y'
                    | '>', '<' -> Some 'X'
                    | _ -> None

            rule1 |> Option.orElseWith rule2 |> Option.orElseWith rule3 |> Option.orElseWith rule4 |> Option.orElseWith rule5

    // The glyph of a code point: the font's own, else its `?`, else its space, else one blank column.
    let private glyphOf (font: FigletFont) (code: int) : string[] =
        let blank () = Array.create font.FontHeight " "

        match font.FontGlyphs.TryFind code with
        | Some rows -> Array.ofList rows
        | None ->
            match font.FontGlyphs.TryFind 63 with
            | Some rows -> Array.ofList rows
            | None ->
                match font.FontGlyphs.TryFind 32 with
                | Some rows -> Array.ofList rows
                | None -> blank ()

    // The code points of a line of text: a tab is a space and a surrogate pair is one code point.
    let private codesOf (line: string) : int list =
        let rec go (i: int) (acc: int list) =
            if i >= line.Length then
                List.rev acc
            else
                let c = line.[i]

                if int c >= 0xD800 && int c <= 0xDBFF && i + 1 < line.Length && int line.[i + 1] >= 0xDC00 && int line.[i + 1] <= 0xDFFF then
                    go (i + 2) ((0x10000 + ((int c - 0xD800) <<< 10) + (int line.[i + 1] - 0xDC00)) :: acc)
                else
                    go (i + 1) ((if c = '\t' then 32 else int c) :: acc)

        go 0 []

    // The rows of one line of text, FIGlet's algorithm: each glyph is moved left over the ones before it by the
    // largest amount every row allows, smushing the touching characters on the way. The hardblank is still in place.
    let private layoutRows (font: FigletFont) (bits: int) (codes: int list) : string[] =
        let h = font.FontHeight
        let hb = font.FontHardblank
        let nul = '\u0000'
        let mutable out : string[] = Array.create h ""
        let mutable prevWidth = 0

        for code in codes do
            let g = glyphOf font code
            let curWidth = g.[0].Length
            let outLen = out.[0].Length

            let amount =
                if bits = 0 then
                    0
                else
                    let mutable m = curWidth

                    for row in 0 .. h - 1 do
                        let o = out.[row]
                        let at (i: int) = if i < o.Length then o.[i] else nul
                        let mutable cb = o.Length

                        while cb > 0 && (at cb = nul || at cb = ' ') do
                            cb <- cb - 1

                        let ch1 = at cb
                        let gr = g.[row]
                        let mutable lb = 0

                        while lb < gr.Length && gr.[lb] = ' ' do
                            lb <- lb + 1

                        let ch2 = if lb < gr.Length then gr.[lb] else nul
                        let mutable amt = lb + outLen - 1 - cb

                        if ch1 = nul || ch1 = ' ' then amt <- amt + 1
                        elif ch2 <> nul && (smushPair bits hb prevWidth curWidth ch1 ch2).IsSome then amt <- amt + 1

                        m <- min m amt

                    max 0 m

            out <-
                out
                |> Array.mapi (fun row o ->
                    let cells = o.ToCharArray()
                    let gr = g.[row]

                    if cells.Length > 0 then
                        for k in 0 .. amount - 1 do
                            let col = max 0 (outLen - amount + k)

                            match smushPair bits hb prevWidth curWidth cells.[col] gr.[k] with
                            | Some c -> cells.[col] <- c
                            | None -> ()

                    System.String(cells) + gr.Substring amount)

            prevWidth <- curWidth

        out

    let private bannerRows (options: FigletOptions) (font: FigletFont) (line: string) : string list =
        let font = if options.FigletAscii && not (isAscii font) then standard else font
        let rows = layoutRows font (layoutBits font options.FigletMode) (codesOf line)
        rows |> Array.map (fun r -> r.Replace(font.FontHardblank, ' ')) |> List.ofArray

    // The lines of the text, with a final line break ignored.
    let private textLines (text: string) : string list =
        let ls = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n') |> List.ofArray

        match List.rev ls with
        | "" :: rest when not rest.IsEmpty -> List.rev rest
        | _ -> ls

    /// Draw `text` in large letters with these options: a block of `font.FontHeight` lines per line of text,
    /// stacked, left to right. A tab is a space. A character the font has no glyph for is drawn as the font's
    /// `?`, or its space. The hardblank prints as a space, so the output of an ASCII font is ASCII, and lines
    /// are not trimmed: every line of a banner is as wide as the banner. Empty text gives the empty string and
    /// an empty line in the text an empty banner (blank lines). `FigletMode` chooses how glyphs meet; the default is
    /// the font's own layout. Pure.
    let renderWith (options: FigletOptions) (font: FigletFont) (text: string) : string =
        if text = "" then
            ""
        else
            textLines text
            |> List.collect (fun line -> if line = "" then List.replicate font.FontHeight "" else bannerRows options font line)
            |> String.concat "\n"

    /// `renderWith FigletOptions.defaults`: the font's own layout.
    let render (font: FigletFont) (text: string) : string = renderWith FigletOptions.defaults font text

    // ---- width ----------------------------------------------------------------------------------------

    // The banners of a text drawn to a width, each as its rows, before alignment. A line of text becomes one banner
    // or, when it is too wide, several: words wrap onto lines, a word wider than the width is broken between letters,
    // and a line with a letter that is wider than the width on its own becomes plain text cut with `…`.
    let private banners (options: FigletOptions) (font: FigletFont) (width: int) (text: string) : string list list =
        let font = if options.FigletAscii && not (isAscii font) then standard else font
        let rowsOfCodes (codes: int list) : string list =
            layoutRows font (layoutBits font options.FigletMode) codes
            |> Array.map (fun r -> r.Replace(font.FontHardblank, ' '))
            |> List.ofArray

        let fits (codes: int list) = (rowsOfCodes codes).Head.Length <= width

        let line (l: string) : string list list =
            let codes = codesOf l
            let words = codes |> List.fold (fun (acc: int list list) c ->
                                    match acc with
                                    | cur :: rest when c <> 32 -> (cur @ [ c ]) :: rest
                                    | [] when c <> 32 -> [ [ c ] ]
                                    | _ when c = 32 -> [] :: acc
                                    | _ -> acc) []
                        |> List.rev
                        |> List.filter (fun w -> not w.IsEmpty)

            if fits codes then
                [ rowsOfCodes codes ]
            elif words.IsEmpty then
                [ List.replicate font.FontHeight "" ]
            elif codes |> List.exists (fun c -> not (fits [ c ])) then
                [ [ Width.truncate width (l.Replace('\t', ' ').Trim()) ] ]
            else
                let finished = ResizeArray<int list>()
                let mutable current : int list = []

                let flush () =
                    if not current.IsEmpty then
                        finished.Add current
                        current <- []

                for word in words do
                    let candidate = if current.IsEmpty then word else current @ [ 32 ] @ word

                    if fits candidate then
                        current <- candidate
                    else
                        flush ()

                        if fits word then
                            current <- word
                        else
                            for c in word do
                                if fits (current @ [ c ]) then
                                    current <- current @ [ c ]
                                else
                                    flush ()
                                    current <- [ c ]

                flush ()
                finished |> Seq.map rowsOfCodes |> List.ofSeq

        if width < 1 || text = "" then [] else textLines text |> List.collect line

    let private alignRows (align: Align) (width: int) (rows: string list) : string list =
        match align with
        | Left -> rows
        | _ -> Block.padTo align width (String.concat "\n" rows) |> Block.lines

    /// Draw `text` in large letters inside `width` columns, with these options. A line of text that is wider
    /// than the width wraps between words, and between letters when a word alone is too wide; a glyph is never
    /// split. Each banner is aligned in the width with `Block.padTo` (`FigletOptions.align`; the default `Left`
    /// leaves lines as they are). When a letter alone is wider than the width the line cannot be drawn: it is
    /// written as plain text cut with `…` to the width instead (one line, so not `FontHeight` lines). A width
    /// below 1 or empty text gives the empty string. No line is ever wider than `width`. Pure.
    let renderInWith (options: FigletOptions) (font: FigletFont) (width: int) (text: string) : string =
        banners options font width text
        |> List.collect (alignRows options.FigletAlign width)
        |> String.concat "\n"

    /// `renderInWith FigletOptions.defaults`.
    let renderIn (font: FigletFont) (width: int) (text: string) : string =
        renderInWith FigletOptions.defaults font width text

    // ---- colour ---------------------------------------------------------------------------------------

    let private lookStyle (theme: Theme) (level: ColourLevel) (look: TableLook option) : Style option =
        match look with
        | None -> None
        | Some(TableLook.Fixed s) -> Some s
        | Some(TableLook.Themed e) ->
            Some { Theme.styleOf e (Theme.downgrade level theme) with Underline = false }

    // The style of line `row` of a banner `height` lines high.
    let private lineStyles (style: FigletStyle) (theme: Theme) (level: ColourLevel) (height: int) : Style option list =
        let solid = lookStyle theme level style.FigletText
        let colourful = level = TrueColour || level = Colour256

        // The colours of the gradient come from the theme as it is, not as the level shows it.
        let ends =
            match lookStyle theme TrueColour style.FigletText, lookStyle theme TrueColour style.FigletGradient with
            | Some a, Some b when colourful ->
                match a.Fg, b.Fg with
                | Some ca, Some cb -> Some(a, Color.toRgb ca, Color.toRgb cb)
                | _ -> None
            | _ -> None

        match ends with
        | None -> List.replicate height solid
        | Some(a, (r1, g1, b1), (r2, g2, b2)) ->
            let mix (x: byte) (y: byte) (t: float) = byte (int (float x + (float y - float x) * t + 0.5))

            [ for row in 0 .. height - 1 ->
                  let t = if height <= 1 then 0.0 else float row / float (height - 1)
                  Some { a with Fg = Some(Rgb(mix r1 r2 t, mix g1 g2 t, mix b1 b2 t)) } ]

    let private paintRows (style: FigletStyle) (theme: Theme) (level: ColourLevel) (rows: string list) : string list =
        List.zip rows (lineStyles style theme level rows.Length)
        |> List.map (fun (row, s) ->
            match s with
            | Some s when row <> "" -> Style.renderAt level s row
            | _ -> row)

    /// `renderInWith`, coloured for a terminal at `level` (themes are converted to it). Layout is decided on
    /// plain text and alignment padding is not painted, so widths never change with colour and at `NoColour`
    /// the result equals `renderInWith`. Each line is painted on its own and its style closed at the end.
    let renderStyledInWith
        (options: FigletOptions)
        (style: FigletStyle)
        (theme: Theme)
        (level: ColourLevel)
        (font: FigletFont)
        (width: int)
        (text: string)
        : string =
        banners options font width text
        |> List.collect (fun rows ->
            let painted = paintRows style theme level rows

            match options.FigletAlign with
            | Left -> painted
            | a -> painted |> List.map (Width.pad a width))
        |> String.concat "\n"

    /// `renderStyledInWith FigletOptions.defaults`.
    let renderStyledIn (style: FigletStyle) (theme: Theme) (level: ColourLevel) (font: FigletFont) (width: int) (text: string) : string =
        renderStyledInWith FigletOptions.defaults style theme level font width text

    /// `render`, coloured. No wrapping: every line of text is one banner of its natural width.
    let renderStyled (style: FigletStyle) (theme: Theme) (level: ColourLevel) (font: FigletFont) (text: string) : string =
        renderStyledInWith FigletOptions.defaults style theme level font System.Int32.MaxValue text

    /// `renderStyled FigletStyle.themed theme level font`: the letters in the theme's `Header` colour.
    let renderThemedWith (font: FigletFont) (theme: Theme) (level: ColourLevel) (text: string) : string =
        renderStyled FigletStyle.themed theme level font text

    /// `renderThemedWith (forTheme theme)`: the theme's own font in the theme's own colours.
    let renderThemed (theme: Theme) (level: ColourLevel) (text: string) : string =
        renderThemedWith (forTheme theme) theme level text

    /// `renderThemedWith`, wrapped to `width`.
    let renderThemedInWith (font: FigletFont) (theme: Theme) (level: ColourLevel) (width: int) (text: string) : string =
        renderStyledIn FigletStyle.themed theme level font width text

    /// `renderThemedInWith (forTheme theme)`.
    let renderThemedIn (theme: Theme) (level: ColourLevel) (width: int) (text: string) : string =
        renderThemedInWith (forTheme theme) theme level width text
