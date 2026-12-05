module Flap.Console.Tests.BarChartTests

open Xunit
open Flap.Console

let private split (s: string) = s.Split('\n') |> List.ofArray
let private plain (s: string) = Width.stripAnsi s

let private fits (w: int) (s: string) =
    for l in split s do
        Assert.True(Width.display l <= w, sprintf "line '%s' is wider than %d" l w)

let private levels = [ NoColour; Colour16; Colour256; TrueColour ]
let private seconds (v: float) = string v + "s"

let private durations =
    [ "Restore", 1.2; "Build", 8.4; "Test", 5.1; "Pack", 0.35; "Publish", 3.0 ]

[<Fact>]
let ``bars are scaled to the largest value with fractional glyphs`` () =
    let c = BarChart.create durations |> BarChart.title "Build durations" |> BarChart.format seconds

    let expected =
        [ "Build durations"
          "Restore ███▊                        1.2s"
          "Build   ██████████████████████████  8.4s"
          "Test    ███████████████▊            5.1s"
          "Pack    █▏                         0.35s"
          "Publish █████████▎                    3s" ]
        |> String.concat "\n"

    Assert.Equal(expected, BarChart.render c 40)

[<Fact>]
let ``a narrower chart rescales`` () =
    let c = BarChart.create durations |> BarChart.format seconds

    let expected =
        [ "Restore █▍          1.2s"
          "Build   ██████████  8.4s"
          "Test    ██████▏     5.1s"
          "Pack    ▍          0.35s"
          "Publish ███▋          3s" ]
        |> String.concat "\n"

    Assert.Equal(expected, BarChart.render c 24)

[<Fact>]
let ``labels can be right aligned`` () =
    let r = BarChart.create [ "a", 1.0; "long", 2.0 ] |> BarChart.labelsRight |> fun c -> BarChart.render c 20
    Assert.StartsWith("   a ", r)
    Assert.StartsWith("long ", split r |> List.item 1)

[<Fact>]
let ``a stated maximum scales the bars and clamps larger values`` () =
    let c = BarChart.create [ "half", 5.0; "over", 50.0 ] |> BarChart.max 10.0
    let ls = BarChart.render c 14 |> split
    // 4 + 1 + 6 + 1 + 2 = 14: the bar is 6 columns
    Assert.Equal("half ███     5", ls.[0])
    Assert.Equal("over ██████ 50", ls.[1])
    // a maximum that is not a positive number is ignored
    let one = BarChart.render (BarChart.create [ "a", 1.0 ]) 12
    Assert.Equal(one, BarChart.render (BarChart.create [ "a", 1.0 ] |> BarChart.max 0.0) 12)
    Assert.Equal(one, BarChart.render (BarChart.create [ "a", 1.0 ] |> BarChart.max nan) 12)

[<Fact>]
let ``zero negative NaN and infinite values give an empty bar and keep their text`` () =
    let c = BarChart.create [ "a", 1.0; "neg", -2.0; "nan", nan; "inf", infinity; "-inf", -infinity; "zero", 0.0 ]
    let ls = BarChart.render c 24 |> split
    Assert.Equal(6, ls.Length)
    Assert.Contains("█", ls.[0])
    for i in 1..5 do
        Assert.DoesNotContain("█", ls.[i])
    Assert.EndsWith("-2", ls.[1])
    Assert.EndsWith("NaN", ls.[2])
    Assert.EndsWith("∞", ls.[3])
    Assert.EndsWith("-∞", ls.[4])
    Assert.EndsWith("0", ls.[5])
    fits 24 (String.concat "\n" ls)

[<Fact>]
let ``the largest value ignores bad values`` () =
    // label 1 + value 3 (NaN) + 2 gaps leaves 14 columns, all of them filled by the only usable value
    let a = BarChart.render (BarChart.create [ "a", 4.0; "x", nan; "y", infinity ]) 20
    Assert.StartsWith("a " + String.replicate 14 "█" + " ", a)

[<Fact>]
let ``a tiny positive value still shows a bar`` () =
    let r = BarChart.create [ "big", 1000.0; "tiny", 0.001 ] |> fun c -> BarChart.render c 30
    Assert.Contains("▏", split r |> List.item 1)

[<Fact>]
let ``all zero one value and empty`` () =
    let z = BarChart.render (BarChart.create [ "a", 0.0; "b", 0.0 ]) 12
    Assert.DoesNotContain("█", z)
    Assert.Equal(2, (split z).Length)
    let one = BarChart.render (BarChart.create [ "only", 7.0 ]) 12
    Assert.Equal("only █████ 7", one)
    Assert.Equal("", BarChart.render (BarChart.create []) 20)
    Assert.Equal("T", BarChart.render (BarChart.create [] |> BarChart.title "T") 20)
    Assert.Equal("", BarChart.render (BarChart.create durations) 0)
    Assert.Equal("", BarChart.render (BarChart.create durations) -4)

[<Fact>]
let ``a long label is shortened before the bar loses its room`` () =
    let r = BarChart.create [ "a-very-long-label-indeed", 5.0; "short", 2.0 ] |> fun c -> BarChart.render c 30
    let ls = split r
    Assert.Equal("a-very-long-label-… ████████ 5", ls.[0])
    Assert.Equal("short               ███▎     2", ls.[1])

