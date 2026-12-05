module Flap.Console.Tests.TableBorderTests

open Xunit
open Flap.Console

let private join (ls: string list) = String.concat "\n" ls

/// One truncated column (left), one right-aligned column, one wrapped column (centre), at width 32.
let private mixed =
    Table.empty
    |> Table.column "Name"
    |> Table.column "Qty"
    |> Table.column "Note"
    |> Table.alignAs 1 Right
    |> Table.alignAs 2 Centre
    |> Table.wrapCol 2
    |> Table.row [ "alphabet soup"; "3"; "needs a careful review by someone" ]
    |> Table.row [ "b|c"; "12"; "ok\nfine" ]

let private fruit =
    Table.empty
    |> Table.column "Name"
    |> Table.column "Qty"
    |> Table.column "Note"
    |> Table.alignAs 1 Right
    |> Table.row [ "alpha"; "3"; "ok" ]
    |> Table.row [ "beta"; "12"; "needs review" ]

let private presets =
    [ "ascii", Ascii
      "unicode", Unicode
      "none", NoBorder
      "rounded", Border.rounded
      "heavy", Border.heavy
      "double", Border.double
      "minimal", Border.minimal
      "horizontal", Border.horizontal ]

// ---- the existing borders are data now, and unchanged -----------------------------------------------

[<Fact>]
let ``the three original borders are described by Border.chars`` () =
    Assert.Equal("┌", (Border.chars Unicode).Top.Value.Start)
    Assert.Equal("+", (Border.chars Ascii).Top.Value.Start)
    Assert.True((Border.chars NoBorder).Top.IsNone)
    Assert.Equal("  ", (Border.chars NoBorder).Gap)

// ---- presets ----------------------------------------------------------------------------------------

[<Fact>]
let ``rounded border`` () =
    let expected =
        [ "╭───────┬─────┬──────────────╮"
          "│ Name  │ Qty │ Note         │"
          "├───────┼─────┼──────────────┤"
          "│ alpha │   3 │ ok           │"
          "│ beta  │  12 │ needs review │"
          "╰───────┴─────┴──────────────╯" ]

    Assert.Equal(join expected, Table.render (fruit |> Table.border Border.rounded) 80)

[<Fact>]
let ``heavy border`` () =
    let expected =
        [ "┏━━━━━━━┳━━━━━┳━━━━━━━━━━━━━━┓"
          "┃ Name  ┃ Qty ┃ Note         ┃"
          "┣━━━━━━━╋━━━━━╋━━━━━━━━━━━━━━┫"
          "┃ alpha ┃   3 ┃ ok           ┃"
          "┃ beta  ┃  12 ┃ needs review ┃"
          "┗━━━━━━━┻━━━━━┻━━━━━━━━━━━━━━┛" ]

    Assert.Equal(join expected, Table.render (fruit |> Table.border Border.heavy) 80)

[<Fact>]
let ``double border`` () =
    let expected =
        [ "╔═══════╦═════╦══════════════╗"
          "║ Name  ║ Qty ║ Note         ║"
          "╠═══════╬═════╬══════════════╣"
          "║ alpha ║   3 ║ ok           ║"
          "║ beta  ║  12 ║ needs review ║"
          "╚═══════╩═════╩══════════════╝" ]

    Assert.Equal(join expected, Table.render (fruit |> Table.border Border.double) 80)

[<Fact>]
let ``minimal border has only a header rule`` () =
    let expected =
        [ "Name   Qty  Note"
          "─────  ───  ────────────"
          "alpha    3  ok"
          "beta    12  needs review" ]

    Assert.Equal(join expected, Table.render (fruit |> Table.border Border.minimal) 80)

[<Fact>]
let ``horizontal border has rules and no vertical lines`` () =
    let expected =
        [ "──────────────────────────"
          " Name   Qty  Note"
          "──────────────────────────"
          " alpha    3  ok"
          " beta    12  needs review"
          "──────────────────────────" ]

    Assert.Equal(join expected, Table.render (fruit |> Table.border Border.horizontal) 80)

