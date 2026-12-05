module Flap.Console.Tests.BreakdownTests

open Xunit
open Flap.Console

let private split (s: string) = s.Split('\n') |> List.ofArray
let private plain (s: string) = Width.stripAnsi s

let private fits (w: int) (s: string) =
    for l in split s do
        Assert.True(Width.display l <= w, sprintf "line '%s' is wider than %d" l w)

let private levels = [ NoColour; Colour16; Colour256; TrueColour ]
let private kib (v: float) = string v + " KiB"

let private sizes =
    [ "Flap", 412.0; "Flap.Console", 268.0; "Flexi.Json", 96.0; "Flexi.Yaml", 71.0; "Other", 12.0 ]

let private chart = Breakdown.create sizes |> Breakdown.format kib

let private usable (v: float) = not (System.Double.IsNaN v || System.Double.IsInfinity v) && v > 0.0

// A small deterministic generator, so the property tests need no extra package and always run the same cases.
let private lcg (seed: int) =
    let mutable s = uint32 seed

    fun () ->
        s <- s * 1664525u + 1013904223u
        float (s >>> 8) / float (1u <<< 24)

[<Fact>]
let ``segments share the width and the legend lists each part`` () =
    let expected =
        [ "███████████████████▓▓▓▓▓▓▓▓▓▓▓▓▓▒▒▒▒░░░▚"
          "██ Flap          412 KiB  48%"
          "▓▓ Flap.Console  268 KiB  31%"
          "▒▒ Flexi.Json     96 KiB  11%"
          "░░ Flexi.Yaml     71 KiB   8%"
          "▚▚ Other          12 KiB   2%" ]
        |> String.concat "\n"

    Assert.Equal(expected, Breakdown.render chart 40)
    Assert.Equal<int list>([ 19; 13; 4; 3; 1 ], Breakdown.segmentWidths sizes 40)
    Assert.Equal<int list>([ 48; 31; 11; 8; 2 ], Breakdown.percentages sizes)

[<Fact>]
let ``segments always add up to the width`` () =
    let next = lcg 42

    for _ in 1..400 do
        let n = 1 + int (next () * 8.0)

        let items =
            [ for i in 1..n ->
                  let kind = next ()
                  let v =
                      if kind < 0.15 then 0.0
                      elif kind < 0.2 then -3.0
                      elif kind < 0.25 then nan
                      elif kind < 0.3 then infinity
                      else System.Math.Pow(10.0, (next () * 18.0) - 9.0)
                  sprintf "item%d" i, v ]

        let drawable = items |> List.filter (fun (_, v) -> usable v) |> List.length

        for w in [ 1; 2; 3; 5; 7; 10; 33; 80; 101; 200 ] do
            let cols = Breakdown.segmentWidths items w
            Assert.Equal(items.Length, cols.Length)
            Assert.True(cols |> List.forall (fun c -> c >= 0))

            if drawable > 0 then
                Assert.Equal(w, List.sum cols)
                // a value that can be drawn gets a column when there are enough of them
                if w >= drawable then
                    for ((_, v), c) in List.zip items cols do
                        if usable v then Assert.True(c >= 1, sprintf "%A at %d: %A" items w cols)
                        else Assert.Equal(0, c)
                Assert.Equal(100, Breakdown.percentages items |> List.sum)
            else
                Assert.Equal(0, List.sum cols)

[<Fact>]
let ``the drawn bar is exactly as wide as asked`` () =
    for w in 1..80 do
        let bar = Breakdown.render (chart |> Breakdown.noLegend) w
        Assert.Equal(w, Width.display bar)
        Assert.Equal(1, (split bar).Length)

[<Fact>]
let ``a small segment keeps a column taken from the largest`` () =
    let items = [ "big", 1000.0; "tiny", 1.0; "tiny2", 1.0 ]
    Assert.Equal<int list>([ 8; 1; 1 ], Breakdown.segmentWidths items 10)
    // with fewer columns than segments the larger values win
    Assert.Equal<int list>([ 1; 1; 0 ], Breakdown.segmentWidths [ "a", 5.0; "b", 4.0; "c", 1.0 ] 2)
    // and a value that rounds to 0% is shown as less than 1%
    let r = Breakdown.render (Breakdown.create [ "big", 1000.0; "tiny", 1.0 ]) 30
    Assert.Contains("<1%", r)

