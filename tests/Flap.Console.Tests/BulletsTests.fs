module Flap.Console.Tests.BulletsTests

open Xunit
open Flap.Console

let private red = Paint.red
let private split (s: string) = s.Split('\n') |> List.ofArray
let private plain (s: string) = Width.stripAnsi s

let private nested =
    [ Bullets.item "one" [ Bullets.leaf "a"; Bullets.item "b" [ Bullets.leaf "deep" ] ]
      Bullets.leaf "two" ]

[<Fact>]
let ``bullets nest under their parent's text with symbols by depth`` () =
    Assert.Equal("• one\n  ◦ a\n  ◦ b\n    ▪ deep\n• two", Bullets.render nested 40)

[<Fact>]
let ``symbols repeat when there are more levels than symbols`` () =
    let o = BulletOptions.defaults |> BulletOptions.symbols [ "-"; "*" ]
    let t = [ Bullets.item "a" [ Bullets.item "b" [ Bullets.item "c" [] ] ] ]
    Assert.Equal("- a\n  * b\n    - c", Bullets.renderWith o t 40)

[<Fact>]
let ``numbered lists restart at each level`` () =
    let o = BulletOptions.defaults |> BulletOptions.numbered NumberStyle.Decimal
    Assert.Equal("1. one\n   1. a\n   2. b\n      1. deep\n2. two", Bullets.renderWith o nested 40)

[<Fact>]
let ``number styles per depth`` () =
    let o = BulletOptions.defaults |> BulletOptions.numberedBy [ NumberStyle.Decimal; NumberStyle.Alpha; NumberStyle.Roman ]
    Assert.Equal("1. one\n   a. a\n   b. b\n      i. deep\n2. two", Bullets.renderWith o nested 40)

[<Fact>]
let ``paren dotted alpha and roman styles`` () =
    let items = Bullets.ofStrings [ "x"; "y"; "z"; "w" ]
    let r s = Bullets.renderWith (BulletOptions.defaults |> BulletOptions.numbered s) items 40
    Assert.Equal("1) x\n2) y\n3) z\n4) w", r NumberStyle.Paren)
    Assert.Equal("a. x\nb. y\nc. z\nd. w", r NumberStyle.Alpha)
    Assert.Equal("  i. x\n ii. y\niii. z\n iv. w", r NumberStyle.Roman)
    let d = Bullets.renderWith (BulletOptions.defaults |> BulletOptions.numbered NumberStyle.Dotted) nested 40
    Assert.Equal("1. one\n   1.1. a\n   1.2. b\n        1.2.1. deep\n2. two", d)

[<Fact>]
let ``alpha continues past z and roman handles large numbers`` () =
    let many = Bullets.ofStrings [ for i in 1..28 -> string i ]
    let a = Bullets.renderWith (BulletOptions.defaults |> BulletOptions.numbered NumberStyle.Alpha) many 40
    Assert.Contains("aa. 27", a)
    Assert.Contains(" z. 26", a)
    let r = Bullets.renderWith (BulletOptions.defaults |> BulletOptions.numbered NumberStyle.Roman |> BulletOptions.startAt 1994) [ Bullets.leaf "x" ] 40
    Assert.Equal("mcmxciv. x", r)

[<Fact>]
let ``numbers are right-aligned so they end together`` () =
    let o = BulletOptions.defaults |> BulletOptions.numbered NumberStyle.Decimal
    let r = Bullets.renderWith o (Bullets.ofStrings [ for i in 1..10 -> "t" ]) 20
    let ls = split r
    Assert.Equal(" 1. t", ls.[0])
    Assert.Equal("10. t", ls.[9])

[<Fact>]
let ``startAt and custom markers and gap`` () =
    let o = BulletOptions.defaults |> BulletOptions.numbered NumberStyle.Decimal |> BulletOptions.startAt 5
    Assert.Equal("5. a\n6. b", Bullets.renderWith o (Bullets.ofStrings [ "a"; "b" ]) 20)
    let c = BulletOptions.defaults |> BulletOptions.custom (fun d i -> sprintf "[%d.%d]" d i) |> BulletOptions.gap 2
    Assert.Equal("[0.0]  a\n[0.1]  b", Bullets.renderWith c (Bullets.ofStrings [ "a"; "b" ]) 20)

[<Fact>]
let ``ascii fallback replaces symbols and custom markers`` () =
    let o = BulletOptions.defaults |> BulletOptions.ascii
    let r = Bullets.renderWith o nested 40
    Assert.Equal("- one\n  * a\n  * b\n    + deep\n- two", r)
    let c = BulletOptions.defaults |> BulletOptions.custom (fun _ _ -> "✔") |> BulletOptions.ascii
    Assert.Equal("- a", Bullets.renderWith c [ Bullets.leaf "a" ] 20)
    let n = BulletOptions.defaults |> BulletOptions.numbered NumberStyle.Decimal |> BulletOptions.ascii
    Assert.Equal("1. a", Bullets.renderWith n [ Bullets.leaf "a" ] 20)
    Assert.False(r |> Seq.exists (fun ch -> int ch > 127))

