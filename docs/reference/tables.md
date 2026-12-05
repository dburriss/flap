# Tables reference

`Flap.Console.Table` builds a table as data and renders it to a string. Everything here is pure, so it works under Native AOT and Fable. For how to use it, see [Print a table](../how-to/tables.md) and [Style and export tables](../how-to/style-and-export-tables.md).

## Border presets

Every table below is the same data (`Name` left-aligned, `Qty` right-aligned) rendered with a different `Table.border`.

`Unicode` (the default) and `Ascii`:

```
┌───────┬─────┬──────────────┐      +-------+-----+--------------+
│ Name  │ Qty │ Note         │      | Name  | Qty | Note         |
├───────┼─────┼──────────────┤      +-------+-----+--------------+
│ alpha │   3 │ ok           │      | alpha |   3 | ok           |
│ beta  │  12 │ needs review │      | beta  |  12 | needs review |
└───────┴─────┴──────────────┘      +-------+-----+--------------+
```

`Border.rounded` and `Border.heavy`:

```
╭───────┬─────┬──────────────╮      ┏━━━━━━━┳━━━━━┳━━━━━━━━━━━━━━┓
│ Name  │ Qty │ Note         │      ┃ Name  ┃ Qty ┃ Note         ┃
├───────┼─────┼──────────────┤      ┣━━━━━━━╋━━━━━╋━━━━━━━━━━━━━━┫
│ alpha │   3 │ ok           │      ┃ alpha ┃   3 ┃ ok           ┃
│ beta  │  12 │ needs review │      ┃ beta  ┃  12 ┃ needs review ┃
╰───────┴─────┴──────────────╯      ┗━━━━━━━┻━━━━━┻━━━━━━━━━━━━━━┛
```

`Border.double`:

```
╔═══════╦═════╦══════════════╗
║ Name  ║ Qty ║ Note         ║
╠═══════╬═════╬══════════════╣
║ alpha ║   3 ║ ok           ║
║ beta  ║  12 ║ needs review ║
╚═══════╩═════╩══════════════╝
```

`Border.minimal` (a rule under the header only) and `Border.horizontal` (rules, no vertical lines):

```
Name   Qty  Note                    ──────────────────────────
─────  ───  ────────────             Name   Qty  Note
alpha    3  ok                      ──────────────────────────
beta    12  needs review             alpha    3  ok
                                     beta    12  needs review
                                    ──────────────────────────
```

`NoBorder`:

```
Name   Qty  Note
alpha    3  ok
beta    12  needs review
```

`Border.markdown`, a GitHub-flavoured pipe table. The second row carries the alignment markers (`:---` left, `---:` right, `:---:` centre):

```
| Name  | Qty | Note         |
| :---- | --: | :----------- |
| alpha |   3 | ok           |
| beta  |  12 | needs review |
```

Markdown differs from the others in four ways. Cells escape `|` as `\|` and line breaks as `<br>`, so a table can hold any text. It ignores the width it is rendered at, and never truncates or wraps, because a cut table would lose data. It always has a header and the alignment row, even after `Table.noHeader`. And `Table.title` and `Table.caption` become paragraphs (`**title**` above, `*caption*` below), because there is no frame to align them in.

### ASCII fallback

`Border.toAscii border` draws any border with `+`, `-` and `|` only, for terminals and logs without box-drawing characters. `toAscii Unicode` is `Ascii`, and it works on `Border.rounded`, `heavy`, `double`, `minimal`, `horizontal` and your own borders. It does not change the `…` that truncation adds.

## A border is data

`Border` is `Ascii | Unicode | NoBorder | Described of BorderChars`. Every preset above (and the first three) is a `BorderChars`, which you get from `Border.chars` and can change:

```fsharp
let dotted = Described { Border.chars Border.rounded with VSep = "┊" }
table |> Table.border dotted
```

| Field | Meaning |
|---|---|
| `Top`, `HeaderRule`, `RowRule`, `Bottom` | The rule above the first row, under the header, between rows (and above a footer), and below the last row. `None` for no rule |
| `VLeft`, `VSep`, `VRight` | The glyph at the left edge, between cells and at the right edge of a row. Empty for none. A line is right-trimmed when `VRight` is empty |
| `Gap` | Spaces between cells when `VSep` is empty |
| `Pad` | Spaces inside each cell on each side (see `Table.padding`) |
| `AlignMarkers` | Draw `HeaderRule` as a Markdown alignment row |
| `Escape` | `NoEscape` or `MarkdownCell` |
| `FitWidth` | Fit the table to the width (off for Markdown) |

