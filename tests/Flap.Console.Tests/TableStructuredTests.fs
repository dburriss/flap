module Flap.Console.Tests.TableStructuredTests

open Xunit
open Flap.Console

let private join (ls: string list) = String.concat "\n" ls

let private sized =
    Table.empty
    |> Table.column "Name"
    |> Table.column "Size (MB)"
    |> Table.column "Ok"
    |> Table.key 1 "size_mb"
    |> Table.alignAs 1 Right
    |> Table.rowOf [ Cell.text "a"; Cell.int 1536L |> Cell.withDisplay "1.5 KiB"; Cell.bool true ]
    |> Table.rowOf [ Cell.text "b"; Cell.float 0.25; Cell.missing "-" ]

// ---- raw values and display -------------------------------------------------------------------------

[<Fact>]
let ``a terminal table shows the display text`` () =
    let out = Table.render sized 80
    Assert.Contains("1.5 KiB", out)
    Assert.DoesNotContain("1536", out)

[<Fact>]
let ``records use raw values by default choice and display text on request`` () =
    let raw = Table.toRecords RawValues sized

    Assert.Equal<(string * CellValue) list list>(
        [ [ "Name", CellValue.Text "a"; "size_mb", CellValue.Int 1536L; "Ok", CellValue.Bool true ]
          [ "Name", CellValue.Text "b"; "size_mb", CellValue.Float 0.25; "Ok", CellValue.Null ] ],
        raw
    )

    let shown = Table.toRecords DisplayText sized
    Assert.Equal<(string * CellValue) list>([ "Name", CellValue.Text "a"; "size_mb", CellValue.Text "1.5 KiB"; "Ok", CellValue.Text "true" ], shown.[0])

[<Fact>]
let ``plain rows have their text as the value`` () =
    let t = Table.empty |> Table.column "A" |> Table.row [ "x" ] |> Table.rows [ [ "y" ] ]
    Assert.Equal<(string * CellValue) list list>([ [ "A", CellValue.Text "x" ]; [ "A", CellValue.Text "y" ] ], Table.toRecords RawValues t)

[<Fact>]
let ``a row built by hand without values falls back to the text`` () =
    let t = { (Table.empty |> Table.column "A") with Rows = [ [ "x" ]; [] ] }
    Assert.Equal<(string * CellValue) list list>([ [ "A", CellValue.Text "x" ]; [ "A", CellValue.Text "" ] ], Table.toRecords RawValues t)

[<Fact>]
let ``structured output strips ANSI escapes and the footer is not included`` () =
    let styled = Style.render (Style.empty |> Style.bold) "hot"

    let t =
        Table.empty
        |> Table.column (Style.render (Style.empty |> Style.bold) "Name")
        |> Table.row [ styled ]
        |> Table.footer [ "Total" ]

    Assert.Equal<(string * CellValue) list list>([ [ "Name", CellValue.Text "hot" ] ], Table.toRecords RawValues t)
    Assert.Equal("Name\nhot", Table.toCsv RawValues t)

// ---- CSV --------------------------------------------------------------------------------------------

[<Fact>]
let ``csv uses keys, raw values, invariant numbers and empty for null`` () =
    Assert.Equal(join [ "Name,size_mb,Ok"; "a,1536,true"; "b,0.25," ], Table.toCsv RawValues sized)

[<Fact>]
let ``csv can use the display text`` () =
    Assert.Equal(join [ "Name,size_mb,Ok"; "a,1.5 KiB,true"; "b,0.25,-" ], Table.toCsv DisplayText sized)

[<Fact>]
let ``csv quotes commas, quotes and line breaks as RFC 4180`` () =
    let t =
        Table.empty
        |> Table.column "a,b"
        |> Table.column "q"
        |> Table.row [ "x,y"; "say \"hi\"" ]
        |> Table.row [ "two\nlines"; "cr\rhere" ]
        |> Table.row [ "plain"; "" ]

    let expected = "\"a,b\",q\n\"x,y\",\"say \"\"hi\"\"\"\n\"two\nlines\",\"cr\rhere\"\nplain,"
    Assert.Equal(expected, Table.toCsv RawValues t)

[<Fact>]
let ``csv of a table with no columns is empty and with no rows is the header`` () =
    Assert.Equal("", Table.toCsv RawValues Table.empty)
    Assert.Equal("A,B", Table.toCsv RawValues (Table.empty |> Table.column "A" |> Table.column "B"))

[<Fact>]
let ``csv numbers ignore the current culture`` () =
    let old = System.Threading.Thread.CurrentThread.CurrentCulture

    try
        System.Threading.Thread.CurrentThread.CurrentCulture <- System.Globalization.CultureInfo("nl-NL")
        let t = Table.empty |> Table.column "x" |> Table.rowOf [ Cell.float 1.5 ]
        Assert.Equal("x\n1.5", Table.toCsv RawValues t)
    finally
        System.Threading.Thread.CurrentThread.CurrentCulture <- old

// ---- TSV --------------------------------------------------------------------------------------------

[<Fact>]
let ``tsv separates with tabs`` () =
    Assert.Equal(join [ "Name\tsize_mb\tOk"; "a\t1536\ttrue"; "b\t0.25\t" ], Table.toTsv RawValues sized)

[<Fact>]
let ``tsv escapes tabs, newlines and backslashes`` () =
    let t =
        Table.empty
        |> Table.column "a\tb"
        |> Table.row [ "x\ty" ]
        |> Table.row [ "l1\nl2" ]
        |> Table.row [ "c\\d\re" ]

    Assert.Equal("a\\tb\nx\\ty\nl1\\nl2\nc\\\\d\\re", Table.toTsv RawValues t)

[<Fact>]
let ``tsv of an empty table is empty`` () = Assert.Equal("", Table.toTsv RawValues Table.empty)
