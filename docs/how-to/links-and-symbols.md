# How to write links and use symbols

Make text clickable with `Style.link` or markup, and draw `✔`, `✘` and other symbols that fall back to ASCII on terminals that cannot show them. The rules for detection and the full lists are in the [reference](../reference/links-and-symbols.md).

## Write a link

A link carries a URL in its style. `Terminal.print` writes it as a hyperlink where the terminal supports them, and as `text (url)` where it does not, so one call is right everywhere:

```fsharp
open Flap.Console

let term = Terminal.system ()

Terminal.printLink term "https://flap.dev/docs" "the docs"
// links on : the docs   (clickable, underlined by the theme)
// links off: the docs (https://flap.dev/docs)
```

`Terminal.link term url text` returns the string instead, for a table cell or a spinner message. To style the text yourself:

```fsharp
let style = Style.empty |> Style.bold |> Style.fg Cyan |> Style.link "https://flap.dev/docs"
Terminal.println term style "the docs"
```

A URL with a control character is rejected and the text is written plain, so a URL from a file or a server cannot inject an escape sequence.

## Write a link in markup

```fsharp
Terminal.printlnMarkup term "See [link=https://flap.dev/docs]the docs[/] or [link]https://flap.dev[/]."
Terminal.printlnMarkup term "[bold red link=https://flap.dev/issues]report a bug[/]"
```

For a URL or text you did not write, build the tag with `Markup.link`, which escapes it:

```fsharp
let tag = Markup.link userUrl userText
Terminal.printlnMarkup term ("Output is in " + tag)
```

## Let users turn links on or off

Detection (see the [rules](../reference/links-and-symbols.md#detection)) honours `FORCE_HYPERLINK=1` or `0`. For an option of your own, override the terminal:

```fsharp
let term =
    match Matches.tryString "hyperlinks" m with
    | Some "always" -> Terminal.system () |> Terminal.withLinks true
    | Some "never" -> Terminal.system () |> Terminal.withLinks false
    | _ -> Terminal.system ()
```

Links are off when output is piped, when colour is off (`NO_COLOR`) and inside a terminal multiplexer (Zellij, tmux, screen), which may drop them: there you get `text (url)`. Zellij 0.45.1 drops them (checked inside Ghostty), so `FORCE_HYPERLINK=1` does not help there. If yours passes them through, set `FORCE_HYPERLINK=1`, after checking with `printf '\e]8;;https://example.com\e\\click me\e]8;;\e\\\n'`: if the word is underlined on hover, links work. Use `FORCE_HYPERLINK=1` or `Terminal.withLinks true` to keep them in a pipe you know can show them, such as `less -R`.

## Wrap and align text with links

Nothing special is needed. `Width.display`, `pad`, `truncate` and `wrap` ignore the link sequences, and a link that wraps stays linked on every line (it is closed at the end of a line and opened again after the next line's indent).

```fsharp
Markup.wrapWith (Terminal.markupOptions term) 40 "[link=https://flap.dev/docs]read the documentation[/] before you start"
```

## Draw symbols

`Terminal.symbol` draws a symbol in the terminal's glyphs and theme:

```fsharp
Terminal.symbol term Symbol.Success   // ✔ in the theme's success colour, OK on a terminal without Unicode
Terminal.symbol term Symbol.Warning   // ⚠ or !
```

or in markup, where `[icon=name]` takes any `Symbol` name:

```fsharp
Terminal.printlnMarkup term "[icon=success] built  [icon=failure] failed  [icon=arrow] next"
```

`Symbols.glyph GlyphSet.Ascii Symbol.Arrow` gives a form directly, and `Symbols.emojiOr` an emoji where there is one.

## Make everything follow the terminal's glyphs

The driver and the prompts already do: a spinner, the `✔` and `✘` that end it, progress bars, the pointer and checkboxes of a select, and the mask of a password change to ASCII on their own. Pass the terminal to them as you do now.

For tables, panels, trees, lists and dividers, apply the glyph set where you draw them:

```fsharp
Table.render (people |> Table.forGlyphs term.Glyphs) width
Panel.render (Panel.create "hello" |> Panel.forGlyphs term.Glyphs) width
Tree.renderWith (TreeOptions.defaults |> TreeOptions.forGlyphs term.Glyphs) tree width
Bullets.renderWith (BulletOptions.defaults |> BulletOptions.forGlyphs term.Glyphs) items width
Divider.render (Divider.titled "Section" |> Divider.forGlyphs term.Glyphs) width
```

`Output.renderFor term.Glyphs format width table` does the same for the `--output table` format (see [Style and export tables](style-and-export-tables.md#output-format-option)). With Unicode glyphs these return the same output as without `forGlyphs`. With ASCII a table is drawn with `+`, `-` and `|` and a cut cell ends in `...`.

## Let users ask for ASCII

Detection reads `TERM` and the locale (see the [rules](../reference/links-and-symbols.md#detection-1)). Add your own switch for the rest:

```fsharp
let term = if Matches.flag "ascii" m then term |> Terminal.withGlyphs GlyphSet.Ascii else term
```

`samples/Flap.Sample` does this for `--ascii` and `--hyperlinks always|never`; run `sample demo links` and `sample demo links --ascii` to compare.

## Know the limits

- Everything Flap draws in ASCII mode is 7-bit, so it is right in any charset; in return the forms are plainer than log-symbols' (`OK`, `x`, `!` where it has `√`, `×`, `‼`). Map them yourself with `Symbols.glyph` and your own table if you want others.
- Text you write by hand is not changed, in a progress-line template or a table cell: only glyphs Flap draws are. Write `[icon=success]` in a template, not `✔`, to have it follow the terminal. A link in a template is written as `text (url)`.
- The detection treats Terminal.app as a terminal without hyperlinks, so it shows the fallback.
