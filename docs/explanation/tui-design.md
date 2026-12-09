# Design sketch: full-screen terminal UIs

Status: proposal, partly built. The input parser (build step 2) and the program loop (build step 3: the program types, `step`, the frame diff, the scripted runner, the no-terminal decision and the real driver, `Tui.run`) are built in the new `Flap.Tui` package, which is not packable yet. `samples/Flap.TuiSpike` began as the throwaway Screen spike and now runs on `Tui.run`. Height-aware `Region` (`Region.leafIn`, build step 4) is built, and so are the first three components (build step 5): `TextInput`, which settled the component conventions below, `Picker`, the list, `TableView`, the table, and `Tabs`, the tab bar. Not built: scroll, and the Windows and Linux terminal sides. It records the decisions to settle before writing code.

## Where we start

`Flap.Console` already has the drawing half of a TUI: pure widgets that take a width (`Panel`, `Table`, `Tree`, charts), `Region` for layout, `Width` for Unicode-aware measuring, themes, and `Terminal` and `TerminalInput` as records of functions that can be faked. `Prompt.fs` is a small Elm-style runtime: a `PromptMachine` has `Init`, a pure `Update: Key -> state -> PromptStep` and a pure `View`, and `Ask.run` drives it. `Viewport` holds the windowing, navigation and filter logic that list prompts use.

What is missing:

| Gap | Today |
|---|---|
| Screen control | Prompts redraw a few lines in place (`\e[nA`, `\e[J`). No alternate screen, no absolute addressing, no guaranteed restore. |
| Input | `Key` is built from `ConsoleKeyInfo`: no Alt or Shift, no function keys, no mouse, no paste. `ReadKey` blocks. |
| Events | Keys only. Resize, timers and background results have no way in. |
| Update | `Key -> state -> Step`. No commands, no async. |
| Frames | Widgets return whole strings; every redraw rewrites everything. |
| Height | `View` gets a width only. Vertical `Fill` in `Region` needs a height. |

## Goals and non-goals

Goals:
- A model, update and view program whose `update` and `view` are pure, so a TUI is tested by feeding events and snapshotting frames, with no terminal.
- Built from the existing widgets and `Region`, not a second drawing system.
- Native AOT and Fable compatible for everything except the real terminal driver.
- A defined behaviour when there is no terminal (pipe, CI, `TERM=dumb`).

Non-goals (for now): a cell-buffer compositor with z-order, a widget toolkit with a layout engine of its own, mouse support in the first cut, Windows legacy console.

## Proposed shape

A new package `Flap.Tui` that depends on `Flap.Console`, not on `Flap`. `Flap.Console` keeps the widgets and `Viewport`; `Flap.Tui` adds the loop, the screen and the stateful components. `Flap` may later offer a thin `App.tui` handler helper, as it does for other edges.

### Events

```fsharp
type Size = { Width: int; Height: int }

type Event =
    | Key of KeyPress          // richer than Flap.Console.Key (see below)
    | Paste of string
    | Resize of Size           // added by the loop
    | Tick of TimeSpan         // only when the program subscribes; the time since the last tick
```

User messages are a separate type parameter, not cases of `Event`. The decoder produces `Key` and `Paste`; `Resize` and `Tick` come from the loop (and from a scripted run).

### Program

```fsharp
type Program<'model, 'msg> =
    { Init: Size -> 'model * Cmd<'msg>
      Update: Input<'msg> -> 'model -> 'model * Cmd<'msg>
      View: Size -> 'model -> Frame
      Subscribe: 'model -> Sub<'msg> list }

type Input<'msg> = Event of Event | Msg of 'msg
```

