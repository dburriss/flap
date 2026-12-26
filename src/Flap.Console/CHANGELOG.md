# Flap.Console changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.5.0] - 2026-12-26

### Added

- `Width.sliceColumns start width text`: the columns from `start` for `width`, for scrolling a long line sideways. Colour and hyperlink escapes are kept (a style or link opened before the cut still applies), an image is kept only when it starts inside the columns, and half of a wide character at either edge becomes a space.
- `Width.expandTabs tabWidth text`: tabs replaced by spaces up to the next tab stop, counting display columns (wide characters two, escapes none).

## [0.4.0] - 2026-12-26

### Fixed

- Text holding an image is measured and stripped correctly: `Width` (and everything that measures, pads, truncates or wraps with it) and `Ansi.toPlain` / `Ansi.toHtml` treat DCS strings (sixel images), APC strings (kitty images), SOS and PM as zero-width escapes ended by `ESC \`, instead of counting their payload as text and leaving it behind when stripping.

### Added

- `Ask.usesKeys env`: whether `Ask.run` asks with key presses in this environment (terminals to read and draw on, not CI unless the policy is `NonInteractive.Ask`). A prompt asked that way leaves exactly one line behind, which a caller can erase.
- fzf-style search: `Viewport.searchScore` and `Viewport.search` (space-separated terms that must all match; plain terms fuzzy, `'exact`, `^prefix`, `suffix$`, `^whole$`, `!not`; consecutive characters and word starts score higher), with `Viewport.rank` (sort items by any scorer) and `Viewport.containsScore` (the existing substring rule as a scorer).
- `Ask.Select.withMatcher` and `Ask.MultiSelect.withMatcher` choose how the typed filter matches (`withMatcher Viewport.searchScore` for fzf-style search), and `visible` gives the items in view for a query.
- `Ask.Select.withWrap` and `Ask.MultiSelect.withWrap`: a label too wide for the terminal continues on more lines, indented under its text, instead of being cut with `…`.
- `Viewport.windowLines`: the window of a list whose rows take different numbers of lines (a label that wraps), with at most a page of rows and a budget of lines, the cursor row near the middle and always in view.

### Changed

- `Ask.Select.Config` and `Ask.MultiSelect.Config` have two new fields, `Match` and `Wrap`. Code that builds the record literally (rather than with `config`) must set them: `Match = Viewport.containsScore` and `Wrap = false` keep today's behaviour.
- **Breaking:** `PromptMachine.Update` and `PromptMachine.View` are given the terminal's width and height: `Update: int -> int -> Key -> 'state -> PromptStep` (width, height, key, state) and `View: Look -> int -> int -> 'state -> string list` (look, width, height, state). Asked on a pipe, the height is `Int32.MaxValue`. Only code that builds or wraps a `PromptMachine` by hand is affected: add the parameters (`fun _ _ key state -> ...`, `fun look width _ state -> ...`) and pass them on to a wrapped machine. The prompts' own `update` and `view` functions are unchanged.
- `Ask.Select` and `Ask.MultiSelect` show no more rows than fit on the terminal, so the cursor row always stays on the screen (before, a page taller than the terminal was cut and the cursor could move off it), and PageUp and PageDown move by the rows shown. A question line wider than the terminal takes a row from the page, and with `withWrap` a label takes as many rows as it wraps onto (a cursor label taller than the terminal on its own is cut, ending with `…`). The page follows a resize at the next key press.
- `Terminal.watchResize`, and so the `OnResize` of `Terminal.system ()` and `Terminal.stderr ()`, reports a resize once the `SIGWINCH` signals have stopped for 100 ms: dragging a window's edge redraws a prompt, a progress line or a TUI once it ends instead of on every step (each step of shrinking left the top of an inline prompt behind in the scrollback), and the size is read after it has settled.

### Fixed

- A prompt asked with key presses no longer leaves stray lines behind or draws over the output above it when its frame is wider or taller than the terminal. Each redraw counts the screen rows the frame takes (a line wider than the terminal wraps onto more rows) and keeps it within the terminal's height: a list keeps its first rows (the question and the top of the list), a prompt that takes typed input its last (where the cursor is). A resize redraws the prompt at once at the new size, without waiting for a key; going back up counts the last frame again at the new width, as most terminals rewrap their lines when resized.

## [0.3.1] - 2026-12-17

### Changed

- The `smiley` theme's header (and so the FIGlet banner letters and the calendar title) is a mid-tone orange, `#B05000`, instead of near-black, so `Usage:` and the other headings stay readable when the theme is used on a dark terminal (3:1 or better on `#1E1E1E`; the header is bold). It still reaches 4.5:1 on light backgrounds.

