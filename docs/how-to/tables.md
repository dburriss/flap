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

Column widths are the widest cell (or header) in each column. If the table is wider than `width`, the widest columns shrink first, and cells that no longer fit are **truncated with `…`** (they are not wrapped). Control this per column:

```fsharp
table
|> Table.maxWidth 0 20   // never wider than 20 columns
|> Table.minWidth 1 6    // never shrink below 6 columns
```

If even the narrowest layout exceeds `width`, the table renders at its minimum width rather than failing. A table with no columns renders as `""`; missing cells in a short row render empty; newlines inside a cell become a space.

## Styled cells

Cells may contain ANSI escapes (for example from `Paint` or `Style.render`). Widths ignore them, and truncation keeps the escapes intact, so a styled cell never leaks its colour. Widths are display widths, so East Asian wide characters and emoji count as two columns.

```fsharp
let ok = Style.renderIf term.SupportsColour (Style.empty |> Style.fg Green) "ok"
let t = Table.empty |> Table.column "Status" |> Table.row [ ok ]
```

`Width.display`, `Width.truncate`, `Width.pad` and `Width.stripAnsi` are public if you need the same measurements for your own layout.
