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

// ---- wrapped columns ----

let private wrapped =
    Table.empty
    |> Table.border Ascii
    |> Table.column "Name"
    |> Table.column "Notes"
    |> Table.wrapCol 1
    |> Table.row [ "apple"; "a crisp red fruit" ]
    |> Table.row [ "fig"; "sweet" ]

[<Fact>]
let ``columns truncate by default`` () =
    Assert.Equal(Truncate, (Table.empty |> Table.column "A").Columns.[0].Overflow)

[<Fact>]
let ``overflowAs and wrapCol set the overflow and ignore a bad index`` () =
    let t = Table.empty |> Table.column "A" |> Table.column "B"
    Assert.Equal(Wrap, (t |> Table.wrapCol 1).Columns.[1].Overflow)
    Assert.Equal(Truncate, (t |> Table.wrapCol 1).Columns.[0].Overflow)
    Assert.Equal(Truncate, (t |> Table.wrapCol 1 |> Table.overflowAs 1 Truncate).Columns.[1].Overflow)
    Assert.Equal(t, t |> Table.wrapCol 5)

[<Fact>]
let ``a wrap column that fits renders like a truncate column`` () =
    let plain = wrapped |> Table.overflowAs 1 Truncate
    Assert.Equal(Table.render plain 80, Table.render wrapped 80)

[<Fact>]
let ``a wrap cell becomes a multi-line row and other cells are padded`` () =
    let expected =
        [ "+-------+-------+"
          "| Name  | Notes |"
          "+-------+-------+"
          "| apple | a     |"
          "|       | crisp |"
          "|       | red   |"
          "|       | fruit |"
          "| fig   | sweet |"
          "+-------+-------+" ]
        |> String.concat "\n"

    // overhead 7: Notes shrinks from 17 to 5 (its longest word), Name keeps 5
    Assert.Equal(expected, Table.render wrapped 17)

[<Fact>]
let ``unicode border draws multi-line rows`` () =
    let expected =
        [ "┌───────┬───────┐"
          "│ Name  │ Notes │"
          "├───────┼───────┤"
          "│ apple │ a     │"
          "│       │ crisp │"
          "│       │ red   │"
          "│       │ fruit │"
          "│ fig   │ sweet │"
          "└───────┴───────┘" ]
        |> String.concat "\n"

    Assert.Equal(expected, Table.render (wrapped |> Table.border Unicode) 17)

[<Fact>]
let ``no border draws multi-line rows`` () =
    let expected =
        [ "Name   Notes"
          "apple  a"
          "       crisp"
          "       red"
          "       fruit"
          "fig    sweet" ]
        |> String.concat "\n"

    // overhead 2: Name 5 + Notes 5
    Assert.Equal(expected, Table.render (wrapped |> Table.border NoBorder) 12)

[<Fact>]
let ``wrapped header cells wrap too`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "Long header text"
        |> Table.wrapCol 0
        |> Table.row [ "x" ]

    let expected =
        [ "+--------+"
          "| Long   |"
          "| header |"
          "| text   |"
          "+--------+"
          "| x      |"
          "+--------+" ]
        |> String.concat "\n"

    Assert.Equal(expected, Table.render t 10)

[<Theory>]
[<InlineData("Left")>]
[<InlineData("Right")>]
[<InlineData("Centre")>]
let ``alignment applies to every wrapped line`` (align: string) =
    let a =
        match align with
        | "Left" -> Left
        | "Right" -> Right
        | _ -> Centre

    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "Notes"
        |> Table.wrapCol 0
        |> Table.alignAs 0 a
        |> Table.row [ "aa bbbb c" ]

    let out = lines (Table.render t 9)

    // the column is 5 wide (the header "Notes"); the cell wraps to aa / bbbb / c
    let expected =
        match a with
        | Left -> [ "| aa    |"; "| bbbb  |"; "| c     |" ]
        | Right -> [ "|    aa |"; "|  bbbb |"; "|     c |" ]
        | Centre -> [ "|  aa   |"; "| bbbb  |"; "|   c   |" ]

    Assert.Equal<string[]>(Array.ofList expected, out.[3..5])

[<Fact>]
let ``explicit newlines start new lines in a wrap column`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "Msg"
        |> Table.wrapCol 0
        |> Table.row [ "one\ntwo\r\nthree" ]
        |> Table.row [ "x" ]

    let expected =
        [ "+-------+"; "| Msg   |"; "+-------+"; "| one   |"; "| two   |"; "| three |"; "| x     |"; "+-------+" ]
        |> String.concat "\n"

    Assert.Equal(expected, Table.render t 80)

