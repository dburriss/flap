namespace Flap.Console

/// A day of the week. Used qualified: `Weekday.Monday`.
[<RequireQualifiedAccess>]
type Weekday =
    | Monday
    | Tuesday
    | Wednesday
    | Thursday
    | Friday
    | Saturday
    | Sunday

/// A day in the proleptic Gregorian calendar (the one ISO 8601 uses): year, month and day of the month. Build
/// one with `CalendarDate.tryCreate`, which checks it is a real day of years 1 to 9999.
type CalendarDate =
    { DayYear: int
      DayMonth: int
      DayOfMonth: int }

/// Dates without `System.DateTime`: no culture, no time zone, no clock, so the answers are the same under
/// .NET, any culture and Fable. Years 1 to 9999. A bad date never throws: it is `None` or 0. Pure.
module CalendarDate =

    /// Divisible by 4, except centuries that are not divisible by 400: 1900 and 2100 are not leap years, 2000
    /// and 2024 are.
    let isLeapYear (year: int) : bool =
        (year % 4 = 0 && year % 100 <> 0) || year % 400 = 0

    /// The days in a month (28 to 31), or 0 for a month that is not 1 to 12.
    let daysInMonth (year: int) (month: int) : int =
        match month with
        | 2 -> if isLeapYear year then 29 else 28
        | 4 | 6 | 9 | 11 -> 30
        | m when m >= 1 && m <= 12 -> 31
        | _ -> 0

    /// The date, when the year is 1 to 9999 and the month and day exist.
    let tryCreate (year: int) (month: int) (day: int) : CalendarDate option =
        if year >= 1 && year <= 9999 && day >= 1 && day <= daysInMonth year month then
            Some { DayYear = year; DayMonth = month; DayOfMonth = day }
        else
            None

    // Days since 1970-01-01 of any year, month and day (proleptic Gregorian; the algorithm is Howard Hinnant's
    // `days_from_civil`). No validation: the renderer uses it for the days around a month.
    let internal ordinalOf (year: int) (month: int) (day: int) : int =
        let y = if month <= 2 then year - 1 else year
        let era = (if y >= 0 then y else y - 399) / 400
        let yoe = y - era * 400
        let doy = (153 * (month + (if month > 2 then -3 else 9)) + 2) / 5 + day - 1
        let doe = yoe * 365 + yoe / 4 - yoe / 100 + doy
        era * 146097 + doe - 719468

    // The inverse: year, month and day of a number of days since 1970-01-01.
    let internal civilOf (ordinal: int) : int * int * int =
        let z = ordinal + 719468
        let era = (if z >= 0 then z else z - 146096) / 146097
        let doe = z - era * 146097
        let yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365
        let doy = doe - (365 * yoe + yoe / 4 - yoe / 100)
        let mp = (5 * doy + 2) / 153
        let day = doy - (153 * mp + 2) / 5 + 1
        let month = if mp < 10 then mp + 3 else mp - 9
        yoe + era * 400 + (if month <= 2 then 1 else 0), month, day

    // Sakamoto's method: 0 is Sunday. Hand-written, so it needs no `DateTime`.
    let private sakamoto (year: int) (month: int) (day: int) : int =
        let t = [| 0; 3; 2; 5; 0; 3; 5; 1; 4; 6; 2; 4 |]
        let y = if month < 3 then year - 1 else year
        (y + y / 4 - y / 100 + y / 400 + t.[month - 1] + day) % 7

    // 0 is Monday, 6 is Sunday, for a valid year, month and day.
    let internal mondayIndex (year: int) (month: int) (day: int) : int =
        (sakamoto year month day + 6) % 7

    let private weekdays =
        [| Weekday.Monday; Weekday.Tuesday; Weekday.Wednesday; Weekday.Thursday; Weekday.Friday; Weekday.Saturday; Weekday.Sunday |]

    /// The position of a weekday counted from Monday: Monday 0, Sunday 6.
    let weekdayIndex (day: Weekday) : int =
        match day with
        | Weekday.Monday -> 0
        | Weekday.Tuesday -> 1
        | Weekday.Wednesday -> 2
        | Weekday.Thursday -> 3
        | Weekday.Friday -> 4
        | Weekday.Saturday -> 5
        | Weekday.Sunday -> 6

    /// The weekday of a date (Sakamoto's algorithm).
    let dayOfWeek (date: CalendarDate) : Weekday =
        weekdays.[mondayIndex date.DayYear date.DayMonth date.DayOfMonth]

    // The ISO week of a day number: the week belongs to the year of its Thursday.
    let internal isoWeekOfOrdinal (ordinal: int) (mondayIdx: int) : int * int =
        let thursday = ordinal - mondayIdx + 3
        let year, _, _ = civilOf thursday
        year, (thursday - ordinalOf year 1 1) / 7 + 1

    /// The ISO 8601 year and week of a date. Weeks start on Monday and week 1 has the year's first Thursday, so
    /// 2021-01-01 is week 53 of 2020 and 2024-12-30 is week 1 of 2025. At the ends of the range the year can be
    /// 0 or 10000.
    let isoWeek (date: CalendarDate) : int * int =
        isoWeekOfOrdinal (ordinalOf date.DayYear date.DayMonth date.DayOfMonth) (mondayIndex date.DayYear date.DayMonth date.DayOfMonth)

    /// The date `n` days later (earlier when negative), or `None` when it falls outside years 1 to 9999.
    let addDays (n: int) (date: CalendarDate) : CalendarDate option =
        let y, m, d = civilOf (ordinalOf date.DayYear date.DayMonth date.DayOfMonth + n)
        tryCreate y m d

    /// The days from the first date to the second (negative when the second is earlier).
    let daysBetween (a: CalendarDate) (b: CalendarDate) : int =
        ordinalOf b.DayYear b.DayMonth b.DayOfMonth - ordinalOf a.DayYear a.DayMonth a.DayOfMonth

    /// `2026-12-05`.
    let toIso (date: CalendarDate) : string =
        let two (n: int) = if n < 10 then "0" + string n else string n
        let year = string date.DayYear
        String.replicate (max 0 (4 - year.Length)) "0" + year + "-" + two date.DayMonth + "-" + two date.DayOfMonth
