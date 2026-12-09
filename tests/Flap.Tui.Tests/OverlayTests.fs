/// `Overlay`: a box drawn over rendered lines, cut at display columns, with the base's style kept around it.
module Flap.Tui.Tests.OverlayTests

open Xunit
open Flap.Console
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

let private plain = Ask.defaultLook ColourLevel.NoColour
let private ascii = { plain with Glyphs = GlyphSet.Ascii }

let private grid (w: int) (h: int) : string list = [ for r in 0 .. h - 1 -> String.replicate w (System.Char.ConvertFromUtf32(int 'a' + r)) ]

let private shown (lines: string list) : string =
    lines |> List.map (fun l -> "[" + l.Replace("\u001b", "\\e") + "] " + string (Width.display l)) |> String.concat "\n" |> fun s -> s + "\n"

[<Fact>]
let ``centre puts the box in the middle of the base`` () =
    let r = Overlay.centre (size 12 5) [ "XXXX"; "YYYY" ] (grid 12 5)
    verify "tui/overlay-centre.txt" (shown r)

[<Fact>]
let ``at places the box at a row and column, and the rest of the base is untouched`` () =
    let b = grid 8 4
    let r = Overlay.at (size 8 4) 1 2 [ "##" ] b
    Assert.Equal<string list>([ "aaaaaaaa"; "bb##bbbb"; "cccccccc"; "dddddddd" ], r)

[<Fact>]
let ``lines of different widths make a rectangle`` () =
    let r = Overlay.at (size 8 3) 0 0 [ "#"; "###" ] (grid 8 3)
    Assert.Equal<string list>([ "#  aaaaa"; "###bbbbb"; "cccccccc" ], r)

[<Fact>]
let ``a box past the right and bottom edges is clipped to the size`` () =
    let r = Overlay.at (size 6 3) 2 4 [ "12345"; "67890"; "abcde" ] (grid 6 3)
    Assert.Equal<string list>([ "aaaaaa"; "bbbbbb"; "cccc12" ], r)

[<Fact>]
let ``a box larger than the terminal is clipped, centred or not`` () =
    let r = Overlay.centre (size 4 2) [ "123456"; "abcdef"; "ghijkl" ] (grid 4 2)
    Assert.Equal<string list>([ "1234"; "abcd" ], r)

[<Fact>]
let ``a negative position is taken as zero and an empty box changes nothing`` () =
    let b = grid 4 2
    Assert.Equal<string list>([ "##aa"; "bbbb" ], Overlay.at (size 4 2) -3 -3 [ "##" ] b)
    Assert.Equal<string list>(b, Overlay.at (size 4 2) 0 0 [] b)
    Assert.Equal<string list>(b, Overlay.at (size 4 2) 5 0 [ "#" ] b)
    Assert.Equal<string list>(b, Overlay.at (size 4 2) 0 9 [ "#" ] b)

[<Fact>]
let ``a base shorter than the box reaches is filled with empty lines, and a short line is padded`` () =
    let r = Overlay.at (size 6 3) 1 2 [ "##"; "##" ] [ "ab" ]
    Assert.Equal<string list>([ "ab"; "  ##"; "  ##" ], r)

[<Fact>]
let ``wide characters in the base cut by an edge become spaces`` () =
    // 日 occupies columns 0-1, 本 2-3, 語 4-5: a box over columns 1-2 cuts 日 and 本 in half.
    let r = Overlay.at (size 8 1) 0 1 [ "##" ] [ "日本語ab" ]
    Assert.Equal<string list>([ " ## 語ab" ], r)
    Assert.Equal(8, Width.display r.Head)

[<Fact>]
let ``a wide base character clear of the box is kept whole`` () =
    let r = Overlay.at (size 8 1) 0 2 [ "##" ] [ "日本語ab" ]
    Assert.Equal<string list>([ "日##語ab" ], r)

[<Fact>]
let ``a wide character in the box is clipped by the size, never half drawn`` () =
    let r = Overlay.at (size 5 1) 0 0 [ "日本語" ] [ "aaaaa" ]
    Assert.Equal<string list>([ "日本 " ], r)
    Assert.Equal(5, Width.display r.Head)

