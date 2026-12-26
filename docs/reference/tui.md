# Full-screen UI (`Flap.Tui`) reference

`Flap.Tui` builds full-screen (or inline) terminal programs from plain records and pure functions. It has no attributes and no reflection, and everything except the real terminal driver is pure, so the pure part works under Native AOT and Fable and is tested without a terminal. This page lists what is in the package. For how to combine the parts, see [Menu bar, sortable table, viewer and form](../how-to/tui-widgets.md); for why they are shaped this way, see [Full-screen terminal UIs](../explanation/tui-design.md).

`Flap.Tui` depends on `Flap.Console` (drawing, `Look`, `Width`, `Region`) and on `Flap` (for `TuiCommand`, which makes a program the handler of a command). It targets `net10.0` and `netstandard2.1`.

Contents: [Program model](#program-model), [Input](#input), [Component conventions](#component-conventions), [Components](#components) ([TextInput](#textinput), [Picker](#picker), [TableView](#tableview), [Tabs](#tabs), [DocView](#docview), [Form](#form), [MenuBar](#menubar), [StatusLine](#statusline), [Overlay](#overlay)), [Layout and focus](#layout-and-focus), [Running a program](#running-a-program), [Testing a program](#testing-a-program).

## Program model

A program is an Elm-style record of four pure functions.

```fsharp
type Program<'model, 'msg> =
    { Init:      Size -> 'model * Cmd<'msg>
      Update:    Input<'msg> -> 'model -> 'model * Cmd<'msg>
      View:      Size -> 'model -> Frame
      Subscribe: 'model -> Sub<'msg> list }
```

| Type | Meaning |
|---|---|
| `Size` | `{ Width; Height }` in character cells |
| `Input<'msg>` | `Event` (from the terminal or loop) or `Msg` (a message the program sent itself) |
| `Frame` | `{ Lines: string list; Cursor: Cursor option }`. Lines are ANSI text; a line holding a newline is several lines, a line wider than the terminal is cut, lines past the height are dropped |
| `Cursor` | `{ Row; Column }`, zero-based within the frame; `None` hides the terminal cursor |

`Frame.ofLines lines`, `Frame.withCursor row column frame` and `Frame.shiftCursor rows columns frame` build and move frames. `shiftCursor` places a component's frame (whose cursor is relative to the component) inside a bigger one.

### Commands (`Cmd<'msg>`)

| Case | What the loop does |
|---|---|
| `Quit` | Stops the loop. The frame of the update that asked for it is still drawn |
| `Batch cmds` | Several commands, in order |
| `After (delay, msg)` | Delivers `msg` as `Input.Msg` after the delay |
| `Run f` | Runs `f: CancellationToken -> 'msg` off the loop's thread and delivers its result. The token is cancelled on `Quit`; a result after `Quit` is dropped. `f` must be thread-safe |
| `Print text` | Writes lines above the UI, so they stay in the scrollback. Inline mode only; ignored in the alternate screen |

`Cmd.none` is the empty command; `Cmd.flatten` unpacks every `Batch`.

### Subscriptions (`Sub<'msg>`)

`Sub.Tick interval` delivers an `Event.Tick` (the time since the last one) every `interval` while the subscription is in the list `Subscribe` returns. An interval of zero or less is ignored.

### Helpers

| Function | Result |
|---|---|
| `Program.ofEvents init update view` | A `Program<'model, unit>` whose `update` takes an `Event` directly, with no `Input.Msg` to match and no subscriptions (set `Subscribe` for ticks) |
| `Program.init program size` | The first model and its commands, flattened |
| `Program.step program input model` | The next model and its commands, flattened, with `Quit` left in the list as data. Nothing runs and nothing is drawn |
| `Program.quits cmds` | Whether the commands ask to quit |

## Input

The decoder turns the terminal's bytes into `Event`s.

| `Event` case | Meaning |
|---|---|
| `Key of KeyPress` | A key and its modifiers |
| `Paste of string` | Text from a bracketed paste, delivered as one event |
| `Mouse of MouseEvent` | A mouse report. Only sent after the program asked with `Options.Mouse`; dropped otherwise |
| `Resize of Size` | The terminal changed size |
| `Tick of TimeSpan` | A `Sub.Tick` fired |

### Keys

`KeyPress` is `{ Code: KeyCode; Ctrl; Alt; Shift }`. `KeyCode` is `Char of string` (one Unicode scalar; a shifted character arrives as itself, `J` not `j` with Shift), `Enter`, `Escape`, `Backspace`, `Tab`, `Up`, `Down`, `Left`, `Right`, `Home`, `End`, `PageUp`, `PageDown`, `Insert`, `Delete` and `F of int` (`F 1` to `F 12`).

A terminal cannot report every combination. The decoder produces Ctrl with a letter (`Ctrl+C` is `Char "c"` with `Ctrl`), Alt with anything, and Shift with keys that are not characters (Shift+Tab, Shift+Right).

| Function | Result |
|---|---|
| `KeyPress.plain code` / `ofChar text` | A key with no modifiers |
| `KeyPress.withCtrl` / `withAlt` / `withShift key` | The key with that modifier set |
| `KeyPress.ofKey key` | The `KeyPress` for a `Flap.Console.Key`, so code that produces `Key`s (prompts, scripted input) can feed a TUI |
| `KeyPress.toKey press` | The `Flap.Console.Key`, or `None` for anything `Key` cannot say (Alt, Shift, Insert, function keys, Ctrl with a non-letter) |

### Mouse

Mouse reports are off by default (`Options.Mouse = MouseMode.Off`), so the terminal keeps its own wheel and text selection. `MouseMode.Buttons` asks for press, release and wheel in the SGR form. It works only in the alternate screen; inline it is ignored. Motion and drag reports are not decoded.

`MouseEvent` is `{ Action; Column; Row; Shift; Alt; Ctrl }`, with zero-based cells from the top-left of the screen. `MouseAction` is `Press of MouseButton`, `Release of MouseButton`, `WheelUp`, `WheelDown`, `WheelLeft` and `WheelRight` (the sideways wheel, SGR buttons 66 and 67; many mice send none, so a sideways scroller also takes Shift with the wheel up and down); `MouseButton` is `Left`, `Middle` or `Right`.

| Function | Result |
|---|---|
| `MouseEvent.press button column row` / `release` / `wheel action column row` | Build an event with no modifiers |
| `MouseEvent.isPlain m` | No modifier held. Components act only on plain events |
| `MouseEvent.isIn box m` | The cell is inside the `RegionBox` |
| `MouseEvent.within box m` | The event with its position relative to the box, or `None` outside it. This is the hit test |
| `MouseEvent.hit name boxes m` | `within` for the first box called `name` in what `Region.place` returned |

### Reading input

`InputSource` (`{ Read: int -> ReadResult }`, with `InputSource.scripted steps` for tests) and `EventReader.create escapeTimeoutMs source` turn bytes into events. A lone `ESC` becomes Escape after `EventReader.defaultEscapeTimeoutMs` (50 ms).

## Component conventions

Every component follows the same shape. Each is a plain record the parent keeps in its model; there is no hidden state and no registry.

- **State** is a record (`TextInput`, `Picker`, `TableState`, `Tabs`, `DocView`, `Form`, `MenuBar`). It has `empty` or `init`.
- **Options** are a record (`PickerOptions<'a>`, ...) built from a function named `options`. Items, rows, lines, tabs and menus are *not* in the options or the state: the parent owns them and passes them to every call, so a count in a badge or a changed list is always current.
- **`update`** takes a `KeyPress` and returns `Updated<'state>`: `{ State; Outcome: KeyOutcome }`. `updatePaste` (where it exists) takes pasted text. `updateMouse` takes a `MouseEvent` relative to the component's top-left cell (use `MouseEvent.within`).
- **`view`** takes a `Look`, a `focused` flag and the size to draw in, and returns a `Frame` (or, for `StatusLine`, a string). A component draws only what fits; a width or height under 1 gives no lines.
- **Focus** is a field of the parent. The parent sends keys only to the focused component and passes `focused` to `view`.
- **`hints`** gives the focused component's key hints, most important first, for `StatusLine.view` and `StatusLine.merge`.

### `KeyOutcome`

| Case | Meaning |
|---|---|
| `Edited` | The key was used and the content changed (or, for `Tabs`, the active tab changed) |
| `Moved` | The key was used and the content did not change (the cursor moved, or there was nothing to do) |
| `Ignored` | Not the component's key: the parent keeps it (Tab, Ctrl+C, an unbound chord, a refused edit) |
| `Submitted` | Enter. The state is unchanged; the parent reads it |
| `Cancelled` | Escape. The state is unchanged; the parent decides what cancelling means |

`KeyOutcome.consumed outcome` is true for `Edited` and `Moved`. `Submitted` and `Cancelled` are reported, not consumed: the parent still answers them.

### Vi keys, the filter and focus

`ViKeys` makes `j` and `k` (and, for `DocView`, `g`, `G`, `h` and `l`) move like the arrow keys. Turn it on only when no text input has focus. `Focus.isShortcut capturesText press` says whether a one-letter key may act as a program shortcut: not when the focused item takes text and the key is text for it.

A list or table does not own its filter. The parent keeps the query (typically in a `TextInput`), passes it to every call, and calls `reset` when it changes.

## Components

| Component | What it is | Keys | Mouse |
|---|---|---|---|
| [`TextInput`](#textinput) | One-line editable field | yes | click places the cursor |
| [`Picker`](#picker) | List to choose one or several items from | yes | click, wheel |
| [`TableView`](#tableview) | Scrollable, selectable, sortable table | yes | click, header click, wheel |
| [`Tabs`](#tabs) | Tab bar | yes | click, wheel |
| [`DocView`](#docview) | Scrollable read-only document | yes | wheel (also sideways), scrollbar click |
| [`Form`](#form) | Labelled text fields, checkboxes and buttons with validation | yes | click |
| [`MenuBar`](#menubar) | Menus with dropdowns | yes | click |
| [`StatusLine`](#statusline) | One-line header or status band with key hints | no | no |
| [`Overlay`](#overlay) | A box drawn over a finished frame (modal, dropdown) | no | no |

### TextInput

A one-line field built on `Flap.Console.EditBuffer`. State is `{ Buffer: EditBuffer; Start: int }`.

`TextInputOptions` (`TextInput.options` is plain: no prompt, no placeholder, shown as typed, no limit, no filter):

| Field | Meaning |
|---|---|
| `Prompt` | Drawn before the text (`"> "`). Left out when there is no room. In no colour an unfocused input shows blanks instead, so focus shows without colour |
| `Placeholder` | Shown, muted, while the text is empty |
| `Echo` | `EchoMode`: as typed, masked (the default mask `•` is drawn as `*` in ASCII), or silent |
| `MaxLength` | `int option`: the most graphemes. Typing or pasting past it keeps what fits |
| `Filter` | `(string -> string option) option`: given the text an edit would give, `Some text` accepts it (possibly changed), `None` refuses it (`Ignored`, nothing changes) |

Functions:

| Function | Result |
|---|---|
| `TextInput.empty` / `init text` | An empty input, or one holding `text` with the cursor at the end (`MaxLength` and `Filter` are not applied) |
| `text` / `cursor state` | The text, and the cursor as a grapheme index |
| `setText text state` / `clear state` | Replace the text (cursor at the end) or remove it |
| `update options press state` | Handle a key |
| `updatePaste options pasted state` | Insert pasted text; line breaks and tabs become spaces, escape sequences are dropped; then `MaxLength` and `Filter` apply |
| `updateMouse options look width mouse state` | A plain left press puts the cursor on the character under the pointer (`Moved`). Everything else, and any press when the text is not shown, is `Ignored` |
| `reveal options look width state` | Move the window just far enough to show the cursor. Call it after `update` for a view that stays put while the cursor moves inside it |
| `view options look focused width state` | One line, with the cursor relative to the input |
| `hints options look` | `Ctrl+U clear`, `Ctrl+W word` |

Keys:

| Key | Action |
|---|---|
| Printable characters (with or without Shift) | Insert |
| Left, Right, Home, End, Ctrl+B, Ctrl+F, Ctrl+A, Ctrl+E | Move |
| Ctrl+Left, Ctrl+Right, Alt+Left, Alt+Right, Alt+B, Alt+F | Move by word (which one a terminal sends for Option or Ctrl with the arrows depends on its settings; macOS terminals send Alt+B and Alt+F) |
| Backspace (also Ctrl+H), Delete | Delete a character |
| Ctrl+D | Delete a character; `Ignored` when the text is empty, so a parent can use it as end of input |
| Ctrl+W, Alt+Backspace | Delete the word before the cursor |
| Alt+D | Delete the word after the cursor |
| Ctrl+K, Ctrl+U | Delete to the end, to the start |
| Enter | `Submitted` |
| Escape | `Cancelled` |

Everything else (Tab, Up, Down, PageUp, PageDown, Insert, function keys, other chords) is `Ignored` and never inserted as text. Not covered: several lines, selection, undo, a yank buffer.

### Picker

A list to choose one or several items from, with a cursor, paging and an optional filter query.

`PickerOptions<'a>` (`Picker.options label` is single choice, clamped, no vi keys, with a position footer, `WheelStep = 3`, `EscClears = true`):

| Field | Meaning |
|---|---|
| `Label` | `'a -> string`: how an item is shown. The filter query is matched against it, so build columns or an icon into the label |
| `Multi` | Several items can be chosen (Space, Ctrl+A, Ctrl+D) |
| `Wrap` | Up and Down go from one end to the other. Off by default, because a held key would jump from the last row to the first. PageUp, PageDown, Home and End never wrap |
| `ViKeys` | `j` and `k` move like Down and Up |
| `ShowPosition` | Show `3/120` under the rows when the list is longer than its height (and the height is at least 3) |
| `WheelStep` | Rows moved by one wheel turn |
| `EscClears` | `Multi` only: Escape first clears the chosen items (`Edited`) and reports `Cancelled` only when none are chosen |

State: `{ Cursor: int; Chosen: Set<int>; Page: int; Top: int option }`. `Cursor` indexes the *filtered* rows; `Chosen` holds indices into the *original* list, so a choice survives a change of filter. `Page` is what PageUp and PageDown move by, and `Top` is set only by a click, so the list does not jump under the pointer.

Functions (`items` is the parent's list, `query` the filter):

| Function | Result |
|---|---|
| `Picker.empty` | Nothing chosen, cursor on the first row, a page of 10 |
| `reset state` | Cursor to the first row. Call it when the query changes |
| `withPage page state` / `pageOf options height` / `withHeight options height state` | Set the page size. `pageOf` is the number of rows a list `height` tall shows (less one for the footer); `withHeight` is `withPage (pageOf ...)`. Pass the height of the list's own box (`Layout.heightOf`) |
| `clearChosen state` | Nothing chosen |
| `current options items query state` | The row under the cursor as `(index in the full list, item)`, or `None` |
| `chosen items state` | The chosen items in list order, including those the query hides |
| `update options items query press state` | Handle a key |
| `updateMouse options look width height items query mouse state` | A left press on a row moves the cursor (`Moved`) without scrolling; in `Multi` a press on the checkbox toggles the row (`Edited`); the wheel moves the cursor by `WheelStep`, stopping at the ends. Everything else is `Ignored` |
| `view options look focused width height items query state` | The window of rows that keeps the cursor in view, then the footer |
| `hints options look` | `↑↓ move` and `Enter choose`; with `Multi`, `Space toggle` and `Ctrl+A all` instead of choosing one |

Keys:

| Key | Action |
|---|---|
| Up, Down, Ctrl+P, Ctrl+N (and `k`, `j` with `ViKeys`) | Move one row (`Moved`) |
| PageUp, PageDown | Move by `Page` |
| Home, End | First and last row |
| Enter | `Submitted`. Single: `Ignored` when there are no rows. Read the result with `current` or `chosen` |
| Escape | `Cancelled`; with `Multi` and `EscClears`, `Edited` (clearing the chosen items) while any are chosen |
| Space (`Multi`) | Toggle the row under the cursor |
| Ctrl+A (`Multi`) | Choose every visible row |
| Ctrl+D (`Multi`) | Clear every visible row (`Edited` when something changed, else `Moved`). Single, it is `Ignored`, so a parent can use it as end of input |

`view` draws the cursor row with a pointer (`❯`, `>` in ASCII) in the accent colour when focused (muted when not, so the position shows without colour). In `Multi` each row has a checkbox. In a narrow width the checkbox goes first, then the pointer. Labels are cut with an ellipsis, and an empty list shows `no matches` (or `no items`). Not covered: grouping, headers, rows taller than one line, loading more rows.

### TableView

A scrollable, selectable table built on `Picker`: it uses the same keys and selection and adds columns and sorting. Column widths come from *all* the rows, so they do not change as you scroll, filter or sort (one pass over the rows per `view`; cap a column with `Table.maxWidth` for a very large table). Only the visible window is laid out.

`TableViewOptions<'a>` (`TableView.options table cells` is single choice, clamped, no vi keys, with a footer, `WheelStep = 3`, no sorting, and a filter that matches any cell):

| Field | Meaning |
|---|---|
| `Table` | The `Flap.Console` `Table` for the columns, alignment, widths, border, header and padding. The view sets the rows, clears the title, caption, footer and row separators, and makes every column `Truncate`, so a row is one line. `Border.markdown` is not meaningful |
| `Cells` | `'a -> string list`: the text of each cell of a row, in column order (missing cells are empty, extras dropped) |
| `Filter` | `'a -> string`: what the query is matched against (all cells joined with a space by default) |
| `Multi`, `Wrap`, `ViKeys`, `ShowPosition`, `WheelStep`, `EscClears` | As in `PickerOptions` |
| `Compare` | `(int -> 'a -> 'a -> int) option`: how two rows compare by a column index. `None` is a table that cannot be sorted |

State is `TableState`: `Picker`'s fields plus `Sort: TableSort option`, where `TableSort` is `{ Column: int; Descending: bool }`. The cursor indexes the rows as shown (filtered and sorted); `Chosen` holds indices into the parent's original list, so a choice follows its row through any sort. The parent's list is never reordered.

| Function | Result |
|---|---|
| `TableView.compact table` | The table with `Border.minimal`: no frame, a styled header and one rule under it. It spends 2 lines on chrome instead of the 4 of a boxed border |
| `sortable options` | Turn sorting on with `compareCells` |
| `compareCells cells` | Compare by the text of one cell (styles removed, trimmed): numbers compare as numbers and come before text, text compares ignoring case, then by case |
| `empty`, `reset`, `withPage`, `clearChosen`, `current`, `chosen` | As in `Picker` (`current` takes the sort into account) |
| `pageOf options height` / `withHeight options height state` | The rows a table `height` tall pages by: the height less the header and border lines and, when shown, the footer. If the height cannot hold the header, borders and one row, `view` drops them and the page is the whole height |
| `rows options items query state` | The rows in the order shown, each with its index in `items` |
| `sortBy options items query sort state` | Set the sort (`None` for the parent's order), keeping the cursor on its row |
| `update options items query press state` | Handle a key |
| `updateMouse options look width height items query mouse state` | As in `Picker`, plus: with `Compare` set, a press on a column's header sorts by it, or reverses the sort when it is already the sort column (`Edited`). A press on a border, the footer, past the last row, or on the header of a table that cannot be sorted is `Ignored` |
| `view options look focused width height items query state` | The header and borders, the window of rows, the footer |
| `hints options look` | The list's hints, then `< > sort` and `r reverse` when the table can be sorted |

Keys are `Picker`'s, plus these when `Compare` is set (all `Edited`; without `Compare` they are `Ignored`): `>` and `<` sort by the next and previous column (ascending), and `r` reverses the direction. Left and Right are `Ignored`: a wide table is truncated column by column, never scrolled sideways.

The sort column's header ends in `▲` or `▼` (`^` or `v` in ASCII), and every header keeps room for the mark so columns do not move. In ASCII the border is `+`, `-` and `|` and a cut cell ends in `...`. Not covered: sideways scrolling, sorting by several columns, wrapped rows, a title, caption or totals row, highlighting the matched text.

### Tabs

A tab bar. The bar does not own the content: the parent draws what belongs to the active tab.

`TabsOptions<'a>` (`Tabs.options label` is clamped, with number keys, no Tab keys, no rule, no badges):

| Field | Meaning |
|---|---|
| `Label` | `'a -> string`: the name of a tab |
| `Badge` | `'a -> string option`: a short mark after the label, such as a count. When the bar is too narrow, the label is cut and the badge is kept |
| `Wrap` | Left and Right (and Tab and Shift+Tab with `TabKeys`) go from one end to the other. Home, End and the number keys never wrap |
| `TabKeys` | Tab and Shift+Tab move between tabs. Off by default, because they are usually the parent's focus keys |
| `NumberKeys` | `1` to `9` jump to that tab; a number past the last tab is `Ignored` |
| `Rule` | Draw a rule under the bar (two lines instead of one) |

State is `{ Active: int }`. An index past the last tab counts as the last.

| Function | Result |
|---|---|
| `Tabs.empty` | The first tab active |
| `select index state` | That tab active (negative is the first) |
| `active count state` | The active index limited to the tabs that exist (0 when there are none). Use it to pick what to draw when the tabs may have changed |
| `height options` | 2 with a `Rule`, else 1. Use it for the height of the `Region` leaf |
| `update options items press state` | Handle a key |
| `updateMouse options look items width mouse state` | A left press on a tab makes it active (`Edited`, or `Moved` when it already was); on the `‹` or `›` mark it moves to the previous or next tab; the wheel goes to the previous (up) or next (down) tab, including `Wrap` |
| `view options look focused width items state` | One line, then the rule when `Rule` |
| `hints options look` | `←→ tab`, and `1-9 jump` with `NumberKeys` |

Keys: Left and Right (previous and next, clamped or wrapping), Home and End (first and last), `1` to `9` with `NumberKeys`, Tab and Shift+Tab with `TabKeys`. `Edited` means the active tab changed, which is when the parent switches its content; `Moved` means the key was used and nothing changed. Everything else is `Ignored`.

The active tab is drawn `[Label]` (accent colour when focused) and the others ` Label ` muted, so the active tab shows without colour and changing it does not move its neighbours. When the tabs do not fit, a window of whole tabs is centred on the active one, with `‹` before and `›` after when tabs are hidden (`<` and `>` in ASCII). Not covered: closable or reorderable tabs, vertical tabs.

### DocView

A scrollable, read-only view of a document given as lines that are already styled, so any highlighter can feed it (`JsonHighlight`, `YamlHighlight` and `MarkdownHighlight` from `Flap.Console`, see the [Highlighting reference](highlighting.md) and its [Markdown section](highlighting.md#markdown-highlighting); a `Markup` render; plain text). Use `renderThemed` for a line-per-line result, or `renderWrapped` when you want the colour to survive your own wrapping. Scrolling depends on how many rows the lines wrap to, which depends on the width, so `update` takes the width and height the view is drawn in (from `Layout.box`).

`DocViewOptions` (`DocView.options` wraps, with a scrollbar, no vi keys, `WheelStep = 3`, no line numbers, `TabWidth = 8`):

| Field | Meaning |
|---|---|
| `Wrap` | Word-wrap long lines (`Width.wrapIndented`, keeping a line's leading spaces as the indent of the rows it wraps onto, and its styles across the break). Off, a line is one row and the view scrolls sideways; an ellipsis at either edge says the line goes on that way |
| `Scrollbar` | Draw a scrollbar in the last column when the document is longer than the view. The column is kept free whenever this is on, so wrapping does not change when the bar appears |
| `ViKeys` | `j`, `k`, `g`, `G`, `h`, `l` move like Down, Up, Home, End, Left, Right |
| `WheelStep` | Rows scrolled by one wheel turn; a sideways turn scrolls twice as many columns |
| `LineNumbers` | Number the lines in a muted gutter on the left that does not scroll sideways; a wrapped line is numbered on its first row. Left out when it would leave no room for text |
| `TabWidth` | Tab stops every this many columns: tabs become spaces (`Width.expandTabs`) before the lines are wrapped or measured |

State is `{ Scroll: int; Column: int }`: the first row in view (a row is a line, or part of a wrapped line) and, with `Wrap` off, the first column in view. Both are clamped to the document. `DocPosition` is `{ First; Shown; Total; Column; Widest }`.

The rows are worked out once for a list of lines at a width and kept, so a big document is not wrapped again on every key: pass the same list (the same object) to `update`, `position` and `view` until the text changes. A new list keeps the rows of each line that is the same string at the same place, so changing a few lines of a big document (marking a search match), or resizing one that is not wrapped, wraps only what changed.

| Function | Result |
|---|---|
| `DocView.empty` / `scrollTo row state` / `scrollToColumn column state` | At the top / with `row` first in view / with `column` first in view |
| `position options width height lines state` | Where the view is: the first row in view (zero-based), the rows shown, the rows the document has at that width, the first column in view and the widest row's columns |
| `rowOfLine options width lines line` | The first row of a line (zero-based) at that width, counting the rows wrapped lines take |
| `reveal options width height lines line column state` | Scrolled so the line, and with `Wrap` off its display column, are in view (what is in view does not move): for bringing a search match into view |
| `percent position` | How far down, 0 to 100 (100 when it all fits or the bottom is in view) |
| `update options width height lines press state` | Handle a key |
| `updateMouse options width height lines mouse state` | The wheel scrolls by `WheelStep`; a left press on the scrollbar scrolls so that row of the bar is where the thumb is. With `Wrap` off the sideways wheel, and Shift with the wheel (up is left), scroll twice `WheelStep` columns. All `Moved`; everything else `Ignored` |
| `view options look focused width height lines state` | The rows in view, with a track (`│`, `|` in ASCII) and a thumb (`█`, `#`) when `Scrollbar` and the document is longer than the height. With `Wrap` off, from the state's column, colours and links carried into the part shown, half of a wide character at an edge a space, and a muted ellipsis on a side the line goes on. The frame has no cursor |
| `hints options look` | `↑↓ scroll`, `←→ sideways` (with `Wrap` off), `PgUp/PgDn page`, `Home/End` |

Keys: Up and Down (and `k`, `j` with `ViKeys`) scroll one row; PageUp and PageDown a page (the height less one row, so a line of context stays); Home and End (`g`, `G`) go to the top and bottom. With `Wrap` off, Left and Right (`h`, `l`) scroll half the text's width sideways, up to the widest line. All report `Moved`, also at the ends. Escape is `Cancelled`, for the parent to close the view. Everything else, Enter included, is `Ignored`, and so are Left and Right with `Wrap` on. Not covered: search itself (`rowOfLine` and `reveal` help a parent that searches), selecting text.

### Form

A container of labelled fields with its own focus order, validation messages and submit and cancel outcomes.

A `FormField` is `{ Id: string; Label: string; Kind: FormFieldKind }`, built with `FormField`:

| Builder | Kind |
|---|---|
| `FormField.text id label` | `Text` with plain `TextInput` options |
| `FormField.textWith options id label` | `Text` with these `TextInputOptions` (a placeholder, a mask for a password, a limit, a filter) |
| `FormField.checkbox id label` | `Checkbox` |
| `FormField.submit id label` | `Submit`: validates, and reports `Submitted` only when valid |
| `FormField.cancel id label` | `Cancel`: reports `Cancelled`, as Escape does |

Buttons are drawn together on one row after the other fields, in the order given, and take Tab in that order.

`FormOptions` (`Form.options fields` has nothing to validate and Tab wraps):

| Field | Meaning |
|---|---|
| `Fields` | The fields, in focus order |
| `Validate` | `Form -> (string * string) list`: `(field id, message)` pairs; an empty list is a valid form. Run when a `Submit` button is pressed, and again for a field that shows a message each time it changes, so the message goes as soon as it is fixed. A message for an id that is not a field (or is a button) is shown above the buttons, for the form as a whole |
| `Wrap` | Tab on the last field goes to the first (Shift+Tab on the first to the last). Off, those are `Ignored`, so the parent can move focus out of the form, to a `Picker` it hosts beside it |

State is `{ Focus; Texts; Checked; Errors; Pressed }`.

| Function | Result |
|---|---|
| `Form.init options` | Every text field empty, every box unchecked, focus on the first field |
| `textOf id state` / `setText id text state` | Read or set a text field's value (`""` for an id that is not one) |
| `isChecked id state` / `setChecked id value state` | Read or set a checkbox |
| `focused state` / `focusOn id state` | The id of the focused field, or move the focus (when the parent moves it back into the form) |
| `pressed state` | The button that ended the form after `Submitted` or `Cancelled` from a button (`None` for Escape) |
| `errors state` | The validation messages shown, by field id |
| `capturesText options state` | Whether the focused field takes text. Use it with `Focus.isShortcut` to keep one-letter shortcuts out of it |
| `update options press state` | Handle a key |
| `updatePaste options pasted state` | Paste into the focused text field; `Ignored` on any other field |
| `height options state` | The rows the form takes: one per field, one per message shown, and a gap and a row for the buttons. Use it for the height of the `Region` leaf |
| `updateMouse options look width mouse state` | A left press on a text field focuses it and places the cursor (`Moved`); on a checkbox row it focuses and toggles it (`Edited`); on a button it presses it as Enter does. Everything else is `Ignored` |
| `view options look focused width state` | One row per field, messages under their fields, the buttons sharing the last row. The frame's cursor is in the focused text field |
| `hints options look state` | What the focused field's keys do, then `Tab next` and `Esc cancel` |

Keys:

| Where | Key | Action |
|---|---|---|
| Any field | Tab, Shift+Tab | Next and previous field (see `Wrap`) |
| Any field except a button | Up, Down | Next and previous field |
| Text field | the `TextInput` keys | Edit. Enter moves to the next field |
| Checkbox | Space | Toggle (`Edited`). Enter moves to the next field |
| Button | Enter, Space | Press it |
| Button | Left, Right | Move between the buttons |
| Anywhere | Escape | `Cancelled`, the state unchanged |

A `Submit` button runs `Validate`. With no messages it reports `Submitted` (read `Form.pressed` for which button). Otherwise it shows the messages, moves the focus to the first field with one and reports `Edited`. A message is drawn on the row under its field after `✘` in the failure colour. Not covered: fields side by side, several-line text, a field's own help text, scrolling a form taller than its box.

### MenuBar

A horizontal bar of menus, each with a dropdown drawn over the screen. The bar is modal while open: give it keys and mouse events first when `MenuBar.isOpen`; while closed, give it the keys too, because it opens on F10 and Alt-letter and ignores the rest.

Build the menus with `MenuBar.menu title entries` (a `Menu<'v>`), `MenuBar.item label value`, `MenuBar.itemWithHint label hint value` (a hint is drawn at the right, such as `Ctrl+S`) and `MenuBar.separator`. An item carries a value of your type. State is `{ Selected; Entry; Open }`, and both indices are kept when the menu closes, so `current` reads what was chosen.

| Function | Result |
|---|---|
| `MenuBar.empty` | Closed, the first menu highlighted |
| `isOpen state` / `height` | Whether a dropdown is open; the bar's height (1) |
| `openAt menus index state` / `close state` | Open menu `index` with its first item highlighted / close the dropdown |
| `current menus state` | The value of the highlighted item (`None` when it is not an item). Read it after `Submitted` |
| `update menus press state` | Handle a key |
| `updateMouse look width menus mouse state` | `mouse` is relative to the bar's top-left cell, so row 0 is the bar and the rows under it are the dropdown (do not use `MouseEvent.within` with the bar's one-line box). A press on a title opens its menu (`Moved`), or closes it when it is the open one (`Cancelled`); a press on an item chooses it (`Submitted`, menu closed); a press elsewhere while open closes it (`Cancelled`). While a menu is open every other event is `Moved`, so nothing under the dropdown reacts; while closed they are `Ignored` |
| `view look width menus state` | The bar as a band in the theme's `Header` style, inverse, each title as ` Title `; the open one as `[Title]` in the accent colour |
| `dropdown look width menus state` | The open dropdown as `(column, lines)` (moved left to fit the width), or `None`. For a parent that places it itself |
| `overlay look size row menus state lines` | `lines` with the open dropdown drawn under the bar (which is at `row`). Draw it last, over everything else |
| `hints look state` | Open: `Enter choose`, the arrows and `Esc close`. Closed: `F10 menu` |

Keys:

| State | Key | Action |
|---|---|---|
| Closed | F10 | Open the last menu used (the first at the start) (`Moved`) |
| Closed | Alt with a letter | Open the menu whose title starts with it (`Moved`) |
| Open | Left, Right | Previous and next menu (wrapping) |
| Open | Up, Down | Previous and next item (wrapping, over separators) |
| Open | Home, End | First and last item |
| Open | a letter | The next item that starts with it |
| Open | Alt with a letter | That menu |
| Open | Enter | Close and `Submitted` |
| Open | Escape, F10 | Close and `Cancelled` |

Not covered: submenus, disabled items, checked items, a mnemonic other than the first letter.

### StatusLine

A one-line band for a header or a status line, in the theme's style for a `ThemeElement` made inverse. Pure functions returning strings.

| Function | Result |
|---|---|
| `StatusLine.view look element width left hints` | Exactly `width` columns (wide characters counted). `left` is the text at the start, cut with the glyph set's ellipsis if it does not fit (then no hints are shown). `hints` are right-aligned, joined by two spaces, and the last ones that do not fit are dropped, never cut in half. `Header` suits a title and `Info` a status line. A width under 1 gives an empty line |
| `StatusLine.merge focused program` | The hints for `view`: the focused component's first (they say what the keys do now), then the program's (`q quit`, `? help`), leaving out a program hint whose key a component hint already names (a hint's key is its text before the first space). Empty and repeated hints are dropped |

The focused component's `hints` function supplies `focused`: `Picker.hints`, `TableView.hints`, `Tabs.hints`, `DocView.hints`, `Form.hints`, `MenuBar.hints` and `TextInput.hints`.

### Overlay

Draws a box over a frame that is already rendered: a modal, a dropdown or a help overlay. `Region` only places tiles side by side, so this works on the finished lines. The box replaces the cells under it, the rest of each line is cut at the right display columns (a wide character counts as two, an escape sequence as none and is never split), and the line's style is put back after the box.

| Function | Result |
|---|---|
| `Overlay.at size row column box base` | `base` with `box` drawn with its top-left cell at `row` and `column` (zero-based). The box is made rectangular, then clipped to `size`; a negative `row` or `column` is taken as 0. A `base` shorter than the box reaches gets empty lines |
| `Overlay.centre size box base` | `at` with the box centred (the extra row or column goes below and to the right) |
| `Overlay.dialog look title width lines` | A bordered, titled box for `at` or `centre`, in the look's theme and glyph set. As wide as its longest line plus the border and one column of padding, never wider than `width`; a line that does not fit is word-wrapped with its leading spaces as the hanging indent, so the box grows taller. An empty `title` draws none |

## Layout and focus

`Layout` asks a `Flap.Console` `Region` where a named leaf sits, so a screen defines its layout once: `View` draws the region, and sizes (a list's page) and hit tests (the mouse) read the same region.

| Function | Result |
|---|---|
| `Layout.box region name size` | The `RegionBox` of the first leaf called `name` when `region` is placed in `size`, or `None` |
| `Layout.heightOf region name size` | That leaf's height, or 0 |

`Focus` is a focus ring over a plain `'id list` the parent builds from its model (what is not shown is not in the list). The shape is provisional.

| Function | Result |
|---|---|
| `Focus.next ring current` / `previous ring current` | The id after / before `current`, wrapping. When `current` is not in the ring: the first / the last. `None` only for an empty ring |
| `Focus.keep ring fallback current` | `current` while it is in the ring, else `fallback` |
| `Focus.move ring current press` | Tab moves to the next id and Shift+Tab to the previous; any other key is `None`. Check it before the component when the component ignores Tab |
| `Focus.isShortcut capturesText press` | Whether the key may be a program-wide shortcut. Not when the focused item captures text and the key is text for it (a character with no Ctrl or Alt) |

## Running a program

### `Tui.run`

`Tui.run options noTerminal program` runs a program on the real terminal and `Tui.runWith host options noTerminal program` runs it on any `Host`. The result is an `Outcome<'model>`.

`Options` (`Tui.options` is the alternate screen, the default escape timeout, Ctrl+C quits, no mouse):

| Field | Meaning |
|---|---|
| `Mode` | `Mode.AlternateScreen` (the program has the whole terminal and the shell's screen comes back) or `Mode.Inline` (below the current line, in the normal screen, so what is drawn stays in the scrollback) |
| `EscapeTimeoutMs` | How long to wait after a lone Escape for the rest of a key sequence |
| `CtrlCQuits` | Ctrl+C quits without the program seeing it. In raw mode it is the byte 3, not a signal, so a program that ignored it would trap the user. Set false to receive it as `Event.Key` |
| `Mouse` | `MouseMode.Off` or `MouseMode.Buttons` (alternate screen only) |

| `Outcome` case | Meaning |
|---|---|
| `Quit (model, reason)` | The loop ran and ended with the last model |
| `Failed message` | Nothing ran: there is no terminal (`NoTerminal.Fail`) or raw mode could not be entered. Print the message and exit non-zero |
| `Printed` | There is no terminal and a static view was written once |
| `UseCustom` | There is no terminal and the program asked for its own handler; the caller runs it |

`QuitReason` is `Requested` (`Cmd.Quit`), Ctrl+C typed (only with `CtrlCQuits`), SIGINT, SIGTERM, or stdin closed. The first reason wins.

One queue merges decoded input, resizes, `Cmd.After` and `Sub.Tick` timers and `Cmd.Run` results, so `Init`, `Update`, `View` and `Subscribe` all run on the calling thread, one at a time. The terminal is handed back on a quit, Ctrl+C, SIGINT, SIGTERM, closed input, an exception from `Init`, `Update`, `View` or a `Run` function (rethrown after the terminal is restored), and an unhandled exception on any thread. The real driver is .NET only; it is empty under Fable.

### Without a terminal

`NoTerminal.decide env fallback` is the pure rule. `Environment` is `{ StdinIsTerminal; OutputIsTerminal; Ci; Term }`. There is no terminal when stdin or the output is not a terminal, `CI` is set, or `TERM` is `dumb` (an unset `TERM` is not a reason). `NoTerminal.reasons env` lists them.

| `NoTerminal` | What happens |
|---|---|
| `Fail` (the default) | Fail with `An interactive terminal is needed (<reasons>).` A UI that quietly became a report when piped would surprise people, so a fallback is opt-in |
| `StaticView size` | Render the first view once at `size` and print it |
| `Custom` | Hand over to the author's own handler |

### As a command (`TuiCommand`)

`TuiCommand` makes a program the handler of a Flap command. `--help`, `--version`, completions and generated docs never reach the handler, so a command that opens a UI is documented like any other, and middleware and the `before` and `after` hooks run around it. The program is built from the `Context`, so it can read the parsed args and `Context.Theme`.

| Function | Without a terminal |
|---|---|
| `TuiCommand.handler options program exit cmd` | Fails with `error: An interactive terminal is needed (...)`, exit code 1 |
| `TuiCommand.handlerStatic size options program exit cmd` | Writes the first view once at `size`, exit code 0 |
| `TuiCommand.handlerWith fallback options program exit cmd` | Runs `fallback: Context -> Result<int, HandlerError>`, a normal handler body, so `mytool tui --json` or a pipe still works |

`program` is `Context -> Program<'model, 'msg>` and `exit` turns the last model into the exit code. The exit code is `exit model` when the program quit or stdin closed, 130 (`TuiCommand.InterruptedCode`) for Ctrl+C typed or SIGINT, and 143 (`TuiCommand.TerminatedCode`) for SIGTERM, so a wrapper can tell a cancelled UI from a finished one. A `Failed` outcome is `error: ...` on stderr in the theme, exit code 1. `TuiCommand.run` is the body on a given `Host`, which a test calls with a fake one.

### Lower-level pieces

`Host` is a record of functions (environment, write, size, clock, wait for the next signal, post, run on the thread pool, start the terminal) so the loop can be driven with a fake clock, fake input and no threads; `Host.system ()` is the real one and `Host.ofTerminal term` draws on a given `Flap.Console` terminal.

Both read keys from stdin. A program whose stdin carries data (`cat app.log | viewer`) reads its keys from the controlling terminal instead: `Host.controlling term` is the real host with keys from `/dev/tty` (`None` when there is none, or on Windows), so read the data first, then `Tui.runWith host options noTerminal program`. `Host.ofTerminalWith term input raw` is the general form: keys from the source `input ()` makes and raw mode from `raw`, both called by `Start`; its `Environment` says stdin is a terminal, whatever stdin is. `ControllingTerminal.open' ()` gives the `/dev/tty` source and its raw mode (`RawMode.enterOn` its descriptor) on their own. `Render` (the `Mode` and the diff from one frame to the next) and `Screen` (the setup and hand-back text, with bracketed paste and mouse reporting) are the pure parts the driver uses.

## Testing a program

A program is pure, so it is tested without a terminal.

### `Scripted.run`

`Scripted.run options program cues` runs a program from a script with no terminal, no threads and no waiting. Time is virtual.

`ScriptOptions` is `{ ScreenSize: Size; Mode: Mode }`. A `Cue<'msg>` is `Send input` (deliver it now) or `Advance span` (let virtual time pass; due `Cmd.After` messages and ticks are delivered, in the order they fall due).

- `Init` runs first; then each `Send` is delivered, and a frame is drawn after every input.
- A `Cmd.After` is delivered once the clock reaches its delay. A `Cmd.Run` function is called at once, in place, with a token that is never cancelled, and its result is delivered next.
- When several are due together, `After` messages go first (in the order asked), then ticks (shortest interval first).
- A `Sub.Tick` runs while `Subscribe` lists it: it starts when it first appears and stops when it disappears.
- A `Resize` input changes the size later views use.
- The run stops at `Cmd.Quit`, after drawing that update's frame.

`ScriptResult` is `{ Model; Frames; Output; Leave; Cmds; Quit }`: the final model, the frame after `Init` and after every input, the text the loop would have written (setup, each draw, each `Cmd.Print`), the hand-back text, every command returned, and whether the run ended because the program quit.

### `Testing`

| Function | Result |
|---|---|
| `Testing.press code` / `key c` | An input for a key with no modifiers / for one character |
| `Testing.typed text` | An input for each character, as if typed |
| `Testing.click column row` / `wheelDown` / `wheelUp` / `wheelLeft` / `wheelRight` | A left click, or a wheel turn, at that cell |
| `Testing.lines frame` / `text frame` | The frame as the screen shows it (styles removed), as lines or as one string |
| `Testing.frameText frame` | The frame for a snapshot: each line between `|` bars so trailing spaces show (escape sequences kept), then `cursor row,column` or `no cursor` |
| `Testing.find needle frame` | The `(column, row)` of the first appearance of `needle` (wide characters count 2, escape sequences 0), or `None` |
| `Testing.clickOn needle frame` | A left click on the first appearance of `needle`. Fails with the frame in the message when the text is not there, so a layout change does not break hard-coded coordinates |

Positions are zero-based, the same as `MouseEvent`. For `Cli.run` and `Snapshot`, which test the command around a program, see the [Testing reference](testing.md).
