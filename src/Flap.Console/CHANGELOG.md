# Flap.Console changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Input, the groundwork for prompts: the `Key` union (`Character`, `Enter`, `Escape`, `Backspace`, `Delete`, `Tab`, arrows, `Home`, `End`, `PageUp`, `PageDown`, `Ctrl 'c'`; used qualified, `Key.Enter`) and the `TerminalInput` record (`IsInputTty`, `ReadKey`, `ReadLine`), a fakeable input side to go with `Terminal`. `TerminalInput.scripted isTty keys lines` and `typeText` build one for tests; `TerminalInput.system ()` reads the real stdin (.NET only): keys without echo, Ctrl+C delivered as `Ctrl 'c'` while a key is awaited and the previous setting put back afterwards. `Terminal.isInputTty ()` says whether stdin is a terminal. A separate record, so existing `Terminal` literals keep compiling. Pure and Fable-compatible apart from `system`.
- `Progress.pulse style tick width`: an indeterminate bar, a block bouncing back and forth. A `Bar` column uses it automatically while a task has no length.
- `Driver.asIProgress task` and `Driver.toIProgress report`: `IProgress<float>` adapters for APIs that report progress that way. .NET only.
- More spinner styles: `dots2`, `dots3`, `simpleDots`, `balloon`, `bounce`, `star`, `grow`, `toggle`, `arc`, `circle`, `pipe` and `moon`, plus `Spinner.all`. `Spinner.tryName` finds any of them, so `{spinner:arc}` works in templates.
- `Driver.track term message source` (and `trackIn group`, `trackN` / `trackInN` with an explicit length): wrap a sequence, tqdm style, `files |> Driver.track (Terminal.stderr ()) "copy"`. Items pass through unchanged. A list, array, set or any `ICollection` / `IReadOnlyCollection` gets a bar with ETA (`Line.tracked`); anything else gets a spinner with a running count and rate (`Line.counter`). The task ends as `✔ message`, or `✘ message (stopped at n/len)` if the consumer stops early or throws. .NET only.
- Several bars and spinners at once: `Driver.group term` returns a `Group` that redraws its tasks as one block in place (cursor up and clear), at most every 50 ms and skipping unchanged blocks. `Driver.addBar`, `addSpinner` and `addTask` (any `LineColumn` list) return a `TaskHandle`; `setPos`, `incBy`, `setMessage`, `setLen`, `setUnit`, `finish`, `failTask` (a finished task stays as `✔ message` / `✘ message`) and `remove`. One lock covers all state and writes, so threads and tasks can update it. Off a terminal it prints `message...` and `done: message` / `failed: message` and never redraws. `Driver.groupWith` takes a clock, ticker and guard for tests; the guard restores the cursor on Ctrl+C. .NET only.
- Log lines above the block: `Driver.println group text` (one write, so it cannot interleave with a redraw) and `Driver.suspend group work` (block cleared and cursor shown while `work` runs, for prompts and child processes). `Driver.dispose group` draws the final state and restores the cursor.
- `Multi.render` (one line per task, pure), `Multi.finishedLine`, `Multi.erase` and `Multi.redraw` (the escape sequences), and `TaskLine`. Pure and Fable-compatible.
- Progress lines you compose: a `LineColumn` list (`Message`, `Spin`, `Bar`, `Percent`, `Position`, `Length`, `PosLen`, `Eta`, `Elapsed`, `Rate`, `Text`, plus `Styled`, `As` and `Fixed` wrappers) rendered by the pure `Line.render level columns view width`, or written as a template with `Line.ofTemplate` / `Line.template`: `"{spinner} {msg:12} {bar} {pos:bytes}/{len:bytes} [dim]{rate} eta {eta}[/]"`. Markup in the template styles the columns around it. The bar takes the remaining width and a long message is shortened first. `Line.classic` is `Progress.render`'s output byte for byte. New `TaskView` (a snapshot with `ElapsedMs`, so time comes from a clock you inject), `ProgressUnit` and `TemplateError`. Pure and Fable-compatible.
- `Format.bytes` (`12.3 MiB`), `duration` (`1:05`, `1:02:03`), `rate`, `eta`, `items` and `perSecond`: pure formatting with no culture. ETA and rate are the average since the start and are unknown (`--:--`, `-/s`) for a stalled or empty task.
- `Spinner.frameAt spinner tick` (pure, no state to carry) and `Spinner.tryName`.
- Named closers in markup: `[/bold red]` closes a `[bold red]` tag when its words match the innermost open tag (in any order and case); `[/]` still closes the innermost. New `MarkupError.MismatchedClose` (strict mode; lenient mode keeps the close as literal text and the tag stays open).
- `Markup.wrap` and `Markup.wrapIndented`: render markup for a `ColourLevel` and word-wrap it, re-applying an open style on each line.
- `Terminal.markup term markup`: render markup for a terminal, to pass to spinner messages, progress labels and table cells (which already measure by display width).
- `Terminal.printMarkup term markup` and `Terminal.printlnMarkup`: write markup to a `Terminal`, rendered for its `ColourLevel` (plain text when colour is off). They compile under Fable.
- A markup language for styled text, mapped onto `Style`: `"[bold red]Error:[/] file [underline]x[/] not found"`. Tags combine every attribute and colour `Style` supports (`[bold red on blue]`, `[#ff8800]`, `[dim italic]`, `[on ansi256:17]`), `[/]` closes the most recent tag and restores the outer style, and `[[` / `]]` are literal brackets. New `Markup.tryParse` (strict, returns `Result<MarkupSpan list, MarkupError>`), `Markup.parse` (lenient: invalid markup stays as literal text), `Markup.escape` (for untrusted text), `Markup.render level` / `tryRender` (colours downgraded to the `ColourLevel`, plain at `NoColour`), `Markup.renderSpans`, `Markup.strip`, `Markup.width` and `Markup.describe`. Pure and Fable-compatible.
- `Terminal.print term style text` and `Terminal.println`: write styled text to a `Terminal`, downgraded to its `ColourLevel` and as plain text when colour is off, so callers no longer need `Style.renderIf` by hand. They compile under Fable (the rest of the `Terminal` module stays .NET only).
- Colour level detection: `ColourLevel` (`NoColour | Colour16 | Colour256 | TrueColour`), the pure `Capability.colourLevel env isTty` (from `COLORTERM`, `TERM`, `WT_SESSION`, `TERM_PROGRAM`, `GITHUB_ACTIONS` and `ConEmuANSI`) and the .NET-only `Terminal.colourLevel ()`.
- Automatic downgrade: `Color.downgrade level colour` (RGB to the nearest 256-palette entry or of the 16 standard colours, palette index to the nearest of the 16) and `Style.renderAt level style text`. `Style.render` and `renderIf` still emit colours exactly as given.
- `FORCE_COLOR` (`0`/`false` off, `1`/`2`/`3` force 16/256/true colour, otherwise force at the detected level), `CLICOLOR_FORCE` and `CLICOLOR=0` are honoured by `Capability.colourLevel`, and so by `Terminal.system ()`, `Terminal.stderr ()` and `Terminal.supportsColour ()`. `NO_COLOR` (non-empty) still wins over all of them, and `TERM=dumb` and non-terminal output stay plain unless forced.
- A 256-colour palette: `Color.Ansi256 of byte` (rendered as `38;5;n` / `48;5;n`).
- `Color.tryHex` (`#rrggbb`, `rrggbb`, `#rgb`), `Color.tryName` (the 16 ANSI names, `bright-red`, `gray`/`grey`), `Color.tryParse` (names, hex or `ansi256:N`) and `Color.toRgb`.
- More text attributes: `Style.dim`, `italic`, `inverse`, `strikethrough`, `hidden`, `blink` and `overline`, and `Paint.dim`, `italic`, `inverse` and `strikethrough`.

