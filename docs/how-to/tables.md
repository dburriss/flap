# How to print a table

`Flap.Console.Table` builds and renders aligned tables. Rendering is pure (`Table.render : Table -> width:int -> string`), so it works under Native AOT and Fable and is easy to test. Install the package with `dotnet add package Flap.Console`.

## Build and render

```fsharp
open Flap.Console

let table =
    Table.empty
    |> Table.column "Name"
    |> Table.column "Qty"
    |> Table.alignAs 1 Right
    |> Table.row [ "apple"; "3" ]
    |> Table.row [ "fig"; "12" ]

printfn "%s" (Table.render table 80)
```

```
┌───────┬─────┐
│ Name  │ Qty │
├───────┼─────┤
│ apple │   3 │
│ fig   │  12 │
└───────┴─────┘
```

The second argument is the width in terminal columns. On .NET, pass the real one with `Terminal.system ()`, which writes to stdout (a table is data; spinners and progress go to `Terminal.stderr ()`):

```fsharp
let term = Terminal.system ()
term.Write(Table.render table (term.Width()) + "\n")
```

## Alignment

`Table.alignAs col align` takes a 0-based column index and `Left`, `Right` or `Centre`. Columns are left-aligned by default. The header uses its column's alignment.

## Borders

| `Table.border` | Look |
|---|---|
| `Unicode` (default) | `┌─┬─┐` and `│` |
| `Ascii` | `+-+-+` and `\|`, safe for logs and legacy terminals |
| `NoBorder` | no lines; columns separated by two spaces |

`Table.noHeader` omits the header row.

## Fit to the width

Column widths are the widest cell (or header) in each column. If the table is wider than `width`, the widest columns shrink first, and by default cells that no longer fit are **truncated with `…`**. To wrap them instead, see [Wrap long cells](#wrap-long-cells). Control this per column:

```fsharp
table
|> Table.maxWidth 0 20   // never wider than 20 columns
|> Table.minWidth 1 6    // never shrink below 6 columns
```

If even the narrowest layout exceeds `width`, the table renders at its minimum width rather than failing. A table with no columns renders as `""`; missing cells in a short row render empty.

## Wrap long cells

`Table.wrapCol col` makes a column wrap its cells onto several lines instead of truncating them (`Table.overflowAs col Truncate` switches it back; `Truncate` is the default, so existing tables render exactly as before).

```fsharp
let table =
    Table.empty
    |> Table.column "Name"
    |> Table.column "Notes"
    |> Table.wrapCol 1
    |> Table.row [ "apple"; "a crisp red fruit" ]
    |> Table.row [ "fig"; "sweet" ]

printfn "%s" (Table.render table 17)
```

```
┌───────┬───────┐
│ Name  │ Notes │
├───────┼───────┤
│ apple │ a     │
│       │ crisp │
│       │ red   │
│       │ fruit │
│ fig   │ sweet │
└───────┴───────┘
```

A row is as tall as its tallest cell. The other cells are padded with blank lines, and `alignAs` applies to every line of a cell, including the header. The same works with `Ascii` and `NoBorder`. Rows are not separated by a rule, so with `NoBorder` (or a table of many wrapped rows) it can be hard to see where one row ends; give the table a border or a distinguishing column if that matters.

Wrapping is ANSI-aware (a style open at a line break is reset and re-applied on the next line, so padding and borders are never coloured), counts wide characters as two columns, and breaks a word that is longer than the column.

### Newlines in cells

In a **wrap** column, `\n` and `\r\n` start a new line, so a cell can hold several lines or paragraphs. Blank lines inside the cell are kept; trailing ones are dropped. In a **truncate** column (the default), newlines are replaced with a space so the row stays one line, and the result is truncated as usual.

### How width is shared

When the table is wider than `width`, wrapping costs only height while truncating loses text, so wrap columns give up width first. Widest column first within each step:

1. Wrap columns shrink down to their longest word (never more than 10 columns, and never below `minWidth`), so words are not broken yet.
2. If the table is still too wide, truncate columns shrink down to their `minWidth`, as in a table with no wrap columns.
3. Only then do wrap columns shrink below their longest word, down to `minWidth` (at least 1 column), breaking long words.

`maxWidth` caps a wrap column's natural width, so it wraps earlier. Use `minWidth` to keep a wrap column from getting too narrow. A table without wrap columns only does step 2.

## Styled cells

Cells may contain ANSI escapes (for example from `Paint` or `Style.render`). Widths ignore them, and truncation (or wrapping) keeps the escapes intact, so a styled cell never leaks its colour. Widths are display widths, so East Asian wide characters and emoji count as two columns.

```fsharp
let ok = Style.renderIf term.SupportsColour (Style.empty |> Style.fg Green) "ok"
let t = Table.empty |> Table.column "Status" |> Table.row [ ok ]
```

`Width.display`, `Width.truncate`, `Width.pad`, `Width.wrap` and `Width.stripAnsi` are public if you need the same measurements for your own layout.
