# Charts reference

Bar charts, stacked breakdowns, sparklines and JSON, YAML and Markdown highlighting in `Flap.Console`. Like the [layout](layout.md) components they are pure: data in, string out, the width passed in. Every example below was produced by running the code. For tasks see [Draw charts and highlight JSON](../how-to/charts.md).

## Bar chart

`BarChart` draws labelled values as bars scaled to the largest value, in eighths of a cell so a bar shows differences smaller than a column.

```fsharp
open Flap.Console

BarChart.create [ "Restore", 1.2; "Build", 8.4; "Test", 5.1; "Pack", 0.35; "Publish", 3.0 ]
|> BarChart.title "Build durations"
|> BarChart.format (fun v -> string v + "s")
|> fun c -> BarChart.render c 40
```

```
Build durations
Restore ███▊                        1.2s
Build   ██████████████████████████  8.4s
Test    ███████████████▊            5.1s
Pack    █▏                         0.35s
Publish █████████▎                    3s
```

Labels sit in a column on the left, bars are padded to a common width and the values form a right-aligned column at the end. The same data at 24 columns:

```
Restore █▍          1.2s
Build   ██████████  8.4s
Test    ██████▏     5.1s
Pack    ▍          0.35s
Publish ███▋          3s
```

### Fractional glyphs

A cell is divided into eighths (`▏▎▍▌▋▊▉█`). Nine values from 0 to 8 over a bar of ten cells (a stated `max` of 8):

```
0/8            0
1/8 █▎         1
2/8 ██▌        2
3/8 ███▊       3
4/8 █████      4
5/8 ██████▎    5
6/8 ███████▌   6
7/8 ████████▊  7
8/8 ██████████ 8
```

### Functions

| Function | Meaning |
|---|---|
| `BarChart.create items` | a horizontal chart of `(label, value)` pairs |
| `title` | a line above the chart (shortened with `…` to the width) |
| `labelsLeft` / `labelsRight` / `labelAlign` | alignment in the label column (left by default) |
| `max m` | the value a full bar stands for; a value that is not a positive number is ignored |
| `format f` | how values are written; the default is invariant (no culture), at most two decimals, no trailing zeros |
| `glyphs g` / `ascii` | `ChartGlyphs.Blocks` (default), `Ascii` (`#`) or `Custom(full, partials)` |
| `vertical` / `horizontal` | the direction |
| `height n` / `barWidth n` | lines and columns of a vertical chart (default 8 and 3) |
| `BarChart.render chart width` | draw in at most `width` columns |
| `BarChart.renderStyled style theme level chart width` | with a `ChartStyle` |
| `BarChart.renderThemed theme level chart width` | `renderStyled ChartStyle.themed`: bars `Accent`, values `Muted`, title `Header` |

`ChartStyle` has `ChartBarLook` (a `label -> value -> TableLook option`, so a bar can be coloured by what it shows), `ChartLabelLook`, `ChartValueLook` and `ChartTitleLook`; build from `ChartStyle.empty` or `themed` with `bar`, `barBy`, `label`, `value` and `title`.

A stated maximum scales the bars, and a value above it fills the bar:

```
cpu  █████████▏                  35%
mem  ████████████████▏           62%
disk ██████████████████████████ 140%
```

Right-aligned labels:

```
Restore ██▎               1.2s
  Build ████████████████  8.4s
   Test █████████▊        5.1s
   Pack ▋                0.35s
Publish █████▊              3s
```

### Values that cannot be drawn

| Value | Bar | Text |
|---|---|---|
| positive, finite | scaled to the maximum; never less than the smallest glyph, so it does not look like zero | the formatted value |
| above `max` | full | the formatted value |
| `0` | empty | `0` |
| negative | empty (there are no negative bars) | for example `-2` |
| `NaN` | empty | `NaN` |
| `+∞` / `-∞` | empty | `∞` / `-∞` (`inf` / `-inf` in ASCII) |

The largest value (the scale) is taken from the finite, positive values only. Nothing here throws or overflows.

```
ok       █████████████████████   4
zero                             0
negative                        -2
nan                            NaN
infinite                         ∞
```

