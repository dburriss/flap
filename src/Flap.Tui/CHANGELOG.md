# Flap.Tui changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- New package `Flap.Tui` (not packable yet), depending on `Flap.Console` and not on `Flap`.
- `KeyPress` (a `KeyCode` plus Ctrl, Alt and Shift) and `Event` (`Key`, `Paste`), with `KeyPress.ofKey` and `KeyPress.toKey` to convert to and from `Flap.Console.Key`.
- `Decoder`: a pure state machine from input bytes to events. Handles several keys per read, UTF-8 split across reads, CSI and SS3 sequences with modifiers (arrows, Home, End, Insert, Delete, PageUp, PageDown, F1-F12, Shift+Tab), bracketed paste as one `Paste`, and a lone Escape through an explicit `Timeout` input. Unknown or malformed sequences are dropped without swallowing the keys after them.
- `InputSource`, `InputSource.scripted` and `EventReader.create`: read events from any byte source with an escape timeout; the scripted source needs no terminal or clock.
- .NET only: `Stdin.source` (reads fd 0 directly, with a timeout read) and `RawMode.enter` (Unix termios raw mode with an idempotent restore that also runs on an unhandled exception).
- `Size`, and two new `Event` cases, `Resize of Size` and `Tick of TimeSpan`, for the loop to deliver (the decoder does not produce them).
- The pure half of the program loop: `Program<'model, 'msg>` (`Init`, `Update`, `View`, `Subscribe`), `Input<'msg>`, `Cmd<'msg>` (`Quit`, `Batch`, `After`, `Run` with a `CancellationToken`, `Print`) with `Cmd.none` and `Cmd.flatten`, `Sub<'msg>` (`Tick`), `Frame` (lines and an optional cursor) and `Cursor`. `Program.init` and `Program.step` return the model and the flattened commands, with `Quit` as data, without running anything; `Program.quits` tells whether the commands ask to quit.
- `Render`: a pure line diff for both `Mode.AlternateScreen` (absolute moves) and `Mode.Inline` (cursor-relative moves, growing by newlines so the terminal scrolls, `Cmd.Print` above the UI). `Render.diff` gives the `Change` list, `Render.toString` and `Render.draw` the text to write, and `Render.enter`, `Render.leave` and `Render.print` the setup, teardown and print text. Lines are cut to the terminal's width (wide characters measured with `Flap.Console.Width`) and height.
- `Scripted.run`: runs a program from a list of cues (`Send` an input, `Advance` virtual time) with no terminal, threads or waiting, resolving `Cmd.After`, `Cmd.Run` and `Sub.Tick`, stopping at `Quit`, and returning the model, frames, terminal output and commands seen.
- `NoTerminal.decide`: the pure rule for a program with no terminal (stdin or output not a terminal, `CI`, `TERM=dumb`): run, fail with a message by default, or use a static view or a custom handler.
- The real driver, .NET only: `Tui.run options program` runs a `Program` on the terminal and `Tui.runWith host` on any `Host`; the result is an `Outcome` (`Quit` with the last model, `Failed` with a message, `Printed` for a static view, `UseCustom`). `Options` (`Tui.options`) holds the `Mode`, the `NoTerminal` fallback, the escape timeout and whether Ctrl+C quits. One queue merges decoded input, resizes, `Cmd.After` and `Sub.Tick` timers and `Cmd.Run` results (thread pool; the token is cancelled on `Quit`, and a result after it is dropped); `Cmd.Print` works inline. The terminal is handed back on a quit, Ctrl+C, SIGINT, SIGTERM, closed input, an exception from `Init`, `Update`, `View` or a `Run` function (rethrown on the loop thread), and an unhandled exception on any thread.
- `Host` (a record of functions: environment, write, size, clock, wait, post, spawn, start) with `Host.system`, `Host.ofTerminal` and `Host.environment`, and `Signal`, so the loop runs on a fake clock and fake input in tests.
- `Timers` (pure: `after`, `sync`, `nextDue`, `take`, `skipMissed`), shared by `Scripted.run` and the real loop so they order deliveries the same way, and `Screen.start` and `Screen.stop` (the setup and hand-back text, with bracketed paste).
- Components, starting with `TextInput`: a one-line field built on `Flap.Console.EditBuffer`, a record state with `TextInput.init`, `update`, `updatePaste`, `view` and `reveal`. `update` returns `Updated<TextInput>` (the new state and a `KeyOutcome`: `Edited`, `Moved`, `Ignored`, `Submitted` for Enter, `Cancelled` for Escape; `KeyOutcome.consumed` says whether the component used the key), so a parent lets unbound keys fall through. Keys: insert, character and word moves (arrows with Ctrl or Alt, Alt+B and Alt+F, Home, End, Ctrl+A, E, B, F), Backspace, Delete, Ctrl+H, Ctrl+D, Ctrl+W, Alt+Backspace, Alt+D, Ctrl+K, Ctrl+U and paste. `TextInputOptions` (`TextInput.options`): prompt, placeholder, `EchoMode`, maximum length and a filter. `view` takes a `Look`, focus and a width and returns a `Frame` with the cursor relative to the component.
- `Frame.shiftCursor`: moves a frame's cursor, to place a component's frame in a bigger one.
