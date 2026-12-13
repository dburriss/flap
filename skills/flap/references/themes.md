# Themes reference

A `Theme` (in `Flap.Console`) is one `Style` per element of console output. Contents: elements · named themes · applying a theme · letting users choose · custom themes · using a theme in your own output.

## Elements
| Element | Used for |
|---|---|
| `Header` | section headings: `Usage:`, `Options:`, `Commands:` |
| `Literal` | flags, commands, subcommands (`--name`, `build`) |
| `Placeholder` | value names and `[OPTIONS]` (`<FILE>`) |
| `Muted` | notes: `[default: ..]`, `[env: ..]`, hints, a prompt's `›` |
| `Accent` | a prompt's `?`, an answer, the selected row, today in a calendar |
| `Success` / `Warning` / `Failure` | `✔` / care needed / `error:` and `✘` |
| `Info` / `Tip` / `Link` | neutral info / `tip:` / hyperlinks |

Callers add attributes on top (`error:` is `Failure` made bold). `Theme.plain` styles nothing.

## Named themes
`Theme.all`, `Theme.names`, `Theme.tryFind "winter"` (case-insensitive; `None` for unknown). Every colour of every named theme reaches WCAG AA contrast (4.5:1) against its own background and a typical background of its kind. On a 256-colour terminal colours snap to the nearest palette entry; on a 16-colour terminal each theme uses its own `Basic` variant; with no colour everything is plain.

| Name | Background | Look |
|---|---|---|
| `default` | Adaptive | the terminal's own 16 colours (what Flap always drew); no background of its own |
| `cyberpunk` | Dark | deep navy; blue literals, violet placeholders, cyan accent |
| `winter` | Dark | slate blue-grey; icy cyan literals, soft mauve accent |
| `vampire` | Dark | dark purple; pink literals, cyan placeholders, purple accent |
| `coffee` | Light | warm cream; brown literals, indigo placeholders, plum accent |
| `sand` | Light | pale parchment; teal literals, blue placeholders, magenta accent |
| `harvest` | Light | soft yellow cream; olive literals, deep teal placeholders, plum accent |
| `smiley` | Light | white; blue literals, orange placeholders and accent |

Each built-in theme also has a matching FIGlet font for banners: `Figlet.forTheme theme`, `Figlet.renderThemed theme level text`. Describe themes to users by their colours, as above.

Flap does not detect a light or dark terminal. If you detect it, choose between e.g. `Theme.coffee` and `Theme.cyberpunk` yourself. Filter by `t.Background = Background.Dark | Light | Adaptive`.

## Apply a theme to help and errors
```fsharp
open Flap
open Flap.Console
Command.create "app" |> App.ofCommand |> App.theme Theme.winter |> App.run argv
```
It styles headings, flags, placeholders, `error:` and `tip:`, including subcommand help. It takes effect only where colour does (off for pipes, `NO_COLOR`, `TERM=dumb`, `App.colour ColourChoice.Never`). Without `App.theme` output is the unthemed default.

## Let users choose
```fsharp
let theme = Arg.create "theme" |> Arg.long "theme" |> Arg.valueName "NAME"
            |> Arg.possibleValues Theme.names |> Arg.ignoreCase |> Arg.global'
cmd |> Command.arg theme |> App.ofCommand
|> App.theme Theme.defaultTheme       // fallback
|> App.themeFromEnv "MYAPP_THEME"     // env var; wins over App.theme; unknown name ignored
|> App.themeFlag "theme"              // --theme winter; wins over env; help and errors of the same run follow it
```
`App.themeFlag` reads the option from argv before parsing; `App.check` reports an id that is not a root option. Handlers get the result in `Context.Theme` and `Context.Look` (colour level, theme, glyphs).

## Custom themes
```fsharp
let orange = Style.empty |> Style.fg (Rgb(255uy, 136uy, 0uy))
let mine =
    Theme.create "mine" Background.Dark                  // everything plain until set
    |> Theme.withStyle ThemeElement.Header (Style.empty |> Style.bold |> Style.fg Color.BrightWhite)
    |> Theme.withStyle ThemeElement.Literal orange
// or start from one:  { Theme.winter with Literal = orange } |> Theme.rename "winter-orange"
// own 16-colour variant (Rgb colours otherwise downgrade and can lose contrast):
let mine' = mine |> Theme.withBasic (Theme.create "mine-basic" Background.Dark |> Theme.withStyle ThemeElement.Literal (Style.empty |> Style.fg Color.BrightYellow))
```
Check contrast with `Color.contrastRatio fg bg` (aim for 4.5 or more). Use an explicit grey for muted text, not `Style.dim`: dim depends on the terminal, so its contrast cannot be checked.

## Use a theme in your own output
```fsharp
let status = Terminal.stderr () |> Terminal.withTheme Theme.winter
let env = Ask.env status (TerminalInput.system ())        // prompts themed
Driver.run status Spinner.dots "Working" work             // ✔ ✘ themed
let level = Terminal.colourLevel ()
Table.renderThemed Theme.winter level table width         // header Header, borders Muted
Progress.renderThemed Theme.winter level bar 0.4 width    // filled Accent, empty Muted
Theme.paint level Theme.winter ThemeElement.Success "done"  // any text in an element's style
```
Other themed renderers: `Panel`, `Tree`, `Divider`, `Bullets`, `BarChart`, `Breakdown`, `Sparkline`, `JsonHighlight`, `YamlHighlight`, `Calendar.renderThemed`, `Multi.renderThemed`.
