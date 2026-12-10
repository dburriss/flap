# How to theme console output

A `Theme` is a style for each element of console output: headings, flags, placeholders, errors and so on. Pick a named theme, build your own, or let your users choose. Themes live in `Flap.Console` (pure, Native AOT and Fable compatible); `Flap` uses them for help and errors. For every element and every named theme see the [Themes reference](../reference/themes.md).

```
dotnet add package Flap.Console
```

## Colour help and errors with a theme

Give the app a theme (`App.theme`). Subcommands show their help in it too:

```fsharp
open Flap
open Flap.Console

Command.create "app"
|> App.ofCommand
|> App.theme Theme.winter
|> App.parse (List.ofArray argv)
```

The theme styles headings (`Usage:`, `Options:`), flags and commands, `<PLACEHOLDERS>`, the `error:` prefix and `tip:`. Without `App.theme`, output is exactly what it has always been (`Theme.defaultTheme`).

A theme only takes effect where colour does: it is off for pipes, `NO_COLOR` and `TERM=dumb`, and `App.colour ColourChoice.Never` turns it off (see [Customize help](customize-help.md#colour)). On a terminal with fewer colours the theme is converted for you: 256 colours, or the theme's own 16-colour variant.

## Pick a theme by name

Named themes are `cyberpunk`, `winter` and `vampire` for dark terminals, `coffee`, `sand`, `harvest` and `summer` for light ones, and `default`, which uses the terminal's own palette. Look one up with `Theme.tryFind` (case-insensitive); `Theme.names` lists them and `Theme.all` has the themes themselves, each with its `Name` and `Background` (`Light`, `Dark` or `Adaptive`):

```fsharp
match Theme.tryFind "Winter" with
| Some theme -> cmd |> App.ofCommand |> App.theme theme
| None -> cmd
```

Choose for a light or dark terminal with the `Background` of each theme:

```fsharp
let darkOnes = Theme.all |> List.filter (fun t -> t.Background = Background.Dark)
```

Flap does not detect whether the terminal is light or dark (`COLORFGBG` and the OSC 11 query are out of scope). If you detect it yourself, choose between two themes before calling `App.theme`, for example `Theme.coffee` on a light background and `Theme.cyberpunk` on a dark one.

## Let your users choose

Name an environment variable with `App.themeFromEnv`:

```fsharp
cmd
|> App.ofCommand
|> App.theme Theme.defaultTheme      // used when the variable is not set
|> App.themeFromEnv "MYAPP_THEME"    // MYAPP_THEME=winter
```

The variable wins over `App.theme`; a name that is not a theme is ignored.

To let users pick it with an option, define the option and name it with `App.themeFlag`. Flap looks for the option on the command line before parsing, so help and errors of the same run use it too; it wins over the environment variable and `App.theme`. `samples/Flap.Sample` does this:

```fsharp
let theme =
    Arg.create "theme" |> Arg.long "theme" |> Arg.valueName "NAME"
    |> Arg.possibleValues Theme.names |> Arg.ignoreCase |> Arg.global'

cmd
|> Command.arg theme
|> App.ofCommand
|> App.themeFlag "theme"              // --theme winter, also for help and errors
|> App.themeFromEnv "MYAPP_THEME"     // used when the option is not given
```

The scan reads the option's long names (and `--name=value`) up to a `--`; the last use wins and a name that is not a theme is left to the parser, which rejects it when `possibleValues` is set. `App.check` reports an id that is not an option of the root command. A handler gets the result in `Context.Theme`, and `Context.Look` (colour level, theme and glyphs) for the components of a full-screen UI.

## Make your own theme

From scratch, starting from a theme that styles nothing and setting the elements you want:

```fsharp
let orange = Style.empty |> Style.fg (Rgb(255uy, 136uy, 0uy))

let mine =
    Theme.create "mine" Background.Dark
    |> Theme.withStyle ThemeElement.Header (Style.empty |> Style.bold |> Style.fg Color.BrightWhite)
    |> Theme.withStyle ThemeElement.Literal orange
    |> Theme.withStyle ThemeElement.Failure (Style.empty |> Style.fg Color.BrightRed)
```

Elements you leave out are plain. Or take a named theme and override some elements with a record copy:

```fsharp
let mine = { Theme.winter with Literal = orange } |> Theme.rename "winter-orange"
```

A custom theme with `Rgb` colours is converted to the nearest 16 colours on a 16-colour terminal, which can lose contrast. Give it its own 16-colour variant:

```fsharp
let basic = Theme.create "mine-basic" Background.Dark |> Theme.withStyle ThemeElement.Literal (Style.empty |> Style.fg Color.BrightYellow)
let mine' = mine |> Theme.withBasic basic
```

### Check the contrast

Body text should reach a 4.5:1 contrast ratio (WCAG AA) against the background. `Color.contrastRatio` computes it:

```fsharp
let background = Rgb(30uy, 30uy, 30uy)
let ratio = Color.contrastRatio (Rgb(255uy, 136uy, 0uy)) background   // 7.0
```

Use an explicit colour for muted text, not `Style.dim`: dim depends on the terminal, so its contrast cannot be checked.

## Use a theme in your own output

Prompts, spinners and progress take the theme from the `Terminal` they draw on:

```fsharp
let status = Terminal.stderr () |> Terminal.withTheme Theme.winter

let env = Ask.env status (TerminalInput.system ())                   // prompts in winter
Driver.run status Spinner.dots "Working" (fun () -> work ())          // ✔ and ✘ in winter
```

Tables and progress bars have themed versions that take the theme and the colour level; the existing `render` functions are unchanged:

```fsharp
let level = Terminal.colourLevel ()
printfn "%s" (Table.renderThemed Theme.winter level table width)                          // header and borders
printfn "%s" (Progress.renderThemed Theme.winter level bar 0.4 width)                     // filled and empty parts
```

To style your own text with an element, use `Theme.paint level theme element text`. It converts the theme to `level` first, so the text is plain at `NoColour`:

```fsharp
printfn "%s" (Theme.paint level Theme.winter ThemeElement.Success "done")
```
