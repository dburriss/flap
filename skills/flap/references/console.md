# Flap.Console reference

`dotnet add package Flap.Console`. Namespace `Flap.Console`. No dependency on `Flap`; Native AOT and Fable friendly (only `Driver`, `Terminal.system`/`stderr`, `TerminalInput.system`, `Ask.system`/`editor` are .NET only). Almost everything is **pure: data in, string out, width passed in**. You print the result. Contents: Style and colour · Markup · Terminal · Tables · Layout · Charts · Banners · Calendars · Prompts · Spinners and progress · Links, symbols, width · Export · Rules of thumb.

## Style and colour
```fsharp
open Flap.Console
let warn = Style.empty |> Style.bold |> Style.fg Color.Yellow
Style.render warn "careful"          // always emits ANSI
Style.renderAt level warn "careful"  // downgraded to the ColourLevel; plain at NoColour
Paint.red "error"                    // quick string -> string; also bold, underline, dim, italic, ...
```
`Color`: `Black Red Green Yellow Blue Magenta Cyan White`, `Bright*`, `Ansi256 n`, `Rgb(r,g,b)`; parse with `Color.tryParse "#ff8800"`. `ColourLevel`: `NoColour | Colour16 | Colour256 | TrueColour`. Decide colour once: `Terminal.colourLevel ()` (.NET, reads TTY/`NO_COLOR`/`TERM`/`FORCE_COLOR`), or the pure `Capability.colourLevel env isTty`. `Color.contrastRatio a b` for WCAG checks.

## Markup
`Markup.render level "[bold red]Error:[/] file [underline]x[/] not found"`; nesting works, `[link=https://x]text[/]`, `[icon=success]`. Escape untrusted text with `Markup.escape` (`[` becomes `[[`). `Markup.parse` is lenient (never throws); `tryParse` is strict. `Markup.strip`, `width`, `wrap level width text`. With a terminal: `Terminal.markup term text`, `Terminal.printlnMarkup term text`.

## Terminal (a record of functions, fakeable)
Fields: `Write`, `Width`, `IsTty`, `SupportsColour`, `ColourLevel`, `Links`, `Glyphs`, `Theme`. `Terminal.system ()` (stdout, for data), `Terminal.stderr ()` (for spinners, progress, prompts). `Terminal.print/println term style text`, `Terminal.withTheme t term`, `withLinks`, `withGlyphs`, `withSize`, `Terminal.size term`. Fake one in tests with a record whose `Write` appends to a `StringBuilder`.

## Tables
```fsharp
Table.empty
|> Table.column "Name" |> Table.column "Size" |> Table.alignAs 1 Right
|> Table.row [ "flap"; "412 KiB" ]
|> Table.border Border.rounded           // also heavy double minimal horizontal markdown Ascii NoBorder
|> fun t -> Table.render t width         // or Table.renderThemed theme level t width
```
Per column: `maxWidth`, `minWidth`, `wrapCol` (wrap instead of truncate with `…`). Also `noHeader`, title, caption, footer, row separators, expand, padding, per-cell styles via `Table.renderStyled`. Export the same table as data: `Output.render format width table` with `OutputFormat` `Table | Json | Yaml | Csv | Tsv | Markdown`, and wire the `--output` option with `Arg.typedWith Output.parser`; `Table.key` names JSON/YAML keys.

## Layout (all pure)
- `Panel.create text |> Panel.title "T" |> Panel.border ..`, then `Panel.render panel width`; panels, tables and trees nest.
- `Tree.node "root" [ Tree.leaf "a" ]`, `Tree.ofRecursive`, `Tree.ofFlat id parent label items`, `Tree.render`; collapsed nodes `▸`, expanded `▾`.
- `Divider.render (Divider.titled "Section") width`; `Bullets.ofStrings`, numbered and nested lists (`BulletOptions.numbered`).
- `Block.joinH` / `joinV` / `columns` / `grid` / `gridCells` (spans) / `fit` / `indent` / `margin` put blocks side by side or stacked.
- `Region`: split a width (and height) into named regions: `Region.row gap [ Region.leaf "nav" (RegionSize.Fixed 20) draw; Region.leaf "main" RegionSize.Fill draw ]` (`draw: int -> string` gets the width), `Region.render region width`; sizes `RegionSize.Fixed n | Ratio weight | Fill`.

