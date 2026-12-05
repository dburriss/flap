namespace Flap.Console

/// Whether the days of the months next to the one drawn are shown in the empty cells of its first and last
/// weeks. Used qualified: `Neighbours.Shown`.
[<RequireQualifiedAccess>]
type Neighbours =
    /// Blank cells (the default).
    | Hidden
    /// The numbers of the neighbouring days (muted when coloured; `-` with `Calendar.ascii`).
    | Shown

/// A month as data. Build with `Calendar.month`, draw with `Calendar.render`.
type Calendar =
    { CalendarYear: int
      CalendarMonth: int
      /// The weekday a week starts on.
      CalendarFirstDay: Weekday
      /// Twelve month names, January first.
      CalendarMonthNames: string list
      /// Seven weekday names, Monday first (whatever `CalendarFirstDay` is).
      CalendarWeekdayNames: string list
      /// Letters of a weekday name in the header: 1, 2 or 3.
      CalendarHeaderWidth: int
      CalendarWeekNumbers: bool
      CalendarNeighbours: Neighbours
      /// A frame around the month, drawn with a `Panel`.
      CalendarBorder: Border option
      CalendarAscii: bool
      /// A day to point out, shown as `( )` and in its own colour.
      CalendarToday: CalendarDate option
      /// Which days are marked, shown as `[ ]` and in their own colour. `None` when nothing is marked.
      CalendarMarked: (CalendarDate -> bool) option }

/// The parts of a calendar a style can colour.
type internal CalendarPart =
    | PartTitle
    | PartWeekdays
    | PartWeekNumber
    | PartOutside
    | PartOrdinary
    | PartWeekend
    | PartToday
    | PartMarked of CalendarDate
    /// Not painted: padding and gaps.
    | PartBlank

