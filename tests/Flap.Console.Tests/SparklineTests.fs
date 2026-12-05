module Flap.Console.Tests.SparklineTests

open Xunit
open Flap.Console

let private plain (s: string) = Width.stripAnsi s

[<Fact>]
let ``values are scaled from zero to the largest`` () =
    Assert.Equal("▁▃▂█▅", Sparkline.render (Sparkline.create [ 1.0; 3.0; 2.0; 8.0; 5.0 ]) 20)
    Assert.Equal(" ▁▄█", Sparkline.render (Sparkline.create [ 0.0; 0.1; 4.0; 8.0 ]) 20)

[<Fact>]
let ``a stated maximum scales and clamps`` () =
    Assert.Equal("▄██", Sparkline.render (Sparkline.create [ 5.0; 10.0; 50.0 ] |> Sparkline.max 10.0) 10)
    Assert.Equal(Sparkline.render (Sparkline.create [ 1.0; 2.0 ]) 5, Sparkline.render (Sparkline.create [ 1.0; 2.0 ] |> Sparkline.max -1.0) 5)

[<Fact>]
let ``bad values show the absent glyph and do not affect the scale`` () =
    Assert.Equal("█·· ", Sparkline.render (Sparkline.create [ 4.0; nan; infinity; 0.0 ]) 10)
    Assert.Equal("█-", Sparkline.render (Sparkline.create [ 4.0; -2.0 ] |> Sparkline.absent "-") 10)
    Assert.Equal("··", Sparkline.render (Sparkline.create [ -1.0; nan ]) 10)

[<Fact>]
let ``more values than the width keep the latest`` () =
    let s = Sparkline.create [ 1.0; 2.0; 3.0; 4.0; 5.0; 6.0; 7.0; 8.0 ]
    Assert.Equal(3, Width.display (Sparkline.render s 3))
    Assert.Equal(Sparkline.render (Sparkline.create [ 6.0; 7.0; 8.0 ] |> Sparkline.max 8.0) 3, Sparkline.render (s |> Sparkline.max 8.0) 3)

[<Fact>]
let ``empty and no room`` () =
    Assert.Equal("", Sparkline.render (Sparkline.create []) 10)
    Assert.Equal("", Sparkline.render (Sparkline.create [ 1.0 ]) 0)
    Assert.Equal("", Sparkline.render (Sparkline.create [ 1.0 ]) -3)
    Assert.Equal(" ", Sparkline.render (Sparkline.create [ 0.0 ]) 1)
    Assert.Equal("█", Sparkline.render (Sparkline.create [ 3.0 ]) 1)

[<Fact>]
let ``never wider than the width`` () =
    let s = Sparkline.create [ for i in 0..100 -> float (i % 9) ]
    for w in 1..120 do
        Assert.True(Width.display (Sparkline.render s w) <= w)

[<Fact>]
let ``ascii uses only ascii`` () =
    let r = Sparkline.render (Sparkline.create [ 0.0; 1.0; 4.0; 8.0; nan ] |> Sparkline.ascii) 10
    Assert.Equal(" _-#?", r)
    Assert.True(r |> Seq.forall (fun c -> int c < 128))

[<Fact>]
let ``custom glyphs`` () =
    Assert.Equal("-=", Sparkline.render (Sparkline.create [ 1.0; 2.0 ] |> Sparkline.levels [ "-"; "=" ]) 5)

[<Fact>]
let ``styled equals plain at no colour and strips back to plain at every level`` () =
    let s = Sparkline.create [ 0.0; 1.0; 4.0; 8.0; nan ]
    let p = Sparkline.render s 10
    Assert.Equal(p, Sparkline.renderThemed Theme.winter NoColour s 10)
    for level in [ Colour16; Colour256; TrueColour ] do
        let r = Sparkline.renderThemed Theme.winter level s 10
        Assert.Equal(p, plain r)
        Assert.Contains("\u001b[", r)

[<Fact>]
let ``each glyph can have its own look`` () =
    let red = TableLook.Fixed(Style.empty |> Style.fg Red)
    let style = SparklineStyle.empty |> SparklineStyle.lookBy (fun v -> if v > 5.0 then Some red else None)
    let r = Sparkline.renderStyled style Theme.plain Colour16 (Sparkline.create [ 1.0; 8.0 ]) 5
    Assert.Equal("▁\u001b[31m█\u001b[0m", r)

[<Fact>]
let ``a sparkline fits in a panel a table cell and a grid`` () =
    let s = Sparkline.create [ 1.0; 5.0; 3.0; 8.0 ]
    let p = Panel.contentWith (fun w -> Sparkline.render s w) |> Panel.render <| 20
    Assert.Contains("▁▅▃█", p)
    let g = Block.grid GridOptions.defaults [ Sparkline.render s 10; Sparkline.render s 10 ] 20
    Assert.Equal("▁▅▃█ ▁▅▃█", g)
