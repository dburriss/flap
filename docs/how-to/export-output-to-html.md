# Export output to HTML

Turn what your CLI prints into HTML, for documentation, a shareable report or a screenshot-free snapshot. Renderers return strings, so there are two ways in: convert a string you already have, or record what is written to a terminal.

## Convert a string

`Ansi.toHtml` works on any text with ANSI escape sequences:

```fsharp
open Flap.Console

let table =
    Table.empty
    |> Table.column "Name"
    |> Table.column "State"
    |> Table.rows [ [ "api"; "up" ]; [ "<db>"; "down" ] ]
    |> fun t -> Table.renderThemed Theme.cyberpunk TrueColour t 40

let options = Ansi.defaultOptions |> Ansi.withTheme Theme.cyberpunk

let snippet = Ansi.toHtml options table          // a <pre class="flap-ansi">...</pre>
let page = Ansi.toHtmlPage options table         // a standalone page
```

Render at `TrueColour` so the theme's colours are in the string; at `NoColour` the string has no escapes and the HTML is plain text. For example `"\u001b[1;38;2;255;85;85mfail\u001b[0m: <a&b>"` becomes:

```html
<pre class="flap-ansi" style="background:#000000;color:#e5e5e5;font-family:ui-monospace,SFMono-Regular,Menlo,Consolas,monospace;padding:1em;overflow:auto;line-height:1.35"><span style="font-weight:bold;color:#ff5555">fail</span>: &lt;a&amp;b&gt;</pre>
```

Text is HTML-escaped, and a hyperlink becomes an `<a>` (see the [reference](../reference/terminal-and-recording.md) for what is supported).

## Record a terminal

To capture a whole run, draw to a recording terminal instead of the real one:

```fsharp
let term = Terminal.system () |> fun t -> { t with ColourLevel = TrueColour; SupportsColour = true; Links = true } |> Terminal.withSize 100 40
let recorder = Recording.capture term     // use Recording.tee term to print as well

Terminal.printlnMarkup recorder.Terminal "[bold green]All good[/] see [link=https://example.com]docs[/]"
Terminal.println recorder.Terminal Style.empty (Table.render table 100)

System.IO.File.WriteAllText("out.html", Recording.htmlPage recorder)
System.IO.File.WriteAllText("out.txt", Recording.plain recorder)
```

`Recording.capture` writes nothing to the real terminal (the terminal is used only for its width, height, colour level, glyphs and theme); `Recording.tee` writes and records. Because the terminal is a record of functions, the code that draws does not change: pass `recorder.Terminal` where you would pass `Terminal.system ()`.

## Choose the colours

A terminal draws the 16 ANSI colours from its own palette, so an export has to pick one. `Ansi.withTheme theme` uses the theme's colours for red, green, yellow, blue, magenta and cyan and its background, so a theme's output looks like it does in a terminal. Without a theme you get xterm's palette. Pass your own `AnsiPalette` with `Ansi.withPalette`.

To restyle without regenerating, write classes and put the CSS in your own stylesheet:

```fsharp
let options = Ansi.defaultOptions |> Ansi.withTheme Theme.winter |> Ansi.withClasses
let css = Ansi.stylesheet options                 // .fg1{...} .bg4{...} .b{...}
let html = Ansi.toHtml options table
```

## Use it in docs and tests

- **Docs:** generate the page in a build step and link or embed it. [`docs/images/output/demo-cyberpunk.html`](../images/output/demo-cyberpunk.html) is the output of `Flap.Sample demo all --theme cyberpunk --html docs/images/output/demo-cyberpunk.html`: tables, panels, charts and a calendar in the cyberpunk theme.
- **Snapshot tests:** compare `Recording.plain recorder` (no colour, carriage returns applied) with a stored file, and `Recording.html` when the colours matter.
- **Sharing:** `Recording.htmlPage` is one self-contained file with no scripts or external resources.

## Limits

- Wide characters and emoji are drawn by the browser's font, which may not be exactly two cells wide; the text and its alignment in a `<pre>` are right, the glyph widths depend on the font.
- Cursor movement is not emulated. A line redrawn with `\r` settles to its last frame, but a multi-line block redrawn upwards (several progress bars) records every frame.
