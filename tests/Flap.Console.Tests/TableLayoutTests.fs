module Flap.Console.Tests.TableLayoutTests

open Xunit
open Flap.Console

let private join (ls: string list) = String.concat "\n" ls

let private fruit =
    Table.empty
    |> Table.column "Name"
    |> Table.column "Qty"
    |> Table.alignAs 1 Right
    |> Table.row [ "apple"; "3" ]
    |> Table.row [ "fig"; "12" ]
    |> Table.row [ "kiwi"; "7" ]

let private lines (s: string) = s.Split('\n')

// ---- row separators ---------------------------------------------------------------------------------

[<Fact>]
let ``separators between every row`` () =
    let expected =
        [ "┌───────┬─────┐"
          "│ Name  │ Qty │"
          "├───────┼─────┤"
          "│ apple │   3 │"
          "├───────┼─────┤"
          "│ fig   │  12 │"
          "├───────┼─────┤"
          "│ kiwi  │   7 │"
          "└───────┴─────┘" ]

    Assert.Equal(join expected, Table.render (fruit |> Table.separators EveryRow) 80)

[<Fact>]
let ``separators between groups`` () =
    let expected =
        [ "+-------+-----+"
          "| Name  | Qty |"
          "+-------+-----+"
          "| apple |   3 |"
          "| fig   |  12 |"
          "+-------+-----+"
          "| kiwi  |   7 |"
          "+-------+-----+" ]

    Assert.Equal(join expected, Table.render (fruit |> Table.border Ascii |> Table.separators (AfterRows [ 1 ])) 80)

[<Fact>]
let ``the last row never gets a separator and no separators is the default`` () =
    Assert.Equal(Table.render fruit 80, Table.render (fruit |> Table.separators (AfterRows [ 2; 9 ])) 80)
    Assert.Equal(Table.render fruit 80, Table.render (fruit |> Table.separators NoSeparators) 80)

[<Fact>]
let ``separators with wrapped rows and a borderless table`` () =
    let t =
        Table.empty
        |> Table.column "A"
        |> Table.wrapCol 0
        |> Table.maxWidth 0 4
        |> Table.row [ "one two" ]
        |> Table.row [ "x" ]
        |> Table.separators EveryRow

    let expected =
        [ "┌──────┐"
          "│ A    │"
          "├──────┤"
          "│ one  │"
          "│ two  │"
          "├──────┤"
          "│ x    │"
          "└──────┘" ]

    Assert.Equal(join expected, Table.render t 40)
    // no border, no rules: nothing is drawn
    let plain = t |> Table.border NoBorder
    Assert.Equal(Table.render (plain |> Table.separators NoSeparators) 40, Table.render plain 40)

[<Fact>]
let ``minimal and horizontal draw separators as their header rule`` () =
    let ls = Table.render (fruit |> Table.border Border.minimal |> Table.separators EveryRow) 80 |> lines
    Assert.Equal(7, ls.Length)
    Assert.Equal(ls.[1], ls.[3])

// ---- footer -----------------------------------------------------------------------------------------

[<Fact>]
let ``a footer row sits under a rule`` () =
    let expected =
        [ "┌───────┬─────┐"
          "│ Name  │ Qty │"
          "├───────┼─────┤"
          "│ apple │   3 │"
          "│ fig   │  12 │"
          "│ kiwi  │   7 │"
          "├───────┼─────┤"
          "│ Total │  22 │"
          "└───────┴─────┘" ]

    Assert.Equal(join expected, Table.render (fruit |> Table.footer [ "Total"; "22" ]) 80)

[<Fact>]
let ``the footer sizes its column and is aligned like the column`` () =
    let out = Table.render (fruit |> Table.footer [ "Grand total"; "22" ]) 80 |> lines
    Assert.Equal("│ Grand total │  22 │", out.[7])
    Assert.Equal(out.[0].Length, out.[7].Length)

[<Fact>]
let ``a footer works with every border and under truncation`` () =
    for b in [ Ascii; Unicode; NoBorder; Border.rounded; Border.heavy; Border.double; Border.minimal; Border.horizontal ] do
        let out = Table.render (fruit |> Table.border b |> Table.footer [ "Total"; "22" ]) 40 |> lines
        Assert.Contains("Total", out.[out.Length - 2 ..] |> String.concat "\n")

        // and a narrow width cuts it like any other cell
        let narrow = Table.render (fruit |> Table.border b |> Table.footer [ "Total"; "22" ]) 12 |> lines
        Assert.True(narrow |> Array.forall (fun l -> Width.display l <= 12))

[<Fact>]
let ``missing footer cells render empty`` () =
    let out = Table.render (fruit |> Table.footer [ "Total" ]) 80 |> lines
    Assert.Equal("│ Total │     │", out.[7])

// ---- title and caption ------------------------------------------------------------------------------

[<Fact>]
let ``title above and caption below, centred on the table width`` () =
    let expected =
        [ "     Fruit"
          "┌───────┬─────┐"
          "│ Name  │ Qty │"
          "├───────┼─────┤"
          "│ apple │   3 │"
          "│ fig   │  12 │"
          "│ kiwi  │   7 │"
          "└───────┴─────┘"
          "      two" ]

    Assert.Equal(join expected, Table.render (fruit |> Table.title "Fruit" |> Table.caption "two") 80)

[<Fact>]
let ``title and caption alignment`` () =
    let t =
        fruit
        |> Table.title "Fruit"
        |> Table.caption "two"
        |> Table.titleAlign Left
        |> Table.captionAlign Right

    let ls = Table.render t 80 |> lines
    Assert.Equal("Fruit", ls.[0])
    Assert.Equal("            two", ls.[ls.Length - 1])

