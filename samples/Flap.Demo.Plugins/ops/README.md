# ops: the progress, prompts and results plugin

`flap-demo-ops` is a plugin for the `flap-demo` host (`flap-demo ops fetch`, `flap-demo ops deploy web`, ...). It shows how a use case can report progress, ask questions and hand back a result without knowing about the console. The use case receives **ports**; the CLI supplies console-backed ones built on `Flap.Console`.

It follows the [architecture sample](../../Flap.Architecture) (slice per command, typed `Arg` keys, a pure `map`, `Command.handlerTaskResult`, `Deps` built once in `main`, one-line `main`). The task-focused version of the ports idea is [Report progress and ask from use cases](../../../docs/how-to/report-progress-and-ask-from-use-cases.md).

```fsharp
// Ops.Domain/Shared.fs: no reference to Flap or the console
type Ports =
    { Report: Progress -> unit
      Ask: Question -> Task<Answer> }
```

## Run it

```
dotnet run --project samples/Flap.Demo.Plugins/ops/Ops.Cli -- fetch
dotnet run --project samples/Flap.Demo.Plugins/ops/Ops.Cli -- fetch --jobs 5 --fail-at 3
dotnet run --project samples/Flap.Demo.Plugins/ops/Ops.Cli -- deploy web          # asks; --yes to skip
dotnet run --project samples/Flap.Demo.Plugins/ops/Ops.Cli -- mirror --sites 5 --fail-at 3
dotnet run --project samples/Flap.Demo.Plugins/ops/Ops.Cli -- rollout             # two questions, one at a time
dotnet run --project samples/Flap.Demo.Plugins/ops/Ops.Cli -- fetch --output json # highlighted on a terminal
dotnet run --project samples/Flap.Demo.Plugins/ops/Ops.Cli -- --flap-describe     # what the host reads
```

| Command | What it shows |
|---|---|
| `fetch [--jobs n] [--delay ms] [--fail-at n]` | One spinner row with a `(done/total)` count, ending in `✔` or `✘` |
| `deploy <target> [--yes] [--delay ms]` | A spinner, a `[y/N]` question through `Ask`, then a second spinner (or an abort) |
| `mirror [--sites n] [--delay ms] [--fail-at n]` | Several jobs at once, **one live row each**; a failure shows a `✘` next to the others' `✔` |
| `rollout [--yes] [--delay ms]` | Three services in parallel. `api` and `worker` **ask a question while `web` keeps working**; the two questions are asked one after the other |

Every command takes `--output table|json|yaml|csv|tsv|markdown` (default `table`) and prints what it handled on **stdout**: one row per source, site or service. Progress and questions go to **stderr**, so `flap-demo ops fetch -o json | jq` is clean.

- On a terminal `json` and `yaml` are highlighted (`JsonHighlight`, `YamlHighlight`) in the run's theme. Piped, redirected or with `NO_COLOR` the text is exactly the data, with no escapes (`Output.fs` keys off `ctx.Look.Level`).
- Without a terminal progress is plain `label...` / `done: label` lines and a question is never guessed: it ends with exit code 2 and a message that says to pass `--yes`.
- Ctrl+C: the first press cancels the use case (`ctx.Cancel`, provided by `App.run` for a `Task` handler), the row ends in `✘ ... cancelled` and the cursor is restored; a second press exits at once. Exit codes: 0 ok, 1 declined, 2 any other domain error or bad input, 130 cancelled.

## Exit codes

| Code | Meaning |
|---|---|
| 0 | Done |
| 1 | Declined (the question was answered no), or an unexpected failure |
| 2 | Any other domain error (a failed job, a question that could not be asked) or invalid input |
| 130 | Ctrl+C (the first press cancels, a second exits at once) |

## Layout

```
Ops.Domain/                  no reference to Flap or Flap.Console
  Shared.fs                  Progress, Question, Answer, Ports, ConcurrentPorts, DomainError, Ports.step/confirm
  Fetch/FetchJobs.fs         handle ports ct cmd
  Deploy/DeployApp.fs
  Mirror/MirrorSites.fs      handle concurrentPorts ct cmd (several jobs at once)
  Rollout/RolloutServices.fs

Ops.Cli/                     references Ops.Domain and Flap; builds flap-demo-ops
  Args.fs                    the arguments slices share: --output, --yes, --delay
  Input.fs                   where answers come from (a record, so tests script it)
  Ui.fs                      the console-backed ports on Driver.group; Ui.session, --yes
  Deps.fs                    Deps (the Ui and stdout width), built once by Deps.system
  Output.fs                  result table, highlight, domain error -> HandlerError and exit code
  Fetch|Deploy|Mirror|Rollout/*Cli.fs   args + pure map + command with its handler
  Cli.fs                     Cli.root deps: the slices and App.pluginAnyHost
  Program.fs                 one line

tests/Flap.Demo.Ops.Tests    domain tests (fake ports), Ui tests (fake terminal, manual ticker),
                             CLI tests with Flap.Testing (Cli.run, Snapshot.help/errors, snapshots/)
```

## Which plugin option to use

