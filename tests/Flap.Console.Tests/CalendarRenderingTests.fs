module Flap.Console.Tests.CalendarRenderingTests

open Xunit
open Flap.Console

let private lines (s: string) = s.Split('\n') |> List.ofArray
let private trimmed (s: string) = lines s |> List.map (fun l -> l.TrimEnd()) |> String.concat "\n"
let private block (ls: string list) = String.concat "\n" ls
let private render (c: Calendar) = Calendar.render c 200
let private widths (s: string) = lines s |> List.map Width.display |> List.distinct

// The day numbers of the grid of a month with 2-column cells and no week numbers, row by row (0 for blank).
let private cells (s: string) : int list list =
    lines s
    |> List.skip 2
    |> List.map (fun l ->
        [ for j in 0..6 ->
              let t = (if l.Length >= 3 * j + 2 then l.Substring(3 * j, 2) else "").Trim()
              if t = "" then 0 else int t ])

let private dayList (s: string) = cells s |> List.concat |> List.filter (fun d -> d > 0)

// ---- hand-checked against cal and ncal -------------------------------------------------------------------

[<Fact>]
let ``December 2026, Monday first (the default)`` () =
    Assert.Equal(
        block [ "   December 2026"; "Mo Tu We Th Fr Sa Su"; "    1  2  3  4  5  6"; " 7  8  9 10 11 12 13"; "14 15 16 17 18 19 20"; "21 22 23 24 25 26 27"; "28 29 30 31" ],
        trimmed (render (Calendar.month 2026 12)))

[<Fact>]
let ``December 2026, Sunday first`` () =
    Assert.Equal(
        block [ "   December 2026"; "Su Mo Tu We Th Fr Sa"; "       1  2  3  4  5"; " 6  7  8  9 10 11 12"; "13 14 15 16 17 18 19"; "20 21 22 23 24 25 26"; "27 28 29 30 31" ],
        trimmed (render (Calendar.month 2026 12 |> Calendar.sundayFirst)))

[<Fact>]
let ``February 2024 has 29 days and February 2026 starts on a Sunday`` () =
    Assert.Equal(
        block [ "   February 2024"; "Mo Tu We Th Fr Sa Su"; "          1  2  3  4"; " 5  6  7  8  9 10 11"; "12 13 14 15 16 17 18"; "19 20 21 22 23 24 25"; "26 27 28 29" ],
        trimmed (render (Calendar.month 2024 2)))

    Assert.Equal(
        block [ "   February 2026"; "Mo Tu We Th Fr Sa Su"; "                   1"; " 2  3  4  5  6  7  8"; " 9 10 11 12 13 14 15"; "16 17 18 19 20 21 22"; "23 24 25 26 27 28" ],
        trimmed (render (Calendar.month 2026 2)))

[<Fact>]
let ``week numbers are ISO 8601, with a Wk header`` () =
    Assert.Equal(
        block [ "     December 2026"; "Wk Mo Tu We Th Fr Sa Su"; "49     1  2  3  4  5  6"; "50  7  8  9 10 11 12 13"; "51 14 15 16 17 18 19 20"; "52 21 22 23 24 25 26 27"; "53 28 29 30 31" ],
        trimmed (render (Calendar.month 2026 12 |> Calendar.weekNumbers)))

[<Fact>]
let ``week numbers at the turn of the year`` () =
    let weeks (y: int) (m: int) =
        lines (render (Calendar.month y m |> Calendar.weekNumbers)) |> List.skip 2 |> List.map (fun l -> l.Substring(0, 2).Trim())

    Assert.Equal<string list>([ "53"; "1"; "2"; "3"; "4" ], weeks 2021 1)
    Assert.Equal<string list>([ "1"; "2"; "3"; "4"; "5" ], weeks 2026 1)
    Assert.Equal<string list>([ "48"; "49"; "50"; "51"; "52"; "1" ], weeks 2024 12)

[<Fact>]
let ``Sunday first week numbers use the ISO week of the row's Thursday`` () =
    let w = lines (render (Calendar.month 2026 12 |> Calendar.sundayFirst |> Calendar.weekNumbers)) |> List.skip 2 |> List.map (fun l -> l.Substring(0, 2).Trim())
    Assert.Equal<string list>([ "49"; "50"; "51"; "52"; "53" ], w)

// ---- months starting on every weekday ---------------------------------------------------------------------

