# How to colour console output

`Flap.Console` is a separate package with no dependency on `Flap`. (`Flap` uses it for coloured help; see [Customize help](customize-help.md#colour).) The styling layer is pure (no console I/O) and works under Native AOT and Fable.

```
dotnet add package Flap.Console
```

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

`Terminal.supportsColour` is a thin wrapper over the pure `Capability.supportsColour isTty noColor term`, which is false when:

- output is not a terminal,
- `NO_COLOR` is set to a non-empty value, or
- `TERM` is `dumb`.

Under Fable the `Terminal` functions are not available (the `Terminal` record type is); read your platform's equivalents and call `Capability.supportsColour` yourself.