## Charts and JSON
`BarChart.create [ "a", 3.0; ... ]` (`vertical`, `max`, `format`, `ascii`), `Breakdown.create items` (stacked bar plus legend, segments always add up to the width), `Sparkline.create values`, each with `render` and `renderThemed`. `JsonHighlight.renderThemed`, `JsonHighlight.pretty indent json` (lenient: invalid JSON comes back unchanged apart from colour).

## Banners and calendars
`Figlet.render font text`, `Figlet.renderIn font width text` (wraps), `Figlet.renderThemed theme level text` (the theme's own font, `FigletStyle.themedGradient` fades to Accent); fonts `standard small mini digital lean big script slant banner`. `Calendar.render (Calendar.month 2026 12) width`, `renderYear`, `mark`, `weekNumbers`, `Calendar.renderThemed theme level`; dates are the hand-written `CalendarDate` (years 1 to 9999, no `DateTime`).

## Prompts (`Ask`, draw on stderr, never hang without a terminal)
```fsharp
let env = Ask.system ()           // .NET; Ask.env terminal input for tests
Ask.text env (Ask.Text.config "Name?" |> Ask.Text.withDefault "world")     // Result<string, PromptError>
Ask.confirm env (Ask.Confirm.config "Continue?" true)
Ask.select env (Ask.Select.config "Pick" id [ "a"; "b" ])                   // arrows, paging, type to filter
Ask.multiSelect env (Ask.MultiSelect.config "Pick" id items)
Ask.password env (Ask.Password.config "Token" |> Ask.Password.withConfirm)
Ask.ifMissing (Matches.tryString "name" m) (fun () -> Ask.text env cfg)    // flag or prompt
```
Non-interactive policy (`Ask.withNonInteractive UseDefault | Fail | Ask`) decides what happens in pipes and CI (`CI` env var). Prompts are pure state machines (`init`, `update`, `view`), so test them with `TerminalInput.scripted isTty keys lines`. `PromptError`: `Cancelled | EndOfInput | NotInteractive | EditorFailed`.

## Spinners and progress
- `Driver.run (Terminal.stderr ()) Spinner.dots "Working" (fun () -> work ())`: spinner on a TTY, plain `message...` / `done:` lines otherwise; `Driver.start/update/succeed/fail` for manual control. Spinners: `dots line arrow ascii dots2 bounce star moon ...` (`Spinner.all`).
- Bars: `Progress.bar |> Progress.withLabel "x"`, `Progress.render bar 0.4 width`; report with `Driver.progress term bar` (a `float -> unit`).
- Rich lines: `Line.ofTemplate "{msg} {bar} {pos}/{len} {eta}"`, `Format.bytes`, `Format.eta`.
- Several at once: `use g = Driver.group term`, `Driver.addBar g "msg" len`, `incBy h 1`, `finish h "done"`, `Driver.println g "log"` (line above the block). Wrap a sequence: `items |> Driver.track term "Copying"`.
- Everything draws to stderr so piped stdout stays clean.

## Links, symbols, width
`Terminal.link term url text` (OSC 8 when supported, `text (url)` otherwise). `Symbols.glyph glyphs Symbol` (`✔ ✘ ⚠ ℹ → …` with ASCII fallbacks); `forGlyphs` variants of tables/panels/trees/spinners give ASCII borders for `GlyphSet.Ascii`. `Width.display` (measure), `truncate`, `wrap`, `pad`, `stripAnsi`, `graphemes` work by grapheme cluster (ZWJ emoji, flags, combining marks, wide CJK) and ignore ANSI codes; use them instead of `String.Length`.

## Export
`Recording.capture term` records writes; `Recording.plain` / `html` / `htmlPage` export them. `Ansi.toHtml options text` and `Ansi.toPlain text` convert any rendered string.

## Rules of thumb
- Pass the width in (`Terminal.size term` or a fixed number in tests); renderers never read the console.
- Each `renderThemed`/`renderStyled` equals the plain output at `NoColour`, so tests can run without colour.
- Put data on stdout, decoration and progress on stderr.
