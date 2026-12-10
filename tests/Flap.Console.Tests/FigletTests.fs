module Flap.Console.Tests.FigletTests

open Xunit
open Flap.Console

// ---- helpers ----------------------------------------------------------------------------------------

/// The text of a tiny font of height 2 where each glyph is made by `glyph code` (rows without end marks).
let private fontText (header: string) (comments: string list) (nl: string) (glyph: int -> string list) (codes: int list) =
    let rows =
        codes
        |> List.collect (fun c ->
            let g = glyph c
            g |> List.mapi (fun i r -> if i = g.Length - 1 then r + "@@" else r + "@"))

    String.concat nl ([ header ] @ comments @ rows) + nl

let private basicCodes = [ 32..126 ] @ [ 196; 214; 220; 228; 246; 252; 223 ]

let private unwrap (r: Result<FigletFont, string>) =
    match r with
    | Ok f -> f
    | Error e -> failwithf "parse failed: %s" e

let private tiny =
    fontText "flf2a$ 2 1 4 -1 2" [ "A tiny font"; "by nobody" ] "\n"
        (fun c -> if c = 32 then [ "$$"; "$$" ] else [ string (char c); "_" + string (char c) ])
        basicCodes

// ---- parser -----------------------------------------------------------------------------------------

[<Fact>]
let ``parse reads the header, the comments and the glyphs`` () =
    let f = unwrap (Figlet.parse tiny)
    Assert.Equal(2, f.FontHeight)
    Assert.Equal(1, f.FontBaseline)
    Assert.Equal(4, f.FontMaxLength)
    Assert.Equal('$', f.FontHardblank)
    Assert.Equal(-1, f.FontOldLayout)
    Assert.Equal(0, f.FontFullLayout)
    Assert.False(f.FontRightToLeft)
    Assert.Equal("A tiny font\nby nobody", f.FontComments)
    Assert.Equal<string list>([ "A "; "_A" ], f.FontGlyphs.[int 'A'])
    Assert.Equal<string list>([ "$$"; "$$" ], f.FontGlyphs.[32])
    Assert.Equal(102, f.FontGlyphs.Count)

[<Fact>]
let ``parse accepts CRLF and trailing spaces`` () =
    let crlf = (fontText "flf2a$ 2 1 4 -1 2" [ "c1"; "c2" ] "  \r\n" (fun c -> [ string (char c); "_" ]) basicCodes)
    let f = unwrap (Figlet.parse crlf)
    Assert.Equal<string list>([ "A"; "_" ], f.FontGlyphs.[int 'A'])
    Assert.Equal("c1\nc2", f.FontComments)

[<Fact>]
let ``parse accepts a byte order mark`` () =
    Assert.True((Figlet.parse ("﻿" + tiny)) |> Result.isOk)

[<Fact>]
let ``a bad header is an error that says what is expected`` () =
    for bad in [ ""; "hello"; "flf2a"; "flf2a$ x 1 4 0 0"; "flf2a$ 2 1 4"; "flf2a$ 0 1 4 0 0"; "flf2a  2 1 4 0 0" ] do
        match Figlet.parse bad with
        | Error e -> Assert.Contains("flf2a", e)
        | Ok _ -> failwithf "'%s' should not parse" bad

[<Fact>]
let ``a font that stops early keeps the glyphs it has`` () =
    let short = fontText "flf2a$ 2 1 4 -1 0" [] "\n" (fun c -> [ string (char c); "_" ]) [ 32..70 ]
    let f = unwrap (Figlet.parse short)
    Assert.Equal(39, f.FontGlyphs.Count)
    Assert.True(f.FontGlyphs.ContainsKey(int 'F'))
    Assert.False(f.FontGlyphs.ContainsKey(int 'G'))

[<Fact>]
let ``comment lines are skipped and counted from the header`` () =
    let f = unwrap (Figlet.parse (fontText "flf2a$ 2 1 4 -1 3" [ "a"; "b"; "c" ] "\n" (fun c -> [ "x"; "y" ]) basicCodes))
    Assert.Equal("a\nb\nc", f.FontComments)
    Assert.Equal(102, f.FontGlyphs.Count)