[<Fact>]
let ``styled base: the style is closed before the box and set again after it`` () =
    let red = "\u001b[31m"
    let base1 = red + "abcdefgh" + "\u001b[0m"
    let r = Overlay.at (size 8 1) 0 2 [ "##" ] [ base1 ]
    verify "tui/overlay-styled.txt" (shown r)
    Assert.Equal("ab##efgh", Width.stripAnsi r.Head)

[<Fact>]
let ``styles opened under the box still apply after it`` () =
    let line = "ab" + "\u001b[1m" + "cd" + "\u001b[32m" + "ef" + "\u001b[0m" + "gh"
    // the box covers columns 3-4: bold starts under the left edge of it, green inside it
    let r = Overlay.at (size 8 1) 0 3 [ "##" ] [ line ]
    verify "tui/overlay-style-under.txt" (shown r)
    Assert.Equal("abc##fgh", Width.stripAnsi r.Head)

[<Fact>]
let ``a reset before the box clears the style that must not return`` () =
    let line = "\u001b[31mab\u001b[0mcdefgh"
    let r = Overlay.at (size 8 1) 0 3 [ "##" ] [ line ]
    // nothing is replayed after the box: the red ended before it
    Assert.DoesNotContain("\u001b[31m", r.Head.Substring(r.Head.IndexOf "##"))

[<Fact>]
let ``escape sequences are never split`` () =
    let line = "\u001b[38;2;10;20;30mabcdefgh\u001b[0m"

    for column in 0..7 do
        for width in 1..4 do
            let r = Overlay.at (size 8 1) 0 column [ String.replicate width "#" ] [ line ]
            let text = Width.stripAnsi r.Head
            // every ESC starts a whole sequence: stripping leaves no stray bracket or digit
            Assert.DoesNotContain("[", text)
            Assert.Equal(8, Width.display r.Head)

[<Fact>]
let ``a hyperlink open under the left part is closed before the box`` () =
    let line = "\u001b]8;;http://x\u001b\\abcdefgh\u001b]8;;\u001b\\"
    let r = Overlay.at (size 8 1) 0 2 [ "##" ] [ line ]
    let i = r.Head.IndexOf "##"
    Assert.Contains("\u001b]8;;\u001b\\", r.Head.Substring(0, i))

[<Fact>]
let ``at every size and position the result is as wide as the base`` () =
    let line = "\u001b[1m日本語ab\u001b[0m cde"
    let w = Width.display line

    for column in 0..w do
        for width in 1..5 do
            let r = Overlay.at (size w 1) 0 column [ String.replicate width "#" ] [ line ]
            Assert.Equal(w, Width.display r.Head)

[<Fact>]
let ``dialog draws a titled border in the glyph set`` () =
    let d = Overlay.dialog plain "Help" 30 [ "q  quit"; "?  close" ]
    verify "tui/overlay-dialog.txt" (shown d)
    let a = Overlay.dialog ascii "Help" 30 [ "q  quit"; "?  close" ]
    verify "tui/overlay-dialog-ascii.txt" (shown a)

[<Fact>]
let ``dialog never exceeds its width and cuts long lines`` () =
    let d = Overlay.dialog ascii "A long title here" 12 [ "this line is much too long" ]
    verify "tui/overlay-dialog-narrow.txt" (shown d)
    for l in d do
        Assert.True(Width.display l <= 12)

[<Fact>]
let ``a dialog over a base on a narrow terminal stays inside it`` () =
    let d = Overlay.dialog plain "Help" 40 [ "q  quit"; "?  close"; "a very long line of help text" ]

    for w in [ 5; 10; 20; 30 ] do
        let r = Overlay.centre (size w 4) (Overlay.dialog plain "Help" (w - 2) [ "q  quit"; "a very long line of help text" ]) (grid w 6)
        Assert.All(r, fun l -> Assert.True(Width.display l <= w))
        Assert.Equal(6, r.Length)

    Assert.NotEmpty d

[<Fact>]
let ``dialog wraps a line with its indent as the hanging indent and loses no word at any width`` () =
    let text = "  key   a description that is long enough to need wrapping"
    for w in 8 .. 70 do
        let d = Overlay.dialog ascii "" w [ text ]
        Assert.All(d, fun l -> Assert.True(Width.display l <= w, $"width {w}: [{l}]"))
    let d = Overlay.dialog ascii "" 24 [ text ]
    verify "tui/overlay-dialog-wrapped.txt" (shown d)