[<Fact>]
let ``newlines in a wrap cell are kept when the cell is narrow`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "Msg"
        |> Table.wrapCol 0
        |> Table.row [ "ab cd\nef" ]

    // overhead 4, available 3: the column shrinks to 3 (header "Msg"), so "ab cd" wraps and "ef" stays apart
    let out = lines (Table.render t 7)
    Assert.Equal<string[]>([| "| ab  |"; "| cd  |"; "| ef  |" |], out.[3..5])

[<Fact>]
let ``trailing newlines do not add blank lines`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "A"
        |> Table.wrapCol 0
        |> Table.row [ "x\n\n" ]

    Assert.Equal(5, (lines (Table.render t 80)).Length)

[<Fact>]
let ``blank lines inside a wrap cell are kept`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "A"
        |> Table.wrapCol 0
        |> Table.row [ "x\n\ny" ]

    Assert.Equal<string[]>([| "| x |"; "|   |"; "| y |" |], (lines (Table.render t 80)).[3..5])

[<Fact>]
let ``truncate columns keep flattening newlines`` () =
    let t = Table.empty |> Table.border Ascii |> Table.column "A" |> Table.row [ "a\r\nb" ]
    Assert.Equal("| a b |", (lines (Table.render t 80)).[3])

[<Fact>]
let ``styled wrapped text re-applies its style on each line`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "S"
        |> Table.wrapCol 0
        |> Table.row [ Paint.red "ab cd ef" ]

    // natural 8, overhead 4; width 6 -> column 2 (the longest word)
    let out = lines (Table.render t 6)
    Assert.Equal<string[]>(
        [| "| \u001b[31mab\u001b[0m |"
           "| \u001b[31mcd\u001b[0m |"
           "| \u001b[31mef\u001b[0m |" |],
        out.[3..5]
    )

    Assert.All(out, fun l -> Assert.Equal(Width.display out.[0], Width.display l))

[<Fact>]
let ``wide characters wrap by display width`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "T"
        |> Table.wrapCol 0
        |> Table.row [ "日本語テキスト" ]

    // 14 columns natural; width 8 -> column 4 -> two characters per line
    let out = lines (Table.render t 8)
    Assert.Equal<string[]>([| "| 日本 |"; "| 語テ |"; "| キス |"; "| ト   |" |], out.[3..6])
    Assert.All(out, fun l -> Assert.Equal(Width.display out.[0], Width.display l))

[<Fact>]
let ``a wrap column gives up width before a truncate column is cut`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "Id"
        |> Table.column "Notes"
        |> Table.wrapCol 1
        |> Table.row [ "abcdefghij"; "aa bb cc dd" ]

    // natural 10 + 11, overhead 7: width 22 leaves 15 -> Notes (the wrap column) shrinks to 5, Id is intact
    let out = lines (Table.render t 22)
    Assert.Equal("| abcdefghij | aa bb |", out.[3])
    Assert.Equal("|            | cc dd |", out.[4])

