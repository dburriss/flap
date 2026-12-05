# Links and symbols reference

Hyperlinks (OSC 8) and symbols with an ASCII fallback, in `Flap.Console`. Everything here is pure: the environment, whether output is a terminal and the platform are passed in, and only `Terminal.system ()` and `Terminal.stderr ()` read the real ones. For a walk-through see [Links and symbols](../how-to/links-and-symbols.md).

## Hyperlinks

A link is written as `ESC ] 8 ; ; URL ESC \ text ESC ] 8 ; ; ESC \`. A terminal that does not support them shows the text, so Flap writes a fallback instead: `text`, or `text (url)` when the text is not the URL.

```text
links on : see ⟨]8;;https://flap.dev/docs\⟩docs⟨]8;;\⟩ for details
links off: see docs (https://flap.dev/docs) for details
```

### Detection

`Capability.supportsLinks env isTty level` decides. The first rule that matches wins.

| # | Rule | Result |
|---|---|---|
| 1 | `FORCE_HYPERLINK` is `0` or `false` | off |
| 1 | `FORCE_HYPERLINK` is any other non-empty value | on, even for a pipe or with colour off |
| 2 | Output is not a terminal, the colour level is `NoColour`, or `TERM` is `dumb` or `linux` | off |
| 3 | `ZELLIJ`, `TMUX` or `STY` is set (inside Zellij, tmux or screen) | off, even when `TERM_PROGRAM` names a known terminal |
| 4 | `TERM_PROGRAM` is `WezTerm`, `vscode` or `ghostty` | on |
| 4 | `TERM_PROGRAM` is `iTerm.app` with `TERM_PROGRAM_VERSION` 3.1 or newer (an unknown version counts as recent) | on |
| 4 | `TERM_PROGRAM` is `Apple_Terminal` or `tmux`, or `TERM` starts with `screen` or `tmux` | off |
| 5 | `WT_SESSION`, `KITTY_WINDOW_ID` or `KONSOLE_VERSION` is set, or `TERM` is `xterm-kitty`, `xterm-ghostty`, `alacritty` or starts with `foot` | on |
| 6 | `VTE_VERSION` is 5001 or more (GNOME Terminal and others; 5000 had a bug) | on |
| 7 | anything else | off |

A multiplexer sits between your program and the terminal and may drop an OSC 8 sequence, and it leaves `TERM_PROGRAM` of the outer terminal in place, so without rule 3 a program in Zellij inside Ghostty would write links that Zellij discards: no link and no URL. With rule 3 it writes `text (url)`. Checked: in Zellij 0.45.1 inside Ghostty, a plain `printf '\e]8;;https://example.com\e\\click me\e]8;;\e\\\n'` shows no link, and `FORCE_HYPERLINK=1` does not help there, so use the fallback. If your multiplexer does pass hyperlinks through (tmux 3.4 or newer configured for it), set `FORCE_HYPERLINK=1`, and test it with that `printf` line first.

Because rule 2 uses the colour level, `NO_COLOR` turns links off too (it gives `NoColour`), and so does a pipe. `FORCE_HYPERLINK=1` is the way to keep links in a pipe, for example into `less -R`.

`Terminal.system ()` and `Terminal.stderr ()` set `Terminal.Links` from this for their own stream. `Terminal.withLinks true` or `false` overrides it, for a `--hyperlinks` option or a terminal the rules do not know.

### Safety

A link can never inject an escape sequence.

| Input | What happens |
|---|---|
| URL with a control character (C0 such as ESC, BEL, newline and tab; DEL; C1 `U+0080` to `U+009F`, which include the 8-bit CSI, OSC and ST) | Rejected: `Link.tryUrl` returns `None`, the link is plain text and the URL is not shown |
| Empty or whitespace URL, or one over 2000 characters after encoding | Rejected the same way |
| Space or non-ASCII character in a URL | Percent-encoded (UTF-8): `https://x/a b` is `https://x/a%20b` |
| Control characters in the text | Removed (`Link.sanitiseText`) |

In markup, an unsafe URL in a tag is `MarkupError.BadLink` from `Markup.tryParse`. `Markup.parse` leaves the tag as literal text with its control characters removed. The text of a link has control characters removed when it is rendered, so it cannot close the link early. Text outside a link is not changed: escape untrusted text with `Markup.escape`.

### Width and wrapping

`Width.display`, `stripAnsi`, `pad`, `truncate` and `wrap` treat an OSC sequence (ended by BEL or `ESC \`) as zero width, like a colour code. When `Width.wrap` breaks a link across lines it closes the link at the end of each line and opens it again after the next line's indent, so every line is linked and an indent never is. A link in a table cell, panel or progress line is measured by its text. An OSC sequence that never ends runs to the end of the text, as a terminal treats it.

### API

| Function | Returns | Notes |
|---|---|---|
| `Style.link url style` | `Style` | Sets `Style.Link`. An unsafe URL gives no link. A style with a link is written as OSC 8 by `Style.render` and by `Style.renderFor` with links on |
| `Style.renderFor level links style text` | `string` | Colours downgraded to `level`; a link as OSC 8 when `links`, otherwise `text (url)` |
| `Style.renderAt level style text`, `Style.renderIf enabled style text` | `string` | Write the fallback for a link (they have no links flag) |
| `Link.create url text` | `Link` | `{ Url; Text }`, both made safe. `Url` is empty when rejected |
| `Link.ofUrl url` | `Link` | The text is the URL |
| `Link.tryUrl url` | `string option` | The URL as written into the sequence, or `None` |
| `Link.sanitiseText text` | `string` | Removes control characters |
| `Link.fallback link` | `string` | `text`, `text (url)`, or just the URL when it is the text |
| `Link.render enabled link` | `string` | OSC 8 when `enabled`, otherwise `fallback`. Unstyled |
| `Link.openSeq url`, `Link.closeSeq` | `string` | The two escape sequences |
| `Capability.supportsLinks env isTty level` | `bool` | The rules above |
| `Terminal.link term url text` | `string` | The link in the terminal's theme (`ThemeElement.Link`: underlined) with its `Links` setting |
| `Terminal.printLink term url text` | `unit` | `link` and a newline |
| `Terminal.withLinks links term` | `Terminal` | Force links on or off |
| `ThemeElement.Link`, `Theme.Link` | | How a link looks. Every theme underlines links: `default` cyan, the named themes use their `Info` colour |

## Symbols

`Symbols.glyph glyphs symbol` gives the Unicode or the ASCII form. The ASCII forms use only the characters 32 to 126, so they come out right in any charset, whatever the locale or console code page (see [Detection](#detection-1)).

| `Symbol` | Unicode | ASCII | Theme element | Drawn by |
|---|---|---|---|---|
| `Success` | `✔` | `OK` | `Success` | driver, `Multi`, prompts |
| `Failure` | `✘` | `x` | `Failure` | driver, `Multi`, prompts |
| `Warning` | `⚠` | `!` | `Warning` | `[icon=warning]`, `Symbols.paint` |
| `Info` | `ℹ` | `i` | `Info` | `[icon=info]`, `Symbols.paint` |
| `Tip` | `💡` | `*` | `Tip` | `[icon=tip]`, `Symbols.paint` |
| `Bullet` | `•` | `*` | `Muted` | `Symbols.paint` (`Bullets` has its own markers) |
| `Arrow` | `→` | `->` | none | `[icon=arrow]` |
| `Ellipsis` | `…` | `...` | none | every shortened message, label and cell with `GlyphSet.Ascii` |
| `Pointer` | `❯` | `>` | `Accent` | select prompts |
| `Prompt` | `›` | `>` | `Muted` | between a prompt and its answer |
| `Mask` | `•` | `*` | none | password prompts (a mask you chose with `withMask` is kept) |
| `Checked` | `◉` | `(x)` | none | multi-select prompts |
| `Unchecked` | `◯` | `( )` | none | multi-select prompts |

`✔` and `✘` are what the driver and prompts drew before symbols existed, so Unicode output is unchanged. The ASCII `Success`, `Arrow`, `Ellipsis` and checkboxes are two or three columns wide; every other symbol is one column in both sets.

`Symbols.emoji` gives `✅ ❌ ⚠️ ℹ️ 💡` for the symbols that have one, and `emojiOr glyphs symbol` uses it for Unicode and the ASCII form otherwise. Emoji are wider than the text forms, and some terminals draw `⚠️` and `ℹ️` two columns wide although `Width` counts one, so use them in running text, not aligned columns.

### Detection

`Capability.glyphSet env isWindows` decides. It does not look at whether output is a terminal, so redirected output keeps its symbols. The first rule that matches wins.

| # | Rule | Result |
|---|---|---|
| 1 | `TERM` is `linux` (the Linux console) or `dumb` | ASCII |
| 2 | On Windows: `WT_SESSION`, a `TERM_PROGRAM`, `ConEmuTask`, `TERMINUS_SUBLIME`, or `TERM` of `xterm*`, `alacritty` or `rxvt*` | Unicode |
| 2 | On Windows, otherwise (the legacy console host) | ASCII |
| 3 | The locale is the first of `LC_ALL`, `LC_CTYPE` and `LANG` that is set and not empty. A UTF-8 charset (`en_US.UTF-8`, `C.utf8`) | Unicode |
| 3 | Any other charset (`en_US.ISO-8859-1`, `C.ASCII`, `ANSI_X3.4-1968`) | ASCII |
| 3 | `C`, `POSIX`, a name with no charset, or no locale at all | Unicode |

A container with `LANG=C` still shows its symbols, which is what most CI logs and terminals expect. Set a non-UTF-8 charset, or call `Terminal.withGlyphs GlyphSet.Ascii`, to opt out.

`Terminal.system ()` and `Terminal.stderr ()` set `Terminal.Glyphs` from this, using `RuntimeInformation` for the platform. There is no environment variable of Flap's own: map your own (`MYAPP_ASCII`, `--ascii`) to `Terminal.withGlyphs`.

### Where the glyph set is used

| Part | With `GlyphSet.Ascii` |
|---|---|
| `Driver` spinners | `Spinner.line` replaces a spinner with non-ASCII frames; a spinner of your own with ASCII frames is kept |
| `Driver` and `Multi` outcomes | `OK message` and `x message` |
| `Driver` progress bars and `Driver.group` bars | `Progress.ascii` (`[####----]`) replaces other glyphs |
| Shortened messages and labels | end in `...` |
| Prompts | `> ` after the question, `>` for the selected row, `(x)` and `( )`, `*` for a password, `x Name - cancelled` |
| `Table`, `Panel`, `Tree`, `Bullets`, `Divider` | use `forGlyphs term.Glyphs` (below) |
| `[icon=name]` in markup | the ASCII form |

With `GlyphSet.Unicode` every output is the same as before glyph sets existed.

### API

| Function | Returns | Notes |
|---|---|---|
| `GlyphSet` | `Unicode \| Ascii` | Used qualified: `GlyphSet.Ascii` |
| `Symbol` | union | `Success \| Failure \| Warning \| Info \| Tip \| Bullet \| Arrow \| Ellipsis \| Pointer \| Prompt \| Mask \| Checked \| Unchecked`. Used qualified: `Symbol.Success` |
| `Symbols.all` | `Symbol list` | Every symbol |
| `Symbols.glyph glyphs symbol` | `string` | The table above |
| `Symbols.emoji symbol`, `Symbols.emojiOr glyphs symbol` | `string option`, `string` | Emoji, see above |
| `Symbols.name symbol`, `Symbols.tryName text` | `string`, `Symbol option` | Lower-case names (`success`, `failure`, ...), matched ignoring case |
| `Symbols.role symbol` | `ThemeElement option` | The element that styles it |
| `Symbols.paint level theme glyphs symbol` | `string` | The glyph in its role's style; plain at `NoColour` |
| `Capability.glyphSet env isWindows` | `GlyphSet` | The rules above |
| `Terminal.Glyphs`, `Terminal.withGlyphs glyphs term` | | The terminal's glyph set; force it |
| `Terminal.symbol term symbol` | `string` | `Symbols.paint` with the terminal's level, theme and glyphs |
| `Width.truncateWith ellipsis width text` | `string` | `truncate` with another ellipsis; `truncate` is `truncateWith "…"` |
| `Spinner.forGlyphs glyphs spinner` | `Spinner` | `Spinner.line` for ASCII unless every frame is ASCII |
| `Progress.styleFor glyphs style`, `Progress.renderFor glyphs bar p width`, `Progress.renderWith ellipsis bar p width` | | ASCII bars and ellipsis |
| `Line.forGlyphs glyphs columns`, `Line.renderFor glyphs level columns view width` | | Spinners, bars and `Icon` columns of a progress line (text you wrote, such as a `✔` you typed, is kept) |
| `Multi.renderFor glyphs theme level tasks width`, `Multi.finishedLineFor glyphs ...` | | Group lines |
| `Output.renderFor glyphs format width table` (in `Flap`) | `string` | The `table` output format with a glyph set; the other formats are data and unchanged |
| `Table.forGlyphs`, `Panel.forGlyphs`, `TreeOptions.forGlyphs`, `BulletOptions.forGlyphs`, `Divider.forGlyphs` | same type | ASCII border, guides, bullets or line for `GlyphSet.Ascii` (a cut table cell ends in `...`); unchanged for Unicode |

## Markup

| Tag | Meaning |
|---|---|
| `[link=https://example.com]docs[/]` | A link to the URL showing `docs`. The URL keeps its case |
| `[link]https://example.com[/]` | A link whose text is its URL |
| `[bold link=...]`, `[red link]...[/]` | Combine with styles in any order. With a theme the link starts from `ThemeElement.Link` and your tags are applied on top |
| `[icon=success]` | A symbol by name (`Symbols.tryName`), in the terminal's glyphs and styled by its theme element |

Links and icons are drawn by `Markup.renderWith` with `MarkupOptions` (`create level`, `withLinks`, `withGlyphs`, `withTheme`), and by `Terminal.markup`, `printMarkup` and `printlnMarkup`, which use the terminal's own settings. `Markup.render level` writes links as `text (url)` and icons in Unicode, without a theme. `Markup.strip` and `Markup.width` use the Unicode glyph of an icon.

A link split over styled text (`[link=...]a [bold]b[/][/]`) is one link, and its fallback shows the URL once. `Markup.link url text` builds a link tag from untrusted input: it escapes brackets and spaces in the URL, escapes the text and removes control characters, and gives just the text when the URL is unsafe.

A markup error for these is `BadLink` (an unsafe or empty URL, or a bare link whose text is not a safe URL) or `UnknownIcon` (a name that is not a symbol). Strict `tryParse` returns them; lenient `parse` leaves the tag as literal text.

In a progress-line template (`Line.ofTemplate`) `[icon=name]` is an `Icon` column, drawn in the glyph set of `Line.renderFor`, `Multi.renderFor` and the driver (`✔`, or `OK` for `Symbol.Success` with ASCII); `{spinner}` and `{bar}` are converted as well. A `[link=...]` is written as `text (url)`: `Line.render` has no links setting, and a progress line is redrawn too often for a clickable link to matter. An unknown icon name is a `TemplateError.BadMarkup`.

`Line.render` draws Unicode, as before; use `Line.renderFor glyphs` to follow a terminal.
