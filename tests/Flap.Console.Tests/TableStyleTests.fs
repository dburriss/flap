module Flap.Console.Tests.TableStyleTests

open Xunit
open Flap.Console

let private esc = "\u001b["

let private red = TableLook.Fixed(Style.empty |> Style.fg Red)
let private bold = TableLook.Fixed(Style.empty |> Style.bold)

let private fruit =
    Table.empty
    |> Table.column "Name"
    |> Table.column "Qty"
    |> Table.alignAs 1 Right
    |> Table.row [ "apple"; "3" ]
    |> Table.row [ "fig"; "12" ]

let private lines (s: string) = s.Split('\n')

let private everything : TableStyle =
    TableStyle.empty
    |> TableStyle.header bold
    |> TableStyle.border red
    |> TableStyle.title bold
    |> TableStyle.caption red
    |> TableStyle.footer bold
    |> TableStyle.column 1 red
    |> TableStyle.cell (fun r c _ -> if r = 1 && c = 0 then Some bold else None)

[<Fact>]
let ``an empty style renders exactly like render`` () =
    Assert.Equal(Table.render fruit 40, Table.renderStyled TableStyle.empty Theme.winter TrueColour fruit 40)

[<Fact>]
let ``renderThemed is renderStyled with the themed style`` () =
    for level in [ NoColour; Colour16; Colour256; TrueColour ] do
        Assert.Equal(
            Table.renderThemed Theme.winter level fruit 40,
            Table.renderStyled TableStyle.themed Theme.winter level fruit 40
        )

[<Fact>]
let ``with colour off every style strips cleanly`` () =
    let t =
        fruit
        |> Table.title "Fruit"
        |> Table.caption "two"
        |> Table.footer [ "Total"; "15" ]

    Assert.Equal(Table.render t 40, Table.renderStyled everything Theme.winter NoColour t 40)

[<Fact>]
let ``styles never change widths`` () =
    let t =
        fruit
        |> Table.row [ "a very long fruit name indeed"; "1" ]
        |> Table.wrapCol 0
        |> Table.title "Fruit"
        |> Table.caption "two"
        |> Table.footer [ "Total"; "16" ]

    for width in [ 18; 25; 40 ] do
        let plain = Table.render t width

        for level in [ Colour16; Colour256; TrueColour ] do
            let styled = Table.renderStyled everything Theme.winter level t width |> lines |> Array.map Width.stripAnsi
            Assert.Equal<string[]>(lines plain, styled)

[<Fact>]
let ``a column style applies to body cells only`` () =
    let s = TableStyle.empty |> TableStyle.column 1 red
    let ls = Table.renderStyled s Theme.defaultTheme Colour16 fruit 40 |> lines
    // header untouched, body cells in the column red
    Assert.DoesNotContain(esc, ls.[1])
    Assert.Contains(esc + "31m3" + esc + "0m", ls.[3])
    Assert.Contains(esc + "31m12" + esc + "0m", ls.[4])
    Assert.DoesNotContain(esc, ls.[3].Substring(0, 9))

[<Fact>]
let ``the cell hook gets row, column and text and wins over the column style`` () =
    let seen = System.Collections.Generic.List<int * int * string>()

    let s =
        TableStyle.empty
        |> TableStyle.column 1 red
        |> TableStyle.cell (fun r c text ->
            seen.Add((r, c, text))
            if text = "12" then Some bold else None)

    let ls = Table.renderStyled s Theme.defaultTheme Colour16 fruit 40 |> lines
    Assert.Contains(esc + "1m12" + esc + "0m", ls.[4])
    Assert.Contains(esc + "31m3" + esc + "0m", ls.[3])
    Assert.Contains((0, 1, "3"), seen)
    Assert.Contains((1, 0, "fig"), seen)

[<Fact>]
let ``the cell hook sees the plain text of a styled cell`` () =
    let styled = Style.render (Style.empty |> Style.bold) "hot"
    let t = Table.empty |> Table.column "A" |> Table.row [ styled ]
    let mutable text = ""

    let s =
        TableStyle.empty
        |> TableStyle.cell (fun _ _ plain ->
            text <- plain
            None)

    Table.renderStyled s Theme.defaultTheme Colour16 t 40 |> ignore
    Assert.Equal("hot", text)

[<Fact>]
let ``header, border, title, caption and footer styles apply to their parts`` () =
    let t =
        fruit
        |> Table.title "Fruit"
        |> Table.caption "two"
        |> Table.footer [ "Total"; "15" ]

    let ls = Table.renderStyled everything Theme.defaultTheme Colour16 t 40 |> lines
    Assert.Contains(esc + "1mFruit" + esc + "0m", ls.[0])
    Assert.StartsWith(esc + "31m┌", ls.[1])
    Assert.Contains(esc + "1mName" + esc + "0m", ls.[2])
    Assert.Contains(esc + "1mTotal" + esc + "0m", ls.[7])
    Assert.Contains(esc + "31mtwo" + esc + "0m", ls.[ls.Length - 1])

[<Fact>]
let ``a themed look follows the theme`` () =
    let s = TableStyle.empty |> TableStyle.column 0 (TableLook.Themed ThemeElement.Success)
    let ls = Table.renderStyled s Theme.defaultTheme Colour16 fruit 40 |> lines
    Assert.Contains(esc + "32mapple" + esc + "0m", ls.[3])

[<Fact>]
let ``styling a wrapped cell styles every line and keeps alignment`` () =
    let t =
        Table.empty
        |> Table.column "Note"
        |> Table.wrapCol 0
        |> Table.row [ "one two three four" ]
        |> Table.maxWidth 0 9

    let s = TableStyle.empty |> TableStyle.column 0 red
    let styled = Table.renderStyled s Theme.defaultTheme Colour16 t 40 |> lines
    let plain = Table.render t 40 |> lines
    Assert.Equal<string[]>(plain, styled |> Array.map Width.stripAnsi)
    Assert.Equal(3, styled |> Array.filter (fun l -> l.Contains(esc + "31m")) |> Array.length)