[<Fact>]
let ``percentages add up to 100 even when thirds do not divide`` () =
    let p = Breakdown.percentages [ "a", 1.0; "b", 1.0; "c", 1.0 ]
    Assert.Equal<int list>([ 34; 33; 33 ], p)
    Assert.Equal<int list>([ 4; 3; 3 ], Breakdown.segmentWidths [ "a", 1.0; "b", 1.0; "c", 1.0 ] 10)

[<Fact>]
let ``bad values have no segment but are listed`` () =
    let b = Breakdown.create [ "a", 3.0; "neg", -2.0; "nan", nan; "inf", infinity; "zero", 0.0 ]
    let ls = Breakdown.render b 20 |> split
    Assert.Equal(String.replicate 20 "█", ls.[0])
    Assert.EndsWith("100%", ls.[1])
    Assert.Equal<int list>([ 20; 0; 0; 0; 0 ], Breakdown.segmentWidths [ "a", 3.0; "neg", -2.0; "nan", nan; "inf", infinity; "zero", 0.0 ] 20)
    for i in 2..5 do
        Assert.EndsWith("0%", ls.[i])
    Assert.Contains("NaN", ls.[3])
    Assert.Contains("∞", ls.[4])

[<Fact>]
let ``nothing drawable gives an empty track`` () =
    let r = Breakdown.render (Breakdown.create [ "a", 0.0; "b", 0.0 ]) 12 |> split
    Assert.Equal(String.replicate 12 "░", r.[0])
    Assert.EndsWith("0%", r.[1])
    Assert.Equal(String.replicate 10 "-", (Breakdown.render (Breakdown.create [ "a", 0.0 ] |> Breakdown.ascii) 10 |> split).[0])

[<Fact>]
let ``empty width and title`` () =
    Assert.Equal("", Breakdown.render (Breakdown.create []) 20)
    Assert.Equal("T", Breakdown.render (Breakdown.create [] |> Breakdown.title "T") 20)
    Assert.Equal("", Breakdown.render chart 0)
    Assert.Equal("", Breakdown.render chart -5)
    let r = Breakdown.render (chart |> Breakdown.title "Sizes") 40 |> split
    Assert.Equal("Sizes", r.[0])
    Assert.Equal(7, r.Length)

[<Fact>]
let ``one value fills the bar`` () =
    let r = Breakdown.render (Breakdown.create [ "only", 5.0 ]) 16 |> split
    Assert.Equal(String.replicate 16 "█", r.[0])
    Assert.Equal("██ only  5  100%", r.[1])

[<Fact>]
let ``adjacent segments use different glyphs so colour is not needed`` () =
    let r = Breakdown.render (chart |> Breakdown.noLegend) 40
    let runs = r |> Seq.fold (fun (acc: char list) c -> match acc with | h :: _ when h = c -> acc | _ -> c :: acc) []
    Assert.Equal(5, runs.Length)
    let a = Breakdown.render (chart |> Breakdown.ascii |> Breakdown.noLegend) 40
    Assert.Equal("###################=============++++***o", a)

[<Fact>]
let ``narrow widths never overflow`` () =
    let datasets =
        [ sizes
          [ "日本語ラベル", 2.0; "😀 emoji label", 4.0 ]
          [ "a-very-long-label-that-goes-on-and-on", 5.0 ]
          [ "x", nan; "y", -1.0; "z", 0.0 ] ]

    for items in datasets do
        for legend in [ LegendLayout.Stacked; LegendLayout.Flow; LegendLayout.Hidden ] do
            for w in 1..70 do
                let b = Breakdown.create items |> Breakdown.title "A long title for the chart" |> Breakdown.legend legend
                fits w (Breakdown.render b w)

[<Fact>]
let ``a narrow legend shortens labels then drops the percentage and the value`` () =
    let ls = Breakdown.render chart 22 |> split
    Assert.Equal("██ Flap   412 KiB  48%", ls.[1])
    Assert.Equal("▓▓ Flap…  268 KiB  31%", ls.[2])
    let tight = Breakdown.render chart 12 |> split
    Assert.Equal("██ Flap", tight.[1])
    Assert.Equal("▓▓ Flap.Con…", tight.[2] |> fun l -> if l.EndsWith "…" then l else l)

