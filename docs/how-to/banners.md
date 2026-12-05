# Draw a banner

A banner is large text built from a FIGlet font. Like the other `Flap.Console` components it is a string made from data and a width, so it goes wherever text goes. The functions are in the [FIGlet reference](../reference/figlet.md).

## Show the app name in the theme's colours

`renderThemed` gives the font of a built-in theme in the theme's own colours. Use the theme and colour level your terminal already has:

```fsharp
open Flap.Console

let term = Terminal.system () |> Terminal.withTheme theme

term.Write(Figlet.renderThemedIn theme term.ColourLevel (term.Width()) "Flap" + "\n")
```

`cyberpunk` draws `digital` in its blue, `vampire` draws `lean` in its white, `harvest` draws `banner` in its brown, and so on. A custom theme, or one that is not built in, gets `standard`. When the output is piped the level is `NoColour` and the banner is plain text.

## Use a font of your own with a theme

`Figlet.forTheme` only knows the built-in themes. For your own theme pass the font yourself:

```fsharp
let font = Figlet.slant   // or a font read with Figlet.parse

Figlet.renderThemedWith font myTheme term.ColourLevel "Flap"
```

## Fit a narrow terminal

`renderIn` wraps between words and then between letters, and never overflows. To keep a name on one line choose a smaller font when the big one does not fit:

```fsharp
let banner width text =
    [ Figlet.standard; Figlet.small; Figlet.mini ]
    |> List.tryFind (fun f -> Block.width (Figlet.render f text) <= width)
    |> Option.defaultValue Figlet.mini
    |> fun f -> Figlet.renderIn f width text
```

If even one letter is wider than the width the line is written as plain text cut with `…`.

## Centre it

```fsharp
let options = FigletOptions.defaults |> FigletOptions.align Centre

Figlet.renderInWith options Figlet.standard width "Flap"
```

## Put it in a panel or above a chart

A banner is a block, so `Panel.contentWith` and `Block.joinV` take it:

```fsharp
let panel =
    Panel.contentWith (fun w -> Figlet.renderThemedIn theme level w "Flap")
    |> Panel.border Border.rounded

Block.joinV Left 1 [ Figlet.renderThemedIn theme level width "Flap"; chart ]
```

## Fade the colour

```fsharp
Figlet.renderStyledIn FigletStyle.themedGradient theme level (Figlet.forTheme theme) width "Flap"
```

The letters fade from the theme's `Header` colour at the top to its `Accent` at the bottom. On a 16-colour terminal the banner is one colour.

## Change how letters meet

```fsharp
Figlet.renderWith (FigletOptions.defaults |> FigletOptions.fullWidth) Figlet.standard "Flap"
```

`fullWidth`, `fitting` and `smushing` override the font's own layout. See [Layout modes](../reference/figlet.md#layout-modes).

## Keep logs ASCII

The output of the bundled fonts is ASCII. For a font read from a file that might not be, add `FigletOptions.ascii`, which swaps in `standard`:

```fsharp
Figlet.renderWith (FigletOptions.defaults |> FigletOptions.ascii) font "Flap"
```

## Read a font from a file

`Figlet.parse` takes the text, so reading the file is yours to do:

```fsharp
match Figlet.parse (System.IO.File.ReadAllText "doom.flf") with
| Ok font -> Figlet.render font "Flap"
| Error message -> eprintfn "%s" message
```

## Related

- [FIGlet reference](../reference/figlet.md)
- [Themes](../reference/themes.md)
- [Draw charts and highlight JSON](charts.md)
