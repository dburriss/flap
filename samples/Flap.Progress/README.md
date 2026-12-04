# Flap.Progress sample

`ops`: a tiny CLI showing how a use case can report progress and ask questions without knowing about the console. The use case receives **ports**; the CLI host supplies console-backed ones built on `Flap.Console`.

It shows the same ports built **two ways**, because the right host depends on whether your work runs one thing at a time or several things at once. See [Which host to use](#which-host-to-use).

```fsharp
// Ops.Domain/Shared.fs: no reference to Flap or the console
type Ports =
    { Report: Progress -> unit
      Ask: Question -> Task<Answer> }
```

This extends the [architecture sample](../Flap.Architecture) (slices, pure mapper, partial active pattern, one-line dispatch, `Deps` built once in `main`). Read [Report progress and ask from use cases](../../docs/how-to/report-progress-and-ask-from-use-cases.md) for the task-focused version.

## Run it

```
dotnet run --project samples/Flap.Progress/Ops.Cli -- fetch
dotnet run --project samples/Flap.Progress/Ops.Cli -- fetch --jobs 5 --fail-at 3
dotnet run --project samples/Flap.Progress/Ops.Cli -- deploy web
dotnet run --project samples/Flap.Progress/Ops.Cli -- deploy web --yes
dotnet run --project samples/Flap.Progress/Ops.Cli -- mirror
dotnet run --project samples/Flap.Progress/Ops.Cli -- mirror --sites 5 --fail-at 3
dotnet run --project samples/Flap.Progress/Ops.Cli -- rollout
dotnet run --project samples/Flap.Progress/Ops.Cli -- rollout --yes
dotnet publish samples/Flap.Progress/Ops.Cli -c Release -r osx-arm64   # Native AOT
```

| Command | Host | What it shows |
|---|---|---|
| `fetch [--jobs n] [--delay ms] [--fail-at n]` | lock (`ConsolePorts`) | One spinner with `(done/total)` progress, ending in `✔` or `✘` |
| `deploy <target> [--yes]` | lock (`ConsolePorts`) | A spinner, a `[y/N]` prompt through `Ask`, then a second spinner (or an abort) |
| `mirror [--sites n] [--delay ms] [--fail-at n]` | mailbox (`LoopPorts`) | Several jobs at once, **one live line each**; a failure shows a `✘` next to the others' `✔` |
| `rollout [--yes] [--delay ms]` | mailbox (`LoopPorts`) | Three services in parallel. `api` and `worker` **ask a question while the others keep working**; the two prompts are asked one after the other |

`fetch` and `deploy` are sequential, so running them on the mailbox host would show nothing the lock host doesn't. `mirror` and `rollout` need concurrency, so they are the ones that use it.

Press Ctrl+C to cancel: the use case stops, the spinner ends with `✘ ... cancelled`, and the cursor is restored. Exit codes: 0 ok, 1 declined, 2 bad input or failure, 130 cancelled.

## Layout

```
Ops.Domain/                  no reference to Flap or Flap.Console
  Shared.fs                  Progress, Question, Answer, Ports, ConcurrentPorts, DomainError, Ports.step/confirm
  Fetch/FetchJobs.fs         handle ports ct cmd
  Deploy/DeployApp.fs
  Mirror/MirrorSites.fs      handle concurrentPorts ct cmd (several jobs at once)
  Rollout/RolloutServices.fs

Ops.Cli/                     references Ops.Domain and Flap
  Shared.fs                  Deps, Input, Ansi, Prompt, ConsolePorts (lock host), Output
  LoopPorts.fs               Screen (pure) and LoopPorts (mailbox host)
  Fetch/FetchCli.fs          Flap definition + mapper + partial active pattern + run
  Deploy/DeployCli.fs
  Mirror/MirrorCli.fs
  Rollout/RolloutCli.fs
  Cli.fs, Program.fs

tests/Flap.Progress.Tests    domain tests (fake ports) and CLI tests (fake Terminal, manual ticker)
```

## Which host to use

Both hosts implement the same `Report` and `Ask` ports, so a use case does not change between them. What changes is **who is allowed to write to the terminal**.

### The lock host: `ConsolePorts` (`fetch`, `deploy`)

`Report` and `Ask` run on the caller's thread and share one lock with `Driver`'s timer. It reuses `Driver` as is: `Started` calls `Driver.startWith`, `Advanced` calls `Driver.update`, `Finished` calls `Driver.succeed` or `Driver.fail`.

**Use it when** the work is one thing at a time: a script-like use case that does step, step, ask, step. It is about 100 lines, needs no new concepts, and gets `Driver`'s non-terminal behaviour for free.

**Don't use it when** two things report at once. `Driver` draws exactly one line, and a lock only stops writes from overlapping; it cannot decide what the screen should look like. A second `Started` just relabels the one spinner.

How it keeps the prompt and the spinner from interleaving: `Driver` has no pause, but its `Ticker` is injectable, so the host passes `Driver.startWith` a *gated* ticker. Each tick takes the host lock and draws only if `paused` is false. `Ask` takes the same lock to set `paused`, clear the line and show the cursor, writes the prompt and reads outside the lock (ticks are no-ops meanwhile), then hides the cursor again. The next tick redraws the spinner on the line *below* the answer, so the question and answer stay in the scrollback.

### The mailbox host: `LoopPorts` (`mirror`, `rollout`)

> `Flap.Console` now has `Driver.group` (several bars and spinners redrawn as one block, `Driver.println` for log lines above it; see [Show several progress bars](../../docs/how-to/multiple-progress-bars.md)). If all you need is the block, use that instead of repainting by hand. This sample keeps the mailbox because it also serialises the prompts with the screen.

One `MailboxProcessor` (an F# message loop) is the **only** thing that touches the terminal. `Report` and `Ask` just post a message and return; the loop handles one message at a time and keeps the whole screen as one immutable `Screen` value (a row per job). `Screen` is pure (state changes and the text to write), so it is tested with no terminal.

**Use it when** several jobs run at once, or when a question can be asked while other work is running. You get, without any locking:

- **One live line per job**, repainted in place from a single piece of state.
- **Prompts that cannot be drawn over.** While the loop waits for an answer it does not read its inbox, so other jobs' reports and the timer's ticks queue up and are applied afterwards. Nothing needs a `paused` flag, because nothing is drawn.
- **Serialised questions.** Two jobs asking at once are asked one after the other, in order (`rollout` does this: `api` then `worker`).
- **Where the question goes.** The question and the typed answer move *above* the block of job lines and stay in the scrollback; the block is repainted below them.

**Don't use it when** the work is sequential. It is a second code path (about 300 lines including the pure `Screen`), it cannot use `Driver` (that is single line, so the loop repaints a block of lines itself, reusing the pure `Spinner`, `Width`, `Style` and `Driver.Ticker`), and you now have a thread to reason about.

Two details worth copying:

- **`Ask` is `PostAndAsyncReply`, bridged to a `Task`.** The use case awaits a `Task<Answer>`; the loop owns the answer, so `Ask` posts the question with a reply channel and `Async.StartAsTask` turns the `Async` into the `Task`. **Cancellation has to be a reply too.** A reply channel can only `Reply` a value, and `PostAndAsyncReply` can't be cancelled while it waits (FSharp.Core only checks the token after a reply arrives), so passing the `CancellationToken` to `StartAsTask` does *not* cancel a pending prompt. The loop replies `Answer option` instead: `None` means cancelled, and `Ask` raises `OperationCanceledException`. (This sample's first version got that wrong and a Ctrl+C test hung.)
- **`Settle`/`Close` before you print.** Drawing is queued, so when the use case's task ends the loop may not have painted the last rows yet. A slice calls `deps.Settle()` before printing its own error; otherwise that line would land in the middle of the block and the next repaint would move up over the wrong rows.

#### Why not a `TaskCompletionSource`?

A `TaskCompletionSource` (TCS) is "a `Task` that something else completes". It is the right tool when the thing that produces the answer is *not* something that can answer a message: a callback API, a UI event, a thread of your own. Here it would just rebuild what the mailbox already gives you:

```fsharp
// With a TCS: you build the hand-back, the cancel path and the threading rule yourself.
let tcs = TaskCompletionSource<Answer>(TaskCreationOptions.RunContinuationsAsynchronously)
box.Post(AskUser(job, q, tcs))                  // loop: tcs.TrySetResult a / tcs.TrySetCanceled ct
tcs.Task

// With the mailbox: it is already a request/reply. Cancel is a reply (`None`) because a channel can't cancel.
async {
    match! box.PostAndAsyncReply(fun reply -> AskUser(job, q, reply)) with
    | Some answer -> return answer
    | None -> return raise (OperationCanceledException ct)
}
|> Async.StartAsTask
```

The TCS version is not wrong, and it was this sample's first version. It needs `RunContinuationsAsynchronously` (or the use case continues inline on the loop's thread and can re-enter the loop) and a `TrySetCanceled` on every path that gives up. The mailbox version has neither, but pays for it in one place: it can't cancel, so cancel is encoded in the reply. That is the real trade-off between the two. Reach for a TCS instead when:

