module Flap.Console.Tests.FigletWidthTests

open System.Text.RegularExpressions
open Xunit
open Flap.Console

let private split (s: string) = s.Split('\n') |> List.ofArray
let private plain (s: string) = Width.stripAnsi s
let private levels = [ NoColour; Colour16; Colour256; TrueColour ]

// A font of height 2 where every letter is 2 wide ("X." over ".."), a space is 1 wide and layout is full width.
let private letters : FigletFont =
    let glyph c = if c = 32 then [ "$"; "$" ] else [ string (char c) + "."; ".." ]

    let rows =
        ([ 32..126 ] @ [ 196; 214; 220; 228; 246; 252; 223 ])
        |> List.collect (fun c ->
            let g = glyph c
            g |> List.mapi (fun i r -> if i = g.Length - 1 then r + "@@" else r + "@"))

    match Figlet.parse (String.concat "\n" ("flf2a$ 2 1 4 -1 0" :: rows)) with
    | Ok f -> f
    | Error e -> failwith e

let private fits (w: int) (s: string) =
    for l in split s do
        Assert.True(Width.display l <= w, sprintf "line '%s' is wider than %d" l w)

// ---- wrapping ---------------------------------------------------------------------------------------

[<Fact>]
let ``a banner that fits is the same as render`` () =
    Assert.Equal(Figlet.render letters "AB CD", Figlet.renderIn letters 9 "AB CD")
    Assert.Equal(Figlet.render Figlet.standard "Hi  you ", Figlet.renderIn Figlet.standard 200 "Hi  you ")

[<Fact>]
let ``a wide banner wraps between words`` () =
    Assert.Equal<string list>([ "A.B."; "...."; "C.D."; "...." ], split (Figlet.renderIn letters 8 "AB CD"))
    Assert.Equal<string list>([ "A.B."; "...."; "C.D."; "...."; "E."; ".." ], split (Figlet.renderIn letters 6 "AB CD E"))

[<Fact>]
let ``a word that is too wide breaks between letters`` () =
    Assert.Equal<string list>([ "A.B."; "...."; "C.D."; "...."; "E."; ".." ], split (Figlet.renderIn letters 4 "ABCDE"))
    Assert.Equal<string list>([ "A."; ".."; "B."; ".." ], split (Figlet.renderIn letters 2 "AB"))

[<Fact>]
let ``a long word follows the words before it onto the line they fit on`` () =
    // "A" then "BCDEF": B..F do not fit after A on the first line, so they start the next.
    let out = split (Figlet.renderIn letters 6 "A BCDEF")
    Assert.Equal<string list>([ "A."; ".."; "B.C.D."; "......"; "E.F."; "...." ], out)

[<Fact>]
let ``each line of a multi-line text wraps on its own`` () =
    Assert.Equal<string list>([ "A."; ".."; "B."; ".." ], split (Figlet.renderIn letters 4 "A\nB"))

[<Fact>]
let ``spaces between wrapped words are dropped`` () =
    Assert.Equal<string list>([ "A."; ".."; "B."; ".." ], split (Figlet.renderIn letters 3 "A   B"))

[<Fact>]
let ``a letter wider than the width gives plain text cut with an ellipsis`` () =
    Assert.Equal("…", Figlet.renderIn letters 1 "ABC")
    Assert.Equal("Hi…", Figlet.renderIn Figlet.standard 3 "Hi there")

[<Fact>]
let ``a width below 1 or empty text gives the empty string`` () =
    Assert.Equal("", Figlet.renderIn letters 0 "A")
    Assert.Equal("", Figlet.renderIn letters -3 "A")
    Assert.Equal("", Figlet.renderIn letters 10 "")

[<Fact>]
let ``a line of only spaces is a blank banner`` () =
    Assert.Equal<string list>([ ""; "" ], split (Figlet.renderIn letters 1 "   "))

// ---- alignment ----------------------------------------------------------------------------------------

