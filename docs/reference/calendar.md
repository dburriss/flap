# Calendar reference

A month drawn as a grid of days in `Flap.Console`, with optional marked days, and a run of months or a whole year. Like the other components it is pure: data in, string out, width passed in, a plain `render` and a `renderStyled` / `renderThemed` that equals the plain one at `NoColour`. It never reads the clock or the culture: the caller passes "today" and any names. Every example below was produced by running the code. For tasks see [Show a calendar](../how-to/calendar.md).

```fsharp
open Flap.Console

Calendar.month 2026 12 |> Calendar.render <| 80
```

```
   December 2026
Mo Tu We Th Fr Sa Su
    1  2  3  4  5  6
 7  8  9 10 11 12 13
14 15 16 17 18 19 20
21 22 23 24 25 26 27
28 29 30 31
```

A month is 20 columns wide: seven cells of two columns (numbers right-aligned) and six gaps of one, with the title centred over the grid. Out of scope: a date picker, an interactive prompt, an events list and an agenda view.

## Dates

`CalendarDate` is `{ DayYear; DayMonth; DayOfMonth }` in the proleptic Gregorian calendar, years 1 to 9999, with no `System.DateTime`, culture or time zone, so the answers are the same under .NET, any culture and Fable.

| Function | What it does |
|---|---|
| `CalendarDate.tryCreate year month day` | `Some date` for a real day, `None` otherwise (never throws) |
| `CalendarDate.isLeapYear year` | 1900 and 2100 are not leap years; 2000 and 2024 are |
| `CalendarDate.daysInMonth year month` | 28 to 31, or 0 for a month that is not 1 to 12 |
| `CalendarDate.dayOfWeek date` | A `Weekday` (`Weekday.Monday` ... `Weekday.Sunday`), by Sakamoto's algorithm |
| `CalendarDate.weekdayIndex weekday` | Monday 0 ... Sunday 6 |
| `CalendarDate.isoWeek date` | The ISO 8601 `(year, week)`: 2021-01-01 is `(2020, 53)`, 2024-12-30 is `(2025, 1)` |
| `CalendarDate.addDays n date` | `None` outside years 1 to 9999 |
| `CalendarDate.daysBetween a b`, `toIso date` | A count of days; `2026-12-05` |

Tests check `dayOfWeek` and `isoWeek` against `System.DateTime` and `ISOWeek` for every day of years 1 to 9999. The plain output was also compared with the real `cal` and `ncal -w` for 131 months from 1753 on (Sunday first against `cal`, Monday first with week numbers against `ncal -w`) with no differences; `cal` uses the Julian calendar before 1752, which this does not.

## Building a month

`Calendar.month year month` starts a calendar; a year or month out of range is moved to the nearest valid one, so a calendar can always be drawn. Pipe options in.

| Option | Effect |
|---|---|
| `Calendar.firstDay weekday`, `mondayFirst`, `sundayFirst` | The weekday a week starts on (Monday by default; any weekday works) |
| `Calendar.names months weekdays` | Twelve month names from January and seven weekday names from Monday, so nothing depends on the culture. A list of the wrong length keeps the English names |
| `Calendar.headerWidth n` | Letters of a weekday name in the header: 1, 2 (default) or 3. With 3 the cells are three columns wide |
| `Calendar.weekNumbers` | A column of ISO 8601 week numbers on the left, headed `Wk` |
| `Calendar.neighbours Neighbours.Shown` | The days of the neighbouring months in the empty cells (`Neighbours.Hidden` by default) |
| `Calendar.border border` / `noBorder` | A frame drawn by a `Panel`: any `Border` preset (`Border.rounded`, `Border.double`, ...) |
| `Calendar.ascii` | `+`, `-` and `|` for the border and `-` for neighbouring days |
| `Calendar.today date` | Point out a day (the caller passes it) |
| `Calendar.mark rule`, `markDates dates`, `markRange first last`, `noMarks` | Mark days (they add up) |

```fsharp
Calendar.month 2026 12 |> Calendar.sundayFirst
Calendar.month 2026 12 |> Calendar.weekNumbers
Calendar.month 2026 12 |> Calendar.neighbours Neighbours.Shown
```

