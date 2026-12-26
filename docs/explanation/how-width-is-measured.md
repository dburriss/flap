# How display width is measured

`Flap.Console` pads, aligns, truncates and wraps text by **terminal columns**, not by `String.Length`. Everything goes through `Width` (`Width.display`, `truncate`, `wrap`, `pad`), so a table, a panel, a progress line and Flap's own `--help` agree about how wide a piece of text is. This page explains the rules and where terminals disagree. The functions are listed in the [Terminal, size and recording reference](../reference/terminal-and-recording.md).

## Clusters, not characters

A "character" on screen is a *grapheme cluster* (Unicode UAX #29): one or more code points that are drawn as one unit. `Width` splits text into extended grapheme clusters and measures, cuts and wraps whole clusters. It never cuts inside one.

| Text | Code points | Columns |
|---|---|---|
| `a` | 1 | 1 |
| `é` written as `e` + U+0301 | 2 | 1 (combining marks add nothing) |
| `日` | 1 | 2 (East Asian Wide) |
| `✅` | 1 | 2 (emoji presentation) |
| `☺` U+263A | 1 | 1 (text presentation) |
| `☺️` U+263A + VS16 | 2 | 2 (VS16 asks for the emoji form) |
| `☺︎` U+263A + VS15 | 2 | 1 (VS15 asks for the text form) |
| `👍🏽` | 2 | 2 (the skin tone joins the emoji) |
| `👩‍💻` woman + ZWJ + laptop | 3 | 2 (a ZWJ sequence is one emoji) |
| `👨‍👩‍👧‍👦` family | 7 | 2 |
| `🇳🇱` two regional indicators | 2 | 2 (a flag); a lone one is 2 too |
| `1️⃣` keycap | 3 | 2 |
| `한` written as three conjoining jamo | 3 | 2 |
| `क्ष` (consonant, virama, consonant) | 3 | 1 (one conjunct, rule GB9c) |
| control characters, zero width space, joiners | | 0 |
| an ANSI colour or OSC 8 link sequence | | 0 |
| a sixel (DCS, `ESC P`) or kitty (APC, `ESC _`) image, up to `ESC \` | | 0 |

The rule is: a cluster is **two columns** when its first character is East Asian Wide or Fullwidth or has emoji presentation, or when VS16, a skin tone or a ZWJ sequence makes it an emoji. It is **zero** for control, combining and zero-width characters, and **one** otherwise. VS15 forces one column.

## Where the tables come from

The tables are generated from the Unicode Character Database, pinned to **Unicode 17.0.0**, by `scripts/gen-width-tables.fsx`, which writes `src/Flap.Console/WidthData.fs` (compact `int[]` ranges). The generated file is committed, so building needs no network. To move to a newer Unicode version, change the version at the top of the script and run `dotnet fsi scripts/gen-width-tables.fsx` (it downloads into the git-ignored `scripts/.unicode-cache/`, or reads a copy with `--from DIR`).

The inputs are `EastAsianWidth.txt`, `emoji-data.txt`, `emoji-variation-sequences.txt`, `GraphemeBreakProperty.txt`, `DerivedCoreProperties.txt` (Indic conjunct breaks) and `DerivedGeneralCategory.txt` (zero-width marks and format characters).

Segmentation is hand-written (UAX #29 rules GB3 to GB13 and GB999). `System.Globalization.StringInfo` is not used: it is not available under Fable, and on netstandard2.1 it follows whichever runtime is loaded, so it does not give the same answer on every target. The same input gives the same widths on .NET, Native AOT and JavaScript (the Fable sample prints the widths of a list of tricky strings on both and they are compared).

## Speed

Printable ASCII is counted without segmenting at all, and `display` does not allocate. Everything else is a binary search over the range tables, one cluster at a time. On a 2,000-row, 6-column table of mixed ASCII, CJK, accented and emoji text (ten renders, Release build), measuring went from about 375 ms to about 200 to 260 ms, and measuring a long ASCII string 20,000 times from about 180 ms to about 7 ms.

## Ambiguous width

Some characters (`°`, `±`, Greek and Cyrillic letters, box drawing such as `─`) are *East Asian Ambiguous*: one column in most terminals, two in a terminal configured for East Asian text (for example "Treat ambiguous-width characters as double width" in iTerm2, or a CJK locale in xterm). They are one column by default. Set `Width.ambiguousWide <- true`, or `FLAP_AMBIGUOUS_WIDE=1` in the environment (read by `Terminal.system ()` and `Terminal.stderr ()`), to count them as two. `Width.displayAmbiguous true text` measures one string either way without touching the setting.

## Which terminals agree

Terminals do not all agree on emoji width, and nothing here can make them. The widths above are what the Unicode standard and the terminals that implement grapheme clustering say. To the best of our knowledge, and without having tested each one in CI:

- Terminals that implement grapheme clustering draw a ZWJ sequence, a flag or a skin-toned emoji as one two-column glyph, and agree with `Width`. These include Ghostty, WezTerm, kitty, foot, Contour, iTerm2 (with "Use Unicode version 9+ widths" on) and Windows Terminal 1.22 or newer.
- Terminals and multiplexers that measure one code point at a time (older xterm, GNOME Terminal and other VTE terminals, Apple Terminal, and tmux, screen and Zellij unless told otherwise) draw a ZWJ sequence as its parts. Their cursor ends up further right than `Width` expects, so a right-hand border after such an emoji can drift. Plain emoji, CJK and combining marks are fine there.
- VS16 (`☺️`) is widened by some terminals and ignored by others, and a few fonts draw the emoji form one column wide whatever the terminal says.

To see what your terminal does, print a line with a marker at a fixed column after each sample:

```fsharp
open Flap.Console

for text in [ "ab"; "日本"; "é"; "☺️"; "👍🏽"; "👩‍💻"; "🇳🇱" ] do
    printfn "%s|" (Width.pad Left 6 text)
```

If every `|` lines up, your terminal agrees with `Width` for that sample. If one is off, tell your users to use a terminal that implements grapheme clustering, or avoid that kind of emoji in aligned output.

## What changed for existing output

Text that was already measured correctly (ASCII, CJK, simple emoji such as ✅ ⭐ 🙂) measures exactly as before. What changed is that sequences are now counted as the terminal draws them (a family emoji is 2 columns, not 8), and that emoji which only have text presentation by default, such as 🌡, are one column unless followed by VS16, where the old table counted whole emoji blocks as double width.
