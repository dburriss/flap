# How to report progress and ask questions from a use case

You want a use case to show a spinner and ask "are you sure?" without referencing the console, so it stays testable. Give it **ports**: functions the host fills in.

The complete version is the [ops plugin](../../samples/Flap.Demo.Plugins/ops). It builds on [Structure an application](structure-an-application.md); use that layout.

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

A spinner's timer tick can redraw over your prompt. Draw the rows on a `Driver.group` and ask inside `Driver.suspend`: it clears the block, shows the cursor, runs your function and redraws the block afterwards. The group takes its lock for every update, so another job's `Report` waits until the answer is in, and two questions are asked one after the other:

```fsharp
let ask (job: string) (ct: CancellationToken) (Confirm prompt) : Task<Answer> =
    Task.Run<Answer>(fun () ->
        Driver.suspend group.Value (fun () ->
            term.Write(promptText job prompt)
            parseAnswer (input.ReadLine())))
```

See `Ui.create` in [`Ops.Cli/Ui.fs`](../../samples/Flap.Demo.Plugins/ops/Ops.Cli/Ui.fs): it also asks on a pool thread (so a job that asks does not stop the others from starting), checks the token first (a queued question must not appear after Ctrl+C), and reads on another thread because a read cannot be cancelled.

## Pipes and `TERM=dumb`

`Driver` already prints plain lines there. For `Ask`, do not guess: return `NoAnswer` and let the CLI explain (the sample suggests `--yes`). `--yes` is a host choice: swap the port, `{ ports with Ask = fun _ -> Task.FromResult Yes }`.

## Test it

Domain: fake ports that log every `Report` and `Ask` into one list and replay scripted answers. No timers, no terminal.

```fsharp
let ports = { Report = fun p -> log.Add(Reported p); Ask = fun q -> log.Add(Asked q); Task.FromResult Yes }
```

Host: a fake `Terminal` (see [Spinners](spinners.md#testing)) and a ticker you call by hand (`Driver.groupWith`), so you can assert on the exact output, including that a tick during a prompt draws nothing.

## One job or several

The same ports serve both. For work that is one thing at a time, `Report` keeps one row (`fetch`, `deploy`); for several jobs at once each gets its own `Ports` (`{ ForJob: string -> Ports }`, see `ConcurrentPorts` in [`Ops.Domain/Shared.fs`](../../samples/Flap.Demo.Plugins/ops/Ops.Domain/Shared.fs)) and its own row (`mirror`, `rollout`). The domain does not change.

Write your own message loop (a `MailboxProcessor` that owns the terminal) only when something other than the rows must be ordered with them, for example prompts whose answers have to be applied to the screen state before other jobs' updates are drawn. The [ops plugin README](../../samples/Flap.Demo.Plugins/ops/README.md#which-host-to-use-for-progress) compares the options.
