/// The display data group: `table`, `tree`, `bar`, `sparkline` and `calendar`. Each draws on stdout with the
/// colour, glyphs and width `Env` gives stdout, so piped output is plain. Data is the lines on stdin (or the
/// arguments, for `tree`, `bar` and `sparkline`); input that does not parse is exit 1 with a one-line `error:`,
/// and nothing on stdin from a terminal is a usage error rather than a wait for typing. The parsers are in
/// `DataInput`.
module Flap.Cli.Display.Data

open Flap
open Flap.Console
open Flap.Cli
open Flap.Cli.Display.DataInput
open Flap.Tui

// ---- input ------------------------------------------------------------------------------------------------

let private failure (message: string) : HandlerError = HandlerError.fail message

let private usage (message: string) : HandlerError =
    HandlerError.fail message |> HandlerError.withCode ExitCode.usage

/// The lines on stdin; a usage error when stdin is a terminal (nothing piped in).
let private stdinLines (ports: Ports) (what: string) : Result<string list, HandlerError> =
    if ports.StdinTty then Error(usage ("no input: pipe " + what + " on stdin")) else Ok(Ports.readLines ports)

/// The arguments, one per line (an argument may hold several), else the lines on stdin.
let private argOrStdinLines (ports: Ports) (what: string) (args: string list) : Result<string list, HandlerError> =
    match args with
    | [] -> stdinLines ports what
    | _ -> Ok(args |> List.collect (fun a -> a.Replace("\r", "").Split '\n' |> List.ofArray))

let private argsOf (id: string) (valueName: string) (help: string) : ArgKey<string> =
    Arg.create id
    |> Arg.positional 1
    |> Arg.manyValues
    |> Arg.valueName valueName
    |> Arg.help help
    |> Arg.typed Value.string

let private writeLine (s: Screen) (text: string) : unit = s.Out.Write(text + "\n")