[<Fact>]
let ``a glyph ends at the end mark whatever it is and double marks end the last row`` () =
    let text =
        fontText "flf2a$ 2 1 4 -1 0" [] "\n" (fun c -> [ "ab"; "cd" ]) [ 32 ]
        |> fun t -> t.Replace("@", "#")

    let f = unwrap (Figlet.parse text)
    Assert.Equal<string list>([ "ab"; "cd" ], f.FontGlyphs.[32])

[<Fact>]
let ``the hardblank is whatever the header says and stays in the glyphs`` () =
    let text = fontText "flf2a# 2 1 4 -1 0" [] "\n" (fun c -> [ "a#b"; "c" ]) [ 32 ]
    let f = unwrap (Figlet.parse text)
    Assert.Equal('#', f.FontHardblank)
    Assert.Equal<string list>([ "a#b"; "c  " ], f.FontGlyphs.[32])

[<Fact>]
let ``rows of a glyph are padded to the same width`` () =
    let f = unwrap (Figlet.parse (fontText "flf2a$ 2 1 4 -1 0" [] "\n" (fun _ -> [ "abc"; "d" ]) [ 32 ]))
    Assert.Equal<string list>([ "abc"; "d  " ], f.FontGlyphs.[32])

[<Fact>]
let ``the layout is read from the full layout, else derived from the old layout`` () =
    let layout header = (unwrap (Figlet.parse (fontText header [] "\n" (fun _ -> [ "a"; "b" ]) [ 32 ]))).FontFullLayout
    Assert.Equal(24463, layout "flf2a$ 2 1 4 15 0 0 24463")
    Assert.Equal(0, layout "flf2a$ 2 1 4 -1 0")
    Assert.Equal(64, layout "flf2a$ 2 1 4 0 0")
    Assert.Equal(128 + 3, layout "flf2a$ 2 1 4 3 0")
    Assert.Equal(128 + 63, layout "flf2a$ 2 1 4 63 0 0")

[<Fact>]
let ``print direction is read`` () =
    let f = unwrap (Figlet.parse (fontText "flf2a$ 2 1 4 0 0 1" [] "\n" (fun _ -> [ "a"; "b" ]) [ 32 ]))
    Assert.True(f.FontRightToLeft)

[<Fact>]
let ``tagged glyphs after the basic ones are read by code`` () =
    let basic = fontText "flf2a$ 2 1 4 -1 0" [] "\n" (fun c -> [ string (char c); "_" ]) basicCodes
    let text = basic + "0x263A  SMILE\nS@\n_@@\n300 A-ring\nR@\n_@@\n"
    let f = unwrap (Figlet.parse text)
    Assert.Equal<string list>([ "S"; "_" ], f.FontGlyphs.[0x263A])
    Assert.Equal<string list>([ "R"; "_" ], f.FontGlyphs.[300])
    Assert.Equal(104, f.FontGlyphs.Count)

// ---- bundled fonts ----------------------------------------------------------------------------------

[<Fact>]
let ``every bundled font parses completely`` () =
    Assert.Equal(9, Figlet.bundled.Length)

    for f in Figlet.bundled do
        Assert.True(f.FontHeight >= 3, f.FontName)
        Assert.Equal(102, f.FontGlyphs.Count)
        Assert.True(Figlet.isAscii f, f.FontName)
        Assert.Contains("Trimmed to ASCII", f.FontComments)

        for rows in f.FontGlyphs |> Map.toList |> List.map snd do
            Assert.Equal(f.FontHeight, rows.Length)

[<Fact>]
let ``the bundled fonts have the heights of their FIGlet originals`` () =
    let heights = Figlet.bundled |> List.map (fun f -> f.FontName, f.FontHeight)

    Assert.Equal<(string * int) list>(
        [ "standard", 6; "small", 5; "mini", 4; "digital", 3; "lean", 8; "big", 8; "script", 7; "slant", 6; "banner", 8 ],
        heights
    )

