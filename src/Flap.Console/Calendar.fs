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
      CalendarAscii: bool }

/// The parts of a calendar a style can colour.
type internal CalendarPart =
    | PartTitle
    | PartWeekdays
    | PartWeekNumber
    | PartOutside
    | PartOrdinary
    | PartWeekend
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
          CalendarAscii = false }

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

    // The lines of the grid (weekday header first) as pieces, and the grid's width. `weekNumbers` is passed
    // separately so the width fallbacks can drop them.
    let private grid (c: Calendar) (weekNumbers: bool) : Seg list list * int =
        let cw = cellWidth c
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

        let row (w: int) : Seg list =
            let start = first - lead + w * 7

            let number : Seg list =
                if weekNumbers then
                    let _, wk = CalendarDate.isoWeekOfOrdinal (start + (3 - startIndex + 7) % 7) 3
                    [ Width.pad Right 2 (string wk), PartWeekNumber; " ", PartBlank ]
                else
                    []

            let cells =
                [ for j in 0..6 ->
                      let y, m, d = CalendarDate.civilOf (start + j)
                      let weekend = (startIndex + j) % 7 >= 5

                      if m = month && y = year then
                          Width.pad Right cw (string d), (if weekend then PartWeekend else PartOrdinary)
                      elif c.CalendarNeighbours = Neighbours.Shown && y >= 1 && y <= 9999 then
                          Width.pad Right cw (if c.CalendarAscii then "-" else string d), PartOutside
                      else
                          blank, PartBlank ]

            number @ (cells |> List.mapi (fun j cell -> if j = 0 then [ cell ] else [ " ", PartBlank; cell ]) |> List.concat)

        let header : Seg list =
            let number : Seg list =
                if weekNumbers then [ (if c.CalendarHeaderWidth = 1 then " W" else "Wk"), PartWeekNumber; " ", PartBlank ] else []

            number @ ([ for j in 0..6 -> if j = 0 then [ weekdayCell j ] else [ " ", PartBlank; weekdayCell j ] ] |> List.concat)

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