let private asHandlerError (r: Result<'a, string>) : Result<'a, HandlerError> = r |> Result.mapError failure

// ---- table ------------------------------------------------------------------------------------------------

let private tableTsv : Arg =
    Arg.create "tsv" |> Arg.long "tsv" |> Arg.flag |> Arg.help "Fields are separated by tabs, not commas"

let private tableSep : ArgKey<string> =
    Arg.create "sep"
    |> Arg.long "sep"
    |> Arg.valueName "S"
    |> Arg.help "The field separator (default: comma). A space or tab splits on runs of whitespace; one character may quote fields, as in CSV"
    |> Arg.typed Value.string

let private tableNoHeader : Arg =
    Arg.create "no-header"
    |> Arg.long "no-header"
    |> Arg.flag
    |> Arg.help "The first row is data, not column names"

let private tableBorder : ArgKey<string> =
    Arg.create "border"
    |> Arg.long "border"
    |> Arg.valueName "NAME"
    |> Arg.possibleValues [ "rounded"; "heavy"; "double"; "minimal"; "horizontal"; "none" ]
    |> Arg.help "The frame (default: rounded)"
    |> Arg.typed Value.string

/// A table from rows: columns as wide as the widest row (short rows are padded), the first row the header
/// unless `header` is false, and a column whose every body cell is a number aligned right.
let private tableOf (header: bool) (rows: string list list) : Table =
    let width = rows |> List.map List.length |> List.max
    let pad (r: string list) = r @ List.replicate (width - r.Length) ""
    let rows = rows |> List.map pad
    let names, body = if header then List.head rows, List.tail rows else List.replicate width "", rows

    let numeric (col: int) =
        let cells = body |> List.map (fun r -> List.item col r) |> List.filter (fun c -> c <> "")
        not cells.IsEmpty && cells |> List.forall (fun c -> (tryNumber c).IsSome)

    let withColumns = names |> List.fold (fun t n -> Table.column n t) Table.empty

    [ 0 .. width - 1 ]
    |> List.fold (fun t col -> if numeric col then Table.alignAs col Align.Right t else t) withColumns
    |> Table.rows body
    |> (fun t -> if header then t else Table.noHeader t)

// ---- table --select ---------------------------------------------------------------------------------------

let private tableSelect : Arg =
    Arg.create "select"
    |> Arg.long "select"
    |> Arg.flag
    |> Arg.help "Pick a row (drawn on stderr, keys from the terminal) and print it on stdout in the input's format"

let private tableMulti : Arg =
    Arg.create "multi"
    |> Arg.long "multi"
    |> Arg.flag
    |> Arg.requires "select"
    |> Arg.help "With --select, pick any number of rows: Space toggles one, Enter prints them, one per line"

let private tableHeight : ArgKey<int> =
    Arg.create "height"
    |> Arg.long "height"
    |> Arg.valueName "N"
    |> Arg.requires "select"
    |> Arg.validate (fun v ->
        match System.Int32.TryParse v with
        | true, n when n >= 1 -> Ok()
        | _ -> Error "must be a whole number of at least 1")
    |> Arg.help "With --select, how many rows to show at once (default: 10)"
    |> Arg.typed Value.int

let private tableTitle : ArgKey<string> =
    Arg.create "title"
    |> Arg.long "title"
    |> Arg.valueName "TEXT"
    |> Arg.requires "select"
    |> Arg.defaultValue "Choose a row"
    |> Arg.help "With --select, the question shown above the table"
    |> Arg.typed Value.string

let private tableDefault : ArgKey<int> =
    Arg.create "default"
    |> Arg.long "default"
    |> Arg.valueName "ROW"
    |> Arg.append
    |> Arg.requires "select"
    |> Arg.validate (fun v ->
        match System.Int32.TryParse v with
        | true, n when n >= 1 -> Ok()
        | _ -> Error "must be a row number, 1 for the first row after the header")
    |> Arg.help "With --select, the row (1 is the first after the header) the cursor starts on, and the answer with nobody to ask; repeat it with --multi"
    |> Arg.typed Value.int

/// The pick-a-row prompt over `rows` (the body, without the header): the table drawn by `TableView` under the
/// question, `<` `>` and `r` to sort. Enter takes the chosen rows, or the row under the cursor when none is chosen;
/// Escape (with `--multi`, once nothing is chosen) and Ctrl+C cancel. The answer is the rows' indices, in list
/// order.
let selectMachine
    (title: string)
    (table: Table)
    (rows: string list list)
    (multi: bool)
    (height: int)
    (first: int)
    : PromptMachine<TableState, int list> =
    let indexed = rows |> List.mapi (fun i r -> i, r)
    let options = { (TableView.options table snd |> TableView.sortable) with Multi = multi }
    let lines = min height (List.length rows) + 3
    // The table's lines on a terminal `rows` tall, under the question line: `--height` rows, fewer when they don't fit.
    let fit (terminal: int) = max 1 (min lines (terminal - 1))
    let start = TableView.withHeight options lines { TableView.empty with Cursor = first }
    let indexOf (row: int * string list) = fst row
    { Title = title
      Init = start
      Update =
        fun _ terminal key state ->
            match key with
            | Key.Ctrl 'c' -> PromptStep.Abort
            | _ ->
                let u = TableView.update options indexed "" (KeyPress.ofKey key) (TableView.withHeight options (fit terminal) state)
                match u.Outcome with
                | KeyOutcome.Submitted ->
                    match TableView.chosen indexed u.State, TableView.current options indexed "" u.State with
                    | [], Some(_, row) -> PromptStep.Done [ indexOf row ]
                    | [], None -> PromptStep.Continue u.State
                    | chosen, _ -> PromptStep.Done(chosen |> List.map indexOf)
                | KeyOutcome.Cancelled -> PromptStep.Abort
                | _ -> PromptStep.Continue u.State
      View =
        fun look width terminal state ->
            let mark = Style.renderAt look.Level (Style.bold (Theme.styleOf ThemeElement.Accent look.Theme)) "?"
            let hint = if multi then "(space toggles, enter confirms)" else "(arrow keys, enter picks, < > sort)"
            let head = mark + " " + Style.renderAt look.Level (Style.bold Style.empty) title + " " + Style.renderAt look.Level (Theme.styleOf ThemeElement.Muted look.Theme) hint
            let frame = TableView.view options look true width (fit terminal) indexed "" (TableView.withHeight options (fit terminal) state)
            let body = frame.Lines |> List.rev |> List.skipWhile (fun l -> l.Trim() = "") |> List.rev
            head :: body
      Answer =
        fun picked ->
            picked
            |> List.map (fun i -> List.item i rows |> List.tryHead |> Option.defaultValue "")
            |> String.concat ", "
      Fallback = fun () -> Error "no default"
      HideCursor = true
      Reset = fun _ -> start }

let private runSelect (ports: Ports) (ctx: Context) (delimiter: Delimiter) (header: bool) (all: string list list) : Result<int, HandlerError> =
    let width = all |> List.map List.length |> List.max
    let pad (r: string list) = r @ List.replicate (width - r.Length) ""
    let body = (if header then List.tail all else all) |> List.map pad
    let multi = Context.flag "multi" ctx
    let defaults = Context.getAll tableDefault ctx
    match defaults |> List.tryFind (fun d -> d > List.length body) with
    | _ when body.IsEmpty -> Error(failure "no rows to choose from")
    | Some d -> Error(usage ("--default " + string d + " is past the last row (" + string (List.length body) + ")"))
    | None when not multi && List.length defaults > 1 -> Error(usage "more than one --default needs --multi")
    | None ->
        let s = Env.ofContext ports ctx
        let border =
            match Context.tryGet tableBorder ctx with
            | Some "none" -> NoBorder
            | Some name -> Flap.Cli.Display.Text.borderOf name
            | None -> Border.minimal
        let table =
            tableOf header (if header then List.head all :: body else body)
            |> Table.border border
            |> Table.forGlyphs s.Err.Glyphs
        let height = Context.tryGet tableHeight ctx |> Option.defaultValue 10
        let first = defaults |> List.tryHead |> Option.map (fun d -> d - 1) |> Option.defaultValue 0
        let machine =
            let m = selectMachine (Context.get tableTitle ctx) table body multi height first
            let start =
                if multi then { m.Init with Chosen = defaults |> List.map (fun d -> d - 1) |> Set.ofList } else m.Init
            { m with
                Init = start
                Reset = fun _ -> start
                Fallback =
                    fun () ->
                        match defaults with
                        | [] -> Error "no default"
                        | ds -> Ok(ds |> List.map (fun d -> d - 1) |> List.distinct |> List.sort) }
        let e =
            if Context.flag Flap.Cli.Prompts.Shared.Option.failIfNoTty ctx then
                s.Prompt |> Ask.withNonInteractive NonInteractive.Fail
            else
                s.Prompt
        Ask.run e machine
        |> Flap.Cli.Prompts.Shared.erase (Flap.Cli.Prompts.Shared.clearing ports ctx) e
        |> Flap.Cli.Prompts.Shared.finish (fun picked ->
            for i in picked do
                s.Out.Write(formatRow delimiter (List.item i body) + "\n")
            ExitCode.ok)

let private table (ports: Ports) : Command =
    Command.create "table"
    |> Command.about "Draw CSV from stdin as a table, or pick rows with --select"
    |> Command.arg tableTsv
    |> Command.argKey tableSep
    |> Command.arg tableNoHeader
    |> Command.argKey tableBorder
    |> Command.arg tableSelect
    |> Command.arg tableMulti
    |> Command.argKey tableTitle
    |> Command.argKey tableHeight
    |> Command.argKey tableDefault
    |> Command.arg (Flap.Cli.Prompts.Shared.failIfNoTtyAlone |> Arg.requires "select")
    |> Command.arg (Flap.Cli.Prompts.Shared.clearArg |> Arg.requires "select")
    |> Command.handlerResult (fun ctx ->
        let delimiter =
            match Context.tryGet tableSep ctx with
            | Some sep when sep <> "" -> delimiterOf (if sep = "\\t" then "\t" else sep)
            | _ -> if Context.flag "tsv" ctx then Delimiter.Tsv else Delimiter.Csv

        match stdinLines ports "rows" with
        | Error e -> Error e
        | Ok lines ->
            match parseRows delimiter lines |> asHandlerError with
            | Error e -> Error e
            | Ok [] when Context.flag "select" ctx -> Error(failure "no rows to choose from")
            | Ok [] -> Ok ExitCode.ok
            | Ok rows when Context.flag "select" ctx ->
                runSelect ports ctx delimiter (not (Context.flag "no-header" ctx)) rows
            | Ok rows ->
                let s = Env.ofContext ports ctx

                let border =
                    match Context.tryGet tableBorder ctx with
                    | Some "none" -> NoBorder
                    | Some name -> Flap.Cli.Display.Text.borderOf name
                    | None -> Border.rounded

                let t =
                    tableOf (not (Context.flag "no-header" ctx)) rows
                    |> Table.border border
                    |> Table.forGlyphs s.Out.Glyphs

                writeLine s (Table.renderStyled TableStyle.themed s.Out.Theme s.Out.ColourLevel t (s.Out.Width()))
                Ok ExitCode.ok)

// ---- tree -------------------------------------------------------------------------------------------------

let private treeText : ArgKey<string> =
    argsOf "text" "LINE" "The indented lines, one argument per line (default: the lines on stdin)"

let private treeGuide : ArgKey<string> =
    Arg.create "guide"
    |> Arg.long "guide"
    |> Arg.valueName "NAME"
    |> Arg.possibleValues [ "unicode"; "rounded"; "heavy"; "double"; "compact"; "ascii" ]
    |> Arg.help "The guide lines (default: unicode)"
    |> Arg.typed Value.string

let private guidesOf (name: string) : TreeGuides =
    match name with
    | "rounded" -> TreeGuides.rounded
    | "heavy" -> TreeGuides.heavy
    | "double" -> TreeGuides.double
    | "compact" -> TreeGuides.compact
    | "ascii" -> TreeGuides.ascii
    | _ -> TreeGuides.unicode

let private tree (ports: Ports) : Command =
    Command.create "tree"
    |> Command.about "Draw indented lines (spaces or tabs) as a tree"
    |> Command.argKey treeText
    |> Command.argKey treeGuide
    |> Command.handlerResult (fun ctx ->
        match argOrStdinLines ports "indented lines" (Context.getAll treeText ctx) with
        | Error e -> Error e
        | Ok lines ->
            match parseTree lines |> asHandlerError with
            | Error e -> Error e
            | Ok [] -> Ok ExitCode.ok
            | Ok forest ->
                let s = Env.ofContext ports ctx

                let options =
                    TreeOptions.defaults
                    |> TreeOptions.guides (Context.tryGet treeGuide ctx |> Option.map guidesOf |> Option.defaultValue TreeGuides.unicode)
                    |> TreeOptions.forGlyphs s.Out.Glyphs

                writeLine s (Tree.renderThemed s.Out.Theme s.Out.ColourLevel options forest (s.Out.Width()))
                Ok ExitCode.ok)

// ---- bar --------------------------------------------------------------------------------------------------

let private barText : ArgKey<string> =
    argsOf "text" "LINE" "Lines of 'label value', 'label,value' or label and value split by a tab (default: the lines on stdin)"

let private barTitle : ArgKey<string> =
    Arg.create "title"
    |> Arg.long "title"
    |> Arg.valueName "TEXT"
    |> Arg.help "A line above the chart"
    |> Arg.typed Value.string

let private barMax : ArgKey<float> =
    Arg.create "max"
    |> Arg.long "max"
    |> Arg.valueName "N"
    |> Arg.help "The value a full bar stands for (default: the largest value)"
    |> Arg.typed (fun t ->
        match tryNumber t with
        | Some v -> Ok v
        | None -> Error("'" + t + "' is not a number"))

let private barVertical : Arg =
    Arg.create "vertical" |> Arg.long "vertical" |> Arg.flag |> Arg.help "Draw columns growing up, not bars across"

let private bar (ports: Ports) : Command =
    Command.create "bar"
    |> Command.about "Draw 'label value' lines as a bar chart"
    |> Command.argKey barText
    |> Command.argKey barTitle
    |> Command.argKey barMax
    |> Command.arg barVertical
    |> Command.handlerResult (fun ctx ->
        match argOrStdinLines ports "'label value' lines" (Context.getAll barText ctx) with
        | Error e -> Error e
        | Ok lines ->
            match parseBars lines |> asHandlerError with
            | Error e -> Error e
            | Ok [] -> Ok ExitCode.ok
            | Ok items ->
                let s = Env.ofContext ports ctx

                let chart =
                    BarChart.create items
                    |> (fun c -> match Context.tryGet barTitle ctx with Some t -> BarChart.title t c | None -> c)
                    |> (fun c -> match Context.tryGet barMax ctx with Some m -> BarChart.max m c | None -> c)
                    |> (fun c -> if Context.flag "vertical" ctx then BarChart.vertical c else c)
                    |> (fun c -> if s.Out.Glyphs = GlyphSet.Ascii then BarChart.ascii c else c)

                writeLine s (BarChart.renderThemed s.Out.Theme s.Out.ColourLevel chart (s.Out.Width()))
                Ok ExitCode.ok)

// ---- sparkline --------------------------------------------------------------------------------------------

let private sparkNumbers : ArgKey<string> =
    argsOf "numbers" "N" "The numbers, separated by spaces or commas (default: those on stdin, spaces, commas or lines)"

let private sparkline (ports: Ports) : Command =
    Command.create "sparkline"
    |> Command.about "Draw numbers as a one-line sparkline"
    |> Command.argKey sparkNumbers
    |> Command.handlerResult (fun ctx ->
        match argOrStdinLines ports "numbers" (Context.getAll sparkNumbers ctx) with
        | Error e -> Error e
        | Ok lines ->
            match parseNumbers (String.concat "\n" lines) |> asHandlerError with
            | Error e -> Error e
            | Ok [] -> Ok ExitCode.ok
            | Ok values ->
                let s = Env.ofContext ports ctx

                let spark =
                    Sparkline.create values
                    |> (fun sp -> if s.Out.Glyphs = GlyphSet.Ascii then Sparkline.ascii sp else sp)

                writeLine s (Sparkline.renderThemed s.Out.Theme s.Out.ColourLevel spark (s.Out.Width()))
                Ok ExitCode.ok)

// ---- calendar ---------------------------------------------------------------------------------------------

let private calMonth : ArgKey<int * int> =
    Arg.create "month"
    |> Arg.long "month"
    |> Arg.valueName "YYYY-MM"
    |> Arg.help "The month to draw (default: the current month)"
    |> Arg.typed parseMonth

let private calHighlight : ArgKey<CalendarDate> =
    Arg.create "highlight"
    |> Arg.long "highlight"
    |> Arg.valueName "YYYY-MM-DD"
    |> Arg.append
    |> Arg.help "A day to mark, shown as [ ]; repeat for several"
    |> Arg.typed parseDate

let private calWeekStart : ArgKey<string> =
    Arg.create "week-start"
    |> Arg.long "week-start"
    |> Arg.valueName "DAY"
    |> Arg.possibleValues [ "monday"; "sunday" ]
    |> Arg.help "The day a week starts on (default: monday)"
    |> Arg.typed Value.string

let private calWeekNumbers : Arg =
    Arg.create "week-numbers" |> Arg.long "week-numbers" |> Arg.flag |> Arg.help "Show ISO week numbers"

let private calendar (ports: Ports) : Command =
    Command.create "calendar"
    |> Command.about "Draw a month, marking today and chosen days"
    |> Command.argKey calMonth
    |> Command.argKey calHighlight
    |> Command.argKey calWeekStart
    |> Command.arg calWeekNumbers
    |> Command.handler (fun ctx ->
        let s = Env.ofContext ports ctx
        let now = ports.Now()
        let today = CalendarDate.tryCreate now.Year now.Month now.Day

        let year, month =
            match Context.tryGet calMonth ctx with
            | Some ym -> ym
            | None -> now.Year, now.Month

        let cal =
            Calendar.month year month
            |> (fun c -> match today with Some d -> Calendar.today d c | None -> c)
            |> Calendar.markDates (Context.getAll calHighlight ctx)
            |> (fun c -> if Context.tryGet calWeekStart ctx = Some "sunday" then Calendar.sundayFirst c else c)
            |> (fun c -> if Context.flag "week-numbers" ctx then Calendar.weekNumbers c else c)
            |> (fun c -> if s.Out.Glyphs = GlyphSet.Ascii then Calendar.ascii c else c)

        writeLine s (Calendar.renderThemed s.Out.Theme s.Out.ColourLevel cal (s.Out.Width()))
        ExitCode.ok)

/// The `data` commands, registered on the root.
let commands (ports: Ports) : Command list =
    [ table ports; tree ports; bar ports; sparkline ports; calendar ports ]