### Width

The label column takes what it needs, but long labels are shortened with `…` (`~` in ASCII) so the bar keeps at least 8 columns when there is room:

```
a-rather-long-labe… ████████ 5
short               ███▎     2
```

With less room the label shrinks to 4 columns, then the bar to 1, then the value column is dropped, then the bar, and finally the label is cut to the width. A chart is never wider than the width given, a width below 1 gives the empty string and no items gives the title alone. Widths are display widths, so wide characters and emoji line up.

### ASCII

`BarChart.ascii` uses `#` and writes only ASCII (`~` for a shortened label, `inf` for infinity):

```
Restore ##                1.2s
Build   ################  8.4s
Test    ##########        5.1s
Pack    #                0.35s
Publish ######              3s
```

```
ok       #####################   4
zero                             0
negative                        -2
nan                            NaN
infinite                       inf
```

### Vertical

`BarChart.vertical` draws one column per item growing up from a baseline with `▁▂▃▄▅▆▇█`, the value above and the label below. Columns have equal width, as wide as the widest label or value up to what fits; items that do not fit at one column each are left out.

```
Seconds
 1.2s    8.4s    5.1s    0.35s    3s
          ███
          ███
          ███     ▅▅▅
          ███     ███             ▁▁▁
          ███     ███             ███
  ▇▇▇     ███     ███     ▂▂▂     ███
Restore  Build   Test    Pack   Publish
```

```
 1.2s    8.4s    5.1s    0.35s    3s
          ###
          ###
          ###     ###
  ###     ###     ###     ###     ###
Restore  Build   Test    Pack   Publish
```

## Breakdown

`Breakdown` is one stacked bar divided by proportion, with a legend, for showing how a whole divides: package sizes, time by phase.

```fsharp
Breakdown.create [ "Flap", 412.0; "Flap.Console", 268.0; "Flexi.Json", 96.0; "Flexi.Yaml", 71.0; "Other", 12.0 ]
|> Breakdown.title "Package sizes"
|> Breakdown.format (fun v -> string v + " KiB")
|> fun b -> Breakdown.render b 40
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

Each segment has its own fill (`█ ▓ ▒ ░ ▚ ▞`, repeating after six), so the segments are told apart without colour; with colour each segment and its legend swatch take a theme element in turn (`Accent`, `Success`, `Warning`, `Failure`, `Info`, `Tip`).

### Sharing the width

Segments share the width with the largest remainder method, the same one `Region` uses: each gets the floor of its exact share and the columns left over go to the largest remainders (earliest first on a tie). They always add up to exactly the width, so no column is lost or added. The 40 columns above are `[19; 13; 4; 3; 1]` and the percentages `[48; 31; 11; 8; 2]`; `Breakdown.segmentWidths items width` and `Breakdown.percentages items` return them.

A value that can be drawn gets at least one column when there are enough of them: the largest segment gives one up. When there are more values than columns the larger ones win. The percentage is shared the same way, so percentages add up to exactly 100, and a value that rounds to 0% is written `<1%`:

```
██████████████████▓▒
██ big    1000  100%
▓▓ tiny      1   <1%
▒▒ tiny…     1   <1%
```

### Legend

| Layout | |
|---|---|
| `LegendLayout.Stacked` (default, `legendStacked`) | one entry per line; label, value and percentage in aligned columns |
| `LegendLayout.Flow` (`legendFlow`) | entries side by side in as many columns as fit, wrapping onto more lines |
| `LegendLayout.Hidden` (`noLegend`) | only the bar |

```
███████████████████████████████▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▒▒▒▒▒▒▒░░░░░▚
██ Flap 412 KiB 48%          ▓▓ Flap.Console 268 KiB 31%
▒▒ Flexi.Json 96 KiB 11%     ░░ Flexi.Yaml 71 KiB 8%
▚▚ Other 12 KiB 2%
```

In a narrow stacked legend a long label is shortened with `…`, then the percentage is dropped, then the value:

```
██████████▓▓▓▓▓▓▓▒▒░░▚
██ Flap   412 KiB  48%
▓▓ Flap…  268 KiB  31%
▒▒ Flex…   96 KiB  11%
░░ Flex…   71 KiB   8%
▚▚ Other   12 KiB   2%
```

### Values that cannot be drawn

Zero, negative, `NaN` and infinite values have no segment but stay in the legend with `0%`. A list with nothing drawable draws an empty track (`░`, or `-` in ASCII). An empty list gives the title alone.

```
████████████████████████
██ a       3  100%
▓▓ zero    0    0%
▒▒ nan   NaN    0%
```

### Functions

| Function | Meaning |
|---|---|
| `Breakdown.create items` | a breakdown of `(label, value)` pairs |
| `title`, `format` | a line above the bar; how values are written (default as for `BarChart`) |
| `glyphs g` / `ascii` | the fills by position / `# = + * o :`, with `~` and `inf` |
| `legend l`, `legendStacked`, `legendFlow`, `noLegend` | the legend layout |
| `segmentWidths items width`, `percentages items` | the shares, without drawing |
| `Breakdown.render breakdown width` | draw in at most `width` columns (below 1 gives the empty string) |
| `Breakdown.renderStyled style theme level breakdown width` | with a `BreakdownStyle` (`BreakdownSegmentLook`: position, label and value to a look; label, value and title looks) |
| `Breakdown.renderThemed theme level breakdown width` | `renderStyled BreakdownStyle.themed` |

