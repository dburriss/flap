/// The pure parsers behind the data display commands (`table`, `tree`, `bar`, `sparkline`, `calendar`): text in,
/// rows, trees, numbers and dates out, or the one-line reason the input is wrong. No console, no clock.
module Flap.Cli.Display.DataInput

open System
open System.Globalization
open System.Text
open Flap.Console

// ---- numbers ----------------------------------------------------------------------------------------------

/// A number written with a `.` for the decimal point (never the culture's), or `None`.
let tryNumber (text: string) : float option =
    match Double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture) with
    | true, v when not (Double.IsNaN v || Double.IsInfinity v) -> Some v
    | _ -> None

/// The numbers in `text`, separated by whitespace or commas; the first word that is not a number is the error.
let parseNumbers (text: string) : Result<float list, string> =
    let words = text.Split([| ' '; '\t'; '\r'; '\n'; ',' |], StringSplitOptions.RemoveEmptyEntries) |> List.ofArray

    let rec go acc rest =
        match rest with
        | [] -> Ok(List.rev acc)
        | w :: tail ->
            match tryNumber w with
            | Some v -> go (v :: acc) tail
            | None -> Error("'" + w + "' is not a number")

    go [] words

// ---- delimited rows ---------------------------------------------------------------------------------------

/// Rows of fields separated by the character `sep`, CSV style: a field may be quoted with `"` to hold the
/// separator, a newline or (doubled, `""`) a quote. Lines end with `\n` or `\r\n`; blank lines are skipped. A
/// quote that never closes is an error.
let parseDelimited (sep: char) (text: string) : Result<string list list, string> =
    let rows = ResizeArray<string list>()
    let fields = ResizeArray<string>()
    let field = StringBuilder()
    let mutable touched = false // the current line has had anything on it
    let mutable atFieldStart = true
    let mutable inQuotes = false
    let mutable line = 1
    let mutable quoteLine = 0
    let mutable i = 0

    let endField () =
        fields.Add(field.ToString())
        field.Clear() |> ignore
        atFieldStart <- true

    let endRow () =
        endField ()
        rows.Add(List.ofSeq fields)
        fields.Clear()
        touched <- false

    while i < text.Length do
        let c = text[i]

        if inQuotes then
            if c = '"' && i + 1 < text.Length && text[i + 1] = '"' then
                field.Append '"' |> ignore
                i <- i + 1
            elif c = '"' then
                inQuotes <- false
            else
                if c = '\n' then line <- line + 1
                field.Append c |> ignore
        elif c = '"' && atFieldStart then
            inQuotes <- true
            touched <- true
            atFieldStart <- false
            quoteLine <- line
        elif c = sep then
            touched <- true
            endField ()
        elif c = '\n' then
            if touched then endRow ()
            line <- line + 1
        elif c = '\r' then
            ()
        else
            touched <- true
            atFieldStart <- false
            field.Append c |> ignore

        i <- i + 1

    if inQuotes then
        Error("line " + string quoteLine + ": a quoted field is never closed")
    else
        if touched then endRow ()
        Ok(List.ofSeq rows)

/// Split a line on a separator string, with no quoting (`--sep '::'`, tabs).
let splitOn (sep: string) (line: string) : string list =
    line.Split([| sep |], StringSplitOptions.None) |> List.ofArray

/// Split a line on runs of whitespace, ignoring the whitespace at its ends (`ls -l | flap table --sep ' '`).
let splitWords (line: string) : string list =
    line.Split([| ' '; '\t' |], StringSplitOptions.RemoveEmptyEntries) |> List.ofArray

/// How the text of `table` is cut into fields.
[<RequireQualifiedAccess>]
type Delimiter =
    /// Comma separated, with quoted fields.
    | Csv
    /// Tab separated, no quoting.
    | Tsv
    /// Runs of spaces and tabs are one separator (a `--sep` of whitespace).
    | Whitespace
    /// One character, with quoted fields (`--sep ';'`).
    | Char of char
    /// A longer separator, no quoting (`--sep '::'`).
    | Text of string

/// The delimiter `--sep S` asks for: whitespace collapses, a single character is CSV style, anything longer is
/// plain.
let delimiterOf (sep: string) : Delimiter =
    if sep.Length > 0 && String.IsNullOrWhiteSpace sep then Delimiter.Whitespace
    elif sep.Length = 1 then Delimiter.Char sep[0]
    else Delimiter.Text sep

/// The rows of `lines`.
let parseRows (delimiter: Delimiter) (lines: string list) : Result<string list list, string> =
    let plain (split: string -> string list) =
        lines |> List.filter (fun l -> l.Trim() <> "") |> List.map (fun l -> split (l.TrimEnd '\r')) |> Ok

    match delimiter with
    | Delimiter.Csv -> parseDelimited ',' (String.concat "\n" lines)
    | Delimiter.Char c -> parseDelimited c (String.concat "\n" lines)
    | Delimiter.Tsv -> plain (splitOn "\t")
    | Delimiter.Whitespace -> plain splitWords
    | Delimiter.Text s -> plain (splitOn s)