## [0.3.0] - 2026-12-14

### Added

- `Ask.toggle` and the `Ask.Toggle` module (`config`, `withLabels`, `update`, `view`): a yes/no prompt drawn as two labels side by side with one highlighted. Left/Right, `h`/`l` and Tab move the highlight, Enter takes it and `y`/`n` still answer at once; `withLabels "Delete" "Keep"` renames the choices. It takes its default when there is no terminal, like `Ask.confirm`.
- `MarkdownHighlight` module (`tokens`, `renderStyled`, `renderThemed`, `renderWrapped`) with `MarkdownTokenKind` and `MarkdownStyle`: syntax highlighting for Markdown text, the counterpart of `JsonHighlight` and `YamlHighlight`, and a source of lines for `Flap.Tui`'s `DocView`. It colours headings, emphasis, strong, inline code, fenced code blocks, block quote and list markers, links and images, thematic breaks, table pipes and rules, inline HTML, and YAML front matter. Lenient (never throws), lossless and linear on long or deeply nested input, with no dependency on `Flap` or any Markdown library.

## [0.2.0] - 2026-12-13

### Added

- `YamlHighlight` module (`tokens`, `renderStyled`, `renderThemed`, `renderWrapped`) with `YamlTokenKind` and `YamlStyle`: syntax highlighting for YAML text, the counterpart of `JsonHighlight`. It colours comments, keys, plain and quoted scalars, numbers, booleans, null, anchors and aliases, tags, `---` / `...` markers, block and flow collections and block scalars (`|`, `>`). Lenient (never throws) and lossless, with no dependency on `Flap` or `Flexi.Yaml`.

## [0.1.1] - 2026-12-10

### Added

- `Terminal.withColour level term`: the terminal with another colour level, keeping `SupportsColour` in step. `Terminal.system ()` and `Terminal.stderr ()` read only the environment, so an app's `--no-color` option had no way to reach a spinner, progress bar or prompt; `Terminal.stderr () |> Terminal.withColour NoColour` does.

### Fixed

- The TypeScript that Fable generates for `Markup`, `Bullets` and `Region` now passes `tsc --strict`. The source avoided three things Fable's TypeScript output gets wrong: `StringBuilder.Insert` (missing from its library), `List.mapFold` (typed with the arguments swapped), and a curried function inside a `Result` error. Behaviour is unchanged.

### Changed

- The package now depends on `FSharp.Core` 8.0.403 instead of the 11.0.101 the SDK put in the nuspec, so a project on an older `FSharp.Core` no longer fails restore with NU1605. The library sets `FSharpCoreImplicitPackageVersion`.

## [0.1.0] - 2026-12-10

### Added

