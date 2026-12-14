# Highlighting reference

`JsonHighlight`, `YamlHighlight` and `MarkdownHighlight` in `Flap.Console` colour text for the terminal. They are hand-written (no JSON, YAML or Markdown library, no reflection, no dependency on `Flap`), so they are Native AOT and Fable friendly, and pure: text in, string out. Every example below was produced by running the code. For tasks see [Highlight JSON and Markdown](../how-to/highlight-text.md).

All three have the same shape:

| Function | Meaning |
|---|---|
| `tokens text` | the pieces, as `(kind * string) list`; the texts always join back to the input and none is empty |
| `renderStyled style theme level text` | colour with the module's style record |
| `renderThemed theme level text` | `renderStyled` with the module's `themed` style |
| `renderWrapped style theme level width text` | `renderStyled`, wrapped to `width`; every line closes its styles and the next opens them again, so colour never leaks. The one function that does not keep the text exactly |

They are lenient (invalid, truncated or empty input never throws), lossless (stripping the ANSI codes from a rendering gives the input, and at `NoColour` the result is the input), and nothing recurses, so nesting depth is no limit. Styles are `TableLook` values, like the [charts](charts.md#styling-and-the-width-rule), and the lines they produce are what a [`DocView`](tui.md#docview) takes.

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

## Related

- [Highlight JSON and Markdown](../how-to/highlight-text.md)
- [Charts reference](charts.md): the same `renderStyled` / `renderThemed` convention
- [Full-screen UI reference](tui.md#docview): `DocView` shows highlighted lines
- [Themes](themes.md)
