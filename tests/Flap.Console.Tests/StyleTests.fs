module Flap.Console.Tests.StyleTests

open Xunit
open Flap.Console

let private e = "\u001b["
let private reset = "\u001b[0m"

let private fgOf c = Style.empty |> Style.fg c

[<Theory>]
[<InlineData(0, "30")>]
[<InlineData(1, "31")>]
[<InlineData(2, "32")>]
[<InlineData(3, "33")>]
[<InlineData(4, "34")>]
[<InlineData(5, "35")>]
[<InlineData(6, "36")>]
[<InlineData(7, "37")>]
let ``standard foreground colours`` (i: int, code: string) =
    let c = [ Black; Red; Green; Yellow; Blue; Magenta; Cyan; White ] |> List.item i
    Assert.Equal(e + code + "mx" + reset, Style.render (fgOf c) "x")

[<Fact>]
let ``bright foreground colours`` () =
    let cs =
        [ BrightBlack; BrightRed; BrightGreen; BrightYellow; BrightBlue; BrightMagenta; BrightCyan; BrightWhite ]

    cs
    |> List.iteri (fun i c -> Assert.Equal(e + string (90 + i) + "mx" + reset, Style.render (fgOf c) "x"))

[<Fact>]
let ``background colours add ten`` () =
    Assert.Equal(e + "41mx" + reset, Style.render (Style.empty |> Style.bg Red) "x")
    Assert.Equal(e + "102mx" + reset, Style.render (Style.empty |> Style.bg BrightGreen) "x")

[<Fact>]
let ``rgb foreground and background`` () =
    Assert.Equal(e + "38;2;1;2;3mx" + reset, Style.render (fgOf (Rgb(1uy, 2uy, 3uy))) "x")
    Assert.Equal(e + "48;2;255;0;10mx" + reset, Style.render (Style.empty |> Style.bg (Rgb(255uy, 0uy, 10uy))) "x")

[<Fact>]
let ``bold and underline`` () =
    Assert.Equal(e + "1mx" + reset, Style.render (Style.empty |> Style.bold) "x")
    Assert.Equal(e + "4mx" + reset, Style.render (Style.empty |> Style.underline) "x")

[<Fact>]
let ``styles compose in a pipeline`` () =
    let s = Style.empty |> Style.bold |> Style.underline |> Style.fg Red |> Style.bg White
    Assert.Equal(e + "1;4;31;47mhi" + reset, Style.render s "hi")

[<Fact>]
let ``styled output always ends with a reset`` () =
    Assert.EndsWith(reset, Style.render (fgOf Green) "ok")

[<Fact>]
let ``empty style returns input unchanged`` () =
    Assert.Equal("plain", Style.render Style.empty "plain")

[<Fact>]
let ``empty string returns unchanged even when styled`` () =
    Assert.Equal("", Style.render (fgOf Red) "")

[<Fact>]
let ``renderIf false returns plain text`` () =
    Assert.Equal("x", Style.renderIf false (fgOf Red) "x")

[<Fact>]
let ``renderIf true styles`` () =
    Assert.Equal(Style.render (fgOf Red) "x", Style.renderIf true (fgOf Red) "x")

[<Fact>]
let ``Paint helpers`` () =
    Assert.Equal(e + "31mx" + reset, Paint.red "x")
    Assert.Equal(e + "32mx" + reset, Paint.green "x")
    Assert.Equal(e + "1mx" + reset, Paint.bold "x")
    Assert.Equal("", Paint.red "")