/// A row written back in the format `delimiter` reads, so `formatRow d >> parseRows d` gives the row again. CSV and
/// a one-character separator quote a field that holds the separator, a quote or a line break
/// (a quote doubled inside); the plain separators join the fields as they are; whitespace joins with one space.
let formatRow (delimiter: Delimiter) (cells: string list) : string =
    let quoted (sep: char) (cell: string) =
        let needs =
            cell.IndexOf sep >= 0
            || cell.IndexOf '"' >= 0
            || cell.IndexOf '\n' >= 0
            || cell.IndexOf '\r' >= 0
        if needs then "\"" + cell.Replace("\"", "\"\"") + "\"" else cell
    match delimiter with
    | Delimiter.Csv -> cells |> List.map (quoted ',') |> String.concat ","
    | Delimiter.Char c -> cells |> List.map (quoted c) |> String.concat (string c)
    | Delimiter.Tsv -> String.concat "\t" cells
    | Delimiter.Whitespace -> String.concat " " cells
    | Delimiter.Text sep -> String.concat sep cells

// ---- tree -------------------------------------------------------------------------------------------------

/// A forest from indented lines. Each deeper indent (spaces or tabs, any width, as long as it is the same
/// within a level) is one level down; blank lines are skipped. A line that outdents to a width no line above
/// used, or past the first line, is an error naming its line.
let parseTree (lines: string list) : Result<Tree list, string> =
    let items =
        lines
        |> List.mapi (fun i l -> i + 1, l.TrimEnd('\r', ' ', '\t'))
        |> List.filter (fun (_, l) -> l <> "")
        |> List.map (fun (n, l) ->
            let label = l.TrimStart([| ' '; '\t' |])
            n, l.Length - label.Length, label)

    // The depth of each line, from the stack of indents still open (innermost first).
    let rec depths (stack: int list) (acc: (int * string) list) rest =
        match rest with
        | [] -> Ok(List.rev acc)
        | (n, indent, label) :: tail ->
            let open' = stack |> List.skipWhile (fun top -> top > indent)
            let popped = open'.Length < stack.Length

            match open' with
            | [] when not stack.IsEmpty -> Error("line " + string n + ": indented less than the first line")
            | [] -> depths [ indent ] ((0, label) :: acc) tail
            | top :: _ when top = indent -> depths open' ((open'.Length - 1, label) :: acc) tail
            | _ when popped -> Error("line " + string n + ": indentation does not match any line above it")
            | _ -> depths (indent :: open') ((open'.Length, label) :: acc) tail

    let rec build depth (rest: (int * string) list) : Tree list * (int * string) list =
        match rest with
        | (d, label) :: tail when d = depth ->
            let kids, afterKids = build (depth + 1) tail
            let siblings, afterSiblings = build depth afterKids
            Tree.node label kids :: siblings, afterSiblings
        | _ -> [], rest

    depths [] [] items |> Result.map (fun flat -> fst (build 0 flat))

// ---- bar --------------------------------------------------------------------------------------------------

/// `label value`, `label,value` or `label<TAB>value`: the value is what follows the last tab, else the last
/// comma, else the last run of whitespace. `n` is the line number, for the error.
let parseLabelled (n: int) (line: string) : Result<string * float, string> =
    let cut (at: int) (width: int) =
        line.Substring(0, at).Trim(), line.Substring(at + width).Trim()

    let label, value =
        match line.LastIndexOf '\t', line.LastIndexOf ',' with
        | t, _ when t >= 0 -> cut t 1
        | _, c when c >= 0 -> cut c 1
        | _ ->
            let t = line.TrimEnd()

            match t.LastIndexOfAny [| ' ' |] with
            | -1 -> t, ""
            | s -> t.Substring(0, s).Trim(), t.Substring(s + 1)

    if value = "" then
        Error("line " + string n + ": expected a label and a value, such as 'apples 3'")
    else
        match tryNumber value with
        | Some v -> Ok(label, v)
        | None -> Error("line " + string n + ": '" + value + "' is not a number")

/// The labelled values of every non-blank line.
let parseBars (lines: string list) : Result<(string * float) list, string> =
    lines
    |> List.mapi (fun i l -> i + 1, l)
    |> List.filter (fun (_, l) -> l.Trim() <> "")
    |> List.fold
        (fun acc (n, l) ->
            match acc with
            | Error e -> Error e
            | Ok items -> parseLabelled n l |> Result.map (fun item -> item :: items))
        (Ok [])
    |> Result.map List.rev

// ---- calendar ---------------------------------------------------------------------------------------------

let private digits (s: string) : int option =
    if s <> "" && s |> Seq.forall Char.IsDigit then Some(int s) else None

/// `2026-12` as year and month.
let parseMonth (text: string) : Result<int * int, string> =
    match text.Split '-' with
    | [| y; m |] ->
        match digits y, digits m with
        | Some year, Some month when y.Length = 4 && year >= 1 && month >= 1 && month <= 12 -> Ok(year, month)
        | _ -> Error("'" + text + "' is not a month: use YYYY-MM, such as 2026-12")
    | _ -> Error("'" + text + "' is not a month: use YYYY-MM, such as 2026-12")

/// `2026-12-24` as a date that exists.
let parseDate (text: string) : Result<CalendarDate, string> =
    let bad = Error("'" + text + "' is not a date: use YYYY-MM-DD, such as 2026-12-24")

    match text.Split '-' with
    | [| y; m; d |] when y.Length = 4 ->
        match digits y, digits m, digits d with
        | Some year, Some month, Some day ->
            match CalendarDate.tryCreate year month day with
            | Some date -> Ok date
            | None -> bad
        | _ -> bad
    | _ -> bad