[<Fact>]
let ``months starting on each weekday put the 1st in the right column, for every first day of the week`` () =
    let all = [ Weekday.Monday; Weekday.Tuesday; Weekday.Wednesday; Weekday.Thursday; Weekday.Friday; Weekday.Saturday; Weekday.Sunday ]

    for first in all do
        for start in all do
            // a month of 2026 or 2024 that starts on `start`
            let y, m =
                [ for y in [ 2026; 2024 ] do
                      for m in 1..12 -> y, m ]
                |> List.find (fun (y, m) -> CalendarDate.dayOfWeek (CalendarDate.tryCreate y m 1).Value = start)

            let c = Calendar.month y m |> Calendar.firstDay first
            let column = (CalendarDate.weekdayIndex start - CalendarDate.weekdayIndex first + 7) % 7
            let rows = cells (render c)
            Assert.Equal(1, rows.Head.[column])
            Assert.True(rows.Head |> List.take column |> List.forall ((=) 0))
            Assert.Equal<int list>([ 1 .. CalendarDate.daysInMonth y m ], dayList (render c))

[<Fact>]
let ``every month has the right number of days, in order`` () =
    for y in [ 1; 1900; 2000; 2024; 2026; 2100; 9999 ] do
        for m in 1..12 do
            Assert.Equal<int list>([ 1 .. CalendarDate.daysInMonth y m ], dayList (render (Calendar.month y m)))

[<Fact>]
let ``a month is as many lines as its weeks plus two, and every line the same width`` () =
    Assert.Equal(7, (lines (render (Calendar.month 2026 12))).Length)
    Assert.Equal(6, (lines (render (Calendar.month 2027 2))).Length)
    Assert.Equal(8, (lines (render (Calendar.month 2026 8))).Length)
    Assert.Equal<int list>([ 20 ], widths (render (Calendar.month 2026 12)))

// ---- neighbours ---------------------------------------------------------------------------------------------

[<Fact>]
let ``neighbouring days can be shown`` () =
    Assert.Equal(
        block [ "   December 2026    "; "Mo Tu We Th Fr Sa Su"; "30  1  2  3  4  5  6"; " 7  8  9 10 11 12 13"; "14 15 16 17 18 19 20"; "21 22 23 24 25 26 27"; "28 29 30 31  1  2  3" ],
        render (Calendar.month 2026 12 |> Calendar.neighbours Neighbours.Shown))

[<Fact>]
let ``neighbouring days are dashes in ASCII`` () =
    let s = render (Calendar.month 2026 12 |> Calendar.neighbours Neighbours.Shown |> Calendar.ascii)
    Assert.Equal<string list>([ " -  1  2  3  4  5  6" ], lines s |> List.skip 2 |> List.take 1)
    Assert.EndsWith("28 29 30 31  -  -  -", s)

[<Fact>]
let ``neighbours at the ends of the range are blank`` () =
    let s = render (Calendar.month 1 1 |> Calendar.neighbours Neighbours.Shown)
    Assert.Equal("Mo Tu We Th Fr Sa Su", (lines s).[1])
    Assert.StartsWith(" 1  2  3  4  5  6  7", (lines s).[2])
    let e = render (Calendar.month 9999 12 |> Calendar.neighbours Neighbours.Shown)
    Assert.DoesNotContain("10000", e)
    Assert.True((lines e |> List.last).TrimEnd().EndsWith "31")

// ---- names, header widths ---------------------------------------------------------------------------------

[<Fact>]
let ``header width 3`` () =
    Assert.Equal(
        block [ "       December 2026       "; "Mon Tue Wed Thu Fri Sat Sun"; "      1   2   3   4   5   6"; "  7   8   9  10  11  12  13"; " 14  15  16  17  18  19  20"; " 21  22  23  24  25  26  27"; " 28  29  30  31            " ],
        render (Calendar.month 2026 12 |> Calendar.headerWidth 3))

[<Fact>]
let ``header widths change the cell width`` () =
    Assert.Equal<int list>([ 27 ], widths (render (Calendar.month 2026 12 |> Calendar.headerWidth 3)))
    Assert.Equal<int list>([ 20 ], widths (render (Calendar.month 2026 12 |> Calendar.headerWidth 2)))
    Assert.Equal<int list>([ 20 ], widths (render (Calendar.month 2026 12 |> Calendar.headerWidth 1)))
    Assert.Equal<int list>([ 27 ], widths (render (Calendar.month 2026 12 |> Calendar.headerWidth 9)))
    Assert.Equal(" M  T  W  T  F  S  S", (lines (render (Calendar.month 2026 12 |> Calendar.headerWidth 1))).[1])
    Assert.Equal("Mon Tue Wed Thu Fri Sat Sun", (lines (render (Calendar.month 2026 12 |> Calendar.headerWidth 3))).[1])

