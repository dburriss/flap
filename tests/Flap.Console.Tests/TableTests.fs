module Flap.Console.Tests.TableTests

open Xunit
open Flap.Console

let private fruit =
    Table.empty
    |> Table.column "Name"
    |> Table.column "Qty"
    |> Table.alignAs 1 Right
    |> Table.row [ "apple"; "3" ]
    |> Table.row [ "fig"; "12" ]

let private lines (s: string) = s.Split('\n')

[<Fact>]
let ``unicode border`` () =
    let expected =
        [ "┌───────┬─────┐"
          "│ Name  │ Qty │"
          "├───────┼─────┤"
          "│ apple │   3 │"
          "│ fig   │  12 │"
          "└───────┴─────┘" ]
        |> String.concat "\n"

    Assert.Equal(expected, Table.render fruit 80)

[<Fact>]
let ``ascii border`` () =
    let expected =
        [ "+-------+-----+"
          "| Name  | Qty |"
          "+-------+-----+"
          "| apple |   3 |"
          "| fig   |  12 |"
          "+-------+-----+" ]
        |> String.concat "\n"

    Assert.Equal(expected, Table.render (fruit |> Table.border Ascii) 80)

[<Fact>]
let ``no border separates columns with two spaces`` () =
    let expected = [ "Name   Qty"; "apple    3"; "fig     12" ] |> String.concat "\n"
    Assert.Equal(expected, Table.render (fruit |> Table.border NoBorder) 80)

[<Fact>]
let ``centre alignment`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "Header"
        |> Table.alignAs 0 Centre
        |> Table.row [ "ab" ]

    let expected = [ "+--------+"; "| Header |"; "+--------+"; "|   ab   |"; "+--------+" ] |> String.concat "\n"
    Assert.Equal(expected, Table.render t 80)

[<Fact>]
let ``no header omits header and separator`` () =
    let expected =
        [ "┌───────┬────┐"; "│ apple │  3 │"; "│ fig   │ 12 │"; "└───────┴────┘" ]
        |> String.concat "\n"

    Assert.Equal(expected, Table.render (fruit |> Table.noHeader) 80)

[<Fact>]
let ``empty table renders nothing`` () = Assert.Equal("", Table.render Table.empty 80)

[<Fact>]
let ``columns without rows render the header only`` () =
    let t = Table.empty |> Table.column "Name"
    Assert.Equal([ "┌──────┐"; "│ Name │"; "└──────┘" ] |> String.concat "\n", Table.render t 80)

[<Fact>]
let ``ragged rows are padded and extras dropped`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "A"
        |> Table.column "B"
        |> Table.row [ "x" ]
        |> Table.row [ "y"; "z"; "extra" ]

    let expected =
        [ "+---+---+"; "| A | B |"; "+---+---+"; "| x |   |"; "| y | z |"; "+---+---+" ]
        |> String.concat "\n"

    Assert.Equal(expected, Table.render t 80)

[<Fact>]
let ``overflowing cells are truncated with an ellipsis to fit the width`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "Name"
        |> Table.row [ "abcdefghij" ]

    let expected =
        [ "+--------+"; "| Name   |"; "+--------+"; "| abcde… |"; "+--------+" ]
        |> String.concat "\n"

    Assert.Equal(expected, Table.render t 10)

[<Theory>]
[<InlineData(15)>]
[<InlineData(20)>]
[<InlineData(30)>]
let ``every line fits the requested width`` (width: int) =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "A"
        |> Table.column "B"
        |> Table.row [ "xxxxxxxxxxxxxxxxxxxx"; "yyyy" ]

    let out = lines (Table.render t width)
    Assert.All(out, fun l -> Assert.True(Width.display l <= width, l))

[<Fact>]
let ``widest column shrinks first`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "A"
        |> Table.column "B"
        |> Table.row [ "xxxxxxxxxx"; "yyyy" ]

    // overhead 7, available 8: A shrinks from 10 to 4, B stays 4
    let out = lines (Table.render t 15)
    Assert.Equal("| xxx… | yyyy |", out.[3])

[<Fact>]
let ``minWidth protects a column from shrinking`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "A"
        |> Table.column "B"
        |> Table.minWidth 1 6
        |> Table.row [ "xxxxxxxxxx"; "yyyyyy" ]

    let out = lines (Table.render t 18)
    Assert.Equal("| xxxx… | yyyyyy |", out.[3])

[<Fact>]
let ``maxWidth caps a column`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "A"
        |> Table.maxWidth 0 3
        |> Table.row [ "abcdef" ]

    Assert.Equal("| ab… |", (lines (Table.render t 80)).[3])

[<Fact>]
let ``a tiny width renders at the minimum without throwing`` () =
    let out = lines (Table.render fruit 1)
    Assert.NotEmpty out
    Assert.All(out, fun l -> Assert.Equal(Width.display out.[0], Width.display l))

[<Fact>]
let ``styled cells are measured without their escapes`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "Status"
        |> Table.row [ Paint.green "ok" ]
        |> Table.row [ "failed" ]

    let out = lines (Table.render t 80)
    Assert.Equal("| " + Paint.green "ok" + "     |", out.[3])
    Assert.All(out, fun l -> Assert.Equal(Width.display out.[0], Width.display l))

[<Fact>]
let ``styled cells truncate without leaking style`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "S"
        |> Table.row [ Paint.red "abcdefgh" ]

    let out = lines (Table.render t 8)
    Assert.Equal("| \u001b[31mabc…\u001b[0m |", out.[3])

[<Fact>]
let ``wide characters keep columns aligned`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "Name"
        |> Table.row [ "日本語" ]
        |> Table.row [ "abc" ]

    let out = lines (Table.render t 80)
    Assert.All(out, fun l -> Assert.Equal(Width.display out.[0], Width.display l))

[<Fact>]
let ``newlines in cells are flattened`` () =
    let t = Table.empty |> Table.border Ascii |> Table.column "A" |> Table.row [ "a\nb" ]
    Assert.Equal(5, (lines (Table.render t 80)).Length)