- `Theme.smiley`, a light blue and white theme with orange accents (banners use the `small` FIGlet font). It is in `Theme.all` and `Theme.names`.
- `Region.place region width height` and the `RegionBox` record: the named regions with their top-left cell and size when drawn by `Region.renderIn`, so a position (a mouse click in a TUI) can be turned into the region it falls in. `Region.measure` gives sizes only.
- `EditBuffer` module: a pure single-line edit buffer, `{ Text; Cursor }` with the cursor a grapheme index, for text inputs. Insert (a typed character or a paste; line breaks and tabs become a space, escape sequences and control characters are dropped), `backspace`, `delete`, `left`, `right`, `toStart`, `toEnd`, `wordLeft`, `wordRight`, `deleteWordLeft`, `deleteWordRight`, `killToEnd`, `killToStart`, `ofText`, `clear`, `cursorColumn`, and `window` / `windowFrom` for a field narrower than the text (wide characters count as two columns and are never cut). The prompts do not use it yet.
- `Region.leafIn name size draw`: a leaf whose draw function takes the width and the height it gets, so a list, viewport or table can page without recomputing the height. With no height it is told `Region.unboundedHeight` (`Int32.MaxValue`). `Region.leaf` is unchanged. This adds a union case, `RegionLeafIn`, so an exhaustive match on `Region` outside the library needs a new arm.
- `Viewport` module: the pure parts of a scrolling list, public so other list widgets can reuse them: `Viewport.windowStart` (first visible row for a cursor), `Viewport.navigate` (cursor move for Up, Down, PageUp, PageDown, Home and End), `Viewport.filter` (case-insensitive substring filter, prefix matches first) and `Viewport.clamp`. `Ask.select` and `Ask.multiSelect` now use it; their behaviour is unchanged.
- Prompts in the `Ask` module: `Ask.text`, `Ask.confirm`, `Ask.select`, `Ask.multiSelect`, `Ask.password` and `Ask.editor` (.NET only), each a pure state machine (`update` / `view`) run against a fakeable `TerminalInput` (`Key`, `TerminalInput.scripted`), with defaults, validation, filtering and paging.
- Non-interactive fallback for prompts: with no terminal or `CI` set, a prompt follows `NonInteractive` (`UseDefault`, `Fail` or `Ask`), set with `Ask.withNonInteractive`; a password never takes a default and fails with `PromptError.NotInteractive`.
- `Ask.ifMissing value ask`: use an argument's value when given, otherwise ask.
- Progress lines you compose: a `LineColumn` list (`Message`, `Spin`, `Bar`, `Percent`, `Eta`, `Rate`, `Icon` and more) rendered by `Line.render`, or written as a template with `Line.ofTemplate` such as `"{spinner} {msg} {bar} {pos:bytes}/{len:bytes} {eta}"`, with `Format.bytes`, `duration`, `rate` and `eta`.
- Several bars and spinners at once: `Driver.group term` redraws its tasks as one block in place (`Driver.addBar`, `addSpinner`, `addTask`, `TaskHandle` operations), with `Driver.println` and `Driver.suspend` for log lines and prompts above the block, and `Multi.render` for the pure form.
- `Driver.track term message source` wraps a sequence tqdm style (a bar with ETA for sized sources, a counting spinner otherwise); `Driver.asIProgress` and `toIProgress` adapt `IProgress<float>` (.NET only).
- `Progress.pulse` for an indeterminate bar, `Spinner.frameAt` and `Spinner.tryName`, and more spinner styles (`Spinner.all`).
- `Driver.progressWith`, `Driver.Clock`, `Driver.Guard` and `Driver.startWithGuard`: injectable clock, redraw interval and cursor-restore hook for testing.
- `Terminal.stderr ()`: the real terminal on stderr for status output (spinners, progress, prompts).
- A markup language for styled text, `"[bold red]Error:[/] file [underline]x[/] not found"`, with `Markup.tryParse`, `render`, `wrap` and `wrapIndented`, named closers (`[/bold red]`), links (`[link=url]docs[/]`), icons (`[icon=success]`) and `MarkupOptions` / `renderWith` variants.
- `Terminal.print`, `println`, `printMarkup`, `printlnMarkup` and `markup`: write styled text or markup to a `Terminal` at its colour level (these compile under Fable).
- Colour support: `ColourLevel` detection (`Capability.colourLevel`, honouring `NO_COLOR`, `FORCE_COLOR`, `CLICOLOR` and `CLICOLOR_FORCE`), automatic downgrade (`Color.downgrade`, `Style.renderAt`), a 256-colour `Color.Ansi256`, and `Color.tryHex`, `tryName`, `tryParse`, `toRgb`.
- More text attributes: `Style.dim`, `italic`, `inverse`, `strikethrough`, `hidden`, `blink`, `overline` and matching `Paint` functions.
- Themes: a `Theme` styles each `ThemeElement` (`Header`, `Muted`, `Accent`, `Success`, `Warning`, `Failure`, `Info`, `Tip`, `Link`) and a `Background`; `Theme.defaultTheme` keeps the old look, six named themes are available, and `Terminal.withTheme` themes prompts and the driver. `Color.luminance` and `contrastRatio` check contrast.
- Hyperlinks (OSC 8): `Style.link`, the `Link` module and `Capability.supportsLinks`; a terminal without link support shows `text (url)`.
- Symbols with an ASCII fallback: `Symbol`, `GlyphSet`, `Symbols.glyph`, `name`, `tryName`, `paint` and `Capability.glyphSet`.
- Text width by extended grapheme cluster (Unicode 17.0.0): `Width.graphemes`, `takeColumns`, `takeEndColumns`, `dropLastGrapheme`, and `Width.ambiguousWide` (or `FLAP_AMBIGUOUS_WIDE=1`) for East Asian terminals.
- `Width.wrap` and `Width.wrapIndented`: ANSI-aware word wrap with optional first-line and hanging indent.
- Tables: wrapped cells (`Table.wrapCol`, `overflowAs`), row separators, footer, title and caption, `Table.padding`, `expand`, `grow` and `widthPct`, border presets as data (`BorderChars`, `Border.rounded`, `heavy`, `double`, `Border.Described`) and styling with `Table.renderStyled` and `TableStyle`.
- Structured table output: `Cell` and `CellValue` keep a raw value next to display text, with `Table.key`, `toRecords`, `toCsv` and `toTsv`.
- Layout and composition: `Block` helpers (`joinH`, `joinV`, `columns`, `indent`, `margin`), grids with spans (`Block.grid`, `gridCells`) and `Region` rows and columns with fixed, ratio and fill sizes.
- Widgets: `Panel`, `Tree`, `Bullets`, `Divider`, `Calendar`, `Figlet` banners (`Figlet.parse`, `render`), `BarChart`, `Breakdown`, `Sparkline` and `JsonHighlight`, each pure and rendered to a width.
- Recording and export: `Recording.capture` and `Recording.tee` return a `Recorder`, with `Recording.plain`, `html` and `htmlPage` for the captured output.
- ANSI to HTML on any string: `Ansi.toHtml`, `toHtmlPage`, `toPlain`, `settle` and `stylesheet`, with `AnsiHtmlOptions`; OSC 8 links become `<a>` for safe schemes only and all text is escaped.

