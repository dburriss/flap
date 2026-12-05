module Flap.Console.Tests.CalendarDateTests

open System
open System.Globalization
open Xunit
open Flap.Console

let private date y m d = (CalendarDate.tryCreate y m d).Value

[<Fact>]
let ``tryCreate accepts real days and rejects the rest without throwing`` () =
    Assert.Equal(Some { DayYear = 2026; DayMonth = 12; DayOfMonth = 5 }, CalendarDate.tryCreate 2026 12 5)
    Assert.True((CalendarDate.tryCreate 1 1 1).IsSome)
    Assert.True((CalendarDate.tryCreate 9999 12 31).IsSome)

    for (y, m, d) in
        [ 0, 1, 1; 10000, 1, 1; -5, 1, 1; 2026, 0, 1; 2026, 13, 1; 2026, 1, 0; 2026, 1, 32; 2026, 4, 31; 2026, 2, 29
          2100, 2, 29; 1900, 2, 29; Int32.MaxValue, 1, 1; Int32.MinValue, 1, 1; 2026, Int32.MinValue, 1 ] do
        Assert.True((CalendarDate.tryCreate y m d).IsNone, sprintf "%d-%d-%d" y m d)

[<Fact>]
let ``leap years follow the century rule`` () =
    for y in [ 1904; 2000; 2024; 2400 ] do Assert.True(CalendarDate.isLeapYear y, string y)
    for y in [ 1900; 2100; 2023; 2026; 1; 9999 ] do Assert.False(CalendarDate.isLeapYear y, string y)
    Assert.Equal(29, CalendarDate.daysInMonth 2000 2)
    Assert.Equal(29, CalendarDate.daysInMonth 2024 2)
    Assert.Equal(28, CalendarDate.daysInMonth 1900 2)
    Assert.Equal(28, CalendarDate.daysInMonth 2100 2)
    Assert.True((CalendarDate.tryCreate 2024 2 29).IsSome)
    Assert.True((CalendarDate.tryCreate 2100 2 29).IsNone)

[<Fact>]
let ``days in a month`` () =
    let expected = [ 31; 28; 31; 30; 31; 30; 31; 31; 30; 31; 30; 31 ]
    for m in 1 .. 12 do Assert.Equal(expected.[m - 1], CalendarDate.daysInMonth 2026 m)
    Assert.Equal(0, CalendarDate.daysInMonth 2026 0)
    Assert.Equal(0, CalendarDate.daysInMonth 2026 13)

[<Fact>]
let ``day of week for known dates`` () =
    let known =
        [ 1970, 1, 1, Weekday.Thursday
          2000, 1, 1, Weekday.Saturday
          2024, 2, 29, Weekday.Thursday
          2026, 12, 5, Weekday.Saturday
          2026, 1, 1, Weekday.Thursday
          2021, 1, 1, Weekday.Friday
          1900, 1, 1, Weekday.Monday
          2100, 12, 31, Weekday.Friday
          1, 1, 1, Weekday.Monday
          9999, 12, 31, Weekday.Friday ]

    for (y, m, d, w) in known do
        Assert.Equal(w, CalendarDate.dayOfWeek (date y m d))

let private weekdayOf (d: DateTime) =
    match d.DayOfWeek with
    | DayOfWeek.Monday -> Weekday.Monday
    | DayOfWeek.Tuesday -> Weekday.Tuesday
    | DayOfWeek.Wednesday -> Weekday.Wednesday
    | DayOfWeek.Thursday -> Weekday.Thursday
    | DayOfWeek.Friday -> Weekday.Friday
    | DayOfWeek.Saturday -> Weekday.Saturday
    | _ -> Weekday.Sunday

[<Fact>]
let ``day of week and ISO week agree with DateTime on every day of years 1 to 9999`` () =
    let mutable day = DateTime(1, 1, 1)
    let last = DateTime(9999, 12, 31)

    while day < last do
        let d = date day.Year day.Month day.Day
        if CalendarDate.dayOfWeek d <> weekdayOf day then Assert.Fail(sprintf "weekday of %s" (CalendarDate.toIso d))
        let y, w = CalendarDate.isoWeek d
        if y <> ISOWeek.GetYear day || w <> ISOWeek.GetWeekOfYear day then Assert.Fail(sprintf "ISO week of %s" (CalendarDate.toIso d))
        day <- day.AddDays 1.0

[<Fact>]
let ``ISO week numbers at the edges of the year`` () =
    Assert.Equal((2020, 53), CalendarDate.isoWeek (date 2020 12 31))
    Assert.Equal((2020, 53), CalendarDate.isoWeek (date 2021 1 1))
    Assert.Equal((2026, 1), CalendarDate.isoWeek (date 2026 1 1))
    Assert.Equal((2025, 1), CalendarDate.isoWeek (date 2024 12 30))
    Assert.Equal((2026, 53), CalendarDate.isoWeek (date 2026 12 31))
    Assert.Equal((2026, 49), CalendarDate.isoWeek (date 2026 12 5))

[<Fact>]
let ``addDays crosses months, years and leap days, and stops at the ends of the range`` () =
    Assert.Equal(Some(date 2024 3 1), CalendarDate.addDays 1 (date 2024 2 29))
    Assert.Equal(Some(date 2027 1 1), CalendarDate.addDays 1 (date 2026 12 31))
    Assert.Equal(Some(date 2025 12 31), CalendarDate.addDays -1 (date 2026 1 1))
    Assert.Equal(Some(date 2026 12 5), CalendarDate.addDays 0 (date 2026 12 5))
    Assert.Equal(Some(date 2027 12 5), CalendarDate.addDays 365 (date 2026 12 5))
    Assert.True((CalendarDate.addDays 1 (date 9999 12 31)).IsNone)
    Assert.True((CalendarDate.addDays -1 (date 1 1 1)).IsNone)
    Assert.True((CalendarDate.addDays Int32.MaxValue (date 2026 1 1)).IsNone)

[<Fact>]
let ``daysBetween and toIso`` () =
    Assert.Equal(30, CalendarDate.daysBetween (date 2026 11 5) (date 2026 12 5))
    Assert.Equal(-1, CalendarDate.daysBetween (date 2026 1 1) (date 2025 12 31))
    Assert.Equal("2026-12-05", CalendarDate.toIso (date 2026 12 5))
    Assert.Equal("0007-01-09", CalendarDate.toIso (date 7 1 9))

[<Fact>]
let ``stepping a day at a time and counting days agree with DateTime over the whole range`` () =
    let first = date 1 1 1
    let mutable current = first
    let mutable n = 0

    while n < 3652058 do
        let expected = DateTime(1, 1, 1).AddDays(float (n + 1))

        match CalendarDate.addDays 1 current with
        | Some next ->
            if next.DayYear <> expected.Year || next.DayMonth <> expected.Month || next.DayOfMonth <> expected.Day then
                Assert.Fail(sprintf "after %s" (CalendarDate.toIso current))

            if n % 997 = 0 && CalendarDate.daysBetween first next <> n + 1 then Assert.Fail(sprintf "between at %d" n)
            current <- next
        | None -> Assert.Fail(sprintf "no next day after %s" (CalendarDate.toIso current))

        n <- n + 1

    Assert.Equal(date 9999 12 31, current)