### Fixed

- Nested styles no longer lose the outer style: in `Paint.red ("a" + Paint.bold "b" + "c")` the `c` is red again. `Style.render` re-emits its opening codes after each reset inside the text (except one at the very end). Output for text without nested styles is unchanged.
- `Width.display`, `truncate` and `pad` now count common emoji such as ✅ ⭐ ❌ ⚡ ⌚ and the 🟢 🥳 🪐 blocks as two columns, matching terminals, so table columns containing them stay aligned.
- A spinner no longer leaves the terminal cursor hidden when the process is interrupted (Ctrl+C) or exits before the spinner is stopped. `Driver.startWith` now restores the cursor on `Console.CancelKeyPress` and `AppDomain.ProcessExit`; the interrupt is not cancelled.

### Changed

- **Breaking for code that builds a `Terminal` record literal:** `Terminal` has a new `ColourLevel` field (`SupportsColour` stays, and is `ColourLevel <> NoColour` for `Terminal.system ()` and `stderr ()`). A real terminal now also turns colour off for `CLICOLOR=0`, and on for `FORCE_COLOR` / `CLICOLOR_FORCE`.
- **Breaking for exhaustive matches on `Color`:** `Color` has a new `Ansi256` case.
- **Breaking for code that builds a `Style` record literal:** `Style` has new `Dim`, `Italic`, `Inverse`, `Strikethrough`, `Hidden`, `Blink` and `Overline` fields. Styles built from `Style.empty` are unaffected, and existing output is byte-for-byte unchanged.
- **Breaking for code that builds a `Column` record literal:** `Column` has a new `Overflow` field. Tables built with `Table.column` and the `Table.*` builders are unaffected and render byte-for-byte as before.
- Spinners and progress bars now default to stderr: the docs and samples pass `Terminal.stderr ()`, so piping stdout (`tool | jq`) no longer captures spinner or progress lines, and they still animate on the terminal. `Terminal.system ()` still writes to stdout and is meant for data such as tables; pass it to `Driver` to keep the old behaviour.
- `Driver.progress` on a terminal now redraws at most every 50 ms and skips a redraw that would write the same line, so reporting from a tight loop no longer floods the terminal. The first and final (1.0) updates are always drawn.