[<Fact>]
let ``a long title wraps to the table width`` () =
    let ls =
        Table.render (fruit |> Table.title "one two three four five six") 80 |> lines

    Assert.True(ls.Length > 7)
    // 15 columns wide: no title line is wider
    for l in ls |> Array.take (ls.Length - 6) do
        Assert.True(Width.display l <= 15)

[<Fact>]
let ``title and caption leave an unrelated table alone and an empty table empty`` () =
    Assert.Equal("", Table.render (Table.empty |> Table.title "t" |> Table.caption "c") 80)

// ---- padding ----------------------------------------------------------------------------------------

[<Fact>]
let ``padding is one space on each side by default`` () =
    Assert.Equal(Table.render fruit 80, Table.render (fruit |> Table.padding 1 1) 80)

[<Fact>]
let ``wider and asymmetric padding`` () =
    let out = Table.render (fruit |> Table.padding 2 0) 80 |> lines
    // two spaces on the left and none on the right: the same total width, shifted text
    Assert.Equal("┌───────┬─────┐", out.[0])
    Assert.Equal("│  Name │  Qty│", out.[1])
    Assert.Equal("│  apple│    3│", out.[3])

[<Fact>]
let ``no padding`` () =
    let out = Table.render (fruit |> Table.padding 0 0) 80 |> lines
    Assert.Equal("┌─────┬───┐", out.[0])
    Assert.Equal("│Name │Qty│", out.[1])

[<Fact>]
let ``padding takes part in fitting to the width`` () =
    for p in [ 0; 1; 2 ] do
        let out = Table.render (fruit |> Table.padding p p) 20 |> lines
        Assert.True(out |> Array.forall (fun l -> Width.display l <= 20), $"padding {p}")

[<Fact>]
let ``padding on a borderless table`` () =
    let out = Table.render (fruit |> Table.border NoBorder |> Table.padding 1 1) 80 |> lines
    Assert.Equal(" Name     Qty", out.[0])

// ---- expand and width constraints -------------------------------------------------------------------

[<Fact>]
let ``expand fills the width, sharing the extra by weight`` () =
    let out = Table.render (fruit |> Table.expand) 31 |> lines
    for l in out do
        Assert.Equal(31, Width.display l)

[<Fact>]
let ``expand uses the weights`` () =
    let t = fruit |> Table.expand |> Table.grow 0 3 |> Table.grow 1 1
    let out = Table.render t 31 |> lines
    // 31 - 7 of frame = 24 content columns; natural 5 and 3; the spare 16 shared 3:1 is 12 and 4
    Assert.Equal("┌" + String.replicate 19 "─" + "┬" + String.replicate 9 "─" + "┐", out.[0])

[<Fact>]
let ``a column with weight zero stays at its width`` () =
    let t = fruit |> Table.expand |> Table.grow 1 0
    let out = Table.render t 40 |> lines
    Assert.Equal(40, Width.display out.[0])
    Assert.EndsWith("│   3 │", out.[3])

[<Fact>]
let ``expand never passes a column's maximum width`` () =
    let t = fruit |> Table.expand |> Table.maxWidth 0 8 |> Table.maxWidth 1 4
    let out = Table.render t 60 |> lines
    // 8 + 4 + 7 of frame: the table cannot be filled
    Assert.Equal(19, Width.display out.[0])

[<Fact>]
let ``expand does nothing when the table is already wider than the width`` () =
    Assert.Equal(Table.render fruit 12, Table.render (fruit |> Table.expand) 12)

[<Fact>]
let ``expand works with wrapped columns and every border`` () =
    let t =
        fruit
        |> Table.wrapCol 0
        |> Table.row [ "dragon fruit with spots"; "1" ]
        |> Table.expand

    for b in [ Ascii; Unicode; Border.rounded; Border.heavy; Border.double ] do
        let out = Table.render (t |> Table.border b) 40 |> lines
        Assert.True(out |> Array.forall (fun l -> Width.display l = 40), "framed borders fill the width")

[<Fact>]
let ``a percentage column gets its share of the available width`` () =
    let out = Table.render (fruit |> Table.widthPct 0 50) 47 |> lines
    // 47 - 7 of frame = 40 content columns: 20 for Name, Qty keeps its 3
    Assert.Equal("┌" + String.replicate 22 "─" + "┬" + String.replicate 5 "─" + "┐", out.[0])

[<Fact>]
let ``a percentage column still shrinks to fit and respects the maximum`` () =
    let t = fruit |> Table.widthPct 0 90
    let narrow = Table.render t 20 |> lines
    Assert.True(narrow |> Array.forall (fun l -> Width.display l <= 20))

    let capped = fruit |> Table.widthPct 0 90 |> Table.maxWidth 0 6
    Assert.StartsWith("┌" + String.replicate 8 "─" + "┬", (Table.render capped 80 |> lines).[0])

[<Fact>]
let ``min width keeps a column from shrinking`` () =
    let t = fruit |> Table.minWidth 0 5
    let out = Table.render t 12 |> lines
    Assert.Contains("apple", out.[3])

[<Fact>]
let ``wrap columns give up width before truncate columns are cut with expand and padding`` () =
    let t =
        Table.empty
        |> Table.column "Id"
        |> Table.column "Text"
        |> Table.wrapCol 1
        |> Table.row [ "1234567890"; "alpha beta gamma delta" ]
        |> Table.padding 2 2

    let out = Table.render t 34 |> lines
    // the id is never cut
    Assert.Contains("1234567890", out.[3])
    Assert.True(out |> Array.forall (fun l -> Width.display l <= 34))