[<Fact>]
let ``forTheme gives each built-in theme its own font`` () =
    let fonts = Theme.all |> List.map (fun t -> (Figlet.forTheme t).FontName)
    Assert.Equal<string list>([ "standard"; "digital"; "big"; "lean"; "script"; "slant"; "banner"; "small" ], fonts)
    Assert.Equal(8, fonts |> List.distinct |> List.length)

[<Fact>]
let ``forTheme is standard for a custom theme or an unknown name and ignores case`` () =
    Assert.Equal("standard", (Figlet.forTheme (Theme.create "mine" Background.Dark)).FontName)
    Assert.Equal("standard", (Figlet.forTheme Theme.plain).FontName)
    Assert.Equal("standard", (Figlet.forTheme (Theme.rename "" Theme.winter)).FontName)
    Assert.Equal("big", (Figlet.forTheme (Theme.rename "WINTER" Theme.winter)).FontName)
    Assert.Equal("big", (Figlet.forTheme (Theme.rename " Winter " Theme.plain)).FontName)

[<Fact>]
let ``tryFindFont finds a bundled font by name`` () =
    Assert.Equal(Some Figlet.slant, Figlet.tryFindFont "SLANT")
    Assert.Equal(None, Figlet.tryFindFont "nope")

[<Fact>]
let ``isAscii is false for a font with a non-ASCII glyph`` () =
    let f = unwrap (Figlet.parse (fontText "flf2a$ 2 1 4 -1 0" [] "\n" (fun _ -> [ "é"; "b" ]) [ 32 ]))
    Assert.False(Figlet.isAscii f)

// ---- layout rules -----------------------------------------------------------------------------------

/// A font of height 1 where `A` is "a" + l and `B` is r + "b", every other glyph "zz", with these layout bits.
let private ruleFont (full: int) (l: char) (r: char) : FigletFont =
    let glyph c =
        match c with
        | 65 -> [ "a" + string l ]
        | 66 -> [ string r + "b" ]
        | 32 -> [ " " ]
        | _ -> [ "zz" ]

    unwrap (Figlet.parse (fontText (sprintf "flf2a$ 1 1 4 0 0 0 %d" full) [] "\n" glyph basicCodes))

let private joinAB (full: int) (l: char) (r: char) (mode: FigletMode) =
    let font = ruleFont full l r
    (Figlet.renderWith { FigletOptions.defaults with FigletMode = mode } font "AB").TrimEnd()

// The expected strings were checked against the real figlet tool on fonts built the same way.
[<Fact>]
let ``smushing rule 1 joins equal characters`` () =
    Assert.Equal("axb", joinAB (128 + 1) 'x' 'x' FigletMode.FontDefault)
    Assert.Equal("axyb", joinAB (128 + 1) 'x' 'y' FigletMode.FontDefault)

[<Fact>]
let ``smushing rule 2 lets a line be replaced by a bracket or a slash`` () =
    Assert.Equal("a|b", joinAB (128 + 2) '_' '|' FigletMode.FontDefault)
    Assert.Equal("a|b", joinAB (128 + 2) '|' '_' FigletMode.FontDefault)
    Assert.Equal("a__b", joinAB (128 + 2) '_' '_' FigletMode.FontDefault)
    Assert.Equal("a_xb", joinAB (128 + 2) '_' 'x' FigletMode.FontDefault)

[<Fact>]
let ``smushing rule 3 keeps the character of the higher class`` () =
    Assert.Equal("a[b", joinAB (128 + 4) '/' '[' FigletMode.FontDefault)
    Assert.Equal("a(b", joinAB (128 + 4) '(' '{' FigletMode.FontDefault)
    Assert.Equal("a/b", joinAB (128 + 4) '|' '/' FigletMode.FontDefault)
    Assert.Equal("a>b", joinAB (128 + 4) '>' '(' FigletMode.FontDefault)
    Assert.Equal("a/\\b", joinAB (128 + 4) '/' '\\' FigletMode.FontDefault)

[<Fact>]
let ``smushing rule 4 turns a pair of opposite brackets into a bar`` () =
    Assert.Equal("a|b", joinAB (128 + 8) '[' ']' FigletMode.FontDefault)
    Assert.Equal("a|b", joinAB (128 + 8) '}' '{' FigletMode.FontDefault)
    Assert.Equal("a[}b", joinAB (128 + 8) '[' '}' FigletMode.FontDefault)

