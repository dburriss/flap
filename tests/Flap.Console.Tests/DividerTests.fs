module Flap.Console.Tests.DividerTests

open Xunit
open Flap.Console

let private plain (s: string) = Width.stripAnsi s

[<Fact>]
let ``a plain divider fills the width`` () =
    Assert.Equal("──────────", Divider.render Divider.create 10)
    Assert.Equal("", Divider.render Divider.create 0)
    Assert.Equal("", Divider.render Divider.create -3)

[<Fact>]
let ``title left centre and right`` () =
    let d = Divider.titled "Results"
    Assert.Equal("─ Results ──", Divider.render d 12)
    Assert.Equal("── Results ──", Divider.render (d |> Divider.titleAlign Centre) 13)
    Assert.Equal("─── Results ─", Divider.render (d |> Divider.titleAlign Right) 13)

[<Fact>]
let ``the glyph comes from the border preset`` () =
    let w b = Divider.render (Divider.titled "T" |> Divider.border b) 9
    Assert.Equal("─ T ─────", w Unicode)
    Assert.Equal("- T -----", w Ascii)
    Assert.Equal("━ T ━━━━━", w Border.heavy)
    Assert.Equal("═ T ═════", w Border.double)
    Assert.Equal("─ T ─────", w Border.rounded)
    Assert.Equal("─ T ─────", w Border.horizontal)
    // presets without a top rule use the header rule, or fall back to ─
    Assert.Equal(9, Width.display (w Border.minimal))
    Assert.Equal(9, Width.display (w NoBorder))
    Assert.Equal(9, Width.display (w Border.markdown))

[<Fact>]
let ``ascii converts any border and a custom glyph`` () =
    Assert.Equal("= T ====", Divider.render (Divider.titled "T" |> Divider.glyph "=" |> Divider.ascii) 8)
    Assert.Equal("- T -----", Divider.render (Divider.titled "T" |> Divider.border Border.double |> Divider.ascii) 9)
    Assert.Equal("- T -----", Divider.render (Divider.titled "T" |> Divider.glyph "·" |> Divider.ascii) 9)

[<Fact>]
let ``custom glyph`` () =
    Assert.Equal("· T ·····", Divider.render (Divider.titled "T" |> Divider.glyph "·") 9)

[<Fact>]
let ``a title longer than the width is shortened or dropped`` () =
    let r = Divider.render (Divider.titled "A very long title") 12
    Assert.Equal(12, Width.display r)
    Assert.Contains("…", r)
    Assert.StartsWith("─ ", r)
    Assert.EndsWith(" ─", r)
    Assert.Equal("───", Divider.render (Divider.titled "Hello") 3)

[<Fact>]
let ``wide characters and emoji titles`` () =
    for t in [ "日本語"; "🙂 done"; "é" ] do
        for a in [ Left; Centre; Right ] do
            Assert.Equal(20, Width.display (Divider.render (Divider.titled t |> Divider.titleAlign a) 20))

[<Fact>]
let ``a styled title keeps its width and is never cut inside an escape`` () =
    let r = Divider.render (Divider.titled (Paint.red "Err")) 12
    Assert.Equal(12, Width.display r)
    Assert.Contains("\u001b[", r)
    let narrow = Divider.render (Divider.titled (Paint.red "A long title here")) 10
    Assert.Equal(10, Width.display narrow)

[<Fact>]
let ``empty title is a plain line`` () =
    Assert.Equal("──────", Divider.render (Divider.titled "") 6)

[<Fact>]
let ``styled output equals plain at NoColour and keeps widths`` () =
    let d = Divider.titled "Results" |> Divider.titleAlign Centre
    let p = Divider.render d 30
    Assert.Equal(p, Divider.renderThemed Theme.defaultTheme NoColour d 30)
    for level in [ Colour16; Colour256; TrueColour ] do
        let s = Divider.renderThemed Theme.winter level d 30
        Assert.Contains("\u001b[", s)
        Assert.Equal(p, plain s)

[<Fact>]
let ``renderStyled paints the line and the title apart`` () =
    let st =
        DividerStyle.empty
        |> DividerStyle.title (TableLook.Fixed(Style.empty |> Style.bold))
    let r = Divider.renderStyled st Theme.defaultTheme Colour16 (Divider.titled "T") 10
    Assert.Contains("\u001b[1mT\u001b[0m", r)
    Assert.StartsWith("─ ", r)
