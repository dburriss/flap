# Themes reference

A theme is a style for each *element* of console output. This page lists the elements, the named themes with their palettes and contrast, and the API. For how to use them see [How to theme console output](../how-to/themes.md).

## Elements

| Element | Used for | In `default` |
|---|---|---|
| `Header` | Section headings: `Usage:`, `Options:`, `Commands:` | bold, underline |
| `Literal` | Flags, commands and subcommands: `--name`, `build` | green |
| `Placeholder` | Value names and `[OPTIONS]`: `<FILE>` | cyan |
| `Muted` | Notes: `[default: ..]`, `[env: ..]`, hints, a prompt's `›` | dim |
| `Accent` | A prompt's `?`, an answer, the selected row | cyan |
| `Success` | `✔` | green |
| `Warning` | Something to be careful about | yellow |
| `Failure` | `error:` (also bold), `✘`, prompt errors | red |
| `Info` | Neutral information | cyan |
| `Tip` | `tip:` | green |
| `Link` | A hyperlink (`Style.link`, `[link=...]`, `Terminal.link`) | underline, cyan |

Elements are base styles. Callers add attributes on top: `error:` is the `Failure` style made bold, and a prompt's `?` is `Accent` made bold. A theme that styles nothing (`Theme.plain`) stays plain.

## Named themes

`Theme.all` lists them, `Theme.names` gives their names and `Theme.tryFind` finds one by name, ignoring case. They are original palettes, each inspired by a popular scheme. The `default` theme uses the terminal's 16 colours, so it follows the user's palette and is the output Flap always had; it has no background of its own (`Background.Adaptive`).

