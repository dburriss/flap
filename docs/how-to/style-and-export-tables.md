# How to style and export a table

This page shows how to colour parts of a table, and how to print the same rows as CSV, TSV, JSON, YAML or Markdown. For the borders, see [Print a table](tables.md); for every type and function, see the [Tables reference](../reference/tables.md).

## Style parts of a table

`Table.render` never adds colour. `Table.renderStyled` does, from a `TableStyle` that says how each part looks:

```fsharp
open Flap.Console

let style =
    TableStyle.themed                                              // header in Header, borders in Muted
    |> TableStyle.footer (TableLook.Fixed(Style.empty |> Style.bold))
    |> TableStyle.column 2 (TableLook.Themed ThemeElement.Muted)   // body cells of column 2

let term = Terminal.system ()
term.Write(Table.renderStyled style Theme.winter term.ColourLevel table (term.Width()) + "\n")
```

A look is `TableLook.Fixed style` (a `Style` as given) or `TableLook.Themed element` (a semantic element of the [theme](themes.md), converted to the terminal's colour level). `TableStyle.empty` styles nothing, and `TableStyle.themed` is what `Table.renderThemed` uses.

| Part | Set with | Applies to |
|---|---|---|
| Header | `TableStyle.header` | the header cells |
| Border | `TableStyle.border` | every rule and vertical line |
| Title, caption | `TableStyle.title`, `TableStyle.caption` | the text (not the alignment spaces) |
| Footer | `TableStyle.footer` | the footer cells |
| Column | `TableStyle.column col look` | the body cells of one column |
| Cell | `TableStyle.cell f` | `f row col text`, returns a look option |

A body cell uses the cell function first, then its column's look.

### Style by value

`TableStyle.cell` is a `StyleFunc`: it gets the body row index, the column index and the cell's plain text (escapes removed), so you can colour by what a cell says:

```fsharp
let byStatus =
    TableStyle.themed
    |> TableStyle.cell (fun _ col text ->
        match col, text with
        | 1, "failed" -> Some(TableLook.Themed ThemeElement.Failure)
        | 1, "passed" -> Some(TableLook.Themed ThemeElement.Success)
        | _ -> None)
```

### Widths and colour off

Layout is decided on plain text and styles are applied afterwards, so styling never changes a width, wrapping or truncation, and a coloured table lines up with a plain one once the escapes are stripped. At `NoColour` the result is byte for byte `Table.render`, which is what you get when output is piped or `NO_COLOR` is set (`term.ColourLevel` is `NoColour` then). Padding is not styled, only the text of each cell. A cell that carries its own ANSI reset can cancel the outer style from that point on.

## Print the rows as data

A terminal table shows display text (`1.5 KiB`); a program wants the value (`1536`). A `Cell` carries both:

```fsharp
let table =
    Table.empty
    |> Table.column "Name"
    |> Table.column "Size"
    |> Table.key 1 "size_bytes"            // the name in JSON and YAML (the header by default)
    |> Table.alignAs 1 Right
    |> Table.rowOf [ Cell.text "a.txt"; Cell.int 1536L |> Cell.withDisplay "1.5 KiB" ]
    |> Table.rowOf [ Cell.text "b.txt"; Cell.int 42L |> Cell.withDisplay "42 B" ]
```

`Table.row` still takes plain strings, and their value is the string itself, so existing tables export as text.

```fsharp
Table.toCsv RawValues table
```

```
Name,size_bytes
a.txt,1536
b.txt,42
```

`Table.toTsv RawValues table` is the same with tabs. `DisplayText` instead of `RawValues` exports the strings the terminal table shows (`1.5 KiB`). A CSV field with a comma, quote or line break is quoted (RFC 4180); TSV escapes tab, newline and backslash. ANSI escapes are always removed, and the footer is not included. `Table.toRecords` returns the rows as `(key, CellValue)` lists if you want to write another format.

## Markdown

Markdown is a border, so it is a table like any other, for a README or a pull request comment:

```fsharp
Table.render (table |> Table.border Border.markdown) 80
```

```
| Name  |    Size |
| :---- | ------: |
| a.txt | 1.5 KiB |
| b.txt |    42 B |
```

Pipes in cells are escaped and the table is never cut to the width. See the [reference](../reference/tables.md#border-presets) for the details.

## Output format option

The `Flap` package turns the same table into JSON and YAML and parses a `--output` option, so one function prints every format:

```fsharp
open Flap

let output =
    Arg.create "output" |> Arg.short 'o' |> Arg.long "output"
    |> Arg.possibleValues Output.names     // table, json, yaml, csv, tsv, markdown
    |> Arg.defaultValue "table"
    |> Arg.typedWith Output.parser

// later
let m = cmd |> Command.parse argv
let term = Terminal.system ()
term.Write(Output.renderFor term.Glyphs (Matches.get output m) (term.Width()) table + "\n")
```

`Output.renderFor term.Glyphs` draws the `table` format with `+`, `-` and `|` and `...` for a cut cell when the terminal cannot show box-drawing characters (see [Links and symbols](links-and-symbols.md)); `Output.render` is the same with Unicode, and the other formats are data and the same either way.

`Output.format` (the parser) is case-insensitive and `md` means `markdown`. `Output.render` uses each cell's raw value (`Output.renderWith DisplayText` uses the display text). Only `OutputFormat.Table` depends on the width; the others are not cut, and none ends with a newline.

```
$ app list -o json
[
  {
    "Name": "a.txt",
    "size_bytes": 1536
  },
  {
    "Name": "b.txt",
    "size_bytes": 42
  }
]

$ app list -o yaml
-
  Name: a.txt
  size_bytes: 1536
-
  Name: b.txt
  size_bytes: 42
```

- **JSON** is an array of objects, one property per column in column order, with `null`, booleans and numbers typed from the cell value (a `NaN` or infinite float is `null`). `Output.toJson table` returns the `JsonValue` (from `Flexi.Json`) if you want to change it first.
- **YAML** is a sequence of mappings in the same shape. Text that would read back as another type (`yes`, `007`, `null`, `2024-01-01`, `a: b`) is quoted by the emitter. `Output.toYaml table` returns the `YamlValue` (from `Flexi.Yaml`).
- **Native AOT:** `Output` publishes as Native AOT with no suppression; if `IL2104` or `IL3053` appear, see [AOT and Fable](aot-and-fable.md#il2104--il3053-warnings-from-fsharpcore).

`samples/Flap.Sample` shows it: `sample demo table` draws a rounded, themed table with a title, caption and footer, and `sample demo table -o json` (or `yaml`, `csv`, `tsv`, `markdown`) prints the same rows as data.
