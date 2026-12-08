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

For text in columns, `Block.columns [ 14; 16 ] 3 [ a; b ]` wraps each block to its column width first. To share a width without doing the sums yourself, use a grid or regions (next).

## Flow blocks into a grid

When there are more blocks than fit on a line (status cards, a gallery of panels), let `Block.grid` choose the columns from the width. Draw each cell at the width you want it to have, then pass the strings in:

```fsharp
let card (title, body) = Panel.create body |> Panel.title title |> Panel.expand |> Panel.border Border.rounded |> fun p -> Panel.render p 13

Block.grid (GridOptions.defaults |> GridOptions.fill) (services |> List.map card) (min 100 (term.Width ()))
```

With 41 columns that is three columns of 13 and a gap of 1; with 27 it is two, and below 27 it is one. `GridOptions.columns 3` fixes the count instead, `maxColumns` caps it and `content` sizes each column to its own widest block. A cell wider than its column is wrapped (or cut, with `noWrap`), so the grid never overflows.

To put a header across the grid, spans do it. `Block.fullRow` takes a whole row and `Block.span n` covers `n` columns:

```fsharp
let cells = Block.fullRow header :: (services |> List.map (card >> Block.cell))
Block.gridCells (GridOptions.defaults |> GridOptions.columns 3 |> GridOptions.fill) cells 29
```

```
═════════ Services ══════════
╭─ api ─╮ ╭─ web ─╮ ╭─ db ──╮
│ up    │ │ up    │ │ down  │
╰───────╯ ╰───────╯ ╰───────╯
╭─ log ─╮
│ ok    │
╰───────╯
```

## Divide the screen into regions

A grid repeats one kind of cell. For a screen with different parts (a header, a sidebar, a main area, a footer), describe the regions and give each a size, then draw them for the width. A region is a name, a size and a function from the width it gets to a string, so a panel, tree or table is drawn to fit:

```fsharp
let layout =
    Region.column 0 [
        Region.leaf "header" (RegionSize.Fixed 3) (fun w -> Panel.create "Flap dashboard" |> Panel.expand |> Panel.border Border.rounded |> fun p -> Panel.render p w)
        Region.row 1 [
            Region.leaf "side" (RegionSize.Fixed 14) (fun w -> sidebar w)
            Region.leaf "main" RegionSize.Fill (fun w -> main w) ]
        Region.leaf "footer" (RegionSize.Fixed 1) (fun _ -> "v1.4.0  ·  last run 12:04") ]

Region.render layout (term.Width ())
```

```
╭──────────────────────────────────────────╮
│ Flap dashboard                           │
╰──────────────────────────────────────────╯
┌─ Menu ─────┐ ┌─ Main ────────────────────┐
│ Overview   │ │ Build 42 passed           │
│ Builds     │ │ 3 warnings                │
│ Tests      │ │ Deployed to staging       │
└────────────┘ └───────────────────────────┘
v1.4.0  ·  last run 12:04
```

`Fixed n` is exactly `n` columns (or lines, in a column), `Ratio w` shares what is left by weight and `Fill` is `Ratio 1`. The shares always add up to the width, so ten columns in three equal parts are 4, 3 and 3. Rows and columns nest to any depth; give a nested one a size with `Region.sized (RegionSize.Ratio 2)`. When the whole thing has a height (a full-screen view), use `Region.renderIn layout width height`: the regions that are not fixed share the height and content is padded or cut to it. `Region.measure` lists each region's width and height without drawing, which is handy in tests.

When a region needs to know how many lines it has, for a scrolling list that keeps its cursor in view, use `Region.leafIn`, whose function takes the width and then the height:

```fsharp
let list (cursor: int) =
    Region.leafIn "list" RegionSize.Fill (fun width height ->
        let start = Viewport.windowStart items.Length height cursor
        items |> List.skip start |> List.truncate height |> String.concat "\n")
```

Under `Region.render` there is no height and the leaf is told `Region.unboundedHeight`, so it draws every row.

A grid is a good region: `Region.leaf "main" RegionSize.Fill (fun w -> Block.grid GridOptions.defaults cards w)` lays the cards out for whatever width the main area ends up with.

## Fit the terminal

Take the width from the terminal and share it out (by hand as here, or let `Block.grid` and `Region` do it). `term.Width ()` comes from `Terminal.system ()`; in tests pass a number:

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