[<Fact>]
let ``the flow legend puts entries side by side`` () =
    let b = Breakdown.create [ "a", 1.0; "b", 1.0; "c", 1.0; "d", 1.0 ] |> Breakdown.legendFlow
    let ls = Breakdown.render b 50 |> split
    // the bar, then one line of four entries
    Assert.Equal(2, ls.Length)
    Assert.Equal("██ a 1 25%  ▓▓ b 1 25%  ▒▒ c 1 25%  ░░ d 1 25%", ls.[1])
    // narrower, it wraps onto more lines
    Assert.Equal(3, (Breakdown.render b 30 |> split).Length)

[<Fact>]
let ``ascii uses only ascii`` () =
    let b =
        Breakdown.create [ "a-very-long-label-indeed", 5.0; "neg", -1.0; "inf", infinity; "x", 0.4; "wide", 2.0 ]
        |> Breakdown.title "A long title that has to be cut"
        |> Breakdown.ascii

    for legend in [ LegendLayout.Stacked; LegendLayout.Flow ] do
        for w in [ 6; 12; 24; 50 ] do
            let r = Breakdown.render (b |> Breakdown.legend legend |> Breakdown.glyphs [ "#"; "="; "+" ] ) w
            Assert.True(r |> Seq.forall (fun ch -> int ch < 128), r)

[<Fact>]
let ``wide labels keep the legend columns aligned`` () =
    let r = Breakdown.create [ "日本語", 3.0; "😀 ok", 6.0; "abc", 1.0 ] |> Breakdown.noLegend |> fun b -> Breakdown.render b 30
    Assert.Equal(30, Width.display r)
    let ls = Breakdown.create [ "日本語", 3.0; "😀 ok", 6.0; "abc", 1.0 ] |> fun b -> Breakdown.render b 30 |> split
    let ws = ls |> List.tail |> List.map Width.display |> List.distinct
    Assert.Equal(1, ws.Length)

[<Fact>]
let ``custom glyphs and format`` () =
    let b = Breakdown.create [ "a", 1.0; "b", 1.0 ] |> Breakdown.glyphs [ "x"; "y" ] |> Breakdown.format (fun v -> sprintf "<%g>" v)
    let ls = Breakdown.render b 14 |> split
    Assert.Equal("xxxxxxxyyyyyyy", ls.[0])
    Assert.Equal("xx a  <1>  50%", ls.[1])

[<Fact>]
let ``styled equals plain at no colour and strips back to plain at every level`` () =
    for layout in [ LegendLayout.Stacked; LegendLayout.Flow; LegendLayout.Hidden ] do
        let c = chart |> Breakdown.title "Sizes" |> Breakdown.legend layout
        let p = Breakdown.render c 40
        Assert.Equal(p, Breakdown.renderThemed Theme.winter NoColour c 40)

        for level in levels do
            let s = Breakdown.renderThemed Theme.winter level c 40
            Assert.Equal(p, plain s)
            Assert.Equal<int list>(p |> split |> List.map Width.display, s |> split |> List.map Width.display)

[<Fact>]
let ``colour on paints each segment and its swatch`` () =
    let s = Breakdown.renderThemed Theme.winter TrueColour chart 40
    Assert.Contains("\u001b[", s)
    // five segments and five swatches, each closed
    Assert.True((s.Split("\u001b[0m").Length - 1) >= 10)
    Assert.DoesNotContain("\u001b[", Breakdown.renderThemed Theme.winter NoColour chart 40)

[<Fact>]
let ``a breakdown inside a panel a region and a grid cell`` () =
    let panel = Panel.contentWith (fun w -> Breakdown.render chart w) |> Panel.title "Sizes" |> Panel.width 40
    let p = Panel.render panel 60
    fits 40 p
    Assert.Contains("Flap.Console", p)

    let region =
        Region.row 2 [ Region.leaf "chart" (RegionSize.Fixed 36) (Breakdown.render chart); Region.leaf "rest" RegionSize.Fill (fun _ -> "text") ]

    fits 50 (Region.render region 50)

    let grid = Block.grid GridOptions.defaults [ Breakdown.render chart 30; Breakdown.render chart 30 ] 62
    fits 62 grid
    Assert.Equal(6, (split grid).Length)