```
   December 2026            December 2026           December 2026
Su Mo Tu We Th Fr Sa   Wk Mo Tu We Th Fr Sa Su   Mo Tu We Th Fr Sa Su
       1  2  3  4  5   49     1  2  3  4  5  6   30  1  2  3  4  5  6
 6  7  8  9 10 11 12   50  7  8  9 10 11 12 13    7  8  9 10 11 12 13
13 14 15 16 17 18 19   51 14 15 16 17 18 19 20   14 15 16 17 18 19 20
20 21 22 23 24 25 26   52 21 22 23 24 25 26 27   21 22 23 24 25 26 27
27 28 29 30 31         53 28 29 30 31            28 29 30 31  1  2  3
```

(Sunday first, week numbers and neighbouring days, side by side with `Block.joinH`.)

### Week numbers

The number on a row is the ISO 8601 week of the row's Thursday. With weeks that start on Monday that is exactly ISO 8601 (so 2020-12-31 and 2021-01-01 are in week 53 and 2026-01-01 is in week 1); with another first day it is the ISO week that holds most of the row. The column is two digits wide, with one space before the first day.

### Neighbouring days

With `Neighbours.Shown` the empty cells of the first and last weeks show the numbers of the days of the neighbouring months (muted when coloured). Without colour they look like the month's own days, so use `Calendar.ascii` (they become `-`) or colour with them:

```
   December 2026
Mo Tu We Th Fr Sa Su
 -  1  2  3  4  5  6
 7  8  9 10 11 12 13
14 15 16 17 18 19 20
21 22 23 24 25 26 27
28 29 30 31  -  -  -
```

Days that would fall before year 1 or after year 9999 are blank.

### Names and header width

```
   Dezember 2026              December 2026             December 2026
Mo Di Mi Do Fr Sa So   Mon Tue Wed Thu Fri Sat Sun    M  T  W  T  F  S  S
    1  2  3  4  5  6         1   2   3   4   5   6       1  2  3  4  5  6
 7  8  9 10 11 12 13     7   8   9  10  11  12  13    7  8  9 10 11 12 13
14 15 16 17 18 19 20    14  15  16  17  18  19  20   14 15 16 17 18 19 20
21 22 23 24 25 26 27    21  22  23  24  25  26  27   21 22 23 24 25 26 27
28 29 30 31             28  29  30  31               28 29 30 31
```

From left to right: German names passed to `Calendar.names`, `headerWidth 3` and `headerWidth 1`.
A month and year wider than the grid (a long custom name) is cut with `…`. `headerWidth 1` is a letter right-aligned over each number.

### Borders

`Calendar.border` takes any `Border` and draws it with a `Panel`, with one column of padding inside, so a bordered month is four columns wider. `Calendar.ascii` converts the border with `Border.toAscii`.

```
╭──────────────────────╮    +----------------------+    ╔══════════════════════╗
│    December 2026     │    |    December 2026     |    ║    December 2026     ║
│ Mo Tu We Th Fr Sa Su │    | Mo Tu We Th Fr Sa Su |    ║ Mo Tu We Th Fr Sa Su ║
│     1  2  3  4  5  6 │    |     1  2  3  4  5  6 |    ║     1  2  3  4  5  6 ║
│  7  8  9 10 11 12 13 │    |  7  8  9 10 11 12 13 |    ║  7  8  9 10 11 12 13 ║
│ 14 15 16 17 18 19 20 │    | 14 15 16 17 18 19 20 |    ║ 14 15 16 17 18 19 20 ║
│ 21 22 23 24 25 26 27 │    | 21 22 23 24 25 26 27 |    ║ 21 22 23 24 25 26 27 ║
│ 28 29 30 31          │    | 28 29 30 31          |    ║ 28 29 30 31          ║
╰──────────────────────╯    +----------------------+    ╚══════════════════════╝
```

(`Border.rounded`, `Border.rounded` with `ascii`, and `Border.double`.) No border is the default.

## Marked days

`Calendar.today date` and `Calendar.mark rule` point out days, and they show **without colour** so they survive a pipe or a log. The marker never changes the width of a cell: the brackets sit in the one-space gaps beside the day.

| Marker | Meaning |
|---|---|
| `[12]` | A marked day |
| `(5)` | The day passed to `Calendar.today` |
| `{5}` | A day that is both |