- `App.pluginAnyHost` (used here): the program works under whichever Flap host starts it. The host passes its name and theme as `--flap-contract` words, so usage and errors say `flap-demo ops` under `flap-demo` and `other-tool ops` under another host. Use it for a plugin you ship to hosts you do not control, or want to try under several.
- `App.plugin "flap-demo"`: tied to one host. Use it when the plugin only makes sense for that host and you want `PluginOptions.minHostApi` or `ownTheme` next to it (`App.pluginWith`).

Either adds the hidden `--flap-describe` flag, which is how the host lists the plugin in `flap-demo --help` and completions without running it. See [Write a plugin](../../../docs/how-to/write-a-plugin.md).

## Which host to use for progress

The ports are the same whichever way they are drawn, so a use case does not change. What changes is **who may write to the terminal**.

| | One `Driver.startWith` spinner | `Driver.group` (this plugin) | A message loop you write |
|---|---|---|---|
| Work shape | One thing at a time | One or several things at once | Several things, plus something that must be serialised with the screen |
| Who writes | Any thread, under a lock you add | Any thread, under the group's lock | Only the loop (a `MailboxProcessor`) |
| Rows on screen | One | One per job, redrawn as one block | Whatever you paint |
| Question vs. spinner | A gated `Ticker` and a `paused` flag you write | `Driver.suspend` clears the block and shows the cursor, then redraws | Not needed: the loop does not read its inbox while asking |
| Two questions at once | Not supported | Asked one after the other (the lock) | Asked one after the other (the inbox) |
| Other jobs during a question | n/a | Keep working; their next `Report` waits until the answer is in | Keep working; their reports queue and are drawn afterwards |
| Where the answer ends up | On the prompt line | On the prompt line, in the scrollback, above the redrawn block | Same |
| Size | About 100 lines with the gate | About 100 lines (`Ui.fs`), no gate, no `Screen` | About 300 lines, half of it a pure `Screen` |
| Testing | Fake `Terminal` and a manual ticker | The same, with `Driver.groupWith` | The same, plus pure `Screen` tests |

**Use `Driver.group` first.** It covers both single spinners and several rows, it is tested, and `Driver.suspend` is the pause that the earlier version of this sample had to build from a gated `Ticker`. This plugin's `Ui.create` is the whole host: `Report` finds or adds the job's row (`addSpinner`, `setMessage`, `finish`, `failTask`), and `Ask` runs inside `Driver.suspend`.

**Write your own loop only when** something other than the rows must be ordered with them, for example prompts whose answers have to be applied to the screen state before other jobs' updates are drawn, or a layout that is not a list of rows. The earlier version of this sample did that with a `MailboxProcessor` and a pure `Screen`; see `samples/Flap.Progress` in the git history for it and for the reasoning on `Ask` as `PostAndAsyncReply` (cancellation has to be a reply, because a reply channel cannot be cancelled).

### Details worth copying

- **`Ask` runs on a pool thread inside `Driver.suspend`.** The use case may be started synchronously by `Task.WhenAll`, and a blocking read there would stop the other jobs from starting. The read itself is `Console.ReadLine` on another pool thread, waited on with the cancellation token, because a read cannot be cancelled: after Ctrl+C that read stays blocked until the process exits.
- **A queued question checks the token first.** Two jobs asking at once are serialised by the lock; the second must not appear after Ctrl+C.
- **`Ui.session` closes the display** when the use case ends, however it ends, before the result is printed, so output lands below the last row and the cursor is restored. `Close` is safe to call twice and ends rows still open as `✘ ... interrupted`.
- **The group is created on first use**, so `--help` and `--flap-describe` never hide the cursor or touch the terminal.
- **`--yes` is a host decision**: `Ui.assumeYes` swaps the `Ask` port; the domain is unchanged.

## Testing

- Domain: fake ports log every `Report` and `Ask` in one list and replay scripted answers (`Script`, `JobScripts`). No timers, no terminal.
- `Ui`: a fake `Terminal` that records writes, `Driver.groupWith` with a manual `Ticker`, and a scripted `Input`.
- CLI: `Cli.run` from `Flap.Testing` with a `Deps` built on the fake terminal; help and usage errors are pinned with `Snapshot.help` / `Snapshot.errors`. The pure `map` of each slice is tested through `App.tryRun`, which gives the `Context` without running anything.

## Publish it

`Ops.Cli` is `PublishAot` and reflection-free; the executable is named `flap-demo-ops`. It is meant to be released as per-RID GitHub release assets for the `ghcli:` installer, which picks the asset whose name has both an OS word (`linux`, `osx`, `win`) and a CPU word (`x64`, `arm64`) and that is a raw executable, a `.zip` or a `.tar.gz`:

```
dotnet publish samples/Flap.Demo.Plugins/ops/Ops.Cli -c Release -r osx-arm64   # also linux-x64, linux-arm64, win-x64, osx-x64
# attach as e.g. flap-demo-ops-osx-arm64.tar.gz (the archive holds the file `flap-demo-ops`)
```

`Ops.Domain` has no Flap reference and is Fable-shaped (the earlier version compiled under Fable; this one was not re-checked and the generated JavaScript was never run); `Ops.Cli` does not compile under Fable (`Driver` is .NET only).