[<Fact>]
let ``smushing rule 5 turns a slash pair into a bar, Y or X`` () =
    Assert.Equal("a|b", joinAB (128 + 16) '/' '\\' FigletMode.FontDefault)
    Assert.Equal("aYb", joinAB (128 + 16) '\\' '/' FigletMode.FontDefault)
    Assert.Equal("aXb", joinAB (128 + 16) '>' '<' FigletMode.FontDefault)
    Assert.Equal("a<>b", joinAB (128 + 16) '<' '>' FigletMode.FontDefault)

[<Fact>]
let ``smushing rule 6 joins two hardblanks and keeps one apart from anything else`` () =
    Assert.Equal("a b", joinAB (128 + 32) '$' '$' FigletMode.FontDefault)
    Assert.Equal("a xb", joinAB (128 + 32) '$' 'x' FigletMode.FontDefault)

[<Fact>]
let ``without rules smushing is universal and the later character wins`` () =
    Assert.Equal("ayb", joinAB 128 'x' 'y' FigletMode.FontDefault)
    Assert.Equal("ayb", joinAB 128 '$' 'y' FigletMode.FontDefault)
    Assert.Equal("axb", joinAB 128 'x' '$' FigletMode.FontDefault)

[<Fact>]
let ``fitting moves glyphs together until they touch`` () =
    let f = ruleFont 64 'x' 'y'
    Assert.Equal("axyb", (Figlet.render f "AB").TrimEnd())

[<Fact>]
let ``full width keeps every glyph whole`` () =
    let f = ruleFont (128 + 1) 'x' 'x'
    Assert.Equal("axxb", (Figlet.renderWith (FigletOptions.defaults |> FigletOptions.fullWidth) f "AB").TrimEnd())

[<Fact>]
let ``the layout mode overrides the font's own layout`` () =
    let f = ruleFont 0 'x' 'x' // full width
    let draw o = (Figlet.renderWith o f "AB").TrimEnd()
    Assert.Equal("axxb", draw FigletOptions.defaults)
    Assert.Equal("axxb", draw (FigletOptions.defaults |> FigletOptions.fitting))
    Assert.Equal("axb", draw (FigletOptions.defaults |> FigletOptions.smushing))
    let smush = ruleFont (128 + 1) 'x' 'x'
    Assert.Equal("axb", (Figlet.render smush "AB").TrimEnd())
    Assert.Equal("axxb", (Figlet.renderWith (FigletOptions.defaults |> FigletOptions.fullWidth) smush "AB").TrimEnd())
    Assert.Equal("axb", (Figlet.renderWith (FigletOptions.defaults |> FigletOptions.fullWidth |> FigletOptions.fontLayout) smush "AB").TrimEnd())

[<Fact>]
let ``glyphs one column wide never overlap`` () =
    let glyph c = if c = 65 || c = 66 then [ "x" ] else [ "zz" ]
    let f = unwrap (Figlet.parse (fontText "flf2a$ 1 1 4 0 0 0 129" [] "\n" glyph basicCodes))
    Assert.Equal("xx", Figlet.render f "AB")

// ---- text ---------------------------------------------------------------------------------------------

let private fontOf (glyph: int -> string list) =
    unwrap (Figlet.parse (fontText "flf2a$ 2 1 4 -1 0" [] "\n" glyph basicCodes))

let private letters =
    fontOf (fun c -> if c = 32 then [ "$"; "$" ] elif c = 63 then [ "??"; "??" ] else [ string (char c) + "."; ".." ])

[<Fact>]
let ``render gives font height lines`` () =
    Assert.Equal<string list>([ "A.B."; "...." ], (Figlet.render letters "AB").Split('\n') |> List.ofArray)

[<Fact>]
let ``multi-line text gives one banner per line, stacked`` () =
    let lines = (Figlet.render letters "A\nB\r\nC").Split('\n') |> List.ofArray
    Assert.Equal<string list>([ "A."; ".."; "B."; ".."; "C."; ".." ], lines)