### Changed

- **Breaking for code that builds a `Terminal` record literal:** `Terminal` has new fields `Theme`, `ColourLevel`, `Height`, `OnResize`, `Glyphs` and `Links`; set them (for example `Theme = Theme.defaultTheme`, `Height = fun () -> 24`, `OnResize = Terminal.noResize`) or build from `Terminal.system ()` / `stderr ()`, which fill them in.
- **Breaking for code that builds or matches `Style`, `Theme`, `ThemeElement`, `Color`, `Column`, `Table`, `Border`, `LineColumn`, `MarkupSpan` or `MarkupError`:** each gained new fields or cases (`Style` text attributes and `Link`, `Color.Ansi256`, `Column.Overflow`, `Key`, `Grow`, `Percent`, new `Table` fields, `Border.Described`, `LineColumn.Icon`, `MarkupSpan.Icon`, `MarkupError.BadLink`, `UnknownIcon` and `MismatchedClose`). Values built with the `Style`, `Table` and `Column` functions are unaffected.
- **Breaking:** `PromptMachine.View` takes a `Look` (colour level, theme, glyphs) in place of the `ColourLevel`; only code that builds a `PromptMachine` by hand is affected.
- Spinners and progress now default to stderr (`Terminal.stderr ()`), so piping stdout no longer captures them; `Terminal.system ()` still writes to stdout.
- `Driver.progress` redraws at most every 50 ms and skips unchanged lines; the first and final updates are always drawn.

### Fixed

- Native AOT: `Tree.render` no longer uses `sprintf` for the `(N hidden)` hint of a collapsed node. That one call made FSharp.Core's printf machinery reachable, so an app that rendered a tree failed to publish as Native AOT with `IL2104` and `IL3053`.
- Truncating and wrapping now cut between grapheme clusters, never inside one, across `Width`, tables, panels, trees, progress lines, grids and prompts.
- `Width` counts ZWJ emoji, flags, skin tones, variation selectors, combining marks and common emoji such as ✅ and ⭐ with terminal-matching widths, so aligned columns stay aligned.
- Nested styles no longer lose the outer style: in `Paint.red ("a" + Paint.bold "b" + "c")` the `c` is red again.
- A spinner no longer leaves the cursor hidden when the process is interrupted (Ctrl+C) or exits early.

## [0.0.2] - 2026-11-30

### Added

- `Flap.Console`, a new package (no dependency on `Flap`) for ANSI colour styling: pure `Color`, `Style` and `Paint` for building and rendering styled text, `Capability.supportsColour` (honours TTY, `NO_COLOR` and `TERM=dumb`) and a .NET-only `Terminal.supportsColour`. `Style.renderIf false` returns plain text so piped output stays clean.
- `Flap.Console` tables: pure `Table.render` with column alignment (`Left`/`Right`/`Centre`), a header row, `Ascii`/`Unicode`/`NoBorder` borders and widths that fit the given width (the widest columns shrink first; overflowing cells are truncated with `…`). Widths are display widths and ignore ANSI escapes, so styled cells align. New `Width` helpers: `display`, `stripAnsi`, `truncate`, `pad`.
- `Flap.Console` progress bars: pure `Progress.render` from a clamped 0.0 to 1.0 value and a width, with an optional label and percentage, `blocks` and `ascii` styles and graceful shrinking on narrow widths.
- `Flap.Console` spinners and a terminal driver: pure `Spinner` frame sequences (`dots`, `line`, `arrow`, `ascii`) and `Spinner.tick`; a `Terminal` record (`Write`, `Width`, `IsTty`, `SupportsColour`) with `Terminal.system ()`; and the .NET-only `Driver` (`run`, `runTask`, `start`/`succeed`/`fail`, `progress`) that redraws a line on a terminal and prints plain static lines when piped, redirected or `TERM=dumb`. New `Capability.supportsAnimation`. The `Terminal` module now shares its name with the new record (source compatible; its compiled name gains a `Module` suffix).
- Fable consumers can compile the package: its F# sources and project file ship under `fable/` in the NuGet package.