[<Fact>]
let ``markdown border is a pipe table with alignment markers`` () =
    let t =
        fruit
        |> Table.alignAs 2 Centre
        |> Table.border Border.markdown

    let expected =
        [ "| Name  | Qty |     Note     |"
          "| :---- | --: | :----------: |"
          "| alpha |   3 |      ok      |"
          "| beta  |  12 | needs review |" ]

    Assert.Equal(join expected, Table.render t 80)

// ---- presets with wrap, truncate and every alignment ------------------------------------------------

[<Fact>]
let ``rounded border with wrap, truncate and alignment`` () =
    let expected =
        [ "╭──────────────┬─────┬─────────╮"
          "│ Name         │ Qty │  Note   │"
          "├──────────────┼─────┼─────────┤"
          "│ alphabet so… │   3 │ needs a │"
          "│              │     │ careful │"
          "│              │     │ review  │"
          "│              │     │   by    │"
          "│              │     │ someone │"
          "│ b|c          │  12 │   ok    │"
          "│              │     │  fine   │"
          "╰──────────────┴─────┴─────────╯" ]

    Assert.Equal(join expected, Table.render (mixed |> Table.border Border.rounded) 32)

[<Fact>]
let ``double border with wrap, truncate and alignment, as ASCII`` () =
    let expected =
        [ "+--------------+-----+---------+"
          "| Name         | Qty |  Note   |"
          "+--------------+-----+---------+"
          "| alphabet so… |   3 | needs a |"
          "|              |     | careful |"
          "|              |     | review  |"
          "|              |     |   by    |"
          "|              |     | someone |"
          "| b|c          |  12 |   ok    |"
          "|              |     |  fine   |"
          "+--------------+-----+---------+" ]

    Assert.Equal(join expected, Table.render (mixed |> Table.border (Border.toAscii Border.double)) 32)

[<Fact>]
let ``minimal border with wrap, truncate and alignment`` () =
    let expected =
        [ "Name           Qty      Note"
          "─────────────  ───  ────────────"
          "alphabet soup    3    needs a"
          "                      careful"
          "                     review by"
          "                      someone"
          "b|c             12       ok"
          "                        fine" ]

    Assert.Equal(join expected, Table.render (mixed |> Table.border Border.minimal) 32)

[<Fact>]
let ``horizontal border with wrap, truncate and alignment`` () =
    let expected =
        [ "────────────────────────────────"
          " Name           Qty     Note"
          "────────────────────────────────"
          " alphabet soup    3   needs a"
          "                      careful"
          "                     review by"
          "                      someone"
          " b|c             12      ok"
          "                        fine"
          "────────────────────────────────" ]

    Assert.Equal(join expected, Table.render (mixed |> Table.border Border.horizontal) 32)

[<Fact>]
let ``every preset fits the width with wrap, truncate and every alignment`` () =
    for name, b in presets do
        for width in [ 20; 26; 32; 80 ] do
            for a in [ Left; Right; Centre ] do
                let t =
                    mixed
                    |> Table.alignAs 0 a
                    |> Table.alignAs 1 a
                    |> Table.alignAs 2 a
                    |> Table.border b

                let out = Table.render t width

                for l in out.Split('\n') do
                    Assert.True(Width.display l <= max width 12, $"{name} at {width}: '{l}' is wider than {width}")

[<Fact>]
let ``every framed preset keeps all lines the same width`` () =
    for name, b in presets |> List.filter (fun (n, _) -> n <> "none" && n <> "minimal" && n <> "horizontal") do
        let widths =
            Table.render (mixed |> Table.border b) 32
            |> fun s -> s.Split('\n') |> Array.map Width.display |> Array.distinct

        let shown = String.concat "," (widths |> Array.map string)
        Assert.True(widths.Length = 1, $"{name}: line widths differ: {shown}")

// ---- ASCII fallback ---------------------------------------------------------------------------------

[<Fact>]
let ``toAscii turns every preset into plain ASCII`` () =
    for name, b in presets do
        let out = Table.render (mixed |> Table.border (Border.toAscii b)) 32
        // the only non-ASCII character left is the truncation ellipsis
        let rest = out |> Seq.filter (fun c -> c > '\u007f' && c <> '…') |> Seq.toList
        Assert.True(rest.IsEmpty, $"{name} still has {rest}")