[<Fact>]
let ``a final line break adds no banner but an empty line in the middle does`` () =
    Assert.Equal(Figlet.render letters "A", Figlet.render letters "A\n")
    Assert.Equal<string list>([ "A."; ".."; ""; ""; "B."; ".." ], (Figlet.render letters "A\n\nB").Split('\n') |> List.ofArray)

[<Fact>]
let ``empty text is the empty string`` () =
    Assert.Equal("", Figlet.render letters "")
    Assert.Equal("", Figlet.render Figlet.standard "")

[<Fact>]
let ``a character without a glyph is drawn as the font's question mark`` () =
    // 'A' (65) is in the font; code 0x2603 is not. Control characters are not drawn.
    Assert.Equal("A.??", (Figlet.render letters "A☃").Split('\n').[0])
    Assert.Equal("A.??", (Figlet.render letters "A\u0001").Split('\n').[0])

[<Fact>]
let ``a surrogate pair is one unknown character`` () =
    Assert.Equal("??", (Figlet.render letters "😀").Split('\n').[0])

[<Fact>]
let ``without a question mark an unknown character is the space glyph, and without that one blank column`` () =
    // a font that stops before '?' (63)
    let short = unwrap (Figlet.parse (fontText "flf2a$ 2 1 4 -1 0" [] "\n" (fun c -> if c = 32 then [ "_"; "_" ] else [ "x"; "y" ]) [ 32..62 ]))
    Assert.Equal("_", (Figlet.render short "☃").Split('\n').[0])
    let bare = unwrap (Figlet.parse (fontText "flf2a$ 2 1 4 -1 0" [] "\n" (fun _ -> [ "x"; "y" ]) []))
    Assert.Equal<string list>([ " "; " " ], (Figlet.render bare "A").Split('\n') |> List.ofArray)

[<Fact>]
let ``a tab is drawn as a space`` () =
    Assert.Equal(Figlet.render Figlet.standard "a b", Figlet.render Figlet.standard "a\tb")

[<Fact>]
let ``the hardblank prints as a space`` () =
    let f = fontOf (fun c -> if c = 65 then [ "a$"; "$b" ] else [ "zz"; "zz" ])
    Assert.Equal<string list>([ "a "; " b" ], (Figlet.render f "A").Split('\n') |> List.ofArray)

[<Fact>]
let ``lines are not trimmed, so a banner is a rectangle`` () =
    for f in Figlet.bundled do
        let lines = (Figlet.render f "Hi, you").Split('\n')
        let w = lines.[0].Length
        Assert.Equal(f.FontHeight, lines.Length)
        for l in lines do
            Assert.Equal(w, l.Length)

[<Fact>]
let ``the plain output of every bundled font is ASCII`` () =
    for f in Figlet.bundled do
        let s = Figlet.render f "The quick brown fox, 123 ~!@#$%^&*()[]{}<>/\\|_ ÄÖÜäöüß"

        for c in s do
            Assert.True(c = '\n' || (int c >= 32 && int c < 127), sprintf "%s: %c" f.FontName c)

[<Fact>]
let ``the ascii option replaces a font with non-ASCII glyphs by standard`` () =
    let wide = fontOf (fun c -> if c = 65 then [ "é"; "é" ] else [ "zz"; "zz" ])
    let ascii = FigletOptions.defaults |> FigletOptions.ascii
    Assert.Equal("é", (Figlet.render wide "A").Split('\n').[0])
    Assert.Equal(Figlet.render Figlet.standard "A", Figlet.renderWith ascii wide "A")
    // an ASCII font is left alone
    Assert.Equal(Figlet.render Figlet.slant "A", Figlet.renderWith ascii Figlet.slant "A")

[<Fact>]
let ``the German characters have glyphs in the bundled fonts`` () =
    for f in Figlet.bundled do
        if f.FontName = "digital" then
            // drawn without the marks, to keep the font ASCII
            Assert.Equal(Figlet.render f "A", Figlet.render f "Ä")
        else
            Assert.NotEqual<string>(Figlet.render f "A", Figlet.render f "Ä")