[<Fact>]
let ``narrow widths never overflow`` () =
    let data =
        [ [ "Restore", 1.2; "Build", 8.4; "Publish", 3.0 ]
          [ "a-very-long-label-indeed", 5.0 ]
          [ "日本語ラベル", 2.0; "😀 emoji", 4.0 ]
          [ "x", nan; "y", -1.0 ] ]

    for items in data do
        for dir in [ ChartDirection.Horizontal; ChartDirection.Vertical ] do
            for w in 1..60 do
                let c = BarChart.create items |> BarChart.title "A title that is long"
                let c = if dir = ChartDirection.Vertical then BarChart.vertical c else c
                fits w (BarChart.render c w)

[<Fact>]
let ``a width of one column`` () =
    let r = BarChart.render (BarChart.create durations) 1
    Assert.Equal(5, (split r).Length)
    fits 1 r

[<Fact>]
let ``wide characters and emoji keep the columns aligned`` () =
    let r = BarChart.create [ "日本語", 3.0; "😀 ok", 6.0; "abc", 1.0 ] |> fun c -> BarChart.render c 30
    let ws = split r |> List.map Width.display |> List.distinct
    Assert.Equal(1, ws.Length)
    Assert.Equal(30, ws.Head)

[<Fact>]
let ``ascii uses only ascii`` () =
    let c =
        BarChart.create [ "a-very-long-label-indeed", 5.0; "neg", -1.0; "nan", nan; "inf", infinity; "x", 0.4 ]
        |> BarChart.title "Title that is much much much too long for it"
        |> BarChart.ascii

    for w in [ 10; 24; 40 ] do
        let r = BarChart.render c w
        Assert.True(r |> Seq.forall (fun ch -> int ch < 128), r)
        Assert.Contains("#", r)

    let v = BarChart.render (c |> BarChart.vertical) 30
    Assert.True(v |> Seq.forall (fun ch -> int ch < 128), v)

[<Fact>]
let ``custom format and glyphs`` () =
    let c =
        BarChart.create [ "a", 0.6; "b", 2.0 ]
        |> BarChart.format (fun v -> sprintf "<%g>" v)
        |> BarChart.glyphs (ChartGlyphs.Custom("=", [ "-" ]))

    let ls = BarChart.render c 16 |> split
    Assert.Equal("a ==-      <0.6>", ls.[0])
    Assert.Equal("b ========   <2>", ls.[1])

[<Fact>]
let ``vertical bars grow up with the value above and the label below`` () =
    let c = BarChart.create [ "a", 2.0; "bb", 4.0 ] |> BarChart.vertical |> BarChart.height 2 |> BarChart.barWidth 1
    let expected = [ "2  4"; "   █"; "█  █"; "a  bb" ] |> String.concat "\n"
    Assert.Equal(expected, BarChart.render c 20)

[<Fact>]
let ``vertical items that do not fit are left out`` () =
    let c = BarChart.create [ "a", 1.0; "b", 2.0; "c", 3.0; "d", 4.0 ] |> BarChart.vertical |> BarChart.height 2
    let r = BarChart.render c 5
    fits 5 r
    let last = split r |> List.last
    Assert.Equal("a b c", last)

[<Fact>]
let ``vertical height counts bar lines`` () =
    let c = BarChart.create durations |> BarChart.vertical |> BarChart.height 5
    // a value row, five bar rows, a label row
    Assert.Equal(7, (split (BarChart.render c 60)).Length)

[<Fact>]
let ``styled equals plain at no colour and strips back to plain at every level`` () =
    let c = BarChart.create durations |> BarChart.title "T" |> BarChart.format seconds

    for chart in [ c; BarChart.vertical c; BarChart.ascii c ] do
        let p = BarChart.render chart 40
        Assert.Equal(p, BarChart.renderThemed Theme.winter NoColour chart 40)
        for level in levels do
            let s = BarChart.renderThemed Theme.winter level chart 40
            Assert.Equal(p, plain s)
            Assert.Equal<int list>(p |> split |> List.map Width.display, s |> split |> List.map Width.display)

[<Fact>]
let ``colour on adds escapes`` () =
    let c = BarChart.create durations
    Assert.Contains("\u001b[", BarChart.renderThemed Theme.winter TrueColour c 30)
    Assert.DoesNotContain("\u001b[", BarChart.renderThemed Theme.winter NoColour c 30)

[<Fact>]
let ``each bar can have its own look`` () =
    let red = TableLook.Fixed(Style.empty |> Style.fg Red)

    let style =
        ChartStyle.empty |> ChartStyle.barBy (fun _ v -> if v > 5.0 then Some red else None)

    let ls = BarChart.renderStyled style Theme.plain Colour16 (BarChart.create durations) 40 |> split
    Assert.Contains("\u001b[31m", ls.[1]) // Build 8.4
    Assert.DoesNotContain("\u001b[", ls.[0]) // Restore 1.2

[<Fact>]
let ``a chart inside a panel a region and a grid cell`` () =
    let chart = BarChart.create durations |> BarChart.format seconds

    let panel = Panel.contentWith (fun w -> BarChart.render chart w) |> Panel.title "Durations" |> Panel.width 40
    let p = Panel.render panel 60
    fits 40 p
    Assert.Contains("Publish", p)
    Assert.Contains("██████", p)

    let region =
        Region.row 2 [ Region.leaf "chart" (RegionSize.Fixed 30) (BarChart.render chart); Region.leaf "rest" RegionSize.Fill (fun _ -> "text") ]

    let r = Region.render region 50
    fits 50 r
    Assert.Contains("Publish", r)

    let grid = Block.grid GridOptions.defaults [ BarChart.render chart 24; BarChart.render chart 24 ] 60
    fits 60 grid
    Assert.Equal(5, (split grid).Length)