### Added

- Wrapped table cells: `Overflow` (`Truncate` | `Wrap`), `Column.Overflow`, `Table.overflowAs` and `Table.wrapCol`. A wrap column word-wraps its cells (ANSI-aware, wide-character aware, over-long words broken) and a row grows to its tallest cell, with the other cells padded and alignment applied per line, for all borders. `\n` and `\r\n` start a new line in a wrap column; truncate columns, the default, still flatten newlines to a space. When the table is too wide, wrap columns give up width first (down to their longest word, capped at 10 columns), then truncate columns are cut, then wrap columns shrink further.
- `Terminal.stderr ()`: the real terminal on stderr for status output (spinners, progress, prompts). TTY, animation and colour are decided from stderr.
- `Driver.Guard`, `Driver.interruptGuard` and `Driver.startWithGuard`: the hook that restores the cursor, injectable like `Driver.Ticker` (`startWith` uses `interruptGuard`).
- `Driver.progressWith`, `Driver.Clock` and `Driver.systemClock`: a progress reporter with an injectable clock and redraw interval.
- `Width.wrap` and `Width.wrapIndented`: ANSI-aware word wrap to a column width, with an optional first-line and hanging indent. Paragraph breaks and leading indentation are kept, over-long words are broken by columns without splitting wide characters, and a style open at a break is reset and re-applied on the next line.

## [0.0.2] - 2026-11-30

### Added

- `Flap.Console`, a new package (no dependency on `Flap`) for ANSI colour styling: pure `Color`, `Style` and `Paint` for building and rendering styled text, `Capability.supportsColour` (honours TTY, `NO_COLOR` and `TERM=dumb`) and a .NET-only `Terminal.supportsColour`. `Style.renderIf false` returns plain text so piped output stays clean.
- `Flap.Console` tables: pure `Table.render` with column alignment (`Left`/`Right`/`Centre`), a header row, `Ascii`/`Unicode`/`NoBorder` borders and widths that fit the given width (the widest columns shrink first; overflowing cells are truncated with `…`). Widths are display widths and ignore ANSI escapes, so styled cells align. New `Width` helpers: `display`, `stripAnsi`, `truncate`, `pad`.
- `Flap.Console` progress bars: pure `Progress.render` from a clamped 0.0 to 1.0 value and a width, with an optional label and percentage, `blocks` and `ascii` styles and graceful shrinking on narrow widths.
- `Flap.Console` spinners and a terminal driver: pure `Spinner` frame sequences (`dots`, `line`, `arrow`, `ascii`) and `Spinner.tick`; a `Terminal` record (`Write`, `Width`, `IsTty`, `SupportsColour`) with `Terminal.system ()`; and the .NET-only `Driver` (`run`, `runTask`, `start`/`succeed`/`fail`, `progress`) that redraws a line on a terminal and prints plain static lines when piped, redirected or `TERM=dumb`. New `Capability.supportsAnimation`. The `Terminal` module now shares its name with the new record (source compatible; its compiled name gains a `Module` suffix).
- Fable consumers can compile the package: its F# sources and project file ship under `fable/` in the NuGet package.