- **There is no mailbox.** The single writer is a UI dispatcher, a `Channel`, or a callback from another library, so there is nothing to `PostAndAsyncReply` to. The one TCS left in this sample is of this kind: `readLine` in `LoopPorts.fs` turns `ct.Register` (a callback) into a `Task` to wait on beside the read.
- **The loop must fail or cancel the awaiting side itself, in more ways than one.** A reply channel can only `Reply` a value. One extra case (cancelled) fits in an `option`, as here; several (cancelled, faulted, timed out) are cleaner with a TCS (`TrySetCanceled`, `TrySetException`) or a `Result` reply.
- **Your domain is `Async` or Fable-bound.** Then `Ask: Question -> Async<Answer>` is just `PostAndAsyncReply`, and neither a TCS nor `StartAsTask` is needed (and a TCS is .NET only).

### Side by side

| | Lock (`ConsolePorts`) | Mailbox (`LoopPorts`) |
|---|---|---|
| Work shape | One thing at a time | Several things at once |
| Who writes to the terminal | Any thread, under a lock | Only the loop |
| Spinner | `Driver` as is | Pure `Spinner` frames, repainted by the loop |
| Lines on screen | One | One per job |
| Prompt vs. spinner | `paused` flag + the same lock | Not needed: the loop doesn't read its inbox while asking |
| Two prompts at once | Not supported (one spinner, one flow) | Serialised, in order |
| Where the answer ends up | On the prompt line | Above the block, in the scrollback |
| Size / concepts | ~100 lines, a lock | ~300 lines (half of it the pure `Screen`), a message loop, `PostAndAsyncReply` |
| Testing | Fake `Terminal` + manual ticker | The same, plus pure `Screen` tests |