A gap shows the closing bracket of the day before it, or the opening bracket of the day after it; between two days with the same marker it stays a space, so a run is bracketed at its ends. Where a marked day meets a differently marked one the closing bracket wins; colour tells them apart.

```fsharp
let day y m d = (CalendarDate.tryCreate y m d).Value

Calendar.month 2026 12
|> Calendar.today (day 2026 12 5)
|> Calendar.markRange (day 2026 12 11) (day 2026 12 13)
|> Calendar.markDates [ day 2026 12 24 ]
```

```
    December 2026
 Mo Tu We Th Fr Sa Su
     1  2  3  4( 5) 6
  7  8  9 10[11 12 13]
 14 15 16 17 18 19 20
 21 22 23[24]25 26 27
 28 29 30 31
```

The first and last columns have no gap to borrow, so **a calendar with marks (or a `today`) has a one-column gutter on each side and is 22 columns wide, not 20**, whether or not the month contains a marked day: all twelve months of a year view stay the same width. Marks add up (`mark`, `markDates` and `markRange` each add days), and `noMarks` clears marks and today. `mark` takes any rule, such as a weekend:

```fsharp
Calendar.month 2026 12
|> Calendar.mark (fun d -> CalendarDate.dayOfWeek d = Weekday.Saturday || CalendarDate.dayOfWeek d = Weekday.Sunday)
```

Marks are never lost to a narrow width: a month with marks that does not fit 22 columns is written as a list where the brackets fit (see below).

## Several months

`Calendar.run template year month count` gives `count` months from a month, each with the options of `template` and rolling over into the next year; `Calendar.yearOf template year` is its twelve months. `Calendar.renderMonths months width` lays them out with `Block.grid` (two spaces between months), as many per row as fit; `renderMonthsWith` takes your own `GridOptions`. Each month is drawn for the width, so a width too narrow for one falls back as a single month does.

```fsharp
Calendar.run (Calendar.month 1 1) 2026 10 3 |> fun q -> Calendar.renderMonths q 66
```

```
    October 2026         November 2026         December 2026
Mo Tu We Th Fr Sa Su  Mo Tu We Th Fr Sa Su  Mo Tu We Th Fr Sa Su
          1  2  3  4                     1      1  2  3  4  5  6
 5  6  7  8  9 10 11   2  3  4  5  6  7  8   7  8  9 10 11 12 13
12 13 14 15 16 17 18   9 10 11 12 13 14 15  14 15 16 17 18 19 20
19 20 21 22 23 24 25  16 17 18 19 20 21 22  21 22 23 24 25 26 27
26 27 28 29 30 31     23 24 25 26 27 28 29  28 29 30 31
                      30
```

At width 50 the same quarter is two months and then one:

```
    October 2026         November 2026
Mo Tu We Th Fr Sa Su  Mo Tu We Th Fr Sa Su
          1  2  3  4                     1
 5  6  7  8  9 10 11   2  3  4  5  6  7  8
12 13 14 15 16 17 18   9 10 11 12 13 14 15
19 20 21 22 23 24 25  16 17 18 19 20 21 22
26 27 28 29 30 31     23 24 25 26 27 28 29
                      30
   December 2026
Mo Tu We Th Fr Sa Su
    1  2  3  4  5  6
 7  8  9 10 11 12 13
14 15 16 17 18 19 20
21 22 23 24 25 26 27
28 29 30 31
```

`Calendar.renderYear 2026 80` draws the year centred over its months; `renderYearOf template year width` takes the options of a template. Three months fit in 64 columns, four in 86:

```
                              2026

    January 2026         February 2026           March 2026
Mo Tu We Th Fr Sa Su  Mo Tu We Th Fr Sa Su  Mo Tu We Th Fr Sa Su
          1  2  3  4                     1                     1
 5  6  7  8  9 10 11   2  3  4  5  6  7  8   2  3  4  5  6  7  8
12 13 14 15 16 17 18   9 10 11 12 13 14 15   9 10 11 12 13 14 15
19 20 21 22 23 24 25  16 17 18 19 20 21 22  16 17 18 19 20 21 22
26 27 28 29 30 31     23 24 25 26 27 28     23 24 25 26 27 28 29
                                            30 31
     April 2026             May 2026             June 2026
...
```

