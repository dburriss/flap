# FIGlet reference

Large banner text in `Flap.Console`: the letters of a [FIGlet](http://www.figlet.org/) font, drawn to a width, in the colours of a theme. Like the other components it is pure: data in, string out, width passed in, a plain `render` and a `renderStyled` / `renderThemed` that equals the plain one at `NoColour`. Every example below was produced by running the code. For tasks see [Draw a banner](../how-to/banners.md).

```fsharp
open Flap.Console

Figlet.render Figlet.standard "Hi"
```

```
 _   _ _
| | | (_)
| |_| | |
|  _  | |
|_| |_|_|
```

A font is data, and the nine fonts below are bundled as strings in the library, so nothing is loaded from disk and it works under Native AOT and Fable.

## Bundled fonts

`Figlet.bundled` lists them and `Figlet.tryFindFont` finds one by name, ignoring case. Each is an official FIGlet font trimmed to ASCII (see [Licences](#licences)); together they are about 60 KB of text (the compiled `Flap.Console.dll` grows by about 156 KB with the whole FIGlet code, because .NET stores strings as UTF-16).

| Font | Lines | Style | Built-in theme |
|---|---|---|---|
| `Figlet.standard` | 6 | plain and heavy | `default`, and any theme that is not built in |
| `Figlet.small` | 5 | compact `standard` | `smiley`, and for narrow widths |
| `Figlet.mini` | 4 | the smallest | for very narrow widths |
| `Figlet.digital` | 3 | letters in `+-+` boxes | `cyberpunk` |
| `Figlet.lean` | 8 | jagged, slanted strokes | `vampire` |
| `Figlet.big` | 8 | clean, open letters | `winter` |
| `Figlet.script` | 7 | soft, joined letters | `coffee` |
| `Figlet.slant` | 6 | calm slant | `sand` |
| `Figlet.banner` | 8 | solid `#` blocks | `harvest` |

`Hi` in each of them:

`standard`

```
 _   _ _
| | | (_)
| |_| | |
|  _  | |
|_| |_|_|
```

`small`

```
 _  _ _
| || (_)
| __ | |
|_||_|_|
```

`mini`

```

|_|o
| ||
```

`digital`

```
+-+-+
|H|i|
+-+-+
```

`lean`

```

    _/    _/  _/
   _/    _/
  _/_/_/_/  _/
 _/    _/  _/
_/    _/  _/
```

`big`

```
 _    _ _
| |  | (_)
| |__| |_
|  __  | |
| |  | | |
|_|  |_|_|
```

`script`

```
 ,
/|   | o
 |___|
 |   |\|
 |   |/|_/
```

`slant`

```
    __  ___
   / / / (_)
  / /_/ / /
 / __  / /
/_/ /_/_/
```

`banner`

```
#     #
#     # #
#     # #
####### #
#     # #
#     # #
#     # #
```

## Drawing text

`Figlet.render font text` returns the text as a block of `font.FontHeight` lines. Several lines of text give one banner each, stacked:

```fsharp
Figlet.render Figlet.mini "Hi\nyou"
```

```

|_|o
| ||


   _
\/(_)|_|
/
```

- A tab is drawn as a space. A final line break adds no banner; an empty line in the middle adds a blank one. Empty text gives the empty string.
- A character the font has no glyph for is drawn as the font's `?`, or its space, or one blank column: it never throws. The bundled fonts have the glyphs for ASCII 32 to 126 and the German characters (`digital` draws them without their marks, to stay ASCII).
- The hardblank, the character a font uses for a space that must not be squeezed, prints as a space. Lines are not trimmed: every line of a banner is as wide as the banner, so the block is a rectangle.

### Layout modes

`Figlet.renderWith options font text` takes `FigletOptions`. The default is the font's own layout (`FigletMode.FontDefault`); the other three always override it. `Flap` in `standard`, which smushes by default:

Full width, `FigletOptions.defaults |> FigletOptions.fullWidth`: every glyph keeps its full width and glyphs do not touch.

```
  _____   _
 |  ___| | |   __ _   _ __
 | |_    | |  / _` | | '_ \
 |  _|   | | | (_| | | |_) |
 |_|     |_|  \__,_| | .__/
                     |_|
```

Fitting (kerning), `FigletOptions.fitting`: glyphs move together until they touch.

```
 _____  _
|  ___|| |  __ _  _ __
| |_   | | / _` || '_ \
|  _|  | || (_| || |_) |
|_|    |_| \__,_|| .__/
                 |_|
```

Smushing, `FigletOptions.smushing`: glyphs overlap by one column where the font's rules allow it.

```
 _____ _
|  ___| | __ _ _ __
| |_  | |/ _` | '_ \
|  _| | | (_| | |_) |
|_|   |_|\__,_| .__/
              |_|
```

Smushing follows the rules the font declares, as FIGlet does: rule 1 joins equal characters, rule 2 lets `_` give way to `|/\[]{}()<>`, rule 3 keeps the character of the higher class (`|`, then `/\`, `[]`, `{}`, `()`, `<>`), rule 4 turns `[]`, `{}` and `()` pairs into `|`, rule 5 turns `/\` into `|`, `\/` into `Y` and `><` into `X`, and rule 6 joins two hardblanks. A font with none of them smushes universally: the later character wins. Characters in a glyph one column wide never overlap. The output is checked against the real `figlet` tool for every bundled font and mode.

`Figlet.parse` keeps the font's layout in `FontOldLayout` and `FontFullLayout` and its print direction in `FontRightToLeft`; drawing is always left to right.

## Width

`Figlet.renderIn font width text` draws to a width.

```fsharp
Figlet.renderIn Figlet.standard 40 "Hello big world"
```

```
 _   _      _ _         _     _
| | | | ___| | | ___   | |__ (_) __ _
| |_| |/ _ \ | |/ _ \  | '_ \| |/ _` |
|  _  |  __/ | | (_) | | |_) | | (_| |
|_| |_|\___|_|_|\___/  |_.__/|_|\__, |
                                |___/
                    _     _
__      _____  _ __| | __| |
\ \ /\ / / _ \| '__| |/ _` |
 \ V  V / (_) | |  | | (_| |
  \_/\_/ \___/|_|  |_|\__,_|
```

A banner that does not fit wraps **between words**; a word that is wider than the width on its own is broken **between letters**. A glyph is never split, spaces at a wrap are dropped and no line is ever wider than the width.

```
 ___
/ __|_  _ _ __  ___ _ _
\__ \ || | '_ \/ -_) '_|
|___/\_,_| .__/\___|_|
         |_|
         _ _  __
 __ __ _| (_)/ _|_ _
/ _/ _` | | |  _| '_|
\__\__,_|_|_|_| |_|

           _ _ _    _
 __ _ __ _(_) (_)__| |_
/ _` / _` | | | (_-<  _|
\__,_\__, |_|_|_/__/\__|
     |___/
 _
(_)__
| / _|
|_\__|
```

`FigletOptions.align` places each banner in the width with `Block.padTo`: `Left` (the default) leaves lines as they are; `Centre` and `Right` pad them with spaces.

```fsharp
Figlet.renderInWith (FigletOptions.defaults |> FigletOptions.align Right) Figlet.small 30 "Hi"
```

```
                       _  _ _
                      | || (_)
                      | __ | |
                      |_||_|_|
```

```fsharp
Figlet.renderInWith (FigletOptions.defaults |> FigletOptions.align Centre) Figlet.small 30 "Hi"
```

```
            _  _ _
           | || (_)
           | __ | |
           |_||_|_|
```

### Too narrow

When even one letter of a line is wider than the width the banner cannot be drawn. That line is then written as plain text, cut with `…` to the width, so the output is one line instead of `FontHeight` and never overflows:

```fsharp
Figlet.renderIn Figlet.standard 3 "Hi there"   // "Hi…"
```

A width below 1, or empty text, gives the empty string.

## Colour and themes

`Figlet.renderStyled style theme level font text` paints the letters, and `renderThemed theme level text` is the whole point: the theme's own font in the theme's own colours, without any per-theme code. `Figlet.forTheme theme` chooses the font from the theme's `Name` (ignoring case, like `Theme.tryFind`) and gives `standard` for a custom theme or an unknown name; `Theme` itself is unchanged. `renderThemedWith font theme level text` takes the font explicitly, which is how a custom theme gets a font of its own.

```fsharp
Figlet.renderThemed Theme.cyberpunk TrueColour "Flap"
```

| Theme | Font | Lines | `Header` (the letters) | `Accent` (gradient end) | At 16 colours |
|---|---|---|---|---|---|
| `default` | `standard` | 6 | the terminal's own colours, bold | the terminal's own | bold, terminal default |
| `cyberpunk` | `digital` | 3 | `#C0CAF5` (10.6:1) | `#7DCFFF` (10.0:1) | BrightWhite |
| `winter` | `big` | 8 | `#ECEFF4` (10.8:1) | `#BE9DB8` (5.2:1) | BrightWhite |
| `vampire` | `lean` | 8 | `#F8F8F2` (13.4:1) | `#BD93F9` (5.9:1) | BrightWhite |
| `coffee` | `script` | 7 | `#4C3A2E` (9.8:1) | `#8A3FA0` (5.8:1) | terminal default (bold) |
| `sand` | `slant` | 6 | `#3B4A4F` (8.5:1) | `#8A3B8F` (6.3:1) | terminal default (bold) |
| `harvest` | `banner` | 8 | `#3C3836` (10.2:1) | `#8F3F71` (5.9:1) | terminal default (bold) |
| `smiley` | `small` | 5 | `#1A1A1A` (17.4:1) | `#9E4300` (6.4:1) | terminal default (bold) |

Contrast is against the background the theme is designed for, the one the [themes reference](themes.md) uses. A test checks that every colour of every named theme's banner, and of its gradient, reaches 4.5:1 against that background and a typical background of its kind. At `Colour256` the colours are the nearest of the palette; at `Colour16` the theme's `Basic` variant is used (bright white on the dark themes, the terminal's own colour in bold on the light ones); at `NoColour` the banner is plain. `standard`, `slant`, `big` and `banner` have strokes that stay readable in 16 colours; `digital` and `script` are the lightest.

The look of the letters is the theme's `Header` **without its underline**: `Header` is underlined in the named themes, and an underline under every line of a banner would be noise. A `TableLook.Fixed` style is used as given.

Each line is painted on its own and its style is closed at the end of the line (`␛[0m`), and alignment padding is never painted, so a banner can be a cell of a panel, a region or a grid. Colour never changes widths. `Hi` in `mini`, in `cyberpunk` (`␛` is the escape character):

True colour:

```
␛[1;38;2;192;202;245m     ␛[0m
␛[1;38;2;192;202;245m|_|o ␛[0m
␛[1;38;2;192;202;245m| || ␛[0m
␛[1;38;2;192;202;245m     ␛[0m
```

16 colours:

```
␛[1;97m     ␛[0m
␛[1;97m|_|o ␛[0m
␛[1;97m| || ␛[0m
␛[1;97m     ␛[0m
```

No colour:

```

|_|o
| ||
```

### Gradient

`FigletStyle.themedGradient` fades the letters from `Header` at the top line to `Accent` at the bottom one, converted with `Color.downgrade` for the level. It needs a foreground colour at both ends and a terminal with more than 16 colours; otherwise the text is the colour of `FigletStyle.themed`.

```fsharp
Figlet.renderStyled FigletStyle.themedGradient Theme.cyberpunk TrueColour Figlet.mini "Hi"
```

```
␛[1;38;2;192;202;245m     ␛[0m
␛[1;38;2;170;204;248m|_|o ␛[0m
␛[1;38;2;147;205;252m| || ␛[0m
␛[1;38;2;125;207;255m     ␛[0m
```

### Styles

`FigletStyle` has two looks, both `TableLook option`s: `FigletText` and `FigletGradient` (the look the letters fade to). Build one with `FigletStyle.empty`, `themed`, `themedGradient`, `look` and `gradient`. `Themed` looks use the theme's element and `Fixed` looks a style of your own.

## ASCII

FIGlet is ASCII by nature: the plain output of every bundled font uses only ASCII, because the hardblank prints as a space. `FigletOptions.ascii` makes sure of it for any font: a font with a non-ASCII glyph (`Figlet.isAscii font` is false) is replaced by `Figlet.standard`.

## Fonts of your own

`Figlet.parse` reads the text of an `.flf` file and returns `Result<FigletFont, string>`. It reads the header (`flf2a$ height baseline maxLength oldLayout commentLines [printDirection [fullLayout [codetagCount]]]`), the comment lines, the glyphs for ASCII 32 to 126 and the German characters, and the glyphs tagged with a code after them. It is lenient: CRLF, trailing spaces, a byte order mark and a file that stops early are accepted. A bad header is the only error:

```
not a FIGlet font: the first line must be a header such as 'flf2a$ 6 5 16 15 10' (signature 'flf2a', ...)
```

A font is the record `FigletFont` (`FontName`, `FontHeight`, `FontBaseline`, `FontMaxLength`, `FontHardblank`, `FontOldLayout`, `FontFullLayout`, `FontRightToLeft`, `FontComments`, `FontGlyphs`), so you can also build or change one in code.

## Functions

| Function | What it does |
|---|---|
| `Figlet.parse flf` | Read an `.flf` file |
| `Figlet.standard`, `small`, `mini`, `digital`, `lean`, `big`, `script`, `slant`, `banner` | The bundled fonts |
| `Figlet.bundled`, `tryFindFont name`, `isAscii font` | Look fonts up and check them |
| `Figlet.forTheme theme` | The font of a built-in theme, `standard` otherwise |
| `Figlet.render font text`, `renderWith options font text` | A banner of the text |
| `Figlet.renderIn font width text`, `renderInWith options font width text` | Wrapped and aligned to a width |
| `Figlet.renderStyled style theme level font text`, `renderStyledIn`, `renderStyledInWith` | Coloured |
| `Figlet.renderThemed theme level text`, `renderThemedWith font`, `renderThemedIn`, `renderThemedInWith` | In the theme's font and colours |
| `FigletOptions` | `defaults`, `fullWidth`, `fitting`, `smushing`, `fontLayout`, `align`, `ascii` |
| `FigletMode` | `FontDefault`, `FullWidth`, `Fitting`, `Smushing` (used qualified) |
| `FigletStyle` | `empty`, `themed`, `themedGradient`, `look`, `gradient` |

## Licences

The bundled fonts come from the FIGlet distribution, which is BSD-licensed, and were trimmed to ASCII. Their authors, the changes made and the licence text are in [`THIRD-PARTY-NOTICES.md`](https://github.com/dburriss/flap/blob/main/src/Flap.Console/THIRD-PARTY-NOTICES.md), which is part of the package. Fonts you load yourself keep their own licences.

## Related

- [Draw a banner](../how-to/banners.md)
- [Themes](themes.md): the colours of each theme
- [Layout reference](layout.md): panels, grids and regions that hold a banner
- [Charts reference](charts.md)
