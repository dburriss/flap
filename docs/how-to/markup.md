# How to write styled text with markup

`Markup` turns a string such as `"[bold red]Error:[/] file [underline]x[/] not found"` into styled output. It is part of the [`Flap.Console`](colour-output.md) package and maps straight onto `Style`, so it supports the same attributes and colours. It is pure (string in, string out) and works under Native AOT and Fable.

```fsharp
open Flap.Console

let line = Markup.render TrueColour "[bold red]Error:[/] file [underline]report.txt[/] not found"
```

`Markup.render` takes the terminal's [colour level](colour-output.md#match-the-terminals-colour-depth). Colours are downgraded to it, and at `NoColour` you get plain text with no escape codes. To print on a terminal without choosing a level yourself, see [Print markup](#print-markup).

## Tags

A tag is `[` words `]`. Words are separated by spaces and are case-insensitive. Close the most recent tag with `[/]`.

| Word | Meaning |
|---|---|
| `bold`, `dim`, `italic`, `underline`, `blink`, `inverse`, `strikethrough`, `hidden`, `overline` | Text attributes (`blink`, `hidden` and `overline` are not supported by every terminal) |
| `red`, `bright-red`, `grey`, ... | Foreground: the 16 ANSI colour names (`black`, `red`, `green`, `yellow`, `blue`, `magenta`, `cyan`, `white`, their `bright-` variants, `gray`/`grey`) |
| `#ff8800`, `#f80` | Foreground: 24-bit hex (the `#` is required) |
| `ansi256:208` | Foreground: a 256-colour palette index |
| `on` colour | Background, with any of the colour forms: `on blue`, `on #00f`, `on ansi256:17` |

Combine words in one tag: `[bold red on blue]`, `[dim italic]`, `[#ff8800 underline]`. If a tag sets a colour twice, the last one wins.

Tags nest. An inner tag adds to the style around it, and `[/]` restores what was there before:

```fsharp
Markup.render Colour16 "[bold red]a [underline]b[/] c[/] d"
// "a " bold red, "b" bold red underlined, " c" bold red again, " d" plain
```

## Literal brackets and untrusted text

Write `[[` for a literal `[` and `]]` for a literal `]`: `"[[bold]]"` shows `[bold]`.

Text you did not write (file names, user input, values from a server) must be escaped, or it can inject tags. `Markup.escape` doubles the brackets:

```fsharp
let message (name: string) =
    Markup.render level $"[bold red]Error:[/] file [underline]{Markup.escape name}[/] not found"
```

`Markup.strip (Markup.escape s)` is always `s`.

## Invalid markup

There are two ways to treat a mistake, depending on where the string comes from.

**Lenient** (`parse`, `render`, `strip`, `width`) never fails. Anything invalid stays in the text exactly as written, so nothing is lost and nothing throws. Use it for strings built at run time.

| Input | Result |
|---|---|
| `[foo]`, `[bold nope]` | shown as literal text |
| `[#12345]`, `[on reed]`, `[on]` | shown as literal text |
| `[]` | shown as literal text |
| `[bold` (no `]`) | shown as literal text |
| a lone `]`, or `[/]` with nothing open | shown as literal text |
| `[bold]x` never closed | bold applies to the end |

**Strict** (`tryParse`, `tryRender`) returns the first problem as a `MarkupError` with its position, for fixed strings where you want a typo caught, for example in a test:

```fsharp
match Markup.tryParse "[bold]careful" with
| Ok spans -> ()
| Error e -> failwith (Markup.describe e)   // tag 'bold' at 0 is never closed
```

| Error | Cause |
|---|---|
| `UnknownTag(tag, pos)` | A word that is not an attribute or a colour name |
| `BadColour(text, pos)` | A `#` or `ansi256:` colour that does not parse, or `on` with a bad or missing colour |
| `EmptyTag pos` | `[]` |
| `UnterminatedTag pos` | A `[` with no `]` |
| `UnclosedTag(tag, pos)` | A tag never closed by `[/]` |
| `StrayClose pos` | A `[/]` with nothing open |
| `StrayBracket pos` | A lone `]` |

## Print markup

`Terminal.printMarkup` and `Terminal.printlnMarkup` render for a `Terminal`'s colour level, so you never pick a level or check for colour yourself. Output is plain when piped, with `NO_COLOR`, or `TERM=dumb`:

```fsharp
let term = Terminal.stderr ()

Terminal.printlnMarkup term $"[bold red]Error:[/] file [underline]{Markup.escape name}[/] not found"
```

They use the lenient renderer, so a typo in a tag shows up as literal text rather than throwing. They work with any `Terminal` record (a fake in tests too) and compile under Fable.

## Plain text and width

`Markup.strip` returns the text without tags, and `Markup.width` its [display width](tables.md), ignoring tags:

```fsharp
Markup.strip "[bold]hi[/] [[there]]"   // "hi [there]"
Markup.width "[bold]hi[/] [[there]]"   // 10
```

## Use markup in tables and progress messages

Tables, spinners and progress messages take plain strings, and their width calculations already ignore ANSI codes. Render the markup first and pass the result:

```fsharp
let level = Terminal.colourLevel ()
let status = Markup.render level "[green]ok[/]"
```