```
###################=============++++***o
## Flap          412 KiB  48%
== Flap.Console  268 KiB  31%
++ Flexi.Json     96 KiB  11%
** Flexi.Yaml     71 KiB   8%
oo Other          12 KiB   2%
```

## Sparkline

`Sparkline` draws a series in one line, a glyph per value (`▁▂▃▄▅▆▇█`). Values are scaled from 0 to the largest (or `Sparkline.max`): `0` is a space and any positive value is at least `▁`. A negative, `NaN` or infinite value shows `·`. More values than the width keep the latest ones, so a rolling series fits.

```fsharp
Sparkline.create [ 1.0; 3.0; 2.0; 8.0; 5.0; 0.0; 6.0; 7.0; 4.0 ] |> fun s -> Sparkline.render s 20
```

```
▁▃▂█▅ ▆▇▄
```

With a value that cannot be drawn: `▄·▂·█`. ASCII (`Sparkline.ascii`, glyphs `_.:-=+*#` and `?`): `_:.#= +`.

| Function | Meaning |
|---|---|
| `Sparkline.create values` | a sparkline of floats |
| `max`, `levels`, `absent`, `ascii` | the full-height value, your own glyphs, the absent glyph, ASCII |
| `Sparkline.render sparkline width` | draw one glyph per value, at most `width` |
| `renderStyled` (`SparklineStyle`: a look per value), `renderThemed` (`Accent`) | styled |

## JSON highlighting

