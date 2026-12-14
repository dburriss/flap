# Draw charts and highlight JSON

Charts and highlighted JSON (or YAML, or Markdown) are strings built from data and a width, so they go wherever text goes: in a panel, a region or a grid cell. The functions are in the [Charts reference](../reference/charts.md).

## Chart durations and sizes

```fsharp
open Flap.Console

let seconds (v: float) = string v + "s"

let durations =
    BarChart.create [ "Restore", 1.2; "Build", 8.4; "Test", 5.1; "Pack", 0.35; "Publish", 3.0 ]
    |> BarChart.title "Build durations"
    |> BarChart.format seconds

BarChart.render durations 40
```

```
Build durations
Restore ███▊                        1.2s
Build   ██████████████████████████  8.4s
Test    ███████████████▊            5.1s
Pack    █▏                         0.35s
Publish █████████▎                    3s
```

For parts of a whole use a breakdown:

```fsharp
let sizes =
    Breakdown.create [ "Flap", 412.0; "Flap.Console", 268.0; "Flexi.Json", 96.0; "Flexi.Yaml", 71.0; "Other", 12.0 ]
    |> Breakdown.format (fun v -> string v + " KiB")

Breakdown.render sizes 40
```

```
Package sizes
███████████████████▓▓▓▓▓▓▓▓▓▓▓▓▓▒▒▒▒░░░▚
██ Flap          412 KiB  48%
▓▓ Flap.Console  268 KiB  31%
▒▒ Flexi.Json     96 KiB  11%
░░ Flexi.Yaml     71 KiB   8%
▚▚ Other          12 KiB   2%
```

The segments always add up to the width, and each has its own fill, so it reads without colour.

## Colour a bar by what it shows

`ChartStyle.barBy` gets the label and value of each bar:

```fsharp
let slow = TableLook.Fixed(Style.empty |> Style.fg Red)

let style =
    ChartStyle.themed
    |> ChartStyle.barBy (fun _ v -> if v > 5.0 then Some slow else Some(TableLook.Themed ThemeElement.Accent))

BarChart.renderStyled style theme term.ColourLevel durations (term.Width())
```

`BarChart.renderThemed theme level chart width` colours the bars with the theme's `Accent` when you do not need more. At `NoColour` the output equals the plain one, so the same code is right for a pipe.

## Put charts in a panel, a region or a grid

A chart is a `width -> string`, so give it to `Panel.contentWith` and it is drawn for the room inside the box:

```fsharp
Region.column 1 [
    Region.leaf "builds" RegionSize.Fill (fun w ->
        Panel.contentWith (fun inner -> BarChart.render durations inner)
        |> Panel.border Border.rounded |> Panel.width w |> fun p -> Panel.render p w)
    Region.leaf "sizes" RegionSize.Fill (fun w ->
        Panel.contentWith (fun inner -> Breakdown.render sizes inner)
        |> Panel.border Border.rounded |> Panel.title "Package sizes" |> Panel.width w |> fun p -> Panel.render p w) ]
|> fun layout -> Region.render layout 50
```

```
╭────────────────────────────────────────────────╮
│ Build durations                                │
│ Restore ████▋                             1.2s │
│ Build   ████████████████████████████████  8.4s │
│ Test    ███████████████████▍              5.1s │
│ Pack    █▍                               0.35s │
│ Publish ███████████▍                        3s │
╰────────────────────────────────────────────────╯

╭─ Package sizes ────────────────────────────────╮
│ ██████████████████████▓▓▓▓▓▓▓▓▓▓▓▓▓▓▒▒▒▒▒░░░░▚ │
│ ██ Flap          412 KiB  48%                  │
│ ▓▓ Flap.Console  268 KiB  31%                  │
│ ▒▒ Flexi.Json     96 KiB  11%                  │
│ ░░ Flexi.Yaml     71 KiB   8%                  │
│ ▚▚ Other          12 KiB   2%                  │
╰────────────────────────────────────────────────╯
```

In a `Block.grid` render each chart to the width of a cell first (`BarChart.render chart 18`) and pass the strings as blocks. A sparkline is a good fit for a cell:

```
a ████▋          1  ████▓▓▓▓▓▓▓▓▓▓▓▓▓▓
b ██████████████ 3  ▁▄▂█
```

## ASCII for logs

`BarChart.ascii`, `Breakdown.ascii` and `Sparkline.ascii` draw only ASCII (`#`, `# = + * o :`, `_.:-=+*#`), for terminals and logs that cannot show block glyphs:

```
Restore ##                1.2s
Build   ################  8.4s
Test    ##########        5.1s
Pack    #                0.35s
Publish ######              3s
```

## Show a rolling series

A sparkline keeps the latest values when there are more than columns, so pass the whole history:

```fsharp
Sparkline.create history |> fun s -> Sparkline.renderThemed theme level s (term.Width() / 2)
```

```
▁▃▂█▅ ▆▇▄
```

## Highlight JSON, for example `--output json`

`Output.render OutputFormat.Json` (in `Flap`) returns JSON text. Highlight it with the terminal's theme and colour level; when the output is a pipe the level is `NoColour` and the text comes back exactly as it was, so the same code serves both:

```fsharp
let json = Output.render OutputFormat.Json (term.Width()) table
term.Write(JsonHighlight.renderThemed term.Theme term.ColourLevel json + "\n")
```

`JsonHighlight` does not depend on `Flap`, so any JSON string works, including invalid or truncated text, which comes back unchanged apart from the colour. To lay out compact JSON first, use `JsonHighlight.pretty 2 json`. To fit a narrow terminal or a panel, use `renderWrapped`:

```
╭─ package.json ───────────────────────────╮
│ {                                        │
│   "name": "flap",                        │
│   "tags": [                              │
│     "cli",                               │
│     "fsharp"                             │
│   ],                                     │
│   "stars": 42,                           │
│   "ratio": 2.5e-3,                       │
│   "stable": false,                       │
│   "parent": null,                        │
│   "nested": {                            │
│     "empty": [],                         │
│     "none": {}                           │
│   }                                      │
│ }                                        │
╰──────────────────────────────────────────╯
```

## Highlight Markdown, for example for a `DocView`

`MarkdownHighlight` works like `JsonHighlight`: the same `renderThemed`, `renderStyled` and `renderWrapped`, and the same lenient behaviour, so a half-typed document is fine. Highlight the text, split it into lines and give them to a `DocView` from `Flap.Tui` (which takes lines that are already styled):

```fsharp
let lines =
    MarkdownHighlight.renderThemed term.Theme term.ColourLevel markdown
    |> fun s -> s.Split('\n')
```

Use `renderWrapped` instead when the text is shown at a width of your own: `MarkdownHighlight.renderWrapped MarkdownStyle.themed term.Theme term.ColourLevel width markdown` closes the styles at the end of every line and opens them again on the next, so a wrapped bold span or code block never colours what follows. See the [Charts reference](../reference/charts.md#markdown-highlighting) for what it colours and what it leaves alone.

## Related

- [Charts reference](../reference/charts.md)
- [Compose layouts](compose-layouts.md)
- [Themes](themes.md)