Months of different heights are top-aligned, as `Block.grid` does. A month is a string, so it also fits a `Panel`, a `Region` leaf or any grid cell:

```
╭─ Release ────────────╮
│    December 2026     │
│ Mo Tu We Th Fr Sa Su │
│     1  2  3  4  5  6 │
│  7  8  9 10 11 12 13 │
│ 14 15 16 17 18 19 20 │
│ 21 22 23 24 25 26 27 │
│ 28 29 30 31          │
╰──────────────────────╯
```

## Width

A width below 1 gives the empty string, and **no line is ever wider than the width**. What a month needs, with all the options asked for:

| Month | Columns |
|---|---|
| Plain, 2-letter header | 20 |
| 3-letter header | 27 |
| With marks or `today` | 22 |
| With week numbers | +3 (the week column replaces the left gutter of a marked month) |
| With a border | +4 |

When the width is smaller, the month gives up, in this order:

1. a 3-letter header becomes 2 letters (a 1-letter header would not save a column: cells stay two columns wide);
2. the border;
3. the week numbers;
4. the grid: the days are written as running text, wrapped to the width.

So a bordered month with week numbers (27) is 26 columns without the border, 22 without the week numbers, and 19 columns is a list. A month with marks needs 22 and is a list at 21, so marks are never silently lost: in the list the brackets fit, as `(5)` and `[11]`. A "no gap" grid is not offered because two-digit numbers would run together (`10111213`).

```
December 2026: 1 2 3         (width 21 with marks)
4 (5) 6 7 8 9 10 [11]
[12] [13] 14 15 16 17
18 19 20 21 22 23
[24] 25 26 27 28 29
30 31
```

```
December 2026: 1 2           (width 19, no marks)
3 4 5 6 7 8 9 10 11
12 13 14 15 16 17
18 19 20 21 22 23
24 25 26 27 28 29
30 31
```

At width 1 the text breaks between characters, one per line; it never overflows. The exact steps are pinned by tests: with week numbers and a border the full month is 27 columns, 23 to 26 draw it without the border, 20 to 22 without the week numbers, and 19 or less is the list.

## Colour and themes

`Calendar.renderStyled style theme level calendar width` paints a month, `Calendar.renderThemed theme level calendar width` is `renderStyled CalendarStyle.themed`: every built-in theme (`Theme.all`) gets a calendar in its own colours with no per-theme code.

| Part | Look in `CalendarStyle.themed` | Why |
|---|---|---|
| Title | `Header`, **without its underline** | A heading; the named themes underline `Header`, which would underline the month name |
| Weekday names, week numbers, neighbouring days, border | `Muted` | Chrome and context: present, but behind the days |
| Weekends | `Placeholder` | A second hue that is not `Accent` or `Warning` in any built-in theme |
| Today | `Accent` | "Something to draw the eye to" |
| A marked day | `Warning` | A deadline, something to be careful about |
| Ordinary days | none: the terminal's own text colour | Most of the grid stays quiet and legible on any background |

A day's look is the first that applies of: marked, today, neighbouring month, weekend, ordinary. Layout is decided on plain text, so **widths never change with colour** and at `NoColour` the result equals `render`. Each piece (a number, a bracket, a weekday name) is painted on its own and its style closed straight after (`␛[0m`); the padding of a right-aligned number and the gaps between cells are never painted, and ordinary days are not painted at all. December 2026 in `winter`, true colour, with today the 5th and the 24th marked (`␛` is the escape character):

```
    ␛[1;38;2;236;239;244mDecember 2026␛[0m
 ␛[38;2;157;169;189mMo␛[0m ␛[38;2;157;169;189mTu␛[0m ␛[38;2;157;169;189mWe␛[0m ␛[38;2;157;169;189mTh␛[0m ␛[38;2;157;169;189mFr␛[0m ␛[38;2;157;169;189mSa␛[0m ␛[38;2;157;169;189mSu␛[0m
 ␛[38;2;157;169;189m30␛[0m  1  2  3  4␛[38;2;190;157;184m(␛[0m ␛[38;2;190;157;184m5␛[0m␛[38;2;190;157;184m)␛[0m ␛[38;2;143;180;218m6␛[0m
```

