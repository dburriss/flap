# Terminal, size and recording reference

The types and functions around `Terminal` for size, resize notifications, recording and export. For how widths are measured see [How display width is measured](../explanation/how-width-is-measured.md); for exporting see [Export output to HTML](../how-to/export-output-to-html.md).

## `Terminal` size

```fsharp
type Terminal =
    { Write: string -> unit
      Width: unit -> int
      Height: unit -> int
      OnResize: (int * int -> unit) -> (unit -> unit)
      IsTty: bool
      SupportsColour: bool
      ColourLevel: ColourLevel
      Links: bool
      Glyphs: GlyphSet
      Theme: Theme }
```

| Field | Meaning |
|---|---|
| `Width` | Columns now. `Terminal.system` / `stderr`: `Console.WindowWidth`, or 80 when it cannot be read. |
| `Height` | Rows now. `Console.WindowHeight`, or 24 when it cannot be read (redirected output, no console). |
| `OnResize` | `OnResize handler` calls `handler (width, height)` whenever either changes and returns the function that unsubscribes. The handler may run on another thread. |

`Height` and `OnResize` are new, so a hand-built `Terminal` record must set them (`Height = fun () -> 24`, `OnResize = Terminal.noResize`).

### What each target gets for resize

| Target | `OnResize` |
|---|---|
| net10.0, Linux and macOS | `SIGWINCH` through `PosixSignalRegistration`: the handler runs as soon as the terminal resizes |
| net10.0, Windows | polling every 250 ms (the signal does not exist there) |
| netstandard2.1 | polling every 250 ms |
| Fable (JavaScript) | none: the record is built by you, so use `Terminal.noResize`, or `Terminal.resizable` and call its `resize` from the host's own resize event |

Polling compares width and height and only calls the handler when they changed.

### Functions

| Function | |
|---|---|
| `Terminal.size term` | `(width, height)` |
| `Terminal.withSize w h term` | A terminal with a fixed size and no resize notifications (for `--width`, tests, documentation) |
| `Terminal.noResize` | A subscription that never fires |
| `Terminal.resizable w h term` | `(terminal, resize)`: a terminal whose size you change with `resize w h`, which also calls every subscribed handler on the calling thread. For tests and for hosts that learn of a resize some other way |
| `Terminal.watchResize handler` | The .NET source: `SIGWINCH` or polling. Returns the unsubscribe function. Not available under Fable |

### What picks up a new width

- `Driver.progress` and `Driver.progressWith`: on a terminal the bar is drawn again at the new width as soon as the terminal is resized. It subscribes on its first drawn update and unsubscribes when it reaches 1.0.
- `Driver.group` (several bars): the block is drawn again on a resize, and unsubscribes on `dispose`.
- Spinners read the width on every frame, so they follow within a frame.
- Everything pure (`Table.render`, `Panel.render`, `Width.wrap`...) takes the width as an argument: pass `term.Width ()` when you render, or subscribe with `OnResize` and render again.

A terminal does not reflow lines that were already drawn. After a shrink, a block of progress lines may leave a stray wrapped line above itself.

## Recording

```fsharp
Recording.capture : Terminal -> Recorder   // records, writes nothing
Recording.tee     : Terminal -> Recorder   // records and still writes
```

A `Recorder` has `.Terminal` (the terminal to write to: the one given, with every write also recorded), `.Text()` (everything written, raw) and `.Clear()`. Recording is thread-safe.

