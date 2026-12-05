# Compose layouts

Panels, trees, dividers, lists and tables are all functions from data and a width to a string, so you build bigger output by putting one inside another. This page shows the patterns. The full list of functions is in the [Layout reference](../reference/layout.md).

## Put a tree in a titled panel

A panel's content can be a function of the width it has, so the tree is drawn for the space inside the box:

```fsharp
open Flap.Console

let deps =
    Tree.node "Flap 0.0.2"
        [ Tree.node "Flap.Console 0.0.2" [ Tree.leaf "Width"; Tree.leaf "Table" ]
          Tree.leaf "Flexi.Json 0.2.1"
          Tree.leaf "Flexi.Yaml 0.2.1" ]

Panel.contentWith (fun w -> Tree.render deps w)
|> Panel.title "Dependencies"
|> Panel.subtitle "4 packages" |> Panel.subtitleAlign Right
|> Panel.border Border.rounded
|> Panel.padding 1 2
|> fun p -> Panel.render p 40
```

```
╭─ Dependencies ───────────╮
│                          │
│  Flap 0.0.2              │
│  ├── Flap.Console 0.0.2  │
│  │   ├── Width           │
│  │   └── Table           │
│  ├── Flexi.Json 0.2.1    │
│  └── Flexi.Yaml 0.2.1    │
│                          │
╰───────────── 4 packages ─╯
```

If you pass a string instead (`Panel.create (Tree.render deps 30)`) the panel wraps it like any text, which breaks guides on a narrow terminal. Use `contentWith` for anything that draws itself to a width.

## Nest panels, tables and lists

Any renderer works as content: a table (`Table.render table w`), another panel, a list (`Bullets.render items w`).

```
┌─ outer ─────┐
│ ╭─ inner ─╮ │
│ │ inner   │ │
│ ╰─────────╯ │
└─────────────┘
```

## Side by side, and stacked

`Block.joinH` puts blocks next to each other (shorter ones padded, aligned top, middle or bottom) and `Block.joinV` stacks them. Render each piece at the width you want it to have:

```fsharp
let left = Panel.contentWith (fun w -> Tree.render deps w) |> Panel.title "Dependencies" |> Panel.border Border.rounded
let right = Panel.contentWith (fun w -> Bullets.render (Bullets.ofStrings [ "restore"; "build"; "test" ]) w) |> Panel.title "Steps" |> Panel.border Border.rounded

Block.joinV Left 1
    [ Divider.render (Divider.titled "Report" |> Divider.border Border.double) 54
      Block.joinH Top 2 [ Panel.render left 34; Panel.render right 16 ] ]
```

```
═ Report ═════════════════════════════════════════════

╭─ Dependencies ─────────╮  ╭─ Steps ───╮
│ Flap 0.0.2             │  │ • restore │
│ ├── Flap.Console 0.0.2 │  │ • build   │
│ │   ├── Width          │  │ • test    │
│ │   └── Table          │  ╰───────────╯
│ ├── Flexi.Json 0.2.1   │
│ └── Flexi.Yaml 0.2.1   │
╰────────────────────────╯
```

For text in columns, `Block.columns [ 14; 16 ] 3 [ a; b ]` wraps each block to its column width first.

## Fit the terminal

Take the width from the terminal and share it out. `term.Width ()` comes from `Terminal.system ()`; in tests pass a number:

```fsharp
let width = min 100 (term.Width ())
let colWidth = (width - 2) / 2
Block.joinH Top 2 [ Panel.render left colWidth; Panel.render right colWidth ]
```

## Colour and themes

Give a panel, tree, divider or list a theme with its `renderThemed`, or choose each part with a style:

```fsharp
let style = PanelStyle.empty |> PanelStyle.frame (TableLook.Themed ThemeElement.Accent) |> PanelStyle.heading (TableLook.Fixed(Style.empty |> Style.bold))
Panel.renderStyled style Theme.winter term.ColourLevel panel 40
```

Content keeps its own styling. To colour pieces of a label, build it with [markup](markup.md) (`Markup.render`) first. Widths are measured without the escape codes, so everything still lines up, and at `NoColour` the output has no escape codes at all.

## ASCII for logs and pipes

Each component has an ASCII form: `Panel.ascii`, `TreeOptions.ascii`, `Divider.ascii` and `BulletOptions.ascii`. Choose them when the output is not a terminal, or from a flag:

```fsharp
let ascii = not (Terminal.isOutputTty ()) || Matches.flag "ascii" m
let panel = if ascii then Panel.ascii panel else panel
```

## Related

- [Layout reference](../reference/layout.md)
- [Print a table](tables.md) and [Style and export tables](style-and-export-tables.md)
- [Themes](themes.md)
