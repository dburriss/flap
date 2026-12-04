# How to show a progress bar

`Progress.render` is pure: give it a bar, a progress value and a width and it returns a string. `Driver.progress` is the effectful part that writes it to a terminal.

## Render a bar

```fsharp
open Flap.Console

let bar = Progress.bar |> Progress.withLabel "Build"

Progress.render bar 0.42 40
// "Build [███████████░░░░░░░░░░░░░░░░]  42%"
```

- Progress is clamped to `0.0`..`1.0`; `NaN` counts as `0.0`. A bar is only full at exactly `1.0`.
- `Progress.withPercent false` hides the percentage.
- `Progress.withStyle Progress.ascii` uses `[####----]` instead of block characters; or pass your own `BarStyle { Fill; Empty; Left; Right }` (each glyph one column wide).
- The result is never wider than `width`. When space is tight the label is shortened first, then dropped, then the percentage, then the brackets, so the bar stays visible.

## Report progress to a terminal (.NET)

```fsharp
let term = Terminal.stderr ()
let report = Driver.progress term (Progress.bar |> Progress.withLabel "Copy")

for i in 0 .. 100 do
    report (float i / 100.0)
```

On a terminal, calls redraw the line in place and a newline is written at `1.0`. Redraws are limited to one every 50 ms, and a call that would draw the same line again writes nothing, so you can report from a tight loop (even millions of times) without flooding the terminal. The first update and the final one are always drawn; a skipped value shows on the next redraw. For a different rate use `Driver.progressWith Driver.systemClock <ms> term bar`. When output is not a terminal (pipe, redirect, `TERM=dumb`), nothing is redrawn: one line is printed at 0% and one at 100%, so logs stay clean. Calls after completion are ignored.

Progress is status, not data, so it goes to stderr through `Terminal.stderr ()`: `mytool | jq` pipes only your real output while the bar still redraws on the terminal. The static-lines fallback applies when stderr is redirected. Use `Terminal.system ()` (stdout) for data.

Under Fable use `Progress.render` with your own output; `Driver` is .NET-only.