[<Fact>]
let ``truncate columns are cut once wrap columns reach their longest word`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "Id"
        |> Table.column "Notes"
        |> Table.wrapCol 1
        |> Table.row [ "abcdefghij"; "aa bb cc dd" ]

    // available 12: Notes stops at 5 (its longest word is the header "Notes"), so Id is cut to 7
    let out = lines (Table.render t 19)
    Assert.Equal("| Id      | Notes |", out.[1])
    Assert.Equal("| abcdef… | aa bb |", out.[3])
    Assert.Equal("|         | cc dd |", out.[4])

[<Fact>]
let ``a long word is not a floor beyond the cap`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "Id"
        |> Table.column "Url"
        |> Table.wrapCol 1
        |> Table.row [ "abcdefghij"; "https://example.com/some/long/path" ]

    // the Url floor is capped at 10, so Id stays whole and the URL is broken
    let out = lines (Table.render t 27)
    Assert.Equal("| abcdefghij | https://ex |", out.[3])
    Assert.Equal("|            | ample.com/ |", out.[4])
    Assert.All(out, fun l -> Assert.True(Width.display l <= 27, l))

[<Fact>]
let ``minWidth sets the wrap floor`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "A"
        |> Table.wrapCol 0
        |> Table.minWidth 0 8
        |> Table.row [ "aa bb cc dd ee" ]

    let out = lines (Table.render t 11)
    Assert.Equal("| aa bb cc |", out.[3])

[<Fact>]
let ``maxWidth caps a wrap column`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "A"
        |> Table.wrapCol 0
        |> Table.maxWidth 0 6
        |> Table.row [ "aa bb cc dd" ]

    Assert.Equal<string[]>([| "| aa bb  |"; "| cc dd  |" |], (lines (Table.render t 80)).[3..4])

[<Theory>]
[<InlineData(1)>]
[<InlineData(6)>]
[<InlineData(12)>]
[<InlineData(20)>]
[<InlineData(30)>]
[<InlineData(60)>]
let ``every wrapped line fits and rows stay rectangular`` (width: int) =
    for b in [ Ascii; Unicode; NoBorder ] do
        let t =
            Table.empty
            |> Table.border b
            |> Table.column "Name"
            |> Table.column "Notes"
            |> Table.column "Id"
            |> Table.wrapCol 1
            |> Table.row [ "apple"; "a crisp red fruit\nwith a 日本語 note"; "1" ]
            |> Table.row [ "fig"; Paint.green "sweet and purple"; "22" ]

        let out = lines (Table.render t width)
        let first = Width.display out.[0]

        if b <> NoBorder then
            Assert.All(out, fun l -> Assert.Equal(first, Width.display l))

        // at width 1 the table renders at its minimum width, which cannot fit
        if width >= 20 then
            Assert.All(out, fun l -> Assert.True(Width.display l <= width, l))

[<Fact>]
let ``all wrap columns cannot overflow the width when it is achievable`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "A"
        |> Table.column "B"
        |> Table.wrapCol 0
        |> Table.wrapCol 1
        |> Table.row [ "aaaa bbbb cccc dddd"; "eeee ffff gggg hhhh" ]

    for w in 9..45 do
        Assert.All(lines (Table.render t w), fun l -> Assert.True(Width.display l <= w, $"{w}: {l}"))

[<Fact>]
let ``wrap with no body renders a wrapped header only`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "Two words"
        |> Table.wrapCol 0

    Assert.Equal(3, (lines (Table.render t 80)).Length)

[<Fact>]
let ``missing cells in a wrap column render empty`` () =
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "A"
        |> Table.column "B"
        |> Table.wrapCol 1
        |> Table.row [ "x" ]

    Assert.Equal("| x |   |", (lines (Table.render t 80)).[3])

[<Fact>]
let ``default output is unchanged for tables without wrap columns`` () =
    // pinned from the pre-wrapping renderer: truncation, flattening and the shrink order
    let t =
        Table.empty
        |> Table.border Ascii
        |> Table.column "Name"
        |> Table.column "Description"
        |> Table.alignAs 1 Right
        |> Table.row [ "alpha"; "one two three four" ]
        |> Table.row [ "multi\nline"; "x" ]

    let expected =
        [ "+-----------+-----------+"
          "| Name      | Descript… |"
          "+-----------+-----------+"
          "| alpha     | one two … |"
          "| multi li… |         x |"
          "+-----------+-----------+" ]
        |> String.concat "\n"

    Assert.Equal(expected, Table.render t 25)
