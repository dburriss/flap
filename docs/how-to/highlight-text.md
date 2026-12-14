# Highlight JSON and Markdown

Highlighted text is a string built from text and, for wrapping, a width, so it goes wherever text goes: in a panel, a region, a grid cell or a `DocView`. `JsonHighlight`, `YamlHighlight` and `MarkdownHighlight` share one shape, so what follows for JSON and Markdown holds for YAML too. The functions are in the [Highlighting reference](../reference/highlighting.md).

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

Use `renderWrapped` instead when the text is shown at a width of your own: `MarkdownHighlight.renderWrapped MarkdownStyle.themed term.Theme term.ColourLevel width markdown` closes the styles at the end of every line and opens them again on the next, so a wrapped bold span or code block never colours what follows. See the [Charts reference](../reference/highlighting.md#markdown-highlighting) for what it colours and what it leaves alone.

## Related

- [Highlighting reference](../reference/highlighting.md)
- [Draw charts](charts.md)
- [Themes](themes.md)
