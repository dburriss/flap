# How to report progress and ask questions from a use case

You want a use case to show a spinner and ask "are you sure?" without referencing the console, so it stays testable. Give it **ports**: functions the host fills in.

The complete version is the [progress sample](../../samples/Flap.Progress). It builds on [Structure an application](structure-an-application.md); use that layout.

## Define the ports in the domain

```fsharp
type Progress =
    | Started of label: string
    | Advanced of completed: int * total: int
    | Finished of ok: bool * summary: string

type Question = Confirm of prompt: string
type Answer = Yes | No | NoAnswer   // NoAnswer: no terminal, or input closed

type Ports =
    { Report: Progress -> unit
      Ask: Question -> Task<Answer> }
```

## Use them in a use case

Pass the ports and a `CancellationToken` to `handle`:

```fsharp
let handle (ports: Ports) (ct: CancellationToken) (cmd: Command) = task {
    ports.Report(Started "Building")
    do! build ct
    ports.Report(Finished(true, "Built"))

    match! ports.Ask(Confirm "Deploy to production?") with
    | Yes -> ... 
    | No -> return Error Declined
    | NoAnswer -> return Error(Unanswered ...)
}
```

Always end what you start with `Finished`, including on failure and cancellation, so the host can draw a cross and restore the cursor.

## Build the ports in the CLI

The host maps `Progress` onto the existing `Driver` and implements `Ask` on the `Terminal` plus a small input record:

```fsharp
| Started l            -> handle <- Some (Driver.startWith ticker term Spinner.dots l)
| Advanced(done', all) -> Driver.update h (label + " (" + string done' + "/" + string all + ")")
| Finished(true, s)    -> Driver.succeed h s
| Finished(false, s)   -> Driver.fail h s
```

Build `term` with `Terminal.stderr ()`: spinners and prompts are status, so stdout stays clean for the command's result. Build the ports once in `main` and pass them in `Deps`. Pass `Ctrl+C` in through a token:

```fsharp
Console.CancelKeyPress.Add(fun e -> e.Cancel <- true; cts.Cancel())
```

## Stop the spinner from fighting the prompt

`Driver` has no pause, so a timer tick can redraw over your prompt. Wrap the `Ticker` you pass to `Driver.startWith` so it draws only when not paused, and take the same lock in `Ask`:

```fsharp
let gated: Driver.Ticker =
    fun tick -> ticker (fun () -> lock sync (fun () -> if not paused.Value then tick ()))
```

`Ask` then: sets `paused` and, under the lock, writes a clear-line and show-cursor; writes the prompt; reads; hides the cursor and clears `paused`. See `ConsolePorts.create` in [`Ops.Cli/Shared.fs`](../../samples/Flap.Progress/Ops.Cli/Shared.fs). The escape strings are private in `Driver`, so the sample repeats them.

## Pipes and `TERM=dumb`

`Driver` already prints plain lines there. For `Ask`, do not guess: return `NoAnswer` and let the CLI explain (the sample suggests `--yes`). `--yes` is a host choice: swap the port, `{ ports with Ask = fun _ -> Task.FromResult Yes }`.

## Test it

Domain: fake ports that log every `Report` and `Ask` into one list and replay scripted answers. No timers, no terminal.

```fsharp
let ports = { Report = fun p -> log.Add(Reported p); Ask = fun q -> log.Add(Asked q); Task.FromResult Yes }
```

Host: a fake `Terminal` (see [Spinners](spinners.md#testing)) and a ticker you call by hand, so you can assert on the exact output, including that a tick during a prompt draws nothing.

## Limits, and when to use a message loop instead

The lock-based host above is for **one piece of work at a time**. For several jobs each with their own line, or questions asked while other work is still running, give the terminal a single owner: a `MailboxProcessor` that handles `Report`, `Ask` and timer ticks one message at a time. `Ask` then posts the question with `PostAndAsyncReply` (no `TaskCompletionSource` needed; the mailbox already does request/reply) and `Async.StartAsTask` gives the `Task` (reply `None` on Ctrl+C: `PostAndAsyncReply` can't be cancelled while it waits), and nothing needs a `paused` flag because the loop does not read its inbox while it waits for an answer. The domain stays the same; each job just gets its own `Ports` (`{ ForJob: string -> Ports }`).

The [progress sample](../../samples/Flap.Progress#which-host-to-use) has both hosts (`fetch` and `deploy` use the lock; `mirror` and `rollout` use the loop) and a side-by-side comparison of when to pick which.
