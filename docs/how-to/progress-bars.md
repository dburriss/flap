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

## Show position, ETA, rate and bytes

A progress *line* is a list of columns. Write it as a template and render it for a snapshot of the task, a `TaskView`. Time comes in as `ElapsedMs`, so rendering stays pure and tests need no clock.

```fsharp
let cols = Line.template "{msg:10} {bar} {pos:bytes}/{len:bytes} [dim]{rate} eta {eta}[/]"

let view =
    { Message = "download"; Pos = 64_200_000L; Len = Some 123_731_968L
      Unit = Bytes; ElapsedMs = 8_700L; Finished = false; Tick = 0 }

Line.render Colour16 cols view 78
// "download   [███████████████░░░░░░░░░░░░░░] 61.2 MiB/118 MiB 7.0 MiB/s eta 0:08"
```

- Fields: `{msg}`, `{spinner}`, `{bar}`, `{percent}`, `{pos}`, `{len}`, `{eta}`, `{elapsed}`, `{rate}`. Arguments follow a colon: a number is a width (`{msg:10}`, `{bar:30}`), `bytes` / `items` sets the unit of `pos`, `len` and `rate`, `ascii` picks the bar glyphs, and `{spinner:line}` picks the frames. `{{` and `}}` are literal braces.
- Everything else is [markup](markup.md): `[dim]...[/]` styles the columns inside it, and `[icon=success]` is a symbol column (`✔`, or `OK` with `Line.renderFor GlyphSet.Ascii`; see [Links and symbols](links-and-symbols.md)). A `[link=...]` is written as `text (url)`: a progress line is redrawn too often for a clickable link to matter. Use `Line.ofTemplate` for a `Result` (`TemplateError`) instead of an exception.
- Without a template, pass columns directly: `[ Message; Text " "; Bar(Progress.blocks, None); Text " "; PosLen; Text " "; Eta ]`. `Styled (style, column)` takes a `Style`; `As (Bytes, column)` and `Fixed (width, column)` override the unit and width.
- The bar takes the width that is left; a long message is shortened with `…` before the bar gives up space; the line is never wider than `width`.
- ETA and rate are the average since the start. They show `--:--` and `-/s` while nothing is done, no time has passed, or the length is unknown or 0.
- `Line.classic` is the default: exactly what `Progress.render` draws. `Format.bytes`, `Format.duration`, `Format.eta` and `Format.rate` are public if you want the numbers.

## When the total is unknown

`Progress.pulse style tick width` draws a short block bouncing back and forth, `[--##------]`, for work with no known length. `tick` is any step counter (it wraps). In a progress line, a `Bar` column pulses by itself while the task has no length (`Len = None`); the driver advances the tick for you.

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
