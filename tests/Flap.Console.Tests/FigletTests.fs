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
    Assert.Equal<string list>([ "standard"; "digital"; "big"; "lean"; "script"; "slant"; "banner" ], fonts)
    Assert.Equal(7, fonts |> List.distinct |> List.length)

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
