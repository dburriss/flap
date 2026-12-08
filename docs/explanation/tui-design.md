# Design sketch: full-screen terminal UIs

Status: proposal, partly built. A throwaway spike exists (`samples/Flap.TuiSpike`). The input parser (build step 2) and the pure half of the program loop (build step 3: the program types, `step`, the frame diff, the scripted runner and the no-terminal decision) are built in the new `Flap.Tui` package, which is not packable yet. Not built: the real loop (threads, raw mode, the terminal driver), height-aware `Region`, and the components. It records the decisions to settle before writing code.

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

Stateful pieces are plain records with their own `update` and `view`, composed by the parent: `ListState` (on `Viewport`), `TextInput` (cursor, editing, optional mask), `Scroll`/viewport for long text and tables, `Tabs`. Focus is a field in the parent's model, not a framework feature. Overlays (modals) are drawn by the parent over the base frame at first; true z-order waits for a cell buffer.

### Height-aware layout

`Region.render` takes a width. Add a height-aware render (`Region.renderIn width height`) so vertical `Fill` and `Ratio` work, and make leaves `Size -> string` or give them a height-taking variant. This is the one change to existing public API and should be additive.

### No terminal

When stdin or the output is not a terminal, `CI` is set, or `TERM` is `dumb`, a `Program` does not run its loop (decision 6). `NoTerminal.decide` is the pure rule: from an `Environment` (`StdinIsTerminal`, `OutputIsTerminal`, `Ci`, `Term`) and the program's `NoTerminal` setting (`Fail`, `StaticView of Size`, `Custom`) it returns a `Launch`: `Run`, `Fail of message`, `UseStaticView of Size` or `UseCustom`. An unset `TERM` is not a reason. Building the `Environment` from the real process and acting on the `Launch` is the edge's job.

### Testing

`Scripted.run options program cues` (in `Flap.Tui`, built) feeds a list of cues to a program with no terminal, no threads and no waiting, and returns the final model, the frame after `Init` and after every input, the text the loop would have written (`Output`), the text that hands the terminal back (`Leave`), every flattened command seen, and whether it quit. A cue is `Send input` or `Advance span`; time is virtual, so `After` messages and ticks fall due when the clock reaches them (`After` before ticks when they fall due together). `Run` functions are called in place with a token that is never cancelled and their result is delivered next; a closure cannot be matched to a scripted result, so a test that wants another result builds the program with another function. The run stops at `Quit` after drawing that update's frame, and an endless chain of zero-delay `After`s is stopped with an error rather than hanging. `Flap.Tui`'s own tests pin frames and `Output` with `Snapshot.verify`. It stays out of `Flap.Testing` until the shape is proven; check with the owner before adding it (see AGENTS.md).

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
3. `Program` loop with `Cmd` and `Sub`, plus the scripted test runner. **Pure half built**: the types, `Program.step`, `Render`, `Scripted.run` and `NoTerminal.decide`. Still to do: the real loop (reader thread and queue, `Cmd.Run` on the thread pool, timers for `After` and `Sub.Tick`, `Resize` from SIGWINCH, cancelling on quit), the `Screen` that writes `Render`'s text and restores the terminal, enabling bracketed paste, and building the `Environment` from the process.
4. Height-aware `Region`.
5. Components, one at a time: list, text input, scroll, tabs.
6. A first real client: a subcommand that opens a filterable, scrollable table.

## Spike findings (`samples/Flap.TuiSpike`, throwaway)

Checked on macOS arm64 with the published Native AOT binary, driven through a pty: quit with `q`, Ctrl+C as a byte, external SIGINT and SIGTERM, an unhandled exception on the loop thread and on a pool thread, and a resize. All restore the terminal (cooked mode, echo, cursor shown, main screen); SIGKILL cannot be handled and leaves it raw. `Terminal.OnResize` (SIGWINCH) redraws at the new size.

- `Console.OpenStandardInput()` on a terminal is a line reader: reads only complete on Enter, whatever the termios flags say. The raw reader must read fd 0 itself (`FileStream` over `SafeFileHandle 0`). This cost most of the debugging time; the real input parser must not use `Console.In` or `OpenStandardInput`.
- A `finally` is not enough: an unhandled exception terminates the process without running it (exit by SIGABRT). Restore from `AppDomain.UnhandledException` too, and make `Leave` idempotent and lock-guarded.
- In raw mode Ctrl+C is byte 3, not a signal, so the loop handles it. An outside SIGINT/SIGTERM needs `Console.CancelKeyPress` / `PosixSignalRegistration`.
- `Region.renderIn` already exists and fits the header, list and footer layout. A leaf only gets a width, so the list had to compute its own page size from the height. This supports the height-aware leaf in build step 4.
- The spike does not split a read that holds several keys (`jjj` in one read is ignored) and has no lone-Escape timeout. The input parser (build step 2) must do both.
- No `sprintf` anywhere; no AOT or trim warnings with `--reflectionfree`.
