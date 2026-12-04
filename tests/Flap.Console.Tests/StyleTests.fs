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

[<Theory>]
[<InlineData("dim", "2")>]
[<InlineData("italic", "3")>]
[<InlineData("blink", "5")>]
[<InlineData("inverse", "7")>]
[<InlineData("hidden", "8")>]
[<InlineData("strikethrough", "9")>]
[<InlineData("overline", "53")>]
let ``new attributes emit their SGR code`` (name: string, code: string) =
    let s =
        match name with
        | "dim" -> Style.dim Style.empty
        | "italic" -> Style.italic Style.empty
        | "blink" -> Style.blink Style.empty
        | "inverse" -> Style.inverse Style.empty
        | "hidden" -> Style.hidden Style.empty
        | "strikethrough" -> Style.strikethrough Style.empty
        | _ -> Style.overline Style.empty

    Assert.Equal(e + code + "mx" + reset, Style.render s "x")

[<Fact>]
let ``attribute order keeps bold and underline first`` () =
    let s =
        Style.empty |> Style.underline |> Style.bold |> Style.italic |> Style.fg Red
    Assert.Equal(e + "1;3;4;31mx" + reset, Style.render s "x")

[<Fact>]
let ``bold and underline output is unchanged`` () =
    Assert.Equal(e + "1;4mx" + reset, Style.render (Style.empty |> Style.bold |> Style.underline) "x")

[<Fact>]
let ``paint helpers for the new attributes`` () =
    Assert.Equal(e + "2mx" + reset, Paint.dim "x")
    Assert.Equal(e + "3mx" + reset, Paint.italic "x")
    Assert.Equal(e + "7mx" + reset, Paint.inverse "x")
    Assert.Equal(e + "9mx" + reset, Paint.strikethrough "x")

[<Fact>]
let ``nested style re-emits the outer style after an inner reset`` () =
    let text = Paint.red ("a" + Paint.bold "b" + "c")
    let expected = e + "31ma" + e + "1mb" + reset + e + "31m" + "c" + reset
    Assert.Equal(expected, text)

[<Fact>]
let ``inner reset at the end of the text is not followed by a redundant open`` () =
    Assert.Equal(e + "31m" + e + "1mb" + reset + reset, Paint.red (Paint.bold "b"))

[<Fact>]
let ``several inner resets each restore the outer style`` () =
    let text = Paint.green (Paint.bold "a" + "-" + Paint.underline "b" + "-")
    let o = e + "32m"
    Assert.Equal(o + e + "1ma" + reset + o + "-" + e + "4mb" + reset + o + "-" + reset, text)

[<Fact>]
let ``unnested text is unchanged`` () =
    Assert.Equal(e + "31mabc" + reset, Paint.red "abc")

[<Fact>]
let ``renderAt truecolor equals render`` () =
    let s = Style.empty |> Style.bold |> Style.fg (Rgb(255uy, 136uy, 0uy))
    Assert.Equal(Style.render s "x", Style.renderAt TrueColour s "x")

[<Fact>]
let ``renderAt downgrades foreground and background`` () =
    let s = Style.empty |> Style.fg (Rgb(255uy, 136uy, 0uy)) |> Style.bg (Rgb(0uy, 0uy, 0uy))
    Assert.Equal(e + "38;5;208;48;5;16mx" + reset, Style.renderAt Colour256 s "x")
    Assert.Equal(e + "33;40mx" + reset, Style.renderAt Colour16 s "x")

[<Fact>]
let ``renderAt no colour returns plain text`` () =
    let s = Style.empty |> Style.bold |> Style.fg Red
    Assert.Equal("x", Style.renderAt NoColour s "x")