[<Fact>]
let ``wrapped items hang under the first line's text`` () =
    let t = [ Bullets.item "alpha beta gamma delta" [ Bullets.leaf "epsilon zeta eta theta" ] ]
    let r = Bullets.render t 14
    Assert.Equal<string list>(
        [ "• alpha beta"; "  gamma delta"; "  ◦ epsilon"; "    zeta eta"; "    theta" ],
        split r)

[<Fact>]
let ``wrapping under numbers`` () =
    let o = BulletOptions.defaults |> BulletOptions.numbered NumberStyle.Decimal
    let r = Bullets.renderWith o [ Bullets.leaf "alpha beta gamma" ] 12
    Assert.Equal<string list>([ "1. alpha"; "   beta"; "   gamma" ], split r)

[<Fact>]
let ``multi-line items keep their indentation`` () =
    let r = Bullets.render [ Bullets.leaf "first\n  second\nthird"; Bullets.leaf "next" ] 40
    Assert.Equal("• first\n    second\n  third\n• next", r)

[<Fact>]
let ``narrow widths never exceed the width when a line can fit`` () =
    for w in [ 8; 10; 12 ] do
        for l in split (Bullets.render [ Bullets.item "alpha beta gamma" [ Bullets.leaf "delta epsilon" ] ] w) do
            Assert.True(Width.display l <= w, l)
    Assert.NotEmpty(Bullets.render nested 1)

[<Fact>]
let ``empty list and empty items`` () =
    Assert.Equal("", Bullets.render [] 20)
    Assert.Equal("•", Bullets.render [ Bullets.leaf "" ] 20)
    Assert.Equal("•\n  ◦ x", Bullets.render [ Bullets.item "" [ Bullets.leaf "x" ] ] 20)

[<Fact>]
let ``wide characters and emoji`` () =
    let r = Bullets.render [ Bullets.item "日本語" [ Bullets.leaf "🙂 ok" ] ] 40
    Assert.Equal("• 日本語\n  ◦ 🙂 ok", r)
    for l in split (Bullets.render [ Bullets.leaf "日本語日本語日本語" ] 9) do
        Assert.True(Width.display l <= 9, l)

[<Fact>]
let ``wide custom markers right-align by columns`` () =
    let o = BulletOptions.defaults |> BulletOptions.custom (fun _ i -> if i = 0 then "✅" else "-")
    Assert.Equal("✅ a\n - b", Bullets.renderWith o (Bullets.ofStrings [ "a"; "b" ]) 20)

[<Fact>]
let ``styled text keeps its colour and the layout`` () =
    let r = Bullets.render [ Bullets.leaf (red "alpha beta gamma") ] 10
    Assert.Contains("\u001b[", r)
    for l in split r do
        Assert.True(Width.display l <= 10)
    Assert.Equal(Bullets.render [ Bullets.leaf "alpha beta gamma" ] 10, plain r)

[<Fact>]
let ``renderStyled equals plain at NoColour and keeps widths at every level`` () =
    let o = BulletOptions.defaults
    let p = Bullets.renderWith o nested 30
    Assert.Equal(p, Bullets.renderThemed Theme.defaultTheme NoColour o nested 30)
    for level in [ Colour16; Colour256; TrueColour ] do
        let s = Bullets.renderThemed Theme.winter level o nested 30
        Assert.Contains("\u001b[", s)
        Assert.Equal(p, plain s)

[<Fact>]
let ``markers are painted without their padding and text by depth`` () =
    let st =
        BulletStyle.empty
        |> BulletStyle.marker (TableLook.Fixed(Style.empty |> Style.dim))
        |> BulletStyle.text (fun d _ -> if d = 1 then Some(TableLook.Fixed(Style.empty |> Style.bold)) else None)
    let o = BulletOptions.defaults |> BulletOptions.numbered NumberStyle.Decimal
    let r = Bullets.renderStyled st Theme.defaultTheme Colour16 o (Bullets.ofStrings [ for i in 1..10 -> "x" ] @ [ Bullets.item "p" [ Bullets.leaf "c" ] ]) 30
    Assert.StartsWith(" \u001b[2m1.\u001b[0m x", r)
    Assert.Contains("\u001b[1mc\u001b[0m", r)

[<Fact>]
let ``a list inside a list of different markers`` () =
    let o = BulletOptions.defaults |> BulletOptions.numberedBy [ NumberStyle.Decimal; NumberStyle.Paren ]
    Assert.Equal("1. a\n   1) b\n   2) c", Bullets.renderWith o [ Bullets.item "a" [ Bullets.leaf "b"; Bullets.leaf "c" ] ] 30)