- `Cmd<'msg>` is data: `Quit`, `Batch`, `After of TimeSpan * 'msg`, `Run of (CancellationToken -> 'msg)` (run off the loop's thread, result posted back as `Msg`), `Print of string` (write above the UI, inline only). `Cmd.none` is `Batch []` and `Cmd.flatten` unpacks nesting. Because `Run` holds a function, `Cmd` has no structural equality: tests pattern match on it, or compare a rendering of it, rather than `=`.
- `Program.step program input model` returns the new model and the flattened commands with `Quit` left in the list as data; `Program.init` does the same for `Init`; nothing runs and nothing is drawn.
- `Sub<'msg>` has one case so far, `Tick of TimeSpan`: an `Event.Tick` every interval while the model's `Subscribe` lists it. A subscription starts when it first appears in the list and stops when it leaves it; an interval of zero or less is ignored. The type parameter is for later subscriptions that deliver a message of their own.
- `View` returns a `Frame`: a list of lines plus an optional cursor (`{ Row; Column }`, zero-based) so text inputs can place the real terminal cursor.
- The mode (`Mode.AlternateScreen` or `Mode.Inline`) is not a field of `Program`: it is how the program is run, so it is given to `Render` and to the runner. One program can run either way.

### How a prompt relates

`PromptMachine` is the special case: keys only, no commands, one answer. Do not rewrite prompts over `Program`. Keep both, and share `Viewport`, `Look` and the widgets. Revisit after `Program` has real users; reimplementing `runKeys` over it is optional.

### Screen and rendering

`Screen` owns the terminal for the life of a program:
- enter the alternate screen, hide the cursor, enable raw input; undo all of it in a `finally`, on Ctrl+C and on an unhandled exception;
- keep the previous frame and write only the lines that changed (line-level diff). A cell buffer is a later step if line diffing flickers on wide lines;
- re-render on `Resize`.

The pure half is `Render` (built): `Render.diff mode size state frame` gives the `Change` list (`Write`, `Erase`, `Trim`, `Grow`, `Reset`, `Place`), `Render.toString` turns it into the text to write, and `Render.draw` does both and returns the next `RenderState`. `enter`, `leave` and `print` give the setup, teardown and `Cmd.Print` text. It never writes; the real `Screen` will just write what it returns.

- Lines are clipped before diffing: split on newlines, cut to the width (measured with `Width.display`, so a wide character counts as two columns and is never split), and at most the height rows. A cursor outside the frame is moved to the nearest place that exists.
- Every line is written after an attribute reset and an erase of its row, and the erase comes first: erasing after writing a full-width line clears its last cell on terminals that defer the wrap.
- Alternate screen: absolute moves (`ESC[r;cH`). A shorter frame erases from the first stale row with `ESC[J`. A size change clears the screen and redraws every row.
- Inline: the terminal scrolls, so rows are addressed relative to where the UI started, and `RenderState.Row` tracks which row the cursor is on. Moves are `ESC[nA`/`ESC[nB`, and each written row returns to the first column itself. A taller frame adds each new row with a newline from the last row (the only way to make the terminal scroll); a shorter one erases from the first stale row down. The cursor is left where the last write put it; there is no parking move when it is hidden. Raw mode turns off output processing, so every line break is `\r\n`.
- Inline frames taller than the terminal are cut to its height: rows that scrolled off cannot be reached again.
- Inline resize is best effort: a narrower terminal wraps the old lines, so the rows above the cursor are counted again at the new width (`wrappedRows`), then everything from the top of the UI is erased and redrawn. How a terminal reflows, and the column the cursor was in, are not known.
- `Cmd.Print` inline erases the UI, writes the text so it stays in the scrollback, and resets the state so the next draw puts the whole UI back below it. In the alternate screen it is dropped (there is no scrollback).
- The alternate screen and inline setup do not enable bracketed paste or the other input modes: those belong to the loop that reads input (next step).

Inline mode (draw below the prompt line and leave the result in scrollback, as prompts do) is the same loop without the alternate screen; both are supported (decision 2).

### Input

A real input parser reads raw bytes from stdin and decodes escape sequences into `KeyPress` (key, Ctrl, Alt, Shift) plus `Paste` (bracketed paste) and later mouse. It needs a timeout read to tell a lone Escape from the start of a sequence. `Console.ReadKey` cannot give modifiers on arrows or distinguish these cases, so it is not enough. The existing `Key` stays for prompts; `KeyPress` converts to and from it.

The loop merges input, resize, timers and command results into one queue. A reader thread feeding a queue is simplest and works on net10.0 and netstandard2.1. Under Fable the real driver is not available, so a Fable build can run a `Program` only with a scripted driver (useful for tests and docs), not on a real terminal.

### Components

Stateful pieces are plain records with their own `update` and `view`, composed by the parent: `TextInput`, `Picker` (the list), `TableView`, `Scroll`/viewport for long text, `Tabs`. Overlays (modals) are drawn by the parent over the base frame at first; true z-order waits for a cell buffer. `TextInput`, `Picker`, `TableView` and `Tabs` are **built**; `TextInput` set the conventions the others copy.

**Conventions** (`Component.fs`, `TextInput.fs`):

- **Shape.** A module with a record state, `init`, `update` and `view`. The parent keeps the state in its model and calls the functions; there is no framework, registry or hidden state. Options (what the author fixes, such as a prompt, a mask or a limit) are a separate record passed to `update` and `view`, first, so a parent can apply them once.
- **Focus** is a field the parent owns. The parent sends keys only to the focused component, so `update` takes no focus flag, and passes `focused` to `view`, which decides the look and whether there is a cursor.
- **`update` returns `Updated<'state>`**: `{ State; Outcome }`. `KeyOutcome` is `Edited` (used, content changed), `Moved` (used, content unchanged), `Ignored` (not the component's, so the parent keeps it), `Submitted` (Enter) and `Cancelled` (Escape). The component does not know what Enter and Escape mean: it reports them and leaves its state alone, and the parent answers (a filter box clears on Escape; a form field moves on at Enter). `KeyOutcome.consumed` is true for `Edited` and `Moved` only, so the parent knows when not to act on the key as well. A key the component does not bind is `Ignored`, never inserted as text, so a list's arrows and Tab fall through to the parent. A paste has its own function (`updatePaste`); the decoder already delivers it as one event.
- **`view` returns a `Frame`**: the component's lines, and a cursor when focused. The cursor is a zero-based row and column in terminal cells (a wide character counts two), **relative to the component's top-left corner**. The parent places the component and moves the cursor with `Frame.shiftCursor rows columns`, then puts the lines in its own frame. A `Region.leafIn` draws a string and cannot return a cursor, so with `Region` the parent computes the cursor from the row it knows the leaf has (the spike's filter row is a fixed one-row leaf at row 1) and shifts the component's cursor by that.
- **Width-dependent state.** `update` does not know the width, so a scroll position that depends on it (`TextInput.Start`, the first grapheme in view) cannot be kept up to date there. `view` always keeps the cursor in view, choosing the window from the stored start, but cannot store it; a parent that wants a view that stays put while the cursor moves inside it calls `TextInput.reveal` after `update`. Without it the window is re-chosen each frame and a cursor in the middle of long text sits at the right edge.
- **Styling** uses `Flap.Console`'s `Look` and theme elements (accent for the focused prompt, muted for an unfocused prompt and the placeholder) and its `GlyphSet`, so the ASCII fallback applies. With no colour an unfocused input blanks its prompt, so focus does not depend on colour alone.
- **Testing.** State and `update` are pure, so tests are key scripts against the state; `view` is a snapshot; and a small `Program` run with `Scripted.run` checks the frames and the cursor the loop would report.

`TextInput` is built on `EditBuffer` (text and grapheme cursor, the edits, the scrolling window). Its options are a prompt, a placeholder, `EchoMode` (reused from `Flap.Console`: plain, masked, silent), a maximum length in graphemes and a filter that accepts, rewrites or refuses each edit. It handles: insert; Left, Right, Home, End, Ctrl+A, Ctrl+E, Ctrl+B, Ctrl+F; word moves on Ctrl+Left and Ctrl+Right, Alt+Left and Alt+Right, and Alt+B and Alt+F (which terminal sends which depends on its settings: macOS terminals send Alt+B and Alt+F for Option with the arrows); Backspace (and Ctrl+H, which is the same byte), Delete and Ctrl+D (ignored on empty text, so a parent can use it as end of input); Ctrl+W and Alt+Backspace (delete word left), Alt+D (delete word right); Ctrl+K and Ctrl+U; paste (newlines and tabs become spaces). Left out: several lines, selection, a yank buffer and undo (each needs state the plain record does not have, and none is wanted by a prompt or filter box), Ctrl+Backspace (terminals disagree on what it sends), and mouse (decision 7).

**What `Picker` settled.** It follows the conventions and adds four:

- **Data the parent owns is passed in, not stored.** The items and the filter query are arguments of `update` and `view` (`Picker.update options items query press state`), so a parent can drive the query from a `TextInput` it also owns and the list does no text editing. The state is only `{ Cursor; Chosen; Page }`: the cursor is an index into the *filtered* rows, `Chosen` is a `Set<int>` of indices into the *original* list, so a choice survives a change of filter. `Picker.reset` puts the cursor on the first row after the query changed; `update` and `view` also clamp a stale cursor, so it is always valid. Items are filtered with `Viewport.filter` on each call, which is fine for lists of thousands; `Flap.Console` needed no change.
- **A size the view needs but `update` cannot see is set by the parent.** `PageUp` and `PageDown` need the page size, so it is a state field (`Page`) that the parent sets with `Picker.withPage (Picker.pageOf options height)` on `Init` and `Resize`. `view` works the page out from the height it is given by the same rule (`pageOf`: the height, less one row for the position footer when that shows), so they agree whenever the list is longer than its height. This is the same job the spike did by hand with its page size in the model.
- **One component for single and multi choice** (`Multi` in the options): they share every key but Space, Ctrl+A and Ctrl+D. Enter is `Submitted` and the parent reads the result with `Picker.current` (single) or `Picker.chosen` (multi, in list order). Single with no rows reports `Ignored` for Enter, as there is nothing to submit. Space toggles, Ctrl+A chooses every visible row, Ctrl+D clears every visible row (both limited to the visible rows, so a filter scopes them; in single they are `Ignored`, so a parent can keep Ctrl+D as end of input). With `Multi` and `EscClears` (on by default) Escape first clears the chosen items (`Edited`, also those a filter hides) and is `Cancelled` only when none are chosen, so a parent that wants a one-key cancel turns it off.
- **Rows are the label string.** `Label` is what is drawn and what the filter matches; a parent that wants columns or an icon builds them into the label. A row-render hook waits for a client that needs it (the table, build step 6). Not covered: grouping and headers, rows taller than one line, loading more rows, a scrollbar, highlighting the matched text (`Viewport.filter` gives no positions, and case folding makes offsets unreliable), mouse.

Keys beyond the conventions: Up and Down (and Ctrl+P, Ctrl+N) **clamp** at the ends by default and wrap with `Wrap`: the prompts wrap, but in a full-screen list a held key would jump from the last row to the first and lose the user's place. PageUp, PageDown, Home and End never wrap. `j` and `k` are the `ViKeys` option, which the parent turns on only when no text input has focus (the list cannot know). The view draws the window (`Viewport.windowStart`) with the pointer (`❯`, `>` in ASCII) on the cursor row, a checked or unchecked box per row in multi, and `3/120` under the rows when the list is longer than its height and the height is at least 3 (at height 1 or 2 rows win over the footer); `no matches` or `no items` when there are no rows. With little width the box goes first, then the pointer, and then only the colour marks the cursor row. Focused the cursor row is the accent colour; unfocused it keeps the pointer but is muted, so focus does not depend on colour alone. Labels are cut with an ellipsis and never split a wide character. The frame never has a terminal cursor.

**What `TableView` settled.** The table is the list with columns, so it reuses `Picker` rather than copying it, and settles four things:

- **The state is `Picker`'s** (`type TableState = Picker`): the cursor, `Chosen` and `Page`, and every key and the selection rules, unchanged. `TableView.update` builds a `PickerOptions` and calls `Picker.update`; `reset`, `withPage`, `current`, `chosen` and `clearChosen` forward. What is not shared is the view and `pageOf`, which know about columns and lines of header and border. Left and Right are `Ignored`: a table wider than its width is truncated by `Table` (the widest column first, down to its `MinWidth`), and a line still too wide is cut. Sideways scrolling would need a field in the state and an ANSI-safe slice, so it waits for a client that needs it; the state can then be wrapped.
- **Rows are a type of the parent's, columns are a `Table` of the parent's.** `TableViewOptions<'a>` holds the `Table` definition (columns, alignment, widths, border, header, padding), `Cells: 'a -> string list` and `Filter: 'a -> string`, which defaults to all the cells joined with a space, so a query matches any cell. `Submitted` is answered with `TableView.current` or `chosen`, which return the `'a`, not strings. The view owns the rest of the `Table`: it sets the rows and clears title, caption, footer and row separators and makes every column `Truncate`, so a row is one line and the header and border lines do not depend on the width. A parent that wants a title or caption draws it as its own `Region` leaf with an explicit height, and the component supplies its own position footer.
- **Widths come from all the rows; only the window is laid out.** `Table.render` sizes each column from every row it is given, so laying out the window alone would change the widths as you scroll. Laying out everything and cutting the output is not an option: on a debug build `Table.render` took about 0.7 s for 10 000 rows and about 100 s for 100 000 (it is worse than linear in the rows; left alone here). So the view measures the widest cell of each column over all the rows (`Width.display`: 3 ms for 10 000 rows of five cells, 25 ms for 100 000) and lays out a "ruler" row of those cells above the window, and then drops the ruler's line. Widths therefore do not change when you scroll or filter, and the cost is one pass over the rows per `view`; a parent with a very large table can cap a column with `Table.maxWidth`. `TableStyle.Cell` is given the row index of the rows laid out, so the selected row is `cursor - windowStart + 1` (the ruler is row 0): that arithmetic is inside the view, and a test checks it at the start, middle and end of the window.
- **The overhead is measured, not computed.** `pageOf` and `view` render two one-row tables that differ only in their cell text; the line where they differ is the number of lines above the rows, and the rest is below. That is right for every border, with or without a header, and a custom border, with no per-border numbers. `pageOf options height` is the height less that overhead, and less one for the position footer when it shows and two rows remain. When the height cannot hold the overhead and one row, the view drops the header and borders and draws only rows, so the cursor row is visible down to a height of 1 (the table then jumps from "header, borders and one row" at the smallest height that holds them to "rows only" one line below it).

The selected row is the cursor row in the accent colour (muted when the table does not have focus), as in `Picker`. There is no selection element in `Theme`; reverse video was not used because `TableStyle` styles the text of a cell and not its padding or the border, which would leave gaps in the bar. A pointer column outside the table (`❯`, `>` in ASCII, with the checkbox in `Multi`) shows the cursor row without colour, so it also survives `NoColour` and ASCII output. The table is drawn with `Table.forGlyphs look.Glyphs`, so the border and the ellipsis follow the glyph set. With no rows the header and borders are drawn over nothing, then `no matches` (or `no items`). Not covered: sideways scrolling, sorting (sort the list before passing it, while nothing is chosen, as `Chosen` holds positions in it; a client that sorts with a selection needs an item key in place of the indices), wrapped rows, a title, caption or totals row inside the component, highlighting the matched text, mouse.

#### Tabs

`Tabs` is the smallest component and settled little, mostly by following the others.

- **The state is one number, and the bar does not own the tabs.** `type Tabs = { Active: int }`. The parent owns the tab items and passes them to `update` and `view`, as `Picker` does with its items, so a count in a badge is always the parent's current one and there is no second copy to keep in step. A tab's id is the item itself. `TabsOptions<'a>` has `Label`, an optional `Badge` (kept when a label is cut), `Wrap`, `TabKeys`, `NumberKeys` and `Rule`. The bar does not own the content either: the parent draws what belongs to the active tab, and each tab's content keeps its own state in the parent's model (the scripted test has a `Picker` and a `TableView` that each remember their cursor while the other is shown).
- **An out-of-range index is clamped on read.** If the tabs shrink while a later one is active, `update` and `view` treat the index as the last tab (`Tabs.active count state`), so nothing throws and the next key writes the clamped value back. `Tabs.select` sets the index.
- **Keys.** Left and Right (clamp; `Wrap` goes round), Home and End (never wrap), 1 to 9 (`NumberKeys`, on; a number past the last tab is `Ignored`, not swallowed). Tab and Shift+Tab are `Ignored` unless `TabKeys` is on, because they are usually the parent's focus keys: that is an option, so the parent does not have to undo anything, and with it on they follow `Wrap`. Enter, Escape, characters, Ctrl+C and chords are `Ignored`. Left out: Ctrl+arrows and Ctrl+PageUp and Ctrl+PageDown (terminals disagree on what they send, and `TextInput` uses Ctrl+arrows for words) and `h` and `l`.
- **The outcome is the same `KeyOutcome`.** `Edited` means the active tab changed, which is when the parent switches its content; `Moved` means the key was used and nothing changed. There is no separate "changed" API. Because the bar takes Home and End while it has focus, a parent that wants a list's Home and End gives the bar focus only when the user moves to it (the spike's third focus stop).
- **The view is one line, or two with a rule.** `Tabs.height options` is the number of lines, for the `Region` leaf: `Region.leaf "tabs" (Fixed (Tabs.height o))` above a `Region.leafIn "content" Fill`. The active tab is `[Label]` and the others ` Label ` (so the active tab does not move its neighbours, and it shows without colour); it is `Accent` when focused and plain when not, the others `Muted`. The glyphs follow the glyph set (`‹ ›` or `< >`). The `Symbol` type has no cases for the overflow marks, so `Tabs` picks them itself from `look.Glyphs` rather than add cases to the public type in `Flap.Console`.
- **Overflow has no stored scroll position.** When the tabs do not fit, the window of whole tabs is centred on the active one (grown right and left while it fits) and a mark shows on a side with hidden tabs. Nothing needs storing, so there is no `reveal` as `TextInput` has, at the cost that the bar moves as you go along it. When the active tab alone is too wide, the marks go, then the brackets (under 3 columns), and its label is cut with an ellipsis (`Width`, so wide characters never split) while the badge is kept. At width 1 only the ellipsis is left. Below 3 columns with no colour the active tab is no longer marked.
- **Not covered:** closable or reorderable tabs, a tab with its own content, vertical tabs, a badge style of its own, mouse (decision 7).

### Height-aware layout

**Built.** `Region.renderIn width height` shares a column's height, and `Region.leafIn name size (draw: width -> height -> string)` tells a leaf the height `Region.measure` reports for it (a row's children get the row's height). `Region.leaf` is unchanged and ignores the height. With no height a `leafIn` is told `Region.unboundedHeight` (`Int32.MaxValue`). It adds one union case, `RegionLeafIn`. Key handling cannot see a leaf's height, so a program still keeps a page size in its model for PageUp and PageDown.

### No terminal

When stdin or the output is not a terminal, `CI` is set, or `TERM` is `dumb`, a `Program` does not run its loop (decision 6). `NoTerminal.decide` is the pure rule: from an `Environment` (`StdinIsTerminal`, `OutputIsTerminal`, `Ci`, `Term`) and the program's `NoTerminal` setting (`Fail`, `StaticView of Size`, `Custom`) it returns a `Launch`: `Run`, `Fail of message`, `UseStaticView of Size` or `UseCustom`. An unset `TERM` is not a reason. Building the `Environment` from the real process and acting on the `Launch` is the edge's job.

### Testing

`Scripted.run options program cues` (in `Flap.Tui`, built) feeds a list of cues to a program with no terminal, no threads and no waiting, and returns the final model, the frame after `Init` and after every input, the text the loop would have written (`Output`), the text that hands the terminal back (`Leave`), every flattened command seen, and whether it quit. A cue is `Send input` or `Advance span`; time is virtual, so `After` messages and ticks fall due when the clock reaches them (`After` before ticks when they fall due together). `Run` functions are called in place with a token that is never cancelled and their result is delivered next; a closure cannot be matched to a scripted result, so a test that wants another result builds the program with another function. The run stops at `Quit` after drawing that update's frame, and an endless chain of zero-delay `After`s is stopped with an error rather than hanging. `Flap.Tui`'s own tests pin frames and `Output` with `Snapshot.verify`. It stays out of `Flap.Testing` until the shape is proven; check with the owner before adding it (see AGENTS.md).

### The driver

`Tui.run options program` (`Tui.runWith host options program` for tests) returns an `Outcome`: `Quit model`, `Failed message`, `Printed` (a static view was written) or `UseCustom` (nothing ran; the caller runs its own handler). The caller decides what to print and exit with. `Options` holds the `Mode`, the `NoTerminal` fallback, the escape timeout and `CtrlCQuits` (default true: in raw mode Ctrl+C is the byte 3, so a program that ignored it would trap the user; false delivers it as a key).

`Host` is a record of functions: `Environment`, `Write`, `Size`, `Now`, `Await` (the one place the loop blocks), `Post`, `Spawn` and `Start` (enter raw mode and feed input, resizes and signals; it is given the loop's idempotent hand-back to call from an unhandled exception). `Host.system ()` is the real one: a `BlockingCollection` is the queue, a reader thread runs `EventReader` over `Stdin.source`, and `Terminal.OnResize`, `Console.CancelKeyPress` and SIGTERM post into it. A test host has a fake clock that moves only when the loop waits, scripted signals and a log, so the loop is tested with no threads and no sleeping (`FakeHost.fs`).

The loop's decisions are pure and shared with `Scripted.run`: `Timers` (when `After` messages and ticks fall due, and in which order), `Screen.start` and `Screen.stop` (the text), `NoTerminal.decide`, `Program.step` and `Render`. What is left in `Tui` is the plumbing: a `while` over `Await`.

- `Init`, `Update`, `View` and `Subscribe` run on the calling thread, one at a time. A `Run` function runs on the pool; its result, or its exception, is posted back as a call on the loop thread. An exception is rethrown there, after the terminal is handed back, so the caller sees it. A result after `Quit` is dropped, the token is cancelled and the loop does not wait.
- Every way out goes through one lock-guarded `leave` that writes `Screen.stop` and restores raw mode once. Writes after it are dropped, so an unhandled exception on another thread cannot draw over a restored terminal.
- A timer that falls due is delivered, then the queue is polled once without waiting, so a program that keeps asking for zero-delay work does not starve input. A tick that missed whole intervals carries on from the latest one instead of firing them back to back. `Event.Tick` carries the nominal interval.
- `Scripted.run` does not write bracketed paste on and off (`Screen` does, in the real loop), so its `Output` and `Leave` are what `Render` writes.

## Open decisions

1. ~~Package: new `Flap.Tui`, or inside `Flap.Console`?~~ **Settled: a new package, `Flap.Tui`, depending on `Flap.Console` and not on `Flap`.** It keeps `Flap.Console` free of the loop and raw input. It lives in `src/Flap.Tui` with `tests/Flap.Tui.Tests`; it is not packable, and not in `publish.sh` or the release workflow, until it is ready to ship.
2. ~~Inline mode in the first cut, or alternate screen only?~~ **Settled: support both.** Inline mode is the same loop without the alternate screen: it draws below the current line, redraws in place relative to where the UI started, and leaves the result in scrollback. It is what progress-style tools and pickers want, and `Cmd.Print` (a line written above the UI) only makes sense there. The cost is small now and expensive to retrofit. Alternate-screen-first is fine as an order of work; inline must be in before the loop's API is fixed. Absolute cursor moves from the spike do not carry over to inline, which needs cursor-relative moves and care when the terminal scrolls.
3. ~~Line diff first, or a cell buffer from the start?~~ **Settled for the first cut: line diff** (spike, `samples/Flap.TuiSpike`). Moving the cursor in a list rewrote 3 of 24 rows (296 bytes against 2311 for a full frame). Scrolling the list, or a page move, rewrites every list row (about 2.2 KB), which is still one `write`. Only a pty was available, so this measures what is written, not how it looks on screen. Revisit a cell buffer if scrolling flickers in a real terminal, or for wide lines and overlays.
4. ~~`Cmd.Run` threading~~ **Settled: thread pool, result posted to the loop's queue.** `Run (unit -> 'msg)` runs off the loop's thread and its result arrives as an ordinary `Msg`, so `update` stays single-threaded and pure. This works on netstandard2.1 and under Native AOT. The author's function must be thread-safe. A `Task`-based overload (`unit -> Task<'msg>`) can be added later behind `#if`, as `Blocking` does in `Flap`, because `Task` is not possible under Fable. Cancellation is designed in: the function receives a `CancellationToken`, which the loop cancels on `Quit`; a result that arrives after `Quit` is dropped and the loop does not wait for the function, so a long command should watch the token. The token type compiles under Fable.
5. ~~Raw mode on Unix without a dependency~~ **Settled for Unix: `tcgetattr`/`cfmakeraw`/`tcsetattr` P/Invoke.** Both ways work under Native AOT on osx-arm64 (published binary, no trim or AOT warnings) and both restore the terminal. P/Invoke wins: no child process (46 ms against 31 ms to first frame), and it also clears `ISIG`, so Ctrl+C is the byte 3. `stty` leaves `ISIG` on (Ctrl+C is a signal) and forks, which also triggers .NET's SIGCHLD terminal handling. Keep `stty` only as a fallback. Treat `termios` as an opaque buffer and let libc edit it (`cfmakeraw`): the struct is 72 bytes on macOS and 60 on Linux. Linux is untested. Windows needs `SetConsoleMode` on stdin (clear `ENABLE_LINE_INPUT`, `ENABLE_ECHO_INPUT`, `ENABLE_PROCESSED_INPUT`; set `ENABLE_VIRTUAL_TERMINAL_INPUT`) and on stdout (`ENABLE_VIRTUAL_TERMINAL_PROCESSING`), restoring the saved modes; not implemented.
6. ~~Non-terminal behaviour~~ **Settled: fail by default, with an opt-in fallback per program.** With no terminal (pipe, CI, `TERM=dumb`) a `Program` does not start its loop: it fails with a clear message that an interactive terminal is needed, as `NonInteractive.Fail` does for prompts. The author can opt into a fallback, either a static view (`View` rendered once at a default size and printed) or a plain handler, so the author decides what a non-interactive run means. A TUI that silently turns into a report when piped would surprise people.
7. Mouse support. Out of the first cut (non-goal above). The input decoder (`Flap.Tui`) drops SGR mouse reports (`ESC [ < b ; x ; y M`) whole, so they never reach the key stream; the legacy X10 form (`ESC [ M` plus three raw bytes) is not handled and would leak its three bytes as keys if X10 reporting were ever enabled. To decide: add `Mouse` events, enabled with `ESC [ ? 1000 h` and `ESC [ ? 1006 h` (SGR) and undone in the restore path, as `Screen` and `RawMode` do for the other modes. SGR only, no X10.
8. Focus events. The terminal sends `ESC [ I` and `ESC [ O` only after `ESC [ ? 1004 h`, which nothing sends yet, so the decoder drops them. To decide: whether the loop wants them (for example to pause ticks while the window is in the background). If so, a new `Event` case (additive), with the enable and disable handled and restored like the other modes.
9. Kitty keyboard protocol. Opt-in (`ESC [ > 1 u` and similar), so a terminal stays on the legacy encoding until the program asks; the decoder drops `ESC [ ... u` sequences whole. The legacy encoding cannot tell Ctrl+I from Tab, Ctrl+M from Enter, or report Shift on characters, and has no key release. To decide: whether any planned prompt or component needs that. Supporting it needs the enable and restore handshake, terminal detection (support varies), and event types (press, repeat, release) that `KeyPress` has no field for, so it is a larger change than a decoder case. Not needed for the first cut.

## Build order

1. `Screen`: alternate screen, raw mode, restore guard, line diff. A throwaway demo to find AOT and platform problems early.
2. Input parser with timeout read, `KeyPress`, scripted input for tests.
3. `Program` loop with `Cmd` and `Sub`, plus the scripted test runner. **Built**: the types, `Program.step`, `Render`, `Scripted.run`, `NoTerminal.decide`, `Timers`, `Screen` and the real driver `Tui.run` (see "The driver"). Checked on macOS arm64 with the published Native AOT binary (below). Not done: Windows (`RawMode` has no implementation), Linux and a real terminal emulator are unverified.
4. Height-aware `Region`. **Built**: `Region.leafIn` (see "Height-aware layout").
5. Components, one at a time: text input (**built**; sets the conventions above), list (`Picker`, **built**), table (`TableView`, **built**), tabs (`Tabs`, **built**), then scroll. The spike has a filter box (`TextInput` over `Viewport.filter`); checked through a pty against the published Native AOT binary on macOS arm64: typing, the cursor moves, word moves, kills, paste, wide characters, a long line, the terminal cursor sitting in the field and hiding when the list has focus.
6. A first real client: a subcommand that opens a filterable, scrollable table (`TableView` is the component for it; `samples/Flap.TuiSpike --table` is the demo).

## Spike findings (`samples/Flap.TuiSpike`, throwaway)

Checked on macOS arm64 with the published Native AOT binary, driven through a pty: quit with `q`, Ctrl+C as a byte, external SIGINT and SIGTERM, an unhandled exception on the loop thread and on a pool thread, and a resize. All restore the terminal (cooked mode, echo, cursor shown, main screen); SIGKILL cannot be handled and leaves it raw. `Terminal.OnResize` (SIGWINCH) redraws at the new size.

- `Console.OpenStandardInput()` on a terminal is a line reader: reads only complete on Enter, whatever the termios flags say. The raw reader must read fd 0 itself (`FileStream` over `SafeFileHandle 0`). This cost most of the debugging time; the real input parser must not use `Console.In` or `OpenStandardInput`.
- A `finally` is not enough: an unhandled exception terminates the process without running it (exit by SIGABRT). Restore from `AppDomain.UnhandledException` too, and make `Leave` idempotent and lock-guarded.
- In raw mode Ctrl+C is byte 3, not a signal, so the loop handles it. An outside SIGINT/SIGTERM needs `Console.CancelKeyPress` / `PosixSignalRegistration`.
- `Region.renderIn` already exists and fits the header, list and footer layout. A leaf only got a width, so the list had to compute its own page size from the height. This led to the height-aware leaf in build step 4 (`Region.leafIn`), which the spike now uses for drawing.
- The spike does not split a read that holds several keys (`jjj` in one read is ignored) and has no lone-Escape timeout. The input parser (build step 2) must do both.
- No `sprintf` anywhere; no AOT or trim warnings with `--reflectionfree`.

## Driver findings (`Tui.run`, `samples/Flap.TuiSpike`)

The sample now runs on `Tui.run` and the spike's own `Screen`, `RawMode` and reader are gone. Checked on macOS arm64 with the published Native AOT binary (`dotnet publish -c Release -r osx-arm64`, no trim or AOT warnings, no `sprintf`), driven through a pty, in the alternate screen and with `--inline`. After each run the pty is in cooked mode with echo, the cursor is shown, bracketed paste is off, and (alternate screen) the main screen is back:

- `q`, Ctrl+C as the byte 3, an external SIGINT, an external SIGTERM: exit 0.
- An exception in `Update`, an exception in a `Run` function (rethrown on the loop thread) and an exception nobody catches on a pool thread: the terminal is restored, then the process ends by SIGABRT with the runtime's message printed on the restored screen.
- A resize (the view redraws at the new size, inline too), `Cmd.Print` (a line in the scrollback inline, nothing in the alternate screen), a bracketed paste (one event), a lone Escape followed by a key (decoded as two keys), and one-second ticks.

Not verified: Linux (`cfmakeraw` and the `termios` size are the unknowns), Windows (no raw mode), a real terminal emulator (a pty shows what is written, not how it looks), SIGKILL (cannot be handled), and an inline UI taller than the window while it scrolls. The Fable build compiles the pure files (`Timers`, `Screen` included); `Host`, `Tui`, `RawMode` and `Stdin` are empty under Fable.

## Picker findings (`samples/Flap.TuiSpike`)

The spike's hand-written list is now `Picker` (single choice, the filter box passes its text in). Checked on macOS arm64 with the published Native AOT binary (no trim or AOT warnings, no `sprintf`), driven through a pty with a terminal emulator reading the output: typing in the filter narrows the list (200 rows to 100) and resets the cursor; arrows reach the list while the filter has focus; PageDown, PageUp, Home and End move and keep the cursor row in the window; Tab moves focus, hides the terminal cursor and turns on `j` and `k`; Enter selects; Escape in the list clears the filter; a resize to 6 and to 20 rows keeps the cursor row in view and shows the right page; quit restores the main screen and shows the cursor. The component also compiles under Fable (a project that calls `Picker`, built with `dotnet fable --lang js`); the output was not run, as no Node was available.

## TableView findings (`samples/Flap.TuiSpike --table`)

The table screen is a `TextInput` filter above a `TableView` of 200 rows (one long name at row 150, wide text and glyphs in some rows). Checked on macOS arm64 with the published Native AOT binary (`dotnet publish -c Release -r osx-arm64`, no trim or AOT warnings, no `sprintf`), driven through a pty with a terminal emulator reading the output: the filter narrows 200 rows to 99 and the header and border lines do not change; 14 PageDowns, End and the filter all leave the column widths as they were (the Name column is wide enough for row 150 from the first frame); exactly one pointer row at every step, and it is the cursor row; a resize to 60x8 and back to 100x20 keeps the cursor row in view and the page follows (12, 1, 12); Enter selects; `q` exits with code 0, the main screen is back, the cursor is shown and the pty is in canonical mode with echo. The component also compiles under Fable (a project that calls `TableView`, built with `dotnet fable --lang js`); the output was not run, as no Node version is set on this machine. Not checked: colour in the pty (the emulator was read as text; colour is covered by the view snapshots), Linux and Windows.

## Tabs findings (`samples/Flap.TuiSpike --tabs`)

The tabs screen is a `Tabs` bar (`List 200`, `Table 200`) over the list and the table, with one filter box for both; Tab cycles the focus filter, bar, content. Checked on macOS arm64 with the published Native AOT binary (`dotnet publish -c Release -r osx-arm64`, no trim or AOT warnings, no `sprintf`), driven through a pty (output read as text): Tab to the bar, Right and Left and the keys 1 and 2 switch between the list and the table (the active tab is bracketed, the content changes, the status line follows), End on the bar goes to the last tab, a resize to 22 columns still fits the bar, a resize to 12 columns scrolls it to `‹[Table 200]`, and back to 60 restores it; `q` exits with code 0 and the output contains the leave-alternate-screen, show-cursor and paste-off sequences. The component also compiles under Fable (`dotnet fable --lang js` in `src/Flap.Tui`); the output was not run. Not checked: the terminal's mode bits after exit (only the restore sequences were looked for), colour in the pty (covered by the view snapshots), a bar of many tabs on the real terminal (covered by the view snapshots and the width sweep test), Linux and Windows.