[<Fact>]
let ``banners are aligned in the width`` () =
    let draw a = Figlet.renderInWith (FigletOptions.defaults |> FigletOptions.align a) letters 6 "A"
    Assert.Equal<string list>([ "A."; ".." ], split (draw Left))
    Assert.Equal<string list>([ "    A."; "    .." ], split (draw Right))
    Assert.Equal<string list>([ "  A.  "; "  ..  " ], split (draw Centre))

[<Fact>]
let ``each wrapped banner is aligned on its own`` () =
    let draw = Figlet.renderInWith (FigletOptions.defaults |> FigletOptions.align Right) letters 6 "AB CDE"
    Assert.Equal<string list>([ "  A.B."; "  ...."; "C.D.E."; "......" ], split draw)

// ---- property: never wider than the width ---------------------------------------------------------------

let private lcg (seed: int) =
    let mutable s = uint32 seed

    fun () ->
        s <- s * 1664525u + 1013904223u
        float (s >>> 8) / float (1u <<< 24)

[<Fact>]
let ``no line is wider than the width and a banner has the font's height`` () =
    let rnd = lcg 7
    let alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 .,!?-_/\\|()[]{}<>~@#$%^&*+=\t"

    let modes =
        [ FigletMode.FontDefault; FigletMode.FullWidth; FigletMode.Fitting; FigletMode.Smushing ]

    let aligns = [ Left; Centre; Right ]

    for f in Figlet.bundled do
        let widest =
            f.FontGlyphs |> Map.toSeq |> Seq.map (fun (_, rows) -> rows.Head.Length) |> Seq.max

        for i in 1..120 do
            let length = int (rnd () * 40.0)
            let text = System.String [| for _ in 1..length -> alphabet.[int (rnd () * float alphabet.Length)] |]
            let width = 1 + int (rnd () * 90.0)
            let mode = modes.[int (rnd () * 4.0)]
            let align = aligns.[int (rnd () * 3.0)]
            let options = { FigletOptions.defaults with FigletMode = mode; FigletAlign = align }
            let out = Figlet.renderInWith options f width text

            for l in split out do
                Assert.True(Width.display l <= width, sprintf "%s '%s' at %d: '%s'" f.FontName text width l)

            // with room for any glyph, every banner is complete
            if width >= widest && out <> "" then
                Assert.Equal(0, (split out).Length % f.FontHeight)

[<Fact>]
let ``a banner is never wider than the width in any bundled font at any width`` () =
    for f in Figlet.bundled do
        for w in 1..60 do
            fits w (Figlet.renderIn f w "Flap console 42")

// ---- composing ------------------------------------------------------------------------------------------

[<Fact>]
let ``a banner is a block that nests in a panel, a region and a grid cell`` () =
    let banner w = Figlet.renderIn Figlet.small w "Hi"

    let panel = Panel.contentWith banner |> Panel.title "T" |> Panel.width 30
    let p = Panel.render panel 40
    fits 30 p

    for l in split (banner 26) do
        Assert.Contains(l.TrimEnd(), p)

    let region =
        Region.row 2 [ Region.leaf "a" (RegionSize.Fixed 12) banner; Region.leaf "b" RegionSize.Fill (fun _ -> "text") ]

    fits 40 (Region.render region 40)

    let grid = Block.grid GridOptions.defaults [ banner 12; banner 12 ] 26
    fits 26 grid

    let block = Block.joinH Top 2 [ banner 12; "x" ]
    Assert.Equal(5, Block.height block)

// ---- ASCII ----------------------------------------------------------------------------------------------

[<Fact>]
let ``the ascii option keeps wrapped output ASCII`` () =
    let wide =
        let rows =
            ([ 32..126 ] @ [ 196; 214; 220; 228; 246; 252; 223 ])
            |> List.collect (fun c -> [ "é@"; "é@@" ])

        match Figlet.parse (String.concat "\n" ("flf2a$ 2 1 4 -1 0" :: rows)) with
        | Ok f -> f
        | Error e -> failwith e

    let out = Figlet.renderInWith (FigletOptions.defaults |> FigletOptions.ascii) wide 30 "Hello there"

    for c in out do
        Assert.True(c = '\n' || int c < 127)
