# How to show a spinner

A spinner has a pure half (frames and `tick`) and an effectful half (`Driver`) that owns the timer and the terminal.

## Pick a style

`Spinner.dots` is the default. Others: `dots2`, `dots3`, `bounce`, `star`, `grow`, `toggle`, `arc`, `circle`, `pipe` and `moon` (Unicode), and `line`, `simpleDots`, `balloon` and `ascii` (ASCII only, for terminals and logs that cannot show Braille). `Spinner.all` lists them with their names, `Spinner.tryName "arc"` finds one by name, and templates take the name too: `{spinner:arc}`. Every frame of a spinner is the same width, so the text next to it does not jiggle. `Spinner.ofFrames` makes your own.

## Run work under a spinner (.NET)

```fsharp
open Flap.Console

let term = Terminal.stderr ()

let result =
    Driver.run term Spinner.dots "Fetching data" (fun () -> fetch ())
```

On a terminal this hides the cursor, redraws one line every 80 ms, then clears it and writes `✔ Fetching data` (or `✘ Fetching data: <error>` and re-raises if the work throws). The cursor is always restored.

For async work use the `Task` version:

```fsharp
let! result = Driver.runTask term Spinner.line "Fetching data" (fun () -> fetchAsync ())
```

For full control, start and stop it yourself:

```fsharp
let h = Driver.start term Spinner.arrow "Working"
Driver.update h "Still working"
Driver.succeed h "Done"   // or Driver.fail h "Something broke"
```

## Styles

| Spinner | Frames | Notes |
|---|---|---|
| `Spinner.dots` | `⠋ ⠙ ⠹ ⠸ ⠼ ⠴ ⠦ ⠧ ⠇ ⠏` | Braille dots; needs a Unicode font |
| `Spinner.line` | `\| / - \\` | Plain ASCII |
| `Spinner.arrow` | `← ↖ ↑ ↗ → ↘ ↓ ↙` | Unicode arrows |
| `Spinner.ascii` | same as `line` | Named alias for "safe everywhere" |
| `Spinner.ofFrames [ ... ]` | your own | An empty list is a blank frame |

To see each one run, use the sample: `dotnet run --project samples/Flap.Sample -- demo spinners` runs every built-in spinner in turn (`demo all` shows them after the tables, layouts and a progress bar) (piped, it prints static lines instead).

## Pipes and logs

A spinner is status, not data, so write it to stderr with `Terminal.stderr ()`. Then `mytool | jq` pipes only your real output, and the spinner keeps animating on the terminal. `Terminal.system ()` writes to stdout; use it for data such as tables.

When output is not a terminal (piped, redirected, or `TERM=dumb`) nothing is animated and no escape codes are written. You get `Fetching data...` once, then `done: Fetching data` (or `failed: ...`). `Driver.update` is ignored there so logs stay clean. With `Terminal.stderr ()` this applies when stderr is redirected (for example `2> build.log`).

## Testing

`Driver.startWith`, `runWith` and `runTaskWith` take a `Driver.Ticker` (a function that schedules a repeating callback). Pass your own to drive frames by hand with no timers, and a fake `Terminal` record to capture output:

```fsharp
let term =
    { (Terminal.stderr ()) with Write = log.Add; IsTty = true; SupportsColour = false; ColourLevel = NoColour }
    |> Terminal.withSize 40 24

// or record what it writes: Recording.capture term, then Recording.plain recorder
```

## From a use case

To drive a spinner from code that must not know about the console, and to ask a question without the spinner redrawing over it, see [Report progress and ask questions from a use case](report-progress-and-ask-from-use-cases.md).

## Other runtimes

The pure part (`Spinner.start`, `Spinner.tick`, the `Terminal` record) compiles under Fable. `Driver` does not: it uses `System.Threading`. On JS or Python, call `Spinner.tick` from your own timer and write through your own `Terminal`.

On a terminal without Unicode (see [Links and symbols](links-and-symbols.md)) the driver draws `Spinner.line` instead of a spinner with non-ASCII frames, and ends with `OK` or `x` instead of `✔` or `✘`; nothing to configure.