[<Fact>]
let ``toAscii maps the original borders and a custom border`` () =
    Assert.Equal(Ascii, Border.toAscii Unicode)
    Assert.Equal(Ascii, Border.toAscii Ascii)
    Assert.Equal(NoBorder, Border.toAscii NoBorder)

    let custom = Described { Border.chars Border.rounded with VSep = "┊" }

    let out = Table.render (fruit |> Table.border (Border.toAscii custom)) 80
    Assert.Contains("| Name  | Qty | Note         |", out)
    Assert.Contains("+-------+-----+--------------+", out)

[<Fact>]
let ``a custom border is a record of characters`` () =
    let custom =
        Described
            { Border.chars Border.rounded with
                VSep = "┆"
                Top = Some { Start = "<"; Fill = "="; Join = "="; End = ">" } }

    let expected =
        [ "<" + String.replicate 28 "=" + ">"
          "│ Name  ┆ Qty ┆ Note         │"
          "├───────┼─────┼──────────────┤"
          "│ alpha ┆   3 ┆ ok           │"
          "│ beta  ┆  12 ┆ needs review │"
          "╰───────┴─────┴──────────────╯" ]

    Assert.Equal(join expected, Table.render (fruit |> Table.border custom) 80)

// ---- Markdown ---------------------------------------------------------------------------------------

[<Fact>]
let ``markdown escapes pipes and line breaks in cells`` () =
    let out = Table.render (mixed |> Table.border Border.markdown) 20

    let expected =
        [ "| Name          | Qty |               Note                |"
          "| :------------ | --: | :-------------------------------: |"
          "| alphabet soup |   3 | needs a careful review by someone |"
          "| b\\|c          |  12 |            ok<br>fine             |" ]

    Assert.Equal(join expected, out)

[<Fact>]
let ``markdown ignores the width and never truncates or wraps`` () =
    let narrow = Table.render (mixed |> Table.border Border.markdown) 5
    let wide = Table.render (mixed |> Table.border Border.markdown) 500
    Assert.Equal(wide, narrow)
    Assert.DoesNotContain("…", narrow)
    // every row is one line
    Assert.Equal(4, narrow.Split('\n').Length)

[<Fact>]
let ``markdown escapes the header and the footer too`` () =
    let t =
        Table.empty
        |> Table.column "a|b"
        |> Table.row [ "x" ]
        |> Table.footer [ "y|z" ]
        |> Table.border Border.markdown

    let out = Table.render t 80
    Assert.Contains("a\\|b", out)
    Assert.Contains("y\\|z", out)

[<Fact>]
let ``markdown alignment markers for each alignment`` () =
    let t =
        Table.empty
        |> Table.column "L"
        |> Table.column "R"
        |> Table.column "C"
        |> Table.alignAs 1 Right
        |> Table.alignAs 2 Centre
        |> Table.row [ "1"; "2"; "3" ]
        |> Table.border Border.markdown

    Assert.Equal(join [ "| L   |   R |  C  |"; "| :-- | --: | :-: |"; "| 1   |   2 |  3  |" ], Table.render t 80)

[<Fact>]
let ``markdown always has a header and an alignment row`` () =
    let t =
        fruit |> Table.noHeader |> Table.border Border.markdown

    let lines = (Table.render t 80).Split('\n')
    Assert.Equal(4, lines.Length)
    Assert.StartsWith("| Name", lines.[0])
    Assert.StartsWith("| :---", lines.[1])

[<Fact>]
let ``markdown with no rows is still a valid table`` () =
    let t =
        Table.empty |> Table.column "A" |> Table.border Border.markdown

    Assert.Equal(join [ "| A   |"; "| :-- |" ], Table.render t 80)

[<Fact>]
let ``markdown title and caption are paragraphs`` () =
    let t =
        fruit
        |> Table.border Border.markdown
        |> Table.title "Inventory"
        |> Table.caption "two items"

    let lines = (Table.render t 80).Split('\n')
    Assert.Equal("**Inventory**", lines.[0])
    Assert.Equal("", lines.[1])
    Assert.StartsWith("| Name", lines.[2])
    Assert.Equal("", lines.[lines.Length - 2])
    Assert.Equal("*two items*", lines.[lines.Length - 1])
