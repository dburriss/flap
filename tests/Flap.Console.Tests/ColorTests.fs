module Flap.Console.Tests.ColorTests

open Xunit
open Flap.Console

[<Fact>]
let ``ansi256 foreground and background`` () =
    Assert.Equal("\u001b[38;5;208mx\u001b[0m", Style.render (Style.empty |> Style.fg (Ansi256 208uy)) "x")
    Assert.Equal("\u001b[48;5;0mx\u001b[0m", Style.render (Style.empty |> Style.bg (Ansi256 0uy)) "x")

[<Theory>]
[<InlineData("#ff8800", 255, 136, 0)>]
[<InlineData("ff8800", 255, 136, 0)>]
[<InlineData("#FF8800", 255, 136, 0)>]
[<InlineData("#f80", 255, 136, 0)>]
[<InlineData("000", 0, 0, 0)>]
let ``tryHex parses six and three digit hex`` (text: string, r: int, g: int, b: int) =
    Assert.Equal(Some(Rgb(byte r, byte g, byte b)), Color.tryHex text)

[<Theory>]
[<InlineData("")>]
[<InlineData("#")>]
[<InlineData("#ff88")>]
[<InlineData("#ff88000")>]
[<InlineData("#gg0000")>]
[<InlineData("##ff8800")>]
let ``tryHex rejects invalid input`` (text: string) = Assert.Equal(None, Color.tryHex text)

[<Fact>]
let ``tryName parses names in any case and spelling`` () =
    Assert.Equal(Some Red, Color.tryName "red")
    Assert.Equal(Some Red, Color.tryName "RED")
    Assert.Equal(Some BrightRed, Color.tryName "bright-red")
    Assert.Equal(Some BrightRed, Color.tryName "Bright Red")
    Assert.Equal(Some BrightRed, Color.tryName "brightred")
    Assert.Equal(Some BrightBlack, Color.tryName "grey")
    Assert.Equal(Some BrightBlack, Color.tryName "gray")
    Assert.Equal(None, Color.tryName "orange")

[<Fact>]
let ``tryParse accepts names hex and ansi256`` () =
    Assert.Equal(Some Cyan, Color.tryParse " cyan ")
    Assert.Equal(Some(Rgb(255uy, 136uy, 0uy)), Color.tryParse "#ff8800")
    Assert.Equal(Some(Ansi256 208uy), Color.tryParse "ansi256:208")
    Assert.Equal(Some(Ansi256 255uy), Color.tryParse "ANSI256:255")
    Assert.Equal(None, Color.tryParse "ansi256:256")
    Assert.Equal(None, Color.tryParse "ansi256:")
    Assert.Equal(None, Color.tryParse "nope")

[<Fact>]
let ``toRgb of palette indices`` () =
    Assert.Equal((0uy, 0uy, 0uy), Color.toRgb (Ansi256 16uy))
    Assert.Equal((255uy, 255uy, 255uy), Color.toRgb (Ansi256 231uy))
    Assert.Equal((255uy, 135uy, 0uy), Color.toRgb (Ansi256 208uy))
    Assert.Equal((8uy, 8uy, 8uy), Color.toRgb (Ansi256 232uy))
    Assert.Equal((238uy, 238uy, 238uy), Color.toRgb (Ansi256 255uy))
    Assert.Equal(Color.toRgb Red, Color.toRgb (Ansi256 1uy))
    Assert.Equal((1uy, 2uy, 3uy), Color.toRgb (Rgb(1uy, 2uy, 3uy)))

let private dg level c = Color.downgrade level c

[<Fact>]
let ``downgrade to truecolor changes nothing`` () =
    for c in [ Red; Ansi256 200uy; Rgb(1uy, 2uy, 3uy) ] do
        Assert.Equal(Some c, dg TrueColour c)

[<Fact>]
let ``downgrade to no colour drops the colour`` () =
    Assert.Equal(None, dg NoColour Red)
    Assert.Equal(None, dg NoColour (Rgb(1uy, 2uy, 3uy)))

[<Theory>]
[<InlineData(0, 0, 0, 16)>]
[<InlineData(255, 255, 255, 231)>]
[<InlineData(255, 0, 0, 196)>]
[<InlineData(0, 255, 0, 46)>]
[<InlineData(0, 0, 255, 21)>]
[<InlineData(255, 136, 0, 208)>]
[<InlineData(128, 128, 128, 244)>]
[<InlineData(8, 8, 8, 232)>]
[<InlineData(238, 238, 238, 255)>]
let ``rgb maps to the nearest 256 palette entry`` (r: int, g: int, b: int, expected: int) =
    Assert.Equal(Some(Ansi256(byte expected)), dg Colour256 (Rgb(byte r, byte g, byte b)))

[<Fact>]
let ``at 256 colours standard colours and palette indices pass through`` () =
    Assert.Equal(Some Red, dg Colour256 Red)
    Assert.Equal(Some(Ansi256 99uy), dg Colour256 (Ansi256 99uy))

[<Theory>]
[<InlineData(0, 0, 0, 0)>]
[<InlineData(200, 0, 0, 1)>]
[<InlineData(255, 136, 0, 3)>]
[<InlineData(128, 128, 128, 8)>]
[<InlineData(255, 0, 0, 9)>]
[<InlineData(0, 255, 0, 10)>]
[<InlineData(255, 255, 255, 15)>]
let ``rgb maps to the nearest of the 16 colours`` (r: int, g: int, b: int, index: int) =
    let all =
        [ Black; Red; Green; Yellow; Blue; Magenta; Cyan; White
          BrightBlack; BrightRed; BrightGreen; BrightYellow; BrightBlue; BrightMagenta; BrightCyan; BrightWhite ]

    Assert.Equal(Some(List.item index all), dg Colour16 (Rgb(byte r, byte g, byte b)))

[<Fact>]
let ``palette indices map to the 16 colours`` () =
    Assert.Equal(Some Red, dg Colour16 (Ansi256 1uy))
    Assert.Equal(Some BrightWhite, dg Colour16 (Ansi256 15uy))
    Assert.Equal(Some BrightWhite, dg Colour16 (Ansi256 231uy))
    Assert.Equal(Some Black, dg Colour16 (Ansi256 16uy))
    Assert.Equal(Some BrightRed, dg Colour16 (Ansi256 196uy))

[<Fact>]
let ``at 16 colours standard colours pass through`` () =
    Assert.Equal(Some BrightCyan, dg Colour16 BrightCyan)
