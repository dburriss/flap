# How to colour console output

`Flap.Console` is a separate package with no dependency on `Flap`. (`Flap` uses it for coloured help; see [Customize help](customize-help.md#colour).) The styling layer is pure (no console I/O) and works under Native AOT and Fable.

```
dotnet add package Flap.Console
```

To colour whole programs consistently (help, errors, prompts, tables, progress), see [How to theme console output](themes.md).

## Style text

Build a `Style` in a pipeline and render it:

```fsharp
open Flap.Console

let warning =
    Style.empty
    |> Style.bold
    |> Style.fg Color.Yellow

printfn "%s" (Style.render warning "careful")
```

Colours are the 8 standard ones (`Black`, `Red`, ... `White`), their `Bright*` variants, `Ansi256 n` (the 256-colour palette) and `Rgb(r, g, b)`. Use `Style.bg` for a background. Attributes: `Style.bold`, `dim`, `italic`, `underline`, `inverse`, `strikethrough` (and `blink`, `hidden`, `overline`, which not every terminal supports).

`Style.render` always ends styled text with a reset (`ESC[0m`). It returns the input unchanged for an empty style or an empty string.

To read a colour from user input or config, use `Color.tryParse` (or `tryHex` / `tryName`):

```fsharp
match Color.tryParse "#ff8800" with
| Some c -> Style.empty |> Style.fg c
| None -> Style.empty
```

Styles nest: the outer style continues after an inner one ends.

```fsharp
Paint.red ("error: " + Paint.bold "disk" + " is full")   // " is full" is still red
```

For quick one-offs, `Paint` has `string -> string` helpers:

```fsharp
printfn "%s" (Paint.red "error")
printfn "%s" (Paint.bold "title")
```

## Respect `NO_COLOR`, pipes and dumb terminals

`Style.render` and `Paint` always emit ANSI codes. To get clean output when piped to a file, decide once whether colour is wanted and use `Style.renderIf`:

```fsharp
let colour = Terminal.supportsColour ()   // .NET only: reads Console.IsOutputRedirected, NO_COLOR, TERM

printfn "%s" (Style.renderIf colour warning "careful")   // plain text when colour is false
```

`Terminal.supportsColour` is a thin wrapper over the pure `Capability.colourLevel env isTty`, which looks variables up through the `env` function you give it. In order of precedence:

1. `NO_COLOR` set to a non-empty value: no colour (it wins over everything below).
2. `FORCE_COLOR`: `0` or `false` turns colour off; `1`, `2` and `3` force 16, 256 and true colour; anything else (empty, `true`) forces colour at the detected level.
3. `CLICOLOR_FORCE` set to anything but empty or `0`: force colour at the detected level.
4. `CLICOLOR=0`: no colour.
5. Output is not a terminal, or `TERM` is `dumb`: no colour.

Otherwise the level is detected: true colour for `COLORTERM=truecolor` or `24bit`, `WT_SESSION` (Windows Terminal), `TERM=*-direct`, `GITHUB_ACTIONS`, `ConEmuANSI=ON` and some `TERM_PROGRAM`s (iTerm, VS Code, WezTerm, Hyper); 256 colours for `TERM=*256color` and Apple Terminal; 16 colours otherwise.

Under Fable the `Terminal` functions are not available (the `Terminal` record type is); read your platform's equivalents and call `Capability.colourLevel` yourself.

### Honour a `--no-color` option

Detection reads only the environment, so `App.colour ColourChoice.Never` and a `--no-color` flag change the help and error output but not a terminal you build yourself. Force the level on that terminal: `Terminal.stderr () |> Terminal.withColour NoColour` makes spinners, progress bars and prompts plain, and sets `SupportsColour` to match.

## Print without checking colour support yourself

`Terminal.print` and `Terminal.println` take a `Terminal`, a style and text. They write plain text when the terminal does not support colour (piped, `NO_COLOR`, `TERM=dumb`) and downgrade colours to the terminal's level otherwise:

```fsharp
let term = Terminal.system ()

Terminal.println term warning "careful"           // coloured on a terminal, plain when piped
Terminal.print term (Style.empty |> Style.fg Red) "error: "
```

Use `Terminal.stderr ()` for status or error output. They work with any `Terminal` record, including a fake one in tests, and compile under Fable.

## Match the terminal's colour depth

`Style.render` emits colours exactly as given. To downgrade them to what the terminal can show (true colour to 256 to 16), render with the detected level:

```fsharp
let level = Terminal.colourLevel ()   // NoColour | Colour16 | Colour256 | TrueColour

let orange = Style.empty |> Style.fg (Rgb(255uy, 136uy, 0uy))
printfn "%s" (Style.renderAt level orange "warm")
```

`Style.renderAt NoColour` returns plain text, like `renderIf false`. `Color.downgrade level colour` does the same for a single colour (`None` at `NoColour`). RGB maps to the nearest entry of the xterm 256 palette (colour cube or grey ramp) or the nearest of the 16 standard colours; palette indices 0 to 15 map straight to the standard colours.
