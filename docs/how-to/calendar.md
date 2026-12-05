# Show a calendar

A calendar is a string made from a month and a width, so it goes wherever text goes. The functions are in the [Calendar reference](../reference/calendar.md). The library never reads the clock: pass "today" in from the edge of your program.

## Show this month with today highlighted

```fsharp
open Flap.Console

let today =
    let t = System.DateTime.Today
    (CalendarDate.tryCreate t.Year t.Month t.Day).Value

let term = Terminal.system () |> Terminal.withTheme theme

Calendar.month today.DayYear today.DayMonth
|> Calendar.today today
|> fun c -> Calendar.renderThemed theme term.ColourLevel c (term.Width())
|> fun s -> term.Write(s + "\n")
```

Today is the theme's `Accent` colour and is also drawn `( )`, so it shows when the output is piped:

```
    December 2026
 Mo Tu We Th Fr Sa Su
     1  2  3  4( 5) 6
  7  8  9 10 11 12 13
 14 15 16 17 18 19 20
 21 22 23 24 25 26 27
 28 29 30 31
```

`CalendarDate.tryCreate` returns an option, so a bad date is a `None`, never an exception.

## Mark deadlines

Mark days by list, by range or by rule. They are drawn `[ ]` in the gaps beside the number, and in the theme's `Warning` colour:

```fsharp
let day y m d = (CalendarDate.tryCreate y m d).Value

Calendar.month 2026 12
|> Calendar.today (day 2026 12 5)
|> Calendar.markDates [ day 2026 12 24; day 2026 12 31 ]
|> Calendar.markRange (day 2026 12 11) (day 2026 12 13)
|> fun c -> Calendar.render c 40
```

Marks add up. A rule marks by anything you can compute, such as every Friday:

```fsharp
Calendar.mark (fun d -> CalendarDate.dayOfWeek d = Weekday.Friday)
```

To colour deadlines differently, choose the look from the date:

```fsharp
let style =
    CalendarStyle.themed
    |> CalendarStyle.markedBy (fun d ->
        if d.DayOfMonth < 15 then Some(TableLook.Themed ThemeElement.Failure) else Some(TableLook.Themed ThemeElement.Warning))

Calendar.renderStyled style theme term.ColourLevel calendar 40
```

A calendar with marks or a `today` is 22 columns wide instead of 20 (the brackets need a column on each side).

## Show a year, or a quarter

```fsharp
Calendar.renderYear 2026 (term.Width())
```

draws the year over twelve months, as many per row as fit (three in 64 columns, four in 86). For other months, or a year with the options of a template:

```fsharp
let template = Calendar.month 1 1 |> Calendar.weekNumbers |> Calendar.today today

// October to December
Calendar.run template 2026 10 3 |> fun q -> Calendar.renderMonths q 80

// the whole year with the template's options, coloured
Calendar.renderYearOfThemed theme term.ColourLevel template 2026 (term.Width())
```

## Start the week on Sunday

```fsharp
Calendar.month 2026 12 |> Calendar.sundayFirst
```

`Calendar.firstDay Weekday.Saturday` works too.

## Show week numbers

```fsharp
Calendar.month 2026 12 |> Calendar.weekNumbers
```

adds ISO 8601 week numbers on the left. 2021-01-01 is in week 53 and 2026-01-01 is in week 1, as ISO 8601 says.

## Use your own language

Pass twelve month names from January and seven weekday names from Monday. Nothing is looked up from the culture:

```fsharp
let months = [ "Januar"; "Februar"; "März"; "April"; "Mai"; "Juni"; "Juli"; "August"; "September"; "Oktober"; "November"; "Dezember" ]
let days = [ "Montag"; "Dienstag"; "Mittwoch"; "Donnerstag"; "Freitag"; "Samstag"; "Sonntag" ]

Calendar.month 2026 12 |> Calendar.names months days |> Calendar.headerWidth 2
```

## Put it in a box, or next to other output

```fsharp
Calendar.month 2026 12 |> Calendar.border Border.rounded           // a frame drawn by a Panel

Panel.contentWith (fun w -> Calendar.render calendar w) |> Panel.title "Release"   // inside your own panel

Block.joinH Top 3 [ Calendar.render calendar 40; Figlet.renderThemed theme level "Flap" ]
```

## Use ASCII for logs

```fsharp
Calendar.month 2026 12
|> Calendar.border Border.rounded
|> Calendar.neighbours Neighbours.Shown
|> Calendar.ascii
```

The border is `+`, `-` and `|`, neighbouring days are `-`, and the markers are ASCII already. Pass `NoColour` (or use `Calendar.render`) when output is piped; the result is the same text.

## Fit a narrow terminal

You do not have to check the width. A month needs 20 columns (22 with marks, more with week numbers and a border); below that it drops the border, then the week numbers, and finally writes the days as wrapped text, with marked days still bracketed. It never overflows and a width below 1 gives the empty string. The exact steps are in the [Calendar reference](../reference/calendar.md#width).
