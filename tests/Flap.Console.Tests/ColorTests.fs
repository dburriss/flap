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