| Name | Background | Inspired by |
|---|---|---|
| [`cyberpunk`](#cyberpunk) | Dark | Tokyo Night |
| [`winter`](#winter) | Dark | Nord |
| [`vampire`](#vampire) | Dark | Dracula |
| [`coffee`](#coffee) | Light | Catppuccin Latte |
| [`sand`](#sand) | Light | Solarized Light |
| [`harvest`](#harvest) | Light | Gruvbox Light |
| [`summer`](#summer) | Light | a blue and white palette with an orange accent |
| `default` | Adaptive | the terminal's own palette |

Every colour of every named theme reaches a contrast ratio of at least 4.5:1 (WCAG AA) against the background shown for it, and against a typical background of its kind (`#FFFFFF` and `#F5F5F5` for light themes, `#1E1E1E` and `#282828` for dark ones); a test checks this. Muted text uses an explicit grey, not the dim attribute. The previews below are generated from the theme definitions by `scripts/gen-theme-docs.fsx`.

On a 256-colour terminal each colour becomes the nearest palette colour. On a 16-colour terminal a named theme uses its own variant instead (`Theme.Basic`): regular colours for the light themes and bright ones for the dark themes, with `Success`, `Warning` and `Failure` kept distinct. With no colour every element is plain.

### cyberpunk

![Help output in the cyberpunk theme](../images/themes/cyberpunk.svg)

Dark, inspired by Tokyo Night. Contrast is against the background `#1A1B26`.

| Element | Colour | Contrast |
|---|---|---|
| `Header` | `#C0CAF5` | 10.6:1 |
| `Literal` | `#7AA2F7` | 6.8:1 |
| `Placeholder` | `#BB9AF7` | 7.4:1 |
| `Muted` | `#8F9BC7` | 6.3:1 |
| `Accent` | `#7DCFFF` | 10.0:1 |
| `Success` | `#9ECE6A` | 9.4:1 |
| `Warning` | `#E0AF68` | 8.5:1 |
| `Failure` | `#F7768E` | 6.5:1 |
| `Info` | `#2AC3DE` | 8.1:1 |
| `Link` | `#2AC3DE` (underlined) | 8.1:1 |
| `Tip` | `#73DACA` | 10.3:1 |

### winter

![Help output in the winter theme](../images/themes/winter.svg)

Dark, inspired by Nord. Contrast is against the background `#2E3440`.

| Element | Colour | Contrast |
|---|---|---|
| `Header` | `#ECEFF4` | 10.8:1 |
| `Literal` | `#88C0D0` | 6.2:1 |
| `Placeholder` | `#8FB4DA` | 5.8:1 |
| `Muted` | `#9DA9BD` | 5.3:1 |
| `Accent` | `#BE9DB8` | 5.2:1 |
| `Success` | `#A3BE8C` | 6.1:1 |
| `Warning` | `#EBCB8B` | 8.0:1 |
| `Failure` | `#E08A93` | 4.9:1 |
| `Info` | `#8FBCBB` | 6.0:1 |
| `Link` | `#8FBCBB` (underlined) | 6.0:1 |
| `Tip` | `#A3D3C2` | 7.5:1 |

### vampire

![Help output in the vampire theme](../images/themes/vampire.svg)

Dark, inspired by Dracula. Contrast is against the background `#282A36`.

| Element | Colour | Contrast |
|---|---|---|
| `Header` | `#F8F8F2` | 13.4:1 |
| `Literal` | `#FF79C6` | 6.0:1 |
| `Placeholder` | `#8BE9FD` | 10.3:1 |
| `Muted` | `#A3A8C0` | 6.0:1 |
| `Accent` | `#BD93F9` | 5.9:1 |
| `Success` | `#50FA7B` | 10.4:1 |
| `Warning` | `#F1FA8C` | 12.7:1 |
| `Failure` | `#FF6E6E` | 5.2:1 |
| `Info` | `#8BE9FD` | 10.3:1 |
| `Link` | `#8BE9FD` (underlined) | 10.3:1 |
| `Tip` | `#FFB86C` | 8.4:1 |

### coffee

![Help output in the coffee theme](../images/themes/coffee.svg)

Light, inspired by Catppuccin Latte. Contrast is against the background `#FBF3E8`.

| Element | Colour | Contrast |
|---|---|---|
| `Header` | `#4C3A2E` | 9.8:1 |
| `Literal` | `#7F4A1D` | 6.6:1 |
| `Placeholder` | `#4C4F9A` | 6.6:1 |
| `Muted` | `#6C5F55` | 5.6:1 |
| `Accent` | `#8A3FA0` | 5.8:1 |
| `Success` | `#2F7A2A` | 4.8:1 |
| `Warning` | `#8A5A00` | 5.4:1 |
| `Failure` | `#B3261E` | 5.9:1 |
| `Info` | `#1F6C8F` | 5.3:1 |
| `Link` | `#1F6C8F` (underlined) | 5.3:1 |
| `Tip` | `#0F766E` | 5.0:1 |

### sand

![Help output in the sand theme](../images/themes/sand.svg)

Light, inspired by Solarized Light. Contrast is against the background `#FDF6E3`.

| Element | Colour | Contrast |
|---|---|---|
| `Header` | `#3B4A4F` | 8.5:1 |
| `Literal` | `#2B6F77` | 5.3:1 |
| `Placeholder` | `#2B6AA3` | 5.3:1 |
| `Muted` | `#55686E` | 5.4:1 |
| `Accent` | `#8A3B8F` | 6.3:1 |
| `Success` | `#56740A` | 5.0:1 |
| `Warning` | `#8A5A00` | 5.5:1 |
| `Failure` | `#B02A24` | 6.1:1 |
| `Info` | `#2B6AA3` | 5.3:1 |
| `Link` | `#2B6AA3` (underlined) | 5.3:1 |
| `Tip` | `#2F7A5E` | 4.8:1 |

### harvest

![Help output in the harvest theme](../images/themes/harvest.svg)

Light, inspired by Gruvbox Light. Contrast is against the background `#FBF1C7`.

| Element | Colour | Contrast |
|---|---|---|
| `Header` | `#3C3836` | 10.2:1 |
| `Literal` | `#6B6608` | 5.2:1 |
| `Placeholder` | `#0B6378` | 6.0:1 |
| `Muted` | `#665C54` | 5.7:1 |
| `Accent` | `#8F3F71` | 5.9:1 |
| `Success` | `#5E6B0B` | 5.2:1 |
| `Warning` | `#8A5A00` | 5.2:1 |
| `Failure` | `#9D0006` | 7.6:1 |
| `Info` | `#0B6378` | 6.0:1 |
| `Link` | `#0B6378` (underlined) | 6.0:1 |
| `Tip` | `#3A6F50` | 5.2:1 |

### summer

![Help output in the summer theme](../images/themes/summer.svg)

Light, blue and white with an orange accent. Contrast is against the background `#FFFFFF`.

| Element | Colour | Contrast |
|---|---|---|
| `Header` | `#111111` | 18.9:1 |
| `Literal` | `#285DAB` | 6.5:1 |
| `Placeholder` | `#1E4A8C` | 8.7:1 |
| `Muted` | `#666666` | 5.7:1 |
| `Accent` | `#B84E00` | 5.1:1 |
| `Success` | `#007A00` | 5.5:1 |
| `Warning` | `#9A5B00` | 5.4:1 |
| `Failure` | `#D90000` | 5.3:1 |
| `Info` | `#285DAB` | 6.5:1 |
| `Link` | `#285DAB` (underlined) | 6.5:1 |
| `Tip` | `#0B6378` | 6.8:1 |

## FIGlet banners

Each built-in theme has a FIGlet font whose style fits its character, so a banner's shape matches its colours. `Figlet.forTheme theme` finds the font by the theme's name and `Figlet.renderThemed theme level text` draws it in the theme's `Header` colour (without the header's underline); `FigletStyle.themedGradient` fades to `Accent`. A custom theme gets `standard`, or any font passed to `Figlet.renderThemedWith`. The banner colour reaches 4.5:1 against the theme's background, which a test checks. The previews are generated by `scripts/gen-theme-docs.fsx`; see the [FIGlet reference](figlet.md) and [Draw a banner](../how-to/banners.md).

### default: `standard`

```
 _____ _
|  ___| | __ _ _ __
| |_  | |/ _` | '_ \
|  _| | | (_| | |_) |
|_|   |_|\__,_| .__/
              |_|
```

Bold, in the terminal's own colours.

### cyberpunk: `digital`

![FIGlet banner in the cyberpunk theme](../images/themes/cyberpunk-figlet.svg)

Letters `#C0CAF5` (`Header`, 10.6:1), gradient end `#7DCFFF` (`Accent`, 10.0:1), against `#1A1B26`. At 16 colours: `BrightWhite`.

### winter: `big`

![FIGlet banner in the winter theme](../images/themes/winter-figlet.svg)

Letters `#ECEFF4` (`Header`, 10.8:1), gradient end `#BE9DB8` (`Accent`, 5.2:1), against `#2E3440`. At 16 colours: `BrightWhite`.

### vampire: `lean`

![FIGlet banner in the vampire theme](../images/themes/vampire-figlet.svg)

Letters `#F8F8F2` (`Header`, 13.4:1), gradient end `#BD93F9` (`Accent`, 5.9:1), against `#282A36`. At 16 colours: `BrightWhite`.

### coffee: `script`

![FIGlet banner in the coffee theme](../images/themes/coffee-figlet.svg)

Letters `#4C3A2E` (`Header`, 9.8:1), gradient end `#8A3FA0` (`Accent`, 5.8:1), against `#FBF3E8`. At 16 colours: the terminal's own colour, bold.

### sand: `slant`

![FIGlet banner in the sand theme](../images/themes/sand-figlet.svg)

Letters `#3B4A4F` (`Header`, 8.5:1), gradient end `#8A3B8F` (`Accent`, 6.3:1), against `#FDF6E3`. At 16 colours: the terminal's own colour, bold.

### harvest: `banner`

![FIGlet banner in the harvest theme](../images/themes/harvest-figlet.svg)

Letters `#3C3836` (`Header`, 10.2:1), gradient end `#8F3F71` (`Accent`, 5.9:1), against `#FBF1C7`. At 16 colours: the terminal's own colour, bold.

### summer: `small`

![FIGlet banner in the summer theme](../images/themes/summer-figlet.svg)

Letters `#111111` (`Header`, 18.9:1), gradient end `#B84E00` (`Accent`, 5.1:1), against `#FFFFFF`. At 16 colours: the terminal's own colour, bold.

## Calendars

`Calendar.renderThemed theme level calendar width` draws a month in the theme's own colours, with no per-theme code: the title is `Header` (without its underline), the weekday names, week numbers, days of the neighbouring months and the border are `Muted`, weekends are `Placeholder`, today is `Accent`, a marked day is `Warning`, and ordinary days keep the terminal's own text colour. Today and marked days are also bracketed, `( )` and `[ ]`, so they show without colour. Every colour reaches 4.5:1 against the theme's background and a typical one of its kind, which a test checks. The previews are generated by `scripts/gen-theme-docs.fsx` from the escape codes the library writes; see the [calendar reference](calendar.md) and [Show a calendar](../how-to/calendar.md). Each preview is December 2026 with week numbers, neighbouring days, today (the 5th), a marked day (the 24th) and a rounded border.

### default

```
╭──────────────────────────╮
│      December 2026       │
│ Wk Mo Tu We Th Fr Sa Su  │
│ 49 30  1  2  3  4( 5) 6  │
│ 50  7  8  9 10 11 12 13  │
│ 51 14 15 16 17 18 19 20  │
│ 52 21 22 23[24]25 26 27  │
│ 53 28 29 30 31  1  2  3  │
╰──────────────────────────╯
```

Title bold, weekday names, week numbers, neighbouring days and border dim, weekends and today cyan (today is also `( )`), the marked day yellow, all in the terminal's own colours.

### cyberpunk

![Calendar in the cyberpunk theme](../images/themes/cyberpunk-calendar.svg)

| Part | Element | Colour | Contrast | At 16 colours |
|---|---|---|---|---|
| Title | `Header` | `#C0CAF5` | 10.6:1 | `BrightWhite` |
| Weekday names, week numbers, neighbouring days, border | `Muted` | `#8F9BC7` | 6.3:1 | `BrightBlack` |
| Weekends | `Placeholder` | `#BB9AF7` | 7.4:1 | `BrightMagenta` |
| Today | `Accent` | `#7DCFFF` | 10.0:1 | `BrightCyan` |
| Marked days | `Warning` | `#E0AF68` | 8.5:1 | `BrightYellow` |

### winter

![Calendar in the winter theme](../images/themes/winter-calendar.svg)

| Part | Element | Colour | Contrast | At 16 colours |
|---|---|---|---|---|
| Title | `Header` | `#ECEFF4` | 10.8:1 | `BrightWhite` |
| Weekday names, week numbers, neighbouring days, border | `Muted` | `#9DA9BD` | 5.3:1 | `BrightBlack` |
| Weekends | `Placeholder` | `#8FB4DA` | 5.8:1 | `BrightMagenta` |
| Today | `Accent` | `#BE9DB8` | 5.2:1 | `BrightCyan` |
| Marked days | `Warning` | `#EBCB8B` | 8.0:1 | `BrightYellow` |

### vampire

![Calendar in the vampire theme](../images/themes/vampire-calendar.svg)

| Part | Element | Colour | Contrast | At 16 colours |
|---|---|---|---|---|
| Title | `Header` | `#F8F8F2` | 13.4:1 | `BrightWhite` |
| Weekday names, week numbers, neighbouring days, border | `Muted` | `#A3A8C0` | 6.0:1 | `BrightBlack` |
| Weekends | `Placeholder` | `#8BE9FD` | 10.3:1 | `BrightMagenta` |
| Today | `Accent` | `#BD93F9` | 5.9:1 | `BrightCyan` |
| Marked days | `Warning` | `#F1FA8C` | 12.7:1 | `BrightYellow` |

### coffee

![Calendar in the coffee theme](../images/themes/coffee-calendar.svg)

| Part | Element | Colour | Contrast | At 16 colours |
|---|---|---|---|---|
| Title | `Header` | `#4C3A2E` | 9.8:1 | terminal default |
| Weekday names, week numbers, neighbouring days, border | `Muted` | `#6C5F55` | 5.6:1 | `BrightBlack` |
| Weekends | `Placeholder` | `#4C4F9A` | 6.6:1 | `Magenta` |
| Today | `Accent` | `#8A3FA0` | 5.8:1 | `Cyan` |
| Marked days | `Warning` | `#8A5A00` | 5.4:1 | `Yellow` |

### sand

![Calendar in the sand theme](../images/themes/sand-calendar.svg)

| Part | Element | Colour | Contrast | At 16 colours |
|---|---|---|---|---|
| Title | `Header` | `#3B4A4F` | 8.5:1 | terminal default |
| Weekday names, week numbers, neighbouring days, border | `Muted` | `#55686E` | 5.4:1 | `BrightBlack` |
| Weekends | `Placeholder` | `#2B6AA3` | 5.3:1 | `Magenta` |
| Today | `Accent` | `#8A3B8F` | 6.3:1 | `Cyan` |
| Marked days | `Warning` | `#8A5A00` | 5.5:1 | `Yellow` |

### harvest

![Calendar in the harvest theme](../images/themes/harvest-calendar.svg)

| Part | Element | Colour | Contrast | At 16 colours |
|---|---|---|---|---|
| Title | `Header` | `#3C3836` | 10.2:1 | terminal default |
| Weekday names, week numbers, neighbouring days, border | `Muted` | `#665C54` | 5.7:1 | `BrightBlack` |
| Weekends | `Placeholder` | `#0B6378` | 6.0:1 | `Magenta` |
| Today | `Accent` | `#8F3F71` | 5.9:1 | `Cyan` |
| Marked days | `Warning` | `#8A5A00` | 5.2:1 | `Yellow` |

### summer

![Calendar in the summer theme](../images/themes/summer-calendar.svg)

| Part | Element | Colour | Contrast | At 16 colours |
|---|---|---|---|---|
| Title | `Header` | `#111111` | 18.9:1 | terminal default |
| Weekday names, week numbers, neighbouring days, border | `Muted` | `#666666` | 5.7:1 | `BrightBlack` |
| Weekends | `Placeholder` | `#1E4A8C` | 8.7:1 | `Magenta` |
| Today | `Accent` | `#B84E00` | 5.1:1 | `Cyan` |
| Marked days | `Warning` | `#9A5B00` | 5.4:1 | `Yellow` |

## API

All in `Flap.Console`, pure.

### Types

| Type | Notes |
|---|---|
| `Theme` | Record: `Name`, `Background`, one `Style` per element (`Header`, `Literal`, `Placeholder`, `Muted`, `Accent`, `Success`, `Warning`, `Failure`, `Info`, `Tip`, `Link`) and `Basic: Theme option`, the theme for a 16-colour terminal |
| `ThemeElement` | `Header \| Literal \| Placeholder \| Muted \| Accent \| Success \| Warning \| Failure \| Info \| Tip \| Link`. Used qualified: `ThemeElement.Success` |
| `Background` | `Light \| Dark \| Adaptive`. Used qualified: `Background.Dark` |

### `Theme` functions

| Function | Returns | Notes |
|---|---|---|
| `Theme.defaultTheme` | `Theme` | The 16 standard colours; today's output |
| `Theme.plain` | `Theme` | Styles nothing: what colour off looks like |
| `Theme.cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `summer` | `Theme` | The named themes |
| `Theme.all` / `Theme.names` | `Theme list` / `string list` | `default` first, then the dark themes, then the light ones |
| `Theme.tryFind name` | `Theme option` | Case-insensitive; `None` for an unknown name (and for `plain`) |
| `Theme.elements` | `ThemeElement list` | Every element |
| `Theme.styleOf element theme` | `Style` | The style a theme gives an element |
| `Theme.create name background` | `Theme` | A theme that styles nothing |
| `Theme.withStyle element style theme` | `Theme` | Set one element |
| `Theme.withBasic basic theme` | `Theme` | Set the 16-colour variant |
| `Theme.rename name theme` | `Theme` | |
| `Theme.downgrade level theme` | `Theme` | The theme as a terminal at `level` shows it: `plain` at `NoColour`, `Basic` at `Colour16` (when it has one), colours converted otherwise |
| `Theme.paint level theme element text` | `string` | `text` in the element's style, downgraded to `level`; plain at `NoColour` |
| `Color.contrastRatio a b` / `Color.luminance c` | `float` | WCAG contrast ratio (1 to 21) and relative luminance |

### Where themes are used

| Where | How |
|---|---|
| `App.theme t` / `App.themeFromEnv name` | Help, usage and `error:` / `tip:` in `Flap`. Root command only; the environment variable wins. See the [API reference](api.md#command) |
| `Terminal.withTheme t term` / `Terminal.Theme` | The theme prompts and the driver (`✔`, `✘`) use. `Terminal.system ()` and `stderr ()` use `Theme.defaultTheme` |
| `Table.renderThemed theme level table width` | `Header` for the header row, `Muted` for the borders |
| `Progress.renderThemed theme level bar progress width` | `Accent` for the filled part, `Muted` for the empty part and the brackets |
| `Multi.renderThemed theme level tasks width` / `Multi.finishedLineThemed` | `Success` / `Failure` for finished lines |
| `Ask.look term` / `Ask.defaultLook level` and each prompt's `viewLook` | The `Look` (colour level and theme) a prompt view is drawn with |
