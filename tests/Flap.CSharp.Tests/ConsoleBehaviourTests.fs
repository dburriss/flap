/// The C# twins of the Flap.Console modules give the same result as the F# functions they wrap, where a conversion
/// could go wrong: lists, options, tuples, function arguments, results and the hand-written twins.
module Flap.CSharp.Tests.ConsoleBehaviourTests

open System
open System.Collections.Generic
open Xunit
open Flap.Console
open Flap.CSharp

type private Node = { Name: string; Kids: Node list }

let private sampleTable =
    Table.empty |> Table.column "Name" |> Table.column "Qty" |> Table.row [ "apple"; "3" ] |> Table.row [ "pear"; "12" ]

let private sampleTableCs =
    ConsoleTable.Row(ConsoleTable.Row(ConsoleTable.Column(ConsoleTable.Column(ConsoleTable.Empty, "Name"), "Qty"), [ "apple"; "3" ]), [ "pear"; "12" ])

[<Fact>]
let ``a list value is the same list`` () =
    Assert.Equal<string list>(Theme.names, List.ofSeq ConsoleTheme.Names)
    Assert.Equal<string list>(Width.wrap 6 "one two three", List.ofSeq (ConsoleWidth.Wrap(6, "one two three")))

[<Fact>]
let ``an option result is a nullable`` () =
    Assert.Equal(Theme.tryFind "winter" |> Option.get, ConsoleTheme.TryFind "winter")
    Assert.Null(box (ConsoleTheme.TryFind "no such theme"))
    for url in [ "https://example.com"; "javascript:alert(1)"; "not a url"; "" ] do
        Assert.Equal(Link.tryUrl url |> Option.toObj, ConsoleLink.TryUrl url)
    Assert.Equal("https://example.com", ConsoleLink.TryUrl "https://example.com")

[<Fact>]
let ``an option of a union is a nullable`` () =
    for symbol in Symbols.all do
        Assert.Equal(Symbols.emoji symbol |> Option.toObj, ConsoleSymbols.Emoji symbol)
    Assert.Equal(Color.Rgb(1uy, 2uy, 3uy), ConsoleColour.Rgb(1uy, 2uy, 3uy))
    Assert.Equal(Color.Ansi256 7uy, ConsoleColour.Ansi256 7uy)

[<Fact>]
let ``a tuple result is a value tuple`` () =
    let struct (r, g, b) = ConsoleColour.ToRgb(Color.Rgb(10uy, 20uy, 30uy))
    Assert.Equal((10uy, 20uy, 30uy), (r, g, b))
    let date = CalendarDate.tryCreate 2026 12 17 |> Option.get
    let struct (week, year) = ConsoleCalendarDate.IsoWeek date
    Assert.Equal(CalendarDate.isoWeek date, (week, year))
    Assert.Equal(date, ConsoleCalendarDate.TryCreate(2026, 12, 17))
    Assert.Null(box (ConsoleCalendarDate.TryCreate(2026, 2, 31)))

[<Fact>]
let ``a styled string is the same`` () =
    let style = Style.empty |> Style.bold |> Style.fg (Color.Rgb(255uy, 0uy, 0uy))
    let styleCs = ConsoleStyle.Fg(ConsoleStyle.Bold ConsoleStyle.Empty, ConsoleColour.Rgb(255uy, 0uy, 0uy))
    Assert.Equal(Style.renderAt ColourLevel.TrueColour style "hi", ConsoleStyle.RenderAt(styleCs, ColourLevel.TrueColour, "hi"))
    Assert.Contains("\u001b[", ConsoleStyle.RenderAt(styleCs, ColourLevel.TrueColour, "hi"))

[<Fact>]
let ``a table built in C# renders the same as in F#`` () =
    let expected = Table.render sampleTable 40
    Assert.Equal(expected, ConsoleTable.Render(sampleTableCs, 40))
    Assert.Contains("apple", expected)

[<Fact>]
let ``a function argument that returns an option is converted`` () =
    // Column 0 is accent-coloured, the rest unstyled: `Func<int, int, string, TableLook?>` against the F# function.
    let look (c: int) (_: int) (_: string) = if c = 0 then Some(TableLook.Themed ThemeElement.Accent) else None
    let expected = Table.renderStyled (TableStyle.empty |> TableStyle.cell look) Theme.winter ColourLevel.TrueColour sampleTable 40
    let styleCs =
        ConsoleTableStyle.Cell(
            ConsoleTableStyle.Empty,
            Func<int, int, string, TableLook>(fun c _ _ -> if c = 0 then TableLook.Themed ThemeElement.Accent else Unchecked.defaultof<TableLook>)
        )
    Assert.Equal(expected, ConsoleTable.RenderStyled(sampleTableCs, styleCs, Theme.winter, ColourLevel.TrueColour, 40))
    Assert.Contains("\u001b[", expected)

