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
    /// `slant`, `harvest` `banner`. A custom theme, or a name that is not built in, gets `standard`; it never
    /// throws. Pair a custom theme with a font of your own by passing the font to `renderThemedWith`.
    let forTheme (theme: Theme) : FigletFont =
        match theme.Name.Trim().ToLowerInvariant() with
        | "cyberpunk" -> digital
        | "winter" -> big
        | "vampire" -> lean
        | "coffee" -> script
        | "sand" -> slant
        | "harvest" -> banner
        | _ -> standard