`JsonHighlight` colours JSON text and can lay it out. It is hand-written: no `System.Text.Json`, no reflection and no dependency on `Flap` or `Flexi.Json`. (The name is `JsonHighlight` because `Json` is `Flexi.Json`, which `Flap`'s `Output` uses.)

```fsharp
JsonHighlight.renderThemed Theme.defaultTheme level """{"name": "flap", "n": [1, 2.5], "ok": true, "x": null}"""
```

At `NoColour` the result is the input:

```
{"name": "flap", "n": [1, 2.5], "ok": true, "x": null}
```

At `Colour16` with the default theme the same text carries these codes (`␛` is the escape character):

```
␛[2m{␛[0m␛[36m"name"␛[0m␛[2m:␛[0m ␛[32m"flap"␛[0m␛[2m,␛[0m ␛[36m"n"␛[0m␛[2m:␛[0m ␛[2m[␛[0m␛[33m1␛[0m␛[2m,␛[0m ␛[33m2.5␛[0m␛[2m]␛[0m␛[2m,␛[0m ␛[36m"ok"␛[0m␛[2m:␛[0m ␛[36mtrue␛[0m␛[2m,␛[0m ␛[36m"x"␛[0m␛[2m:␛[0m ␛[2mnull␛[0m␛[2m}␛[0m
```

Each token is styled and closed on its own. Keys use the theme's `Info`, strings `Success`, numbers `Warning`, booleans `Placeholder`, `null` and punctuation `Muted` (`JsonStyle.themed`). The default theme has few hues, so keys and booleans share cyan there; the named themes tell them apart. Pass your own `JsonStyle` (`JsonKeyLook`, `JsonStringLook`, `JsonNumberLook`, `JsonBooleanLook`, `JsonNullLook`, `JsonPunctuationLook`, each a `TableLook option`) to `renderStyled`.

### Lenient

It never throws and never changes the text: invalid or truncated JSON, strings with escapes and unicode, huge numbers, deep nesting and empty input all come back exactly, and stripping the ANSI codes from the result gives the input. (If the input carries escape sequences of its own, `Width.stripAnsi` removes those too.) A string ends at its closing quote, at a line break or at the end of the text, so one missing quote does not swallow the rest. Anything unrecognised is shown unstyled. Truncated input:

```
␛[2m{␛[0m␛[36m"a"␛[0m␛[2m:␛[0m ␛[2m[␛[0m␛[33m1␛[0m␛[2m,␛[0m ␛[33m2␛[0m␛[2m,␛[0m
 ␛[32m"oops␛[0m
```

`JsonHighlight.tokens` returns the pieces as `(JsonTokenKind * string) list` (`Key`, `String`, `Number`, `Boolean`, `Null`, `Punctuation`, `Space`, `Other`; used qualified); their texts always join back to the input. Nothing recurses, so nesting depth is no limit, and numbers are never parsed, so any size is fine.

### Pretty-printing and wrapping

`JsonHighlight.pretty indent json` puts one value per line, a space after each `:`, and keeps empty `{}` and `[]` on one line. Whitespace between pieces is replaced; strings and numbers are copied as they are. It is lenient too (invalid or truncated input is laid out as well as it can be, a stray closer never goes below depth 0), and indentation stops growing at 64 levels so a pathologically deep document cannot use unbounded memory.

```
{
  "name": "flap",
  "tags": [
    "cli",
    "fsharp"
  ],
  "stars": 42,
  "ratio": 2.5e-3,
  "stable": false,
  "parent": null,
  "nested": {
    "empty": [],
    "none": {}
  }
}
```

`JsonHighlight.renderWrapped style theme level width json` wraps to a width, closing the styles at the end of each line and opening them again on the next, so colour never leaks and the result can be a `Panel`'s content. Wrapping drops the spaces at a break, so it is the one function that does not keep the text exactly.

```fsharp
Panel.contentWith (fun w -> JsonHighlight.renderWrapped JsonStyle.themed theme level w (JsonHighlight.pretty 2 json))
|> Panel.title "package.json" |> Panel.border Border.rounded |> Panel.width 44
```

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

| Function | Meaning |
|---|---|
| `JsonHighlight.tokens json` | the pieces, in order |
| `renderStyled style theme level json` | colour with a `JsonStyle` (`JsonStyle.empty`, `themed`, `keys`, `strings`, `numbers`, `booleans`, `nulls`, `punctuation`) |
| `renderThemed theme level json` | `renderStyled JsonStyle.themed` |
| `renderWrapped style theme level width json` | colour, wrapped to `width` |
| `pretty indent json` | lay out with `indent` spaces per level |

## YAML highlighting

`YamlHighlight` colours YAML text the way `JsonHighlight` colours JSON: `tokens`, `renderStyled`, `renderThemed` and `renderWrapped`, hand-written with no YAML library, no reflection and no dependency on `Flap` or `Flexi.Yaml`. There is no `pretty`.

```fsharp
YamlHighlight.renderThemed Theme.defaultTheme level "name: flap\ntags: [a, b]\n# a comment\nok: true\n"
```

`YamlHighlight.tokens` returns `(YamlTokenKind * string) list`: `Key`, `String`, `Number`, `Boolean`, `Null`, `Punctuation` (`- : ? , [ ] { }` and block scalar headers such as `|` or `>-`), `Comment`, `Anchor` (`&a` and `*a`), `Tag` (`!!str`), `Marker` (`---`, `...` and `%` directives), `Space` and `Other`; used qualified. Plain scalars are told apart by the YAML 1.2 core schema (`true`, `null`, `~`, `-1.5e3`, `0x1F`, `.inf`); other spellings such as `yes` stay strings. The lines of a block scalar (`|`, `>`) are `String`, even if they look like keys or comments.

Keys use the theme's `Info`, strings `Success`, numbers `Warning`, booleans and anchors `Placeholder`, tags `Accent`, and null, punctuation, comments and markers `Muted` (`YamlStyle.themed`). Pass your own `YamlStyle` (`YamlKeyLook`, `YamlStringLook`, `YamlNumberLook`, `YamlBooleanLook`, `YamlNullLook`, `YamlPunctuationLook`, `YamlCommentLook`, `YamlAnchorLook`, `YamlTagLook`, `YamlMarkerLook`, each a `TableLook option`; builders `YamlStyle.empty`, `keys`, `strings`, `numbers`, `booleans`, `nulls`, `punctuation`, `comments`, `anchors`, `tags`, `markers`) to `renderStyled`. `renderWrapped style theme level width yaml` wraps to a width like the JSON one, and is the one function that does not keep the text exactly.

It is a line scanner, not a parser, and lenient: invalid YAML, tabs, odd indentation, unterminated quotes and empty input never throw, the pieces of `tokens` join back to the input, and stripping the ANSI codes from a rendering gives the input exactly. The only state it carries from one line to the next is whether a block scalar is open and how deep a flow collection is nested, so a quoted scalar ends at its line (a continuation line is read as plain) and a multi-line plain scalar is read as separate scalars. Nothing recurses.

## Markdown highlighting

`MarkdownHighlight` colours Markdown text the way `JsonHighlight` colours JSON: `tokens`, `renderStyled`, `renderThemed` and `renderWrapped`, hand-written with no Markdown library, no reflection and no dependency on `Flap`. There is no `pretty`. Its lines are what a [`DocView`](tui.md#docview) takes.

```fsharp
MarkdownHighlight.renderThemed Theme.defaultTheme level "# Flap\n\nA **pipe-friendly** CLI parser, see [docs](https://x.y) and `Flap.run`.\n- fast\n- *small*\n"
```

At `NoColour` the result is the input:

```
# Flap

A **pipe-friendly** CLI parser, see [docs](https://x.y) and `Flap.run`.
- fast
- *small*
```

At `Colour16` with the default theme the same text carries these codes (`␛` is the escape character):

```
␛[2m#␛[0m ␛[1;4mFlap␛[0m

A ␛[36m**pipe-friendly**␛[0m CLI parser, see ␛[2m[␛[0m␛[4;36mdocs␛[0m␛[2m](␛[0m␛[2mhttps://x.y␛[0m␛[2m)␛[0m and ␛[32m`Flap.run`␛[0m.
␛[2m-␛[0m fast
␛[2m-␛[0m ␛[36m*small*␛[0m
```

`MarkdownHighlight.tokens` returns `(MarkdownTokenKind * string) list`; used qualified:

| Kind | What it is |
|---|---|
| `HeadingMarker`, `Heading level` | the `#`s, and the text of the heading with its level (1 to 6; the text is not scanned for emphasis) |
| `Emphasis`, `Strong` | `*x*` or `_x_`, and `**x**`, `__x__` or `***x***`, delimiters included |
| `Code` | an inline code span, backticks included (any run length: ``` ``a`b`` ```) |
| `CodeFence`, `CodeBlock` | a fence line with its info string (```` ```json ````, `~~~`), and each line of the body (one kind: no language highlighting) |
| `QuoteMarker`, `ListMarker` | each `>`, and a bullet (`-`, `*`, `+`) or a number with `.` or `)` |
| `LinkText`, `LinkDestination`, `Image`, `Punctuation` | the text of `[text](dest)`, its destination (a title stays with it), the alt text of `![alt](dest)`, and the `[`, `](`, `)`, `![` around them |
| `Rule` | a thematic break (`---`, `***`, `_ _ _`) or the rule row of a table (`\|---\|:-:\|`) |
| `TablePipe` | each `\|` of a table row (a line that starts or ends with `\|`, or has ` \| ` in it) |
| `Html` | an inline tag or autolink: `<b>`, `</b>`, `<https://x.y>` |
| `FrontMatter` | every line of YAML front matter, delimiters included (only when the text starts with `---` and a closing `---` or `...` follows) |
| `Text`, `Space` | everything else, and spaces, tabs and line breaks |

```
HeadingMarker  "##"
Heading 2      "Hi *there*"
QuoteMarker    ">"
Punctuation    "["
LinkText       "a"
Punctuation    "]("
LinkDestination "b"
Punctuation    ")"
```

(That is `tokens "## Hi *there*\n> [a](b)\n"`, without the `Space` pieces.)

Headings use the theme's `Header`, emphasis `Placeholder`, strong `Accent`, code (inline and fenced) `Success`, link text `Link`, images `Info`, HTML `Tip`, and heading markers, quote and list markers, fences, rules, table pipes, link punctuation and destinations and front matter `Muted` (`MarkdownStyle.themed`). Pass your own `MarkdownStyle` (`MdHeadingLook`, `MdHeadingMarkerLook`, `MdEmphasisLook`, `MdStrongLook`, `MdCodeLook`, `MdFenceLook`, `MdCodeBlockLook`, `MdQuoteLook`, `MdListMarkerLook`, `MdLinkTextLook`, `MdLinkDestinationLook`, `MdImageLook`, `MdRuleLook`, `MdTablePipeLook`, `MdHtmlLook`, `MdFrontMatterLook`, `MdPunctuationLook`, each a `TableLook option`; builders `MarkdownStyle.empty`, `headings`, `headingMarkers`, `emphasis`, `strong`, `code`, `fences`, `codeBlocks`, `quotes`, `listMarkers`, `linkTexts`, `linkDestinations`, `images`, `rules`, `tablePipes`, `html`, `frontMatter`, `punctuation`) to `renderStyled`.

`renderWrapped style theme level width markdown` wraps to a width like the JSON one, closing the styles at the end of each line and opening them again on the next so colour never leaks, and is the one function that does not keep the text exactly. At `NoColour` and width 24, `"A **pipe-friendly** parser, with `Flap.run` and a [link](https://example.com)."` becomes:

```
A **pipe-friendly**
parser, with `Flap.run`
and a
[link](https://example.c
om).
```

It is a line scanner, not a parser, and lenient: half-typed Markdown never throws (an unclosed `**` or backtick is plain text, a fence that never closes runs to the end, a link cut short is plain text), the pieces of `tokens` join back to the input, and stripping the ANSI codes from a rendering gives the input exactly. The state it carries from one line to the next is whether a fenced code block is open and whether the text started with front matter. Inline markup is found within one line and one level deep (an emphasis inside a strong span is part of the strong span), and every search is remembered, so a long line of unmatched openers is still scanned once. Nothing recurses, so nesting depth is no limit. Not covered: setext headings (`Title` over `=====`), indented code blocks, reference links and their definitions, strikethrough, and a fence inside a block quote.

The body of a fenced block is a single `CodeBlock` kind for now. Colouring a `json` or `yaml` block with `JsonHighlight` or `YamlHighlight` would be a small addition (both are pure and sit earlier in the compile order), but it is not done.

## Styling and the width rule

Like the layout components, each chart has a plain `render` and a `renderStyled` / `renderThemed` taking a style, a `Theme` and a `ColourLevel`. Layout is decided on plain text and styles are applied afterwards, so widths never change with colour, and at `NoColour` the styled result equals the plain one. Styles are `TableLook` values (`TableLook.Fixed style` or `TableLook.Themed element`).

## Related

- [Draw charts and highlight JSON](../how-to/charts.md) (and YAML and Markdown)
- [Layout reference](layout.md): panels, grids and regions that hold a chart
- [Themes](themes.md)
- [FIGlet reference](figlet.md): large banner text