| Function | Result |
|---|---|
| `Recording.text r` | The raw text, with escape sequences |
| `Recording.plain r` | Carriage returns applied (`Ansi.settle`) and every escape sequence removed |
| `Recording.html r` | An HTML snippet (`Ansi.toHtml`), drawn with the terminal theme's palette |
| `Recording.htmlPage r` | A standalone HTML page (`Ansi.toHtmlPage`) |
| `Recording.htmlWith options r`, `htmlPageWith options r` | The same with your own `AnsiHtmlOptions` |
| `Recording.options r` | The default options for that recorder (its theme's palette, inline styles) |

A recorder writes whatever the code writes, so make the terminal you wrap with the colour level you want recorded: `TrueColour` keeps RGB theme colours, `NoColour` records plain text. Cursor movement (a multi-line `Driver.group` redrawing upwards) is recorded but not emulated; a single line redrawn with `\r` settles to its last frame.

## `Ansi`

Pure functions on any string with escape sequences: the text a renderer returned, a recording, or a log.

| Function | |
|---|---|
| `Ansi.toPlain text` | Every escape sequence and control character removed; newlines and tabs kept |
| `Ansi.settle text` | Applies carriage returns: only what follows the last `\r` of a line is kept; `\r\n` is a line break |
| `Ansi.toHtml options text` | A `<pre class="flap-ansi">` with `<span>`s and `<a>`s |
| `Ansi.toHtmlPage options text` | The same as a standalone page: doctype, UTF-8, `<title>`, page background |
| `Ansi.stylesheet options` | The CSS for the classes `toHtml` writes when `Classes` is set (a full page includes it) |
| `Ansi.defaultOptions` | The xterm palette, inline styles, title `Terminal output` |
| `Ansi.withTheme theme`, `withPalette`, `withClasses`, `withTitle` | Change the options |
| `Ansi.paletteOf theme` | The theme's `AnsiPalette` |
| `Ansi.xtermPalette` | The default 16 colours |

### SGR codes supported

| Code | Effect | HTML |
|---|---|---|
| `0`, empty | reset everything | closes the span |
| `1` | bold | `font-weight:bold` |
| `2` | dim | `opacity:.6` |
| `3` | italic | `font-style:italic` |
| `4`, `21` | underline | `text-decoration:underline` |
| `9` | strike | `text-decoration:line-through` (`underline line-through` with `4`) |
| `7` | reverse | swaps foreground and background; a default colour becomes the page's background or text colour |
| `8` | conceal | `visibility:hidden` |
| `22` | bold and dim off | |
| `23`, `24`, `27`, `28`, `29` | italic, underline, reverse, conceal, strike off | |
| `30`-`37`, `90`-`97` | foreground, normal and bright | palette colour 0-15 |
| `40`-`47`, `100`-`107` | background, normal and bright | palette colour 0-15 |
| `38;5;n`, `48;5;n` (also `38:5:n`) | 256-colour: 0-15 from the palette, 16-231 the 6x6x6 cube, 232-255 the grey ramp | `color:` / `background:` |
| `38;2;r;g;b`, `48;2;r;g;b` (also `38:2:r:g:b` and `38:2::r:g:b`) | 24-bit colour, values clamped to 0-255 | `color:` / `background:` |
| `39`, `49` | default foreground, background | |

Blink (`5`, `6`) and every other code are ignored, as are cursor, erase and mode sequences. Images (sixel in a DCS string, kitty in an APC string, both ended by `ESC \`) are dropped whole, payload and all. A run of text with the same attributes is one `<span>` carrying all of them, so styles never nest.

### Hyperlinks

An OSC 8 link (`ESC ] 8 ; params ; URL ST ... ESC ] 8 ; ; ST`, ended by BEL or `ESC \`) becomes `<a href="URL">` around the spans of its text. Only `http`, `https`, `mailto` and `file` targets are written; any other scheme (`javascript:`, `data:`, a bare `//host`), a target with a control character, or one over the length limit is shown as plain text without a link. Text and attribute values are HTML-escaped.

### Classes

With `Ansi.withClasses` the 16 colours and the attributes are written as classes (`b`, `d`, `i`, `u`, `s`, `us`, `h`, `fg0`-`fg15`, `bg0`-`bg15`) and the snippet needs `Ansi.stylesheet options` (or its own CSS); 256-colour and RGB values stay inline.

### Palettes

`AnsiPalette` is `{ Foreground: string; Background: string; Colours: string list }` (`#rrggbb`, 16 colours in palette order: black, red, green, yellow, blue, magenta, cyan, white, then bright). `Ansi.paletteOf theme` uses the theme's `Failure` as red, `Success` as green, `Warning` as yellow, `Info` as blue, `Tip` as magenta and `Accent` as cyan (and the bright variants), `Muted` as bright black, `Header` as the text colour and the theme's background. Black and white keep the xterm values. A theme that uses the terminal's own 16 colours (`Theme.defaultTheme`, `Theme.plain`) has no colours of its own, so it gives the xterm palette.