[<Fact>]
let ``a tree of a generic type is rendered the same`` () =
    let root = { Name = "root"; Kids = [ { Name = "a"; Kids = [ { Name = "a1"; Kids = [] } ] }; { Name = "b"; Kids = [] } ] }
    let expected = Tree.render (Tree.ofRecursive (fun n -> n.Name) (fun n -> n.Kids) root) 40
    let treeCs =
        ConsoleTree.OfRecursive(Func<Node, string>(fun n -> n.Name), Func<Node, IEnumerable<Node>>(fun n -> n.Kids :> IEnumerable<Node>), root)
    Assert.Equal(expected, ConsoleTree.Render(treeCs, 40))
    Assert.Contains("a1", expected)

[<Fact>]
let ``a forest from a flat list is the same for a class key and a struct key`` () =
    let items = [ ("a", None, "Alpha"); ("b", Some "a", "Beta"); ("c", Some "b", "Gamma"); ("d", None, "Delta") ]
    let expected = Tree.ofFlat (fun (k, _, _) -> k) (fun (_, p, _) -> p) (fun (_, _, l) -> l) items |> List.map (fun t -> Tree.render t 40)
    let byClass =
        ConsoleTree.OfFlat(
            Func<_, string>(fun (k, _, _) -> k),
            Func<_, string>(fun (_, p, _) -> Option.toObj p),
            Func<_, string>(fun (_, _, l) -> l),
            items
        )
        |> Seq.map (fun t -> Tree.render t 40)
        |> List.ofSeq
    Assert.Equal<string list>(expected, byClass)
    // The same shape with int keys; 0 is an ordinary id, not "no parent".
    let numbered = [ (0, Nullable<int>(), "zero"); (1, Nullable 0, "one"); (2, Nullable 1, "two") ]
    let byStruct =
        ConsoleTree.OfFlatStruct(Func<_, int>(fun (k, _, _) -> k), Func<_, Nullable<int>>(fun (_, p, _) -> p), Func<_, string>(fun (_, _, l) -> l), numbered)
    Assert.Equal(1, byStruct.Count)
    Assert.Contains("two", Tree.render byStruct[0] 40)

[<Fact>]
let ``a filtered list of a generic type is the same`` () =
    let items = [ "apple"; "banana"; "apricot" ]
    let expected = Viewport.filter id items "ap"
    let actual = ConsoleViewport.Filter(Func<string, string>(id), items, "ap") |> Seq.map (fun struct (i, x) -> i, x) |> List.ofSeq
    Assert.Equal<(int * string) list>(expected, actual)
    Assert.Equal(2, actual.Length)

[<Fact>]
let ``a hand-written factory builds the F# case`` () =
    Assert.Equal(Separators.AfterRows [ 1; 3 ], ConsoleTable.AfterRows [ 1; 3 ])
    Assert.Equal(LineColumn.Bar(Progress.blocks, None), ConsoleLine.Bar Progress.blocks)
    Assert.Equal(LineColumn.Bar(Progress.blocks, Some 20), ConsoleLine.Bar(Progress.blocks, Nullable 20))

[<Fact>]
let ``a result is a Result`` () =
    let ok = ConsoleMarkup.TryParse "[bold]hi[/]"
    Assert.True ok.IsOk
    let bad = ConsoleMarkup.TryParse "[bold]unclosed"
    Assert.False bad.IsOk

[<Fact>]
let ``a function that takes the same type twice keeps its argument order`` () =
    // `daysBetween a b` is b - a: the C# twin is a plain static method, so it cannot swap them.
    let a = CalendarDate.tryCreate 2026 1 1 |> Option.get
    let b = CalendarDate.tryCreate 2026 1 11 |> Option.get
    Assert.Equal(10, CalendarDate.daysBetween a b)
    Assert.Equal(10, ConsoleCalendarDate.DaysBetween(a, b))
    Assert.Equal(-10, ConsoleCalendarDate.DaysBetween(b, a))
    Assert.Equal(Color.contrastRatio Color.Black Color.White, ConsoleColour.ContrastRatio(Color.Black, Color.White))

[<Fact>]
let ``the builders of records with F# lists and options build the same record`` () =
    Assert.Equal(
        { Message = "x"; Pos = 1L; Len = Some 5L; Unit = ProgressUnit.Items; ElapsedMs = 10L; Finished = false; Tick = 0 },
        ConsoleLine.TaskView("x", 1L, Nullable 5L, ProgressUnit.Items, 10L, false, 0)
    )
    Assert.Equal(None, (ConsoleLine.TaskView("x", 1L, Nullable<int64>(), ProgressUnit.Bytes, 0L, true, 3)).Len)
    let view = ConsoleLine.TaskView("x", 1L, Nullable<int64>(), ProgressUnit.Items, 0L, true, 0)
    let line = ConsoleMulti.TaskLine([ LineColumn.Text "a"; LineColumn.Text "b" ], view, Nullable<struct (bool * string)>(struct (true, "done")))
    Assert.Equal(2, line.Columns.Length)
    Assert.Equal(Some(true, "done"), line.Outcome)
    Assert.Equal(None, (ConsoleMulti.TaskLine([], view)).Outcome)
    Assert.Equal(ChartGlyphs.Custom("=", [ "-" ]), ConsoleBarChart.CustomGlyphs("=", [ "-" ]))
    let colours = List.replicate 16 "#000"
    Assert.Equal({ Foreground = "#fff"; Background = "#000"; Colours = colours }, ConsoleAnsi.Palette("#fff", "#000", colours))
