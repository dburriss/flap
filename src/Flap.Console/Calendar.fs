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

/// How the parts of a calendar are coloured by `Calendar.renderStyled`. `None` leaves a part as it is. Used with
/// `TableLook`: `Fixed` for a style of your own, `Themed` for a theme element.
type CalendarStyle =
    { /// The month and year over the grid (an underline is dropped).
      CalendarTitleLook: TableLook option
      /// The weekday names.
      CalendarWeekdaysLook: TableLook option
      /// Ordinary days.
      CalendarDayLook: TableLook option
      /// Saturdays and Sundays.
      CalendarWeekendLook: TableLook option
      /// The day passed to `Calendar.today`.
      CalendarTodayLook: TableLook option
      /// A day picked by `Calendar.mark`, by rule: the look can depend on the date. Only asked for marked days.
      CalendarMarkedLook: CalendarDate -> TableLook option
      /// Days of the neighbouring months.
      CalendarOutsideLook: TableLook option
      /// The week numbers and their `Wk` heading.
      CalendarWeekNumberLook: TableLook option
      /// The border.
      CalendarFrameLook: TableLook option }

module CalendarStyle =

    /// No styling.
    let empty : CalendarStyle =
        { CalendarTitleLook = None
          CalendarWeekdaysLook = None
          CalendarDayLook = None
          CalendarWeekendLook = None
          CalendarTodayLook = None
          CalendarMarkedLook = fun _ -> None
          CalendarOutsideLook = None
          CalendarWeekNumberLook = None
          CalendarFrameLook = None }

    /// A theme's own colours: the title in `Header` (without its underline), the weekday names, week numbers,
    /// neighbouring days and border in `Muted`, weekends in `Placeholder`, today in `Accent`, marked days in
    /// `Warning` and ordinary days in the terminal's own text colour.
    let themed : CalendarStyle =
        { CalendarTitleLook = Some(TableLook.Themed ThemeElement.Header)
          CalendarWeekdaysLook = Some(TableLook.Themed ThemeElement.Muted)
          CalendarDayLook = None
          CalendarWeekendLook = Some(TableLook.Themed ThemeElement.Placeholder)
          CalendarTodayLook = Some(TableLook.Themed ThemeElement.Accent)
          CalendarMarkedLook = fun _ -> Some(TableLook.Themed ThemeElement.Warning)
          CalendarOutsideLook = Some(TableLook.Themed ThemeElement.Muted)
          CalendarWeekNumberLook = Some(TableLook.Themed ThemeElement.Muted)
          CalendarFrameLook = Some(TableLook.Themed ThemeElement.Muted) }

    let title (l: TableLook) (s: CalendarStyle) : CalendarStyle = { s with CalendarTitleLook = Some l }
    let weekdays (l: TableLook) (s: CalendarStyle) : CalendarStyle = { s with CalendarWeekdaysLook = Some l }
    let day (l: TableLook) (s: CalendarStyle) : CalendarStyle = { s with CalendarDayLook = Some l }
    let weekend (l: TableLook) (s: CalendarStyle) : CalendarStyle = { s with CalendarWeekendLook = Some l }
    let today (l: TableLook) (s: CalendarStyle) : CalendarStyle = { s with CalendarTodayLook = Some l }
    /// Every marked day with this look.
    let marked (l: TableLook) (s: CalendarStyle) : CalendarStyle = { s with CalendarMarkedLook = fun _ -> Some l }
    /// A look chosen by the date of each marked day, for example a different colour for each deadline.
    let markedBy (f: CalendarDate -> TableLook option) (s: CalendarStyle) : CalendarStyle = { s with CalendarMarkedLook = f }
    let outside (l: TableLook) (s: CalendarStyle) : CalendarStyle = { s with CalendarOutsideLook = Some l }
    let weekNumber (l: TableLook) (s: CalendarStyle) : CalendarStyle = { s with CalendarWeekNumberLook = Some l }
    let frame (l: TableLook) (s: CalendarStyle) : CalendarStyle = { s with CalendarFrameLook = Some l }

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

    // Paint the text of a piece but not the spaces round it: a right-aligned number's padding is layout.
    let private paintBody (paint: string -> string) (text: string) : string =
        let body = text.Trim(' ')

        if body = "" || body.Length = text.Length then
            paint text
        else
            let lead = text.Length - text.TrimStart(' ').Length
            String.replicate lead " " + paint body + String.replicate (text.Length - lead - body.Length) " "

    // The month as a block: title, grid, frame. `paint` colours a piece; `frame` draws the border round a block.
    let private drawn
        (paint: CalendarPart -> string -> string)
        (frame: Border -> string -> string)
        (c: Calendar)
        (weekNumbers: bool)
        : string =
        let rows, gridWidth = grid c weekNumbers
        let body = rows |> List.map (fun segs -> segs |> List.map (fun (t, p) -> if p = PartBlank then t else paintBody (paint p) t) |> String.concat "")
        let title = Width.truncate gridWidth (titleText c)
        let pad = gridWidth - Width.display title
        let left = pad / 2
        let heading = String.replicate left " " + paint PartTitle title + String.replicate (pad - left) " "
        let block = String.concat "\n" (heading :: body)

        match c.CalendarBorder with
        | None -> block
        | Some b -> frame (if c.CalendarAscii then Border.toAscii b else b) block

    // The width a month needs with these options: the grid, and the frame's four columns.
    let private needed (c: Calendar) (weekNumbers: bool) : int =
        snd (grid c weekNumbers) + (if c.CalendarBorder.IsSome then 4 else 0)

    // What to draw in `width` columns: the options that fit, given up in this order, or `None` for the list.
    // 1. a 3-letter weekday header becomes 2 letters (the cells of a 2-letter header are as wide as a
    // 1-letter one, so going lower gains nothing), 2. the border, 3. the week numbers.
    let private fitted (c: Calendar) (width: int) : (Calendar * bool) option =
        let letters = min c.CalendarHeaderWidth 2
        let narrower = { c with CalendarHeaderWidth = letters }
        let borderless = { narrower with CalendarBorder = None }

        [ c, c.CalendarWeekNumbers
          narrower, c.CalendarWeekNumbers
          borderless, c.CalendarWeekNumbers
          borderless, false ]
        |> List.tryFind (fun (o, wk) -> needed o wk <= width)

    // The days of the month as running text, for a width that has no room for the grid. Marked days keep
    // their brackets, which fit here because the text wraps.
    let private listed (paint: CalendarPart -> string -> string) (c: Calendar) (width: int) : string =
        let days = CalendarDate.daysInMonth c.CalendarYear c.CalendarMonth

        let item (d: int) : string =
            let date = { DayYear = c.CalendarYear; DayMonth = c.CalendarMonth; DayOfMonth = d }
            let mk = markOf c date
            let text = opening mk |> fun o -> (if mk = 0 then "" else o) + string d + (if mk = 0 then "" else closing mk)

            if mk &&& 1 = 1 then paint (PartMarked date) text
            elif mk = 2 then paint PartToday text
            else text

        let text = paint PartTitle (titleText c) + ":" + String.concat "" [ for d in 1..days -> " " + item d ]
        String.concat "\n" (Width.wrap width text)

    let private renderCore (paint: CalendarPart -> string -> string) (frame: Border -> string -> string) (c: Calendar) (width: int) : string =
        if width < 1 then
            ""
        else
            match fitted c width with
            | Some(o, wk) -> drawn paint frame o wk
            | None -> listed paint c width

    let private plainFrame (b: Border) (block: string) : string =
        Panel.contentWith (fun _ -> block) |> Panel.border b |> fun p -> Panel.render p (Block.width block + 4)

    /// Draw the month in at most `width` columns. It needs 20 (`headerWidth` letters: 27 with 3), 22 with marks
    /// or a `today`, three more with week numbers and four more with a border. A width that is too small gives
    /// up, in this order, letters in the weekday header (down to 1), the border and the week numbers; when
    /// even the plain grid does not fit, the days are written as running text under the month and year,
    /// wrapped to the width, with marked days as `[12]`, `(5)` and `{5}`. Lines of a grid are as wide as the
    /// grid, so a month is a rectangle. A width below 1 gives the empty string; no line is ever wider than the
    /// width. Pure.
    let render (c: Calendar) (width: int) : string = renderCore (fun _ t -> t) plainFrame c width

    // ---- colour -----------------------------------------------------------------------------------------

    let private underlineless (theme: Theme) (level: ColourLevel) (look: TableLook option) : string -> string =
        match look with
        | Some(TableLook.Themed e) ->
            let s = { Theme.styleOf e (Theme.downgrade level theme) with Underline = false }
            fun text -> if text = "" then text else Style.renderAt level s text
        | other -> Looks.paint theme level other

    // A painter for the parts of a calendar. Looks that do not depend on the date are made once.
    let private painter (style: CalendarStyle) (theme: Theme) (level: ColourLevel) : CalendarPart -> string -> string =
        let title = underlineless theme level style.CalendarTitleLook
        let weekdays = Looks.paint theme level style.CalendarWeekdaysLook
        let day = Looks.paint theme level style.CalendarDayLook
        let weekend = Looks.paint theme level style.CalendarWeekendLook
        let today = Looks.paint theme level style.CalendarTodayLook
        let outside = Looks.paint theme level style.CalendarOutsideLook
        let weekNumber = Looks.paint theme level style.CalendarWeekNumberLook

        fun part text ->
            match part with
            | PartTitle -> title text
            | PartWeekdays -> weekdays text
            | PartWeekNumber -> weekNumber text
            | PartOutside -> outside text
            | PartOrdinary -> day text
            | PartWeekend -> weekend text
            | PartToday -> today text
            | PartMarked date -> Looks.paint theme level (style.CalendarMarkedLook date) text
            | PartBlank -> text

    let private styledFrame (style: CalendarStyle) (theme: Theme) (level: ColourLevel) (b: Border) (block: string) : string =
        let panelStyle = { PanelStyle.empty with FrameLook = style.CalendarFrameLook }

        Panel.contentWith (fun _ -> block)
        |> Panel.border b
        |> fun p -> Panel.renderStyled panelStyle theme level p (Block.width block + 4)

    /// `render`, coloured for a terminal at `level` (themes are converted to it). Layout is decided on plain
    /// text, so widths never change with colour and at `NoColour` the result equals `render`. Each piece is
    /// painted on its own and its style closed straight after, and the padding of right-aligned numbers and
    /// the gaps between cells are never painted. A day's look is the first that applies of: marked, today,
    /// neighbouring month, weekend, ordinary.
    let renderStyled (style: CalendarStyle) (theme: Theme) (level: ColourLevel) (c: Calendar) (width: int) : string =
        renderCore (painter style theme level) (styledFrame style theme level) c width

    /// `renderStyled CalendarStyle.themed`.
    let renderThemed (theme: Theme) (level: ColourLevel) (c: Calendar) (width: int) : string =
        renderStyled CalendarStyle.themed theme level c width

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
            Width.pad Centre (Block.width months) (string (max 1 (min 9999 year))) + "\n\n" + months

    /// `renderYearOf (Calendar.month 1 1)`: a year with the default options.
    let renderYear (year: int) (width: int) : string = renderYearOf (month 1 1) year width

    /// `renderMonthsWith`, coloured as `renderStyled` does.
    let renderMonthsStyledWith (options: GridOptions) (style: CalendarStyle) (theme: Theme) (level: ColourLevel) (months: Calendar list) (width: int) : string =
        if width < 1 || months.IsEmpty then
            ""
        else
            Block.grid options (months |> List.map (fun c -> renderStyled style theme level c width)) width

    /// `renderMonths`, coloured.
    let renderMonthsStyled (style: CalendarStyle) (theme: Theme) (level: ColourLevel) (months: Calendar list) (width: int) : string =
        renderMonthsStyledWith monthsGrid style theme level months width

    /// `renderMonthsStyled CalendarStyle.themed`.
    let renderMonthsThemed (theme: Theme) (level: ColourLevel) (months: Calendar list) (width: int) : string =
        renderMonthsStyled CalendarStyle.themed theme level months width

    /// `renderYearOf`, coloured; the year is painted as the title.
    let renderYearOfStyled (style: CalendarStyle) (theme: Theme) (level: ColourLevel) (template: Calendar) (year: int) (width: int) : string =
        if width < 1 then
            ""
        else
            let months = renderMonthsStyled style theme level (yearOf template year) width
            let label = underlineless theme level style.CalendarTitleLook (string (max 1 (min 9999 year)))
            Width.pad Centre (Block.width months) label + "\n\n" + months

    /// `renderYearOfStyled CalendarStyle.themed`.
    let renderYearOfThemed (theme: Theme) (level: ColourLevel) (template: Calendar) (year: int) (width: int) : string =
        renderYearOfStyled CalendarStyle.themed theme level template year width

    /// `renderYear`, coloured.
    let renderYearStyled (style: CalendarStyle) (theme: Theme) (level: ColourLevel) (year: int) (width: int) : string =
        renderYearOfStyled style theme level (month 1 1) year width

    /// `renderYearStyled CalendarStyle.themed`.
    let renderYearThemed (theme: Theme) (level: ColourLevel) (year: int) (width: int) : string =
        renderYearStyled CalendarStyle.themed theme level year width