If in doubt, start with the lock host. Move to the mailbox when you find yourself wanting a second spinner.

### What both share

- **Cancellation.** Ctrl+C cancels a `CancellationToken` passed into every use case. A cancelled use case reports `Finished(false, ...)`, so the spinner or row ends in `✘` and the cursor is restored. A second Ctrl+C shows the cursor and lets the runtime exit. `main` also closes both hosts in a `finally` to end anything left open by an exception.
- **No terminal** (piped, redirected, `TERM=dumb`): plain `label...` / `done: label` lines, no escapes, no animation. `Ask` does not guess: it returns `NoAnswer`, the use case returns `Unanswered`, and the CLI says to pass `--yes`. `--yes` is a host decision, so it swaps the `Ask` port for one that answers `Yes`; the domain is unchanged.
- **Domain.** The use cases take `Ports` (one piece of work) or `ConcurrentPorts` (`{ ForJob: string -> Ports }`, so each job gets ordinary ports and `Ports.step` is reused unchanged).

### What `Driver` does not give you

`Driver` has no pause and resume, and draws one line. The lock host builds a pause from the public `Ticker` seam and the mailbox host paints its own block, and both **re-declare the escape strings** (`Ansi` in `Shared.fs`) that `Driver` keeps private. The smallest change to `Flap.Console` that would simplify the lock host:

```fsharp
/// Stop drawing, clear the line and show the cursor; the handle stays open.
val pause: Handle -> unit
/// Hide the cursor again and draw on the next tick.
val resume: Handle -> unit
```

`Finish` already ignores ticks once `finished` is set, so `pause`/`resume` would be a second flag checked in the same place. That is a public API change in `Flap.Console` (with a changelog entry), so it is not part of this sample. It would not help the mailbox host, which needs a multi-line block rather than a pausable single line.

## Limits

- **The lock host runs one piece of work at a time.** A use case calls `Report` and `Ask` in sequence. For concurrent jobs, use the mailbox host.
- **The mailbox host serialises prompts by design**, so a job that asks waits its turn; and while a prompt is open every other job's *display* is frozen (their work continues, and the display catches up afterwards).
- **Prompts must be short.** Both hosts assume a prompt and answer fit the terminal width closely enough for the "move up N lines" arithmetic; the mailbox host counts wrapped rows of the prompt, but not a terminal that is resized mid-run.
- **The input is `Console.ReadLine`** on a pool thread, so after Ctrl+C that read stays blocked until the process exits (harmless here, `main` returns). The prompt is a yes/no question only.
- **Rows never leave the block.** Finished jobs stay on screen until the command ends; this is not a scrolling log.

## Native AOT and Fable

Both projects are reflection-free (`--reflectionfree`, `IsAotCompatible`) and `Ops.Cli` publishes as Native AOT like the other samples.

`Ops.Domain` compiles under Fable (checked with `dotnet fable --lang js`; the generated JavaScript was **not** run, so `Task.Delay` and `CancellationToken` behaviour there is unverified). `Ops.Cli` does not compile under Fable: `ConsolePorts` uses `Driver` (.NET only), and `LoopPorts` uses `MailboxProcessor`. The pure `Screen` module has no such dependency, but it lives in the same file.