A `Rule` is `{ Start; Fill; Join; End }`: the `Start` glyph, then the `Fill` glyph repeated over each column (including its padding), the columns joined by `Join`, then `End`. For `├───┼───┤` that is `├`, `─`, `┼` and `┤`. The width of a rule is worked out from the widths of the glyphs, so multi-column glyphs are fine as long as every row line is as wide as the rules.

## Functions

| Function | Notes |
|---|---|
| `Table.border b`, `Table.noHeader` | The border; omit the header row |
| `Table.separators s` | `NoSeparators` (default), `EveryRow` or `AfterRows [ i; ... ]` (0-based body rows; the last row never gets a rule) |
| `Table.footer cells` | A row under a rule; sizes its column like any row; not in structured output |
| `Table.title text`, `Table.caption text` | Above and below the table, wrapped to its width |
| `Table.titleAlign a`, `Table.captionAlign a` | `Left`, `Right` or `Centre` (default) |
| `Table.padding left right` | Spaces inside each cell |
| `Table.expand` | Fill the width given to `render` |
| `Table.grow col weight` | Share of the extra width when expanding (default 1; 0 keeps the column's width) |
| `Table.widthPct col pct` | A column's share of the available width, instead of its content width |
| `Table.key col name` | The name of the column in JSON and YAML (the header by default) |
| `Table.rowOf cells` | A row of `Cell`s with display text and a raw value |
| `Table.render table width` | Plain text, never coloured |
| `Table.renderStyled style theme level table width` | Coloured per `TableStyle`; equals `render` at `NoColour` |
| `Table.renderThemed theme level table width` | `renderStyled TableStyle.themed` |
| `Table.toRecords source table` | Rows as `(key, CellValue)` lists |
| `Table.toCsv source table`, `Table.toTsv source table` | CSV (RFC 4180) and TSV |

`source` is `RawValues` (each cell's raw `CellValue`) or `DisplayText` (what the terminal table shows, without ANSI escapes).

## Types

| Type | Shape |
|---|---|
| `Border` | `Ascii \| Unicode \| NoBorder \| Described of BorderChars` |
| `BorderChars`, `Rule`, `Escaping` | See above; `Escaping` is `NoEscape \| MarkdownCell` |
| `Separators` | `NoSeparators \| EveryRow \| AfterRows of int list` |
| `Layout` | `Fit \| Expand` |
| `Column` | `{ Header; Align; MinWidth; MaxWidth; Overflow; Key; Grow; Percent }` |
| `Table` | `{ Columns; Rows; Border; ShowHeader; Values; Title; TitleAlign; Caption; CaptionAlign; Footer; Separators; Padding; Layout }`. Build it with the `Table` functions rather than a record literal |
| `CellValue` | `Null \| Bool \| Int of int64 \| Float of float \| Text of string`, used qualified (`CellValue.Int`) |
| `Cell` | `{ Text; Value }`. `Cell.text`, `Cell.int`, `Cell.float`, `Cell.bool`, `Cell.missing display`, `Cell.withDisplay display cell` |
| `ValueSource` | `RawValues \| DisplayText` |
| `TableLook` | `Fixed of Style \| Themed of ThemeElement`, used qualified |
| `TableStyle` | `{ Header; Border; Title; Caption; Footer; Column; Cell }`; `TableStyle.empty`, `themed`, `header`, `border`, `title`, `caption`, `footer`, `column`, `cell` |

## Structured output rules

- **Keys:** a column's `Key` (`Table.key`), else its header with ANSI escapes removed.
- **Values:** `Table.row` stores each string as a `CellValue.Text`; `Table.rowOf` stores the cell's value. A row built by hand without values falls back to the cell text.
- **Text:** ANSI escapes are removed from text values and headers.
- **CSV:** a header row of keys, then one line per row. A field containing a comma, a double quote, a CR or an LF is quoted, with quotes doubled. Lines end with `\n` (RFC 4180 says CRLF; most readers accept both) and the last has no line ending. `Null` is empty, numbers use the invariant culture.
- **TSV:** the same with tabs. There is no quoting, so a backslash, tab, LF and CR inside a field are written `\\`, `\t`, `\n` and `\r`.
- **Footer:** not included.

In the `Flap` package, `Output` turns the same records into JSON and YAML; see [Style and export tables](../how-to/style-and-export-tables.md#output-format-option).
