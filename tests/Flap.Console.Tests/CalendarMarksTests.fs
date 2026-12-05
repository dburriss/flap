module Flap.Console.Tests.CalendarMarksTests

open Xunit
open Flap.Console

let private date y m d = (CalendarDate.tryCreate y m d).Value
let private lines (s: string) = s.Split('\n') |> List.ofArray
let private block (ls: string list) = String.concat "\n" ls
let private widths (s: string) = lines s |> List.map Width.display |> List.distinct
let private render (c: Calendar) = Calendar.render c 200

let private marked =
    Calendar.month 2026 12
    |> Calendar.today (date 2026 12 5)
    |> Calendar.markRange (date 2026 12 11) (date 2026 12 13)
    |> Calendar.markDates [ date 2026 12 24 ]

// ---- marks --------------------------------------------------------------------------------------------------

[<Fact>]
let ``marked days and today sit in brackets that fit the gaps`` () =
    Assert.Equal(
        block
            [ "    December 2026     "
              " Mo Tu We Th Fr Sa Su "
              "     1  2  3  4( 5) 6 "
              "  7  8  9 10[11 12 13]"
              " 14 15 16 17 18 19 20 "
              " 21 22 23[24]25 26 27 "
              " 28 29 30 31          " ],
        render marked)

[<Fact>]
let ``a calendar with marks is 22 columns, with or without a marked day in the month`` () =
    Assert.Equal<int list>([ 22 ], widths (render marked))
    Assert.Equal<int list>([ 22 ], widths (render (Calendar.month 2026 12 |> Calendar.mark (fun _ -> false))))
    Assert.Equal<int list>([ 22 ], widths (render (Calendar.month 2026 12 |> Calendar.today (date 2030 1 1))))
    Assert.Equal<int list>([ 20 ], widths (render (Calendar.month 2026 12)))

[<Fact>]
let ``marks do not change the cells, only the gaps`` () =
    let strip (s: string) = lines s |> List.map (fun l -> l.Replace('[', ' ').Replace(']', ' ').Replace('(', ' ').Replace(')', ' ').Trim()) |> String.concat "\n"
    let plain = render (Calendar.month 2026 12)
    Assert.Equal(strip plain, strip (render marked))

[<Fact>]
let ``a day that is marked and today uses braces`` () =
    let c = Calendar.month 2026 12 |> Calendar.today (date 2026 12 5) |> Calendar.markDates [ date 2026 12 5 ]
    Assert.Contains("4{ 5} 6", render c)

[<Fact>]
let ``a marked day next to today shows the closing bracket of the first`` () =
    let c = Calendar.month 2026 12 |> Calendar.today (date 2026 12 5) |> Calendar.markDates [ date 2026 12 4 ]
    Assert.Contains("3[ 4]", render c)
    Assert.DoesNotContain("( 5", render c |> fun s -> s.Replace("[ 4]( 5)", ""))

[<Fact>]
let ``marking by a rule`` () =
    let weekends = Calendar.month 2026 12 |> Calendar.mark (fun d -> CalendarDate.dayOfWeek d = Weekday.Saturday || CalendarDate.dayOfWeek d = Weekday.Sunday)
    let s = render weekends
    Assert.Contains("[ 5  6]", s)
    Assert.Contains("[12 13]", s)
    Assert.Contains("[26 27]", s)

[<Fact>]
let ``marks at the first and last column are bracketed in the gutters`` () =
    let c = Calendar.month 2026 12 |> Calendar.markDates [ date 2026 12 7; date 2026 12 6 ]
    let ls = lines (render c)
    Assert.StartsWith("[ 7", ls.[3])
    Assert.EndsWith(" 6]", ls.[2].TrimEnd() + "")

[<Fact>]
let ``marks and week numbers together`` () =
    let s = render (marked |> Calendar.weekNumbers)
    Assert.Equal<int list>([ 24 ], widths s)
    Assert.Contains("50  7  8  9 10[11 12 13]", s)

[<Fact>]
let ``noMarks removes marks and today`` () =
    Assert.Equal(render (Calendar.month 2026 12), render (marked |> Calendar.noMarks))

[<Fact>]
let ``marks outside the month and the neighbouring days are not drawn as marks`` () =
    let c = Calendar.month 2026 12 |> Calendar.neighbours Neighbours.Shown |> Calendar.markDates [ date 2026 11 30 ]
    Assert.DoesNotContain("[", render c)