At `Colour16` the theme's `Basic` variant is used (here `␛[90m` for the weekday names, `␛[96m` for today, `␛[95m` for a weekend, `␛[93m` for a marked day); at `Colour256` the nearest palette colour; at `NoColour` nothing. Colour costs bytes, not columns: a year view of 2,178 characters plain is 4,085 at `Colour16`, 5,339 at `Colour256` and 7,011 at `TrueColour` (twelve months, today and a marked day, winter theme, width 120).

Every colour of every named theme reaches 4.5:1 against the background the theme is designed for and a typical background of its kind (a test checks it); the [themes reference](themes.md#calendars) lists the colours and contrast of each theme with a preview. The `default` theme uses the terminal's own 16 colours, so it has no background to check against; there weekend and today are both cyan, and today is told apart by its `( )`.

### Styles

`CalendarStyle` holds a `TableLook option` for each part (`TableLook.Fixed style` or `TableLook.Themed element`), and `CalendarMarkedLook` is a function of the date, so a caller can colour deadlines by rule. It is only asked about days that `Calendar.mark` picked.

| Field | Part |
|---|---|
| `CalendarTitleLook` | The month and year (an underline is dropped) |
| `CalendarWeekdaysLook` | The weekday names |
| `CalendarDayLook` | Ordinary days |
| `CalendarWeekendLook` | Saturdays and Sundays |
| `CalendarTodayLook` | The day passed to `today` |
| `CalendarMarkedLook` | `CalendarDate -> TableLook option`, for marked days |
| `CalendarOutsideLook` | Days of the neighbouring months |
| `CalendarWeekNumberLook` | Week numbers and `Wk` |
| `CalendarFrameLook` | The border |

`CalendarStyle.empty` and `themed` are the starting points; `title`, `weekdays`, `day`, `weekend`, `today`, `marked`, `markedBy`, `outside`, `weekNumber` and `frame` change one part.

```fsharp
let urgent d = if d.DayOfMonth < 15 then Some(TableLook.Themed ThemeElement.Failure) else Some(TableLook.Themed ThemeElement.Warning)

Calendar.renderStyled (CalendarStyle.themed |> CalendarStyle.markedBy urgent) theme level calendar 40
```

`renderMonthsStyled`, `renderMonthsThemed`, `renderYearOfStyled`, `renderYearOfThemed`, `renderYearStyled` and `renderYearThemed` do the same for runs of months and years.

## ASCII

`Calendar.ascii` draws the border with `+`, `-` and `|` and shows neighbouring days as `-`; the markers (`[ ]`, `( )`, `{ }`) are ASCII already, so a calendar for a log has only ASCII (a test checks every option on). Month and weekday names are whatever you pass.

## Functions

| Function | What it does |
|---|---|
| `Calendar.month year month`, `ofDate date` | A calendar for a month |
| `Calendar.firstDay`, `mondayFirst`, `sundayFirst`, `names`, `headerWidth`, `weekNumbers`, `neighbours`, `border`, `noBorder`, `ascii` | Options |
| `Calendar.today`, `mark`, `markDates`, `markRange`, `noMarks` | Marked days |
| `Calendar.render calendar width` | Draw a month |
| `Calendar.renderStyled style theme level calendar width`, `renderThemed theme level calendar width` | Coloured |
| `Calendar.run template year month count`, `yearOf template year` | Months to draw |
| `Calendar.renderMonths months width`, `renderMonthsWith options`, `monthsGrid` | Months in a grid |
| `Calendar.renderYear year width`, `renderYearOf template year width` | A year |
| `Calendar.renderMonthsStyled`, `renderMonthsThemed`, `renderMonthsStyledWith`, `renderYearStyled`, `renderYearThemed`, `renderYearOfStyled`, `renderYearOfThemed` | Coloured months and years |
| `CalendarStyle` | `empty`, `themed`, `title`, `weekdays`, `day`, `weekend`, `today`, `marked`, `markedBy`, `outside`, `weekNumber`, `frame` |
| `CalendarDate`, `Weekday`, `Neighbours` | Types (`Weekday` and `Neighbours` are used qualified) |

## Related

- [Show a calendar](../how-to/calendar.md)
- [Themes](themes.md#calendars): the colours of each theme
- [Layout reference](layout.md): panels, grids and regions that hold a month
- [Charts reference](charts.md), [FIGlet reference](figlet.md)