[<Fact>]
let ``names are passed in, and a list of the wrong length is ignored`` () =
    let months = [ "Januar"; "Februar"; "März"; "April"; "Mai"; "Juni"; "Juli"; "August"; "September"; "Oktober"; "November"; "Dezember" ]
    let days = [ "Montag"; "Dienstag"; "Mittwoch"; "Donnerstag"; "Freitag"; "Samstag"; "Sonntag" ]
    let s = render (Calendar.month 2026 12 |> Calendar.names months days)
    Assert.Equal("   Dezember 2026", (lines s).[0].TrimEnd())
    Assert.Equal("Mo Di Mi Do Fr Sa So", (lines s).[1])
    let kept = render (Calendar.month 2026 12 |> Calendar.names [ "x" ] [ "y" ])
    Assert.Equal(render (Calendar.month 2026 12), kept)

[<Fact>]
let ``a title wider than the grid is cut with an ellipsis`` () =
    let long = List.replicate 12 "Extraordinarily long month name"
    let s = render (Calendar.month 2026 12 |> Calendar.names long [])
    Assert.EndsWith("…", (lines s).[0].TrimEnd())
    Assert.Equal<int list>([ 20 ], widths s)

[<Fact>]
let ``a bad year or month is moved into range and never throws`` () =
    Assert.Equal(render (Calendar.month 1 12), render (Calendar.month -5 99))
    Assert.Equal(render (Calendar.month 9999 1), render (Calendar.month 123456 0))

// ---- borders ------------------------------------------------------------------------------------------------

[<Fact>]
let ``rounded, ASCII and no border`` () =
    let c = Calendar.month 2026 12
    Assert.Equal(
        block [ "╭──────────────────────╮"; "│    December 2026     │"; "│ Mo Tu We Th Fr Sa Su │"; "│     1  2  3  4  5  6 │"; "│  7  8  9 10 11 12 13 │"; "│ 14 15 16 17 18 19 20 │"; "│ 21 22 23 24 25 26 27 │"; "│ 28 29 30 31          │"; "╰──────────────────────╯" ],
        render (c |> Calendar.border Border.rounded))

    let a = render (c |> Calendar.border Border.rounded |> Calendar.ascii)
    Assert.StartsWith("+----------------------+", a)
    Assert.Contains("|    December 2026     |", a)
    Assert.All(a.ToCharArray(), fun ch -> Assert.True(int ch < 128))
    Assert.Equal(render c, render (c |> Calendar.border Border.rounded |> Calendar.noBorder))

[<Fact>]
let ``every border preset gives a rectangle`` () =
    for b in [ Border.Unicode; Border.Ascii; Border.rounded; Border.heavy; Border.double ] do
        let s = render (Calendar.month 2026 12 |> Calendar.border b)
        Assert.Equal<int list>([ 24 ], widths s)

// ---- composition --------------------------------------------------------------------------------------------

[<Fact>]
let ``a month sits in a panel, a region and a grid cell`` () =
    let c = Calendar.month 2026 12
    let m = render c
    let panel = Panel.create m |> Panel.title "Release" |> Panel.render <| 40
    Assert.Contains("│ Mo Tu We Th Fr Sa Su │", panel)

    let region =
        Region.row 2 [ Region.leaf "a" (RegionSize.Fixed 20) (fun w -> Calendar.render c w); Region.leaf "b" (RegionSize.Fixed 20) (fun w -> Calendar.render (Calendar.month 2027 1) w) ]
        |> fun r -> Region.render r 42

    Assert.Contains("   December 2026", region)
    Assert.Contains("January 2027", region)
    Assert.True(widths region |> List.forall (fun w -> w <= 42))

    let g = Block.grid (GridOptions.defaults |> GridOptions.gap 2) [ m; render (Calendar.month 2027 1) ] 44
    Assert.Contains("Mo Tu We Th Fr Sa Su  Mo Tu We Th Fr Sa Su", g)

[<Fact>]
let ``width below one gives nothing`` () =
    Assert.Equal("", Calendar.render (Calendar.month 2026 12) 0)
    Assert.Equal("", Calendar.render (Calendar.month 2026 12) -4)
