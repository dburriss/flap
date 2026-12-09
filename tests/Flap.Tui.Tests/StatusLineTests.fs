/// `StatusLine`: padding, truncation, dropped hints and the theme's style. Plain looks are compared as text; one
/// coloured case checks the style is the theme's, made inverse.
module Flap.Tui.Tests.StatusLineTests

open Xunit
open Flap.Console
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

let private plain = Ask.defaultLook ColourLevel.NoColour
let private ascii = { plain with Glyphs = GlyphSet.Ascii }
let private colour = Ask.defaultLook ColourLevel.Colour16
let private hints = [ "q quit"; "? help"; "/ filter"; "Tab focus" ]

let private line (look: Look) (width: int) (left: string) (h: string list) =
    StatusLine.view look ThemeElement.Info width left h

[<Fact>]
let ``widths sweep: always exactly the width, hints right-aligned and dropped from the end`` () =
    let rows =
        [ for w in [ 0; 1; 2; 5; 12; 20; 30; 40; 50; 60 ] ->
              let l = line plain w "status | table" hints
              string w + " [" + l + "] " + string (Width.display l) ]

    for w in [ 1; 2; 5; 12; 20; 30; 40; 50; 60 ] do
        Assert.Equal(w, Width.display (line plain w "status | table" hints))

    verify "tui/statusline-sweep.txt" (String.concat "\n" rows + "\n")

[<Fact>]
let ``a width below 1 is an empty line`` () =
    Assert.Equal("", line plain 0 "x" hints)
    Assert.Equal("", line plain -3 "x" hints)

[<Fact>]
let ``no hints pads the text to the width`` () =
    Assert.Equal(" ready     ", line plain 11 "ready" [])

[<Fact>]
let ``text that does not fit is cut with the glyph set's ellipsis`` () =
    Assert.Equal(" abcdefg… ", line plain 10 "abcdefghijkl" hints)
    Assert.Equal(" abcdefg... ", line ascii 12 "abcdefghijkl" hints)

[<Fact>]
let ``the highest priority hints are the ones kept`` () =
    Assert.Equal(" ok    q quit ", line plain 14 "ok" hints)
    Assert.Equal(" ok  q quit  ? help ", line plain 20 "ok" hints)

[<Fact>]
let ``wide characters are measured in columns`` () =
    let l = line plain 18 "日本語" [ "q 終了" ]
    Assert.Equal(18, Width.display l)
    Assert.Equal(" 日本語    q 終了 ", l)

[<Fact>]
let ``the band is the theme's style for the element, inverse`` () =
    let expected = Style.renderAt colour.Level (Style.inverse (Theme.styleOf ThemeElement.Header colour.Theme)) " hi  "
    Assert.Equal(expected, StatusLine.view colour ThemeElement.Header 5 "hi" [])
    Assert.Contains("\u001b[", expected)