/// Months drawn as grids of days, one two-character cell per day. Pure: data in, string out, the width passed in.
///
///     Calendar.month 2026 12 |> Calendar.weekNumbers |> Calendar.render <| 40
///
/// A month is 20 columns wide: seven cells of two columns and six gaps of one, with the title centred over the
/// grid. English names by default; pass your own with `Calendar.names` so nothing depends on the culture.
module Calendar =

    let private englishMonths =
        [ "January"; "February"; "March"; "April"; "May"; "June"; "July"; "August"; "September"; "October"; "November"; "December" ]

    let private englishWeekdays = [ "Monday"; "Tuesday"; "Wednesday"; "Thursday"; "Friday"; "Saturday"; "Sunday" ]

    /// The month `month` (1 to 12) of `year` (1 to 9999): weeks start on Monday, a two-letter header, English
    /// names, no week numbers, no neighbouring days, no border. A year or month out of range is moved to the
    /// nearest valid one, so a calendar can always be drawn.
    let month (year: int) (month: int) : Calendar =
        { CalendarYear = max 1 (min 9999 year)
          CalendarMonth = max 1 (min 12 month)
          CalendarFirstDay = Weekday.Monday
          CalendarMonthNames = englishMonths
          CalendarWeekdayNames = englishWeekdays
          CalendarHeaderWidth = 2
          CalendarWeekNumbers = false
          CalendarNeighbours = Neighbours.Hidden
          CalendarBorder = None
          CalendarAscii = false
          CalendarToday = None
          CalendarMarked = None }

    /// The month of a date.
    let ofDate (date: CalendarDate) : Calendar = month date.DayYear date.DayMonth

    /// Weeks start on this day (Monday by default).
    let firstDay (day: Weekday) (c: Calendar) : Calendar = { c with CalendarFirstDay = day }
    let mondayFirst (c: Calendar) : Calendar = firstDay Weekday.Monday c
    let sundayFirst (c: Calendar) : Calendar = firstDay Weekday.Sunday c

    /// Month and weekday names: twelve starting with January and seven starting with Monday. A list of the
    /// wrong length keeps the English names for that part.
    let names (months: string list) (weekdays: string list) (c: Calendar) : Calendar =
        { c with
            CalendarMonthNames = (if months.Length = 12 then months else c.CalendarMonthNames)
            CalendarWeekdayNames = (if weekdays.Length = 7 then weekdays else c.CalendarWeekdayNames) }

    /// How many letters of a weekday name the header shows: 1, 2 (the default) or 3. A 3-letter header makes
    /// the cells three columns wide.
    let headerWidth (n: int) (c: Calendar) : Calendar = { c with CalendarHeaderWidth = max 1 (min 3 n) }

    /// A column of ISO 8601 week numbers on the left, headed `Wk`.
    let weekNumbers (c: Calendar) : Calendar = { c with CalendarWeekNumbers = true }

    /// Show or hide the days of the neighbouring months.
    let neighbours (n: Neighbours) (c: Calendar) : Calendar = { c with CalendarNeighbours = n }

    /// A frame around the month: any preset (`Border.rounded`, `Border.Unicode`, ...).
    let border (b: Border) (c: Calendar) : Calendar = { c with CalendarBorder = Some b }

    /// No frame (the default).
    let noBorder (c: Calendar) : Calendar = { c with CalendarBorder = None }

    /// ASCII only: the frame is drawn with `+`, `-` and `|` and neighbouring days are `-`.
    let ascii (c: Calendar) : Calendar = { c with CalendarAscii = true }

    // ---- marks ----------------------------------------------------------------------------------------

    /// Point out a day, normally today (the caller passes it: the library never reads the clock). The day is
    /// drawn `( )` and, coloured, in its own look.
    let today (date: CalendarDate) (c: Calendar) : Calendar = { c with CalendarToday = Some date }

    /// Mark the days a rule picks, such as a weekend or a range. A marked day is drawn `[ ]`: the brackets sit
    /// in the gaps beside the day, so cells keep their width, and a run of marked days is bracketed at its
    /// ends (`[11 12 13]`). A calendar with marks (or a `today`) has a one-column gutter on each side, so it
    /// is 22 columns wide instead of 20, whether or not the month has a marked day in it.
    /// Marks add up: a day is marked when any `mark`, `markDates` or `markRange` call picks it.
    let mark (rule: CalendarDate -> bool) (c: Calendar) : Calendar =
        match c.CalendarMarked with
        | Some earlier -> { c with CalendarMarked = Some(fun d -> earlier d || rule d) }
        | None -> { c with CalendarMarked = Some rule }

    /// Mark these days.
    let markDates (dates: CalendarDate list) (c: Calendar) : Calendar = mark (fun d -> List.contains d dates) c

    /// Mark every day from the first to the last date, both included.
    let markRange (first: CalendarDate) (last: CalendarDate) (c: Calendar) : Calendar =
        mark (fun d -> CalendarDate.daysBetween first d >= 0 && CalendarDate.daysBetween d last >= 0) c

    /// Remove the marks and today.
    let noMarks (c: Calendar) : Calendar = { c with CalendarToday = None; CalendarMarked = None }

    // ---- layout ---------------------------------------------------------------------------------------

    // The first `n` columns of a name, never splitting a surrogate pair.
    let private prefix (n: int) (s: string) : string =
        let sb = System.Text.StringBuilder()
        let mutable i = 0
        let mutable go = true

        while go && i < s.Length do
            let size = if int s.[i] >= 0xD800 && int s.[i] <= 0xDBFF && i + 1 < s.Length then 2 else 1
            let next = s.Substring(i, size)

            if Width.display (sb.ToString() + next) <= n then
                sb.Append next |> ignore
                i <- i + size
            else
                go <- false

        sb.ToString()

    // A piece of a line and the part it belongs to.
    type private Seg = string * CalendarPart

    let private cellWidth (c: Calendar) : int = max 2 c.CalendarHeaderWidth

    let private hasMarks (c: Calendar) : bool = c.CalendarMarked.IsSome || c.CalendarToday.IsSome

    // How a day is marked: 0 not, 1 marked, 2 today, 3 both.
    let private markOf (c: Calendar) (date: CalendarDate) : int =
        (match c.CalendarMarked with
         | Some rule when rule date -> 1
         | _ -> 0)
        + (if c.CalendarToday = Some date then 2 else 0)

    let private opening (mark: int) : string =
        match mark with
        | 1 -> "["
        | 2 -> "("
        | 3 -> "{"
        | _ -> " "

    let private closing (mark: int) : string =
        match mark with
        | 1 -> "]"
        | 2 -> ")"
        | 3 -> "}"
        | _ -> " "

    // The lines of the grid (weekday header first) as pieces, and the grid's width. `weekNumbers` is passed
    // separately so the width fallbacks can drop them.
    let private grid (c: Calendar) (weekNumbers: bool) : Seg list list * int =
        let cw = cellWidth c
        let marks = hasMarks c
        let year, month = c.CalendarYear, c.CalendarMonth
        let first = CalendarDate.ordinalOf year month 1
        let startIndex = CalendarDate.weekdayIndex c.CalendarFirstDay
        let lead = (CalendarDate.mondayIndex year month 1 - startIndex + 7) % 7
        let days = CalendarDate.daysInMonth year month
        let weeks = (lead + days + 6) / 7
        let blank = String.replicate cw " "

        let weekdayCell (j: int) : Seg =
            let name = List.item ((startIndex + j) % 7) c.CalendarWeekdayNames
            Width.pad Right cw (prefix c.CalendarHeaderWidth name), PartWeekdays

        // A cell: its text, its part, and how it is marked.
        let cell (start: int) (j: int) : string * CalendarPart * int =
            let y, m, d = CalendarDate.civilOf (start + j)
            let weekend = (startIndex + j) % 7 >= 5

            if m = month && y = year then
                let date = { DayYear = y; DayMonth = m; DayOfMonth = d }
                let mk = markOf c date

                let part =
                    if mk &&& 1 = 1 then PartMarked date
                    elif mk = 2 then PartToday
                    elif weekend then PartWeekend
                    else PartOrdinary

                Width.pad Right cw (string d), part, mk
            elif c.CalendarNeighbours = Neighbours.Shown && y >= 1 && y <= 9999 then
                Width.pad Right cw (if c.CalendarAscii then "-" else string d), PartOutside, 0
            else
                blank, PartBlank, 0

        // The piece between two cells, or beside the first and last: a bracket when a marked day is next to it.
        let between (a: string * CalendarPart * int) (b: string * CalendarPart * int) : Seg =
            let _, pa, ma = a
            let _, pb, mb = b

            if ma = mb then " ", PartBlank
            elif ma <> 0 then closing ma, pa
            else opening mb, pb

        let row (w: int) : Seg list =
            let start = first - lead + w * 7
            let cells = [ for j in 0..6 -> cell start j ]
            let none = "", PartBlank, 0
            let inner = cells |> List.mapi (fun j cl -> if j = 0 then [] else [ between cells.[j - 1] cl ])
            let body = List.zip cells inner |> List.collect (fun ((t, p, _), gap) -> gap @ [ t, p ])

            let number : Seg list =
                if weekNumbers then
                    let _, wk = CalendarDate.isoWeekOfOrdinal (start + (3 - startIndex + 7) % 7) 3
                    [ Width.pad Right 2 (string wk), PartWeekNumber ]
                else
                    []

            let left : Seg list =
                if marks then [ between none cells.[0] ]
                elif weekNumbers then [ " ", PartBlank ]
                else []

            let right : Seg list = if marks then [ between cells.[6] none ] else []
            number @ left @ body @ right

        let header : Seg list =
            let number : Seg list =
                if weekNumbers then [ (if c.CalendarHeaderWidth = 1 then " W" else "Wk"), PartWeekNumber ] else []

            let edge : Seg list = if weekNumbers || marks then [ " ", PartBlank ] else []

            let body = [ for j in 0..6 -> if j = 0 then [ weekdayCell j ] else [ " ", PartBlank; weekdayCell j ] ] |> List.concat
            number @ edge @ body @ (if marks then [ " ", PartBlank ] else [])

        let rows = header :: [ for w in 0 .. weeks - 1 -> row w ]
        rows, rows.Head |> List.sumBy (fun (t, _) -> Width.display t)

    // ---- one month --------------------------------------------------------------------------------------

    let private titleText (c: Calendar) : string =
        sprintf "%s %d" (List.item (c.CalendarMonth - 1) c.CalendarMonthNames) c.CalendarYear

    // The month as a block: title, grid, frame. `paint` colours a piece; `frame` draws the border round a block.
    let private drawn
        (paint: CalendarPart -> string -> string)
        (frame: Border -> string -> string)
        (c: Calendar)
        (weekNumbers: bool)
        : string =
        let rows, gridWidth = grid c weekNumbers
        let body = rows |> List.map (fun segs -> segs |> List.map (fun (t, p) -> if p = PartBlank then t else paint p t) |> String.concat "")
        let title = Width.truncate gridWidth (titleText c)
        let pad = gridWidth - Width.display title
        let left = pad / 2
        let heading = String.replicate left " " + paint PartTitle title + String.replicate (pad - left) " "
        let block = String.concat "\n" (heading :: body)

        match c.CalendarBorder with
        | None -> block
        | Some b -> frame (if c.CalendarAscii then Border.toAscii b else b) block

    let private plainFrame (b: Border) (block: string) : string =
        Panel.contentWith (fun _ -> block) |> Panel.border b |> fun p -> Panel.render p (Block.width block + 4)

    /// Draw the month. Lines are as wide as the month, so every line of a month is the same width; the width
    /// given is only checked (a width below 1 gives the empty string).
    let render (c: Calendar) (width: int) : string =
        if width < 1 then "" else drawn (fun _ t -> t) plainFrame c c.CalendarWeekNumbers

    // ---- several months ---------------------------------------------------------------------------------

    /// `count` months from a month of a year, each with the options of `template` (first day, names, borders,
    /// marks, ...) and rolling over into the next year: `Calendar.run (Calendar.month 2026 1) 2026 10 3` is the
    /// last quarter. A count below 1 gives no months, and months stop at December 9999.
    let run (template: Calendar) (year: int) (month: int) (count: int) : Calendar list =
        let start = (max 1 (min 9999 year) - 1) * 12 + (max 1 (min 12 month) - 1)

        [ for i in 0 .. count - 1 do
              let n = start + i
              if n < 9999 * 12 then yield { template with CalendarYear = n / 12 + 1; CalendarMonth = n % 12 + 1 } ]

    /// The twelve months of a year with the options of `template`.
    let yearOf (template: Calendar) (year: int) : Calendar list = run template year 1 12

    /// Months in rows and columns, as many per row as fit in `width` (`Block.grid`), with these grid options
    /// (the gap between months, the vertical alignment, a cap with `GridOptions.maxColumns`, ...). Each month
    /// is drawn for the width, so a width too narrow for one falls back as `render` does.
    let renderMonthsWith (options: GridOptions) (months: Calendar list) (width: int) : string =
        if width < 1 || months.IsEmpty then "" else Block.grid options (months |> List.map (fun c -> render c width)) width

    /// The grid options `renderMonths` uses: two spaces between months.
    let monthsGrid : GridOptions = GridOptions.defaults |> GridOptions.gap 2

    /// `renderMonthsWith` with two spaces between months.
    let renderMonths (months: Calendar list) (width: int) : string = renderMonthsWith monthsGrid months width

    /// A year as twelve months under the year, centred: 4 months wide when the width allows, otherwise 3, 2
    /// or 1 per row, with the options of `template`.
    let renderYearOf (template: Calendar) (year: int) (width: int) : string =
        if width < 1 then
            ""
        else
            let months = renderMonths (yearOf template year) width
            Block.joinV Centre 1 [ string (max 1 (min 9999 year)); months ]

    /// `renderYearOf (Calendar.month 1 1)`: a year with the default options.
    let renderYear (year: int) (width: int) : string = renderYearOf (month 1 1) year width
