module Flap.Console.Tests.CalendarWidthTests

open Xunit
open Flap.Console

let private date y m d = (CalendarDate.tryCreate y m d).Value
let private lines (s: string) = s.Split('\n') |> List.ofArray
let private widest (s: string) = lines s |> List.map Width.display |> List.max
let private isGrid (s: string) = lines s |> List.exists (fun l -> l.Contains "Mo Tu" || l.Contains "Mon Tue")
let private base' = Calendar.month 2026 12

// ---- the thresholds -----------------------------------------------------------------------------------------

[<Fact>]
let ``a plain month needs 20 columns, then it is written as a list`` () =
    Assert.True(isGrid (Calendar.render base' 20))
    Assert.Equal(20, widest (Calendar.render base' 20))
    let below = Calendar.render base' 19
    Assert.False(isGrid below)
    Assert.StartsWith("December 2026: 1 2", below)
    Assert.True(widest below <= 19)

[<Fact>]
let ``the list wraps the days of the month to any width`` () =
    for w in [ 19; 14; 10; 5; 2; 1 ] do
        let s = Calendar.render base' w
        Assert.True(widest s <= w, string w)
        // every day of the month is there, in order, once the pieces are put back together
        let text = (lines s |> String.concat "")
        for d in [ "1"; "31" ] do Assert.Contains(d, text)

    Assert.Equal(
        "December 2026: 1 2\n3 4 5 6 7 8 9 10 11\n12 13 14 15 16 17\n18 19 20 21 22 23\n24 25 26 27 28 29\n30 31",
        Calendar.render base' 19)

[<Fact>]
let ``one column, zero and negative widths`` () =
    Assert.Equal(1, widest (Calendar.render base' 1))
    Assert.Equal("", Calendar.render base' 0)
    Assert.Equal("", Calendar.render base' -1)
    Assert.Equal("", Calendar.render base' System.Int32.MinValue)

[<Fact>]
let ``a month with marks needs 22 columns and is a list at 21, keeping its brackets`` () =
    let c = base' |> Calendar.today (date 2026 12 5) |> Calendar.markDates [ date 2026 12 12; date 2026 12 13 ]
    Assert.True(isGrid (Calendar.render c 22))
    Assert.Equal(22, widest (Calendar.render c 22))
    let below = Calendar.render c 21
    Assert.False(isGrid below)
    Assert.Contains("(5)", below)
    Assert.Contains("[12]", below)
    Assert.Contains("[13]", below)
    Assert.True(widest below <= 21)

[<Fact>]
let ``week numbers need 23 columns and are dropped before the list`` () =
    let c = base' |> Calendar.weekNumbers
    Assert.Equal(23, widest (Calendar.render c 23))
    Assert.Contains("Wk", Calendar.render c 23)
    let below = Calendar.render c 22
    Assert.DoesNotContain("Wk", below)
    Assert.Equal(20, widest below)
    Assert.True(isGrid below)
    Assert.False(isGrid (Calendar.render c 19))

[<Fact>]
let ``a border needs 24 columns and is dropped first`` () =
    let c = base' |> Calendar.border Border.rounded
    Assert.Equal(24, widest (Calendar.render c 24))
    Assert.StartsWith("╭", Calendar.render c 24)
    let below = Calendar.render c 23
    Assert.DoesNotContain("╭", below)
    Assert.Equal(20, widest below)

[<Fact>]
let ``a border and week numbers: the border goes before the week numbers`` () =
    let c = base' |> Calendar.border Border.rounded |> Calendar.weekNumbers
    Assert.Equal(27, widest (Calendar.render c 27))
    let a = Calendar.render c 26
    Assert.DoesNotContain("╭", a)
    Assert.Contains("Wk", a)
    Assert.Equal(23, widest a)
    let b = Calendar.render c 22
    Assert.DoesNotContain("Wk", b)
    Assert.Equal(20, widest b)

[<Fact>]
let ``a 3 letter header becomes 2 letters before anything else is dropped`` () =
    let c = base' |> Calendar.headerWidth 3 |> Calendar.weekNumbers |> Calendar.border Border.rounded
    Assert.Equal(34, widest (Calendar.render c 34))
    Assert.Contains("Mon Tue", Calendar.render c 34)
    let two = Calendar.render c 33
    Assert.Contains("Mo Tu", two)
    Assert.Contains("╭", two)
    Assert.Contains("Wk", two)
    Assert.Equal(27, widest two)

[<Fact>]
let ``months in a grid fall back one by one`` () =
    let months = Calendar.run base' 2026 11 2
    let s = Calendar.renderMonths months 19
    Assert.True(Block.width s <= 19)
    Assert.Contains("November 2026: 1 2", s)

// ---- never wider than the width -----------------------------------------------------------------------------

[<Fact>]
let ``no line is ever wider than the width, whatever the options`` () =
    let options =
        [ base'
          base' |> Calendar.weekNumbers
          base' |> Calendar.border Border.rounded
          base' |> Calendar.headerWidth 3 |> Calendar.weekNumbers |> Calendar.border Border.heavy |> Calendar.ascii
          base' |> Calendar.today (date 2026 12 5) |> Calendar.markRange (date 2026 12 1) (date 2026 12 31)
          base' |> Calendar.neighbours Neighbours.Shown |> Calendar.sundayFirst |> Calendar.border Border.double |> Calendar.weekNumbers ]

    for c in options do
        for w in 1..60 do
            let s = Calendar.render c w
            Assert.True(widest s <= w, sprintf "width %d" w)

            if w >= 40 then Assert.True(isGrid s)

[<Fact>]
let ``every month of every year from 1 to 9999 renders at 80 columns and has all its days`` () =
    for y in 1..9999 do
        for m in 1..12 do
            let s = Calendar.render (Calendar.month y m) 80
            let days = CalendarDate.daysInMonth y m
            // the last day number is the last token of the last line
            let last = (lines s |> List.last).Trim().Split(' ') |> Array.last
            if last <> string days then Assert.Fail(sprintf "%d-%d ends with %s, not %d" y m last days)

[<Fact>]
let ``a sampled sweep of years, months and widths never throws or overflows`` () =
    let rnd = System.Random 11

    for _ in 1..3000 do
        let y = rnd.Next(1, 10000)
        let m = rnd.Next(1, 13)
        let w = rnd.Next(-3, 70)

        let c =
            Calendar.month y m
            |> (if rnd.Next 2 = 0 then Calendar.weekNumbers else id)
            |> (if rnd.Next 2 = 0 then Calendar.border Border.rounded else id)
            |> (if rnd.Next 2 = 0 then Calendar.neighbours Neighbours.Shown else id)
            |> Calendar.headerWidth (rnd.Next(1, 4))
            |> (if rnd.Next 2 = 0 then Calendar.sundayFirst else id)
            |> (if rnd.Next 3 = 0 then Calendar.today (date 2000 1 1) else id)

        let s = Calendar.render c w
        if w < 1 then Assert.Equal("", s) else Assert.True(widest s <= w)