[<Fact>]
let ``a marked month inside a panel and a block grid`` () =
    let m = render marked
    Assert.Contains("[11 12 13]", Panel.render (Panel.create m) 40)
    Assert.Contains("[24]", Block.grid GridOptions.defaults [ m; m ] 60)

// ---- several months -----------------------------------------------------------------------------------------

[<Fact>]
let ``run rolls over into the next year`` () =
    let q = Calendar.run (Calendar.month 1 1) 2026 11 4
    Assert.Equal<(int * int) list>([ 2026, 11; 2026, 12; 2027, 1; 2027, 2 ], q |> List.map (fun c -> c.CalendarYear, c.CalendarMonth))
    Assert.Empty(Calendar.run (Calendar.month 1 1) 2026 1 0)
    Assert.Empty(Calendar.run (Calendar.month 1 1) 2026 1 -3)
    Assert.Equal(1, (Calendar.run (Calendar.month 1 1) 9999 12 5).Length)

[<Fact>]
let ``a quarter is laid out in as many columns as fit`` () =
    let q = Calendar.run (Calendar.month 1 1) 2026 10 3
    let three = Calendar.renderMonths q 66
    Assert.Equal(8, (lines three).Length)
    Assert.Contains("October 2026         November 2026         December 2026", three)
    Assert.Equal(64, (lines three) |> List.map Width.display |> List.max)
    Assert.Equal(64, (lines (Calendar.renderMonths q 64)).Head.Length |> fun _ -> Block.width (Calendar.renderMonths q 64))
    // one column less: two and one
    let two = Calendar.renderMonths q 63
    Assert.Contains("October 2026         November 2026", two)
    Assert.DoesNotContain("December 2026         ", two)
    Assert.Equal(15, (lines two).Length)
    let one = Calendar.renderMonths q 41
    Assert.Equal(22, (lines one).Length)

[<Fact>]
let ``months never exceed the width`` () =
    let q = Calendar.yearOf (Calendar.month 1 1 |> Calendar.weekNumbers |> Calendar.border Border.rounded) 2026

    for w in [ 1; 5; 19; 20; 24; 27; 28; 40; 59; 60; 61; 80; 120; 200 ] do
        Assert.True(Block.width (Calendar.renderMonths q w) <= w, string w)

[<Fact>]
let ``a year is the year over twelve months`` () =
    let y = Calendar.renderYear 2026 80
    let ls = lines y
    Assert.Equal("2026", ls.[0].Trim())
    Assert.Equal("", ls.[1])
    Assert.Contains("January 2026", y)
    Assert.Contains("December 2026", y)
    // 3 per row at 80, 4 per row at 86
    Assert.Equal(64, Block.width y)
    Assert.Equal(86, Block.width (Calendar.renderYear 2026 86))
    Assert.Equal(4, (lines y |> List.filter (fun l -> l.Contains "Mo Tu We Th Fr Sa Su")).Length)
    Assert.Equal(3, (lines (Calendar.renderYear 2026 86) |> List.filter (fun l -> l.Contains "Mo Tu We Th Fr Sa Su")).Length)

[<Fact>]
let ``a year of marked months keeps every month the same width`` () =
    let y = Calendar.renderYearOf (Calendar.month 1 1 |> Calendar.today (date 2026 12 5)) 2026 200
    Assert.Equal(12 * 22 + 11 * 2 |> min 200, Block.width y |> max (12 * 22 + 11 * 2) |> min 200)
    Assert.Contains("( 5)", y)

[<Fact>]
let ``months and years with no room give nothing`` () =
    Assert.Equal("", Calendar.renderMonths [] 80)
    Assert.Equal("", Calendar.renderMonths [ Calendar.month 2026 1 ] 0)
    Assert.Equal("", Calendar.renderYear 2026 0)
    Assert.Equal("", Calendar.renderYear 2026 -1)

[<Fact>]
let ``the lines of a year are not re-centred: a short last week stays in its own column`` () =
    let y = Calendar.renderYear 2026 86
    Assert.Contains("\n26 27 28 29 30 31     23 24 25 26 27 28", y)
    let styled = Calendar.renderYearThemed Theme.winter NoColour 2026 86
    Assert.Equal(y, styled)
    // the heading is centred over the months
    Assert.Equal(("2026".PadLeft((Block.width y + 4) / 2)).TrimEnd(), (lines y).[0].TrimEnd())
