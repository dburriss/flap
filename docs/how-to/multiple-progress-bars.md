# How to show several progress bars at once

A `Group` draws several bars and spinners as one block and redraws it in place. It is the effectful part; `Multi.render` (one line per task) and `Line` (what a line looks like) are pure. `Driver` is .NET only.

```fsharp
open Flap.Console

let term = Terminal.stderr ()
use group = Driver.group term

let download = Driver.addBar group "download" 118L
let extract = Driver.addSpinner group "extract"

Driver.println group "resolved 14 packages"   // appears above the block
Driver.setPos download 61L
Driver.finish extract "extracted 80 files"    // becomes ✔ and stays in the block
```

On a terminal the block looks like this and is redrawn in place:

```
resolved 14 packages
download [███████████████░░░░░░░░░░░░░░░░░░░░░]  52%
✔ extracted 80 files
```

## Choose what a line shows

`addBar` draws the classic `label [███░░]  42%` line and `addSpinner` draws `⠋ message`. For anything else pass columns or a template (see [Progress bars](progress-bars.md#show-position-eta-rate-and-bytes)):

```fsharp
let cols = Line.template "{spinner} {msg:10} {bar} {pos:bytes}/{len:bytes} [dim]{rate} eta {eta}[/]"
let dl = Driver.addTask group cols "download" (Some 123_731_968L)
Driver.setUnit dl Bytes
Driver.incBy dl 65_536L
```

## Log without corrupting the block

Use `Driver.println group "text"` instead of `printfn` while a group is active: it clears the block, writes the line and redraws, in one write. For things that write to the terminal themselves (a prompt, a child process) wrap them in `Driver.suspend group (fun () -> ...)`: the block is cleared and the cursor shown while it runs, and the block comes back afterwards, even if it throws.

## From several threads or tasks

Every call takes the group's lock, so any thread or task may call `incBy`, `setPos`, `finish` or `println`. Redraws are limited to one every 50 ms and unchanged blocks are skipped, so updating from a tight loop is cheap.

## When it is not a terminal

Nothing is redrawn and there are no escape codes: `message...` is printed when a task is added, `done: message` or `failed: message` when it finishes, and `println` writes a plain line. Position updates print nothing.

## Wrap a sequence

`Driver.track` adds progress to any sequence, tqdm style. The items pass through unchanged.

```fsharp
for file in files |> Driver.track (Terminal.stderr ()) "copy" do
    copy file
// copy [██████░░░░░░░░░░░░] 3/5 eta 0:04
```

- A list, array, set or any `ICollection` / `IReadOnlyCollection` has a known length, so it gets a bar with ETA. Anything else (`Seq.map`, a lazy `seq { }`) shows a spinner with a running count and rate: `⠋ reading 42 (7.3/s)`. `Driver.trackN term message len source` gives such a sequence a length.
- The position counts the items handed out so far, so the last item shows `5/5` while it is processed.
- When the sequence ends the line becomes `✔ copy`. If the consumer stops early or throws it becomes `✘ copy (stopped at 2/5)`.
- Nothing is drawn until you start enumerating, and the group is created and disposed with the enumeration. To share a group with other bars (and `println` through it) use `Driver.trackIn group message source`.

## Pass progress to an `IProgress<float>` API

`Driver.asIProgress task` gives an `IProgress<float>` for a task: `Report 0.42` sets the position to 42% of its length (a task without a length gets one of 100). It runs on the calling thread, unlike `System.Progress<T>`. For a single bar from `Driver.progress`, wrap the reporter with `Driver.toIProgress`.

```fsharp
let task = Driver.addBar group "upload" 100L
do! client.UploadAsync(file, Driver.asIProgress task)
```

## Test it

`Driver.groupWith clock ticker guard minIntervalMs term` takes the clock (milliseconds), the ticker that advances spinners and the guard that restores the cursor, so a test needs no timer and no sleeping. See `tests/Flap.Console.Tests/MultiTests.fs`.

## Related

- Remove a task with `Driver.remove`; `Driver.dispose` (or `use`) draws the final state and restores the cursor. The cursor is also restored on Ctrl+C.
- A task that never finishes stays as its last line when the group is disposed.
