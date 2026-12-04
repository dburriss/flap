# How to ask the user questions

`Flap.Console` has prompts: ask for text, a yes/no answer, and (see below) pick from a list or read a secret. Each prompt is a pure state machine (a key and a state give a new state; a state gives lines to draw) with a thin driver that reads keys and writes the lines. The driver talks to a `Terminal` and a `TerminalInput`, both plain records, so a prompt can be tested with scripted keys and no real console.

Prompts are drawn on **stderr**, like spinners and progress, so `tool | jq` still prompts on the terminal and stdout carries only data.

```fsharp
open Flap.Console

let env = Ask.system ()   // stderr + stdin, defaults when there is no terminal
```

## Ask for text

```fsharp
match Ask.text env (Ask.Text.config "Name" |> Ask.Text.withDefault "world") with
| Ok name -> printfn "Hello, %s" name
| Error e -> eprintfn "%s" (Ask.describe e)
```

On a terminal it looks like this and is replaced by one line when answered:

```
? Name (world) › Devon_          →   ✔ Name › Devon
```

Enter on an empty answer takes the default. Typing, Backspace and Ctrl+U edit the line. Ctrl+C and Escape cancel.

### Validate and convert

`Ask.Text.withParser` takes the same kind of function Flap uses for typed args, `string -> Result<'T, string>` (for example `Value.int`). An `Error` is shown above the prompt, and it asks again with what was typed still in place:

```fsharp
let port =
    Ask.text env (Ask.Text.config "Port" |> Ask.Text.withDefault "8080" |> Ask.Text.withParser Value.int)
// Result<int, PromptError>
```

```
✘ not a valid integer
? Port (8080) › abc_
```

`Ask.Text.nonEmpty` rejects a blank answer. The default goes through the parser too.

## Ask yes or no

```fsharp
Ask.confirm env (Ask.Confirm.config "Overwrite?" false)   // [y/N]
Ask.confirm env (Ask.Confirm.config "Continue?" true)     // [Y/n]
```

`y` or `n` answers at once (no Enter needed), Enter takes the default.

```
? Overwrite? [y/N] ›             →   ✔ Overwrite? › No
```

## Cancelling

Ctrl+C and Escape return `Error PromptError.Cancelled` and leave `✘ Name · cancelled` on the screen. Nothing throws, so you decide the exit code (130 is the convention for Ctrl+C). If the input ends (EOF) you get `Error PromptError.EndOfInput`.

## When there is nothing to ask

A prompt only waits for a person when stdin **and** the prompt's output are terminals and the `CI` environment variable is not set. Otherwise it follows the policy you set, so a script never hangs:

```fsharp
let env = Ask.system () |> Ask.withNonInteractive NonInteractive.Fail
```

| Policy | When there is no terminal |
|---|---|
| `NonInteractive.UseDefault` (default) | Take the prompt's default; with no default, `Error (PromptError.NotInteractive message)` |
| `NonInteractive.Fail` | Always `Error (PromptError.NotInteractive message)`, even with a default |
| `NonInteractive.Ask` | Ask anyway: on a terminal in CI, with keys as usual; on a pipe, read one line of stdin per question and type it into the prompt (`echo Devon \| tool`) |

The message names the prompt and the reason, for example `Name: not interactive and no default`, so it is ready to print. `Ask.withCi true` forces the CI behaviour (`Ask.system ()` reads `CI`).

## Pass an argument or answer the prompt

Flap args and prompts fit together: use the value from the command line when it is there, otherwise ask. `Ask.ifMissing` takes an option and a function that asks:

```fsharp
let name =
    Ask.ifMissing (Matches.tryString "name" m) (fun () ->
        Ask.text env (Ask.Text.config "Name" |> Ask.Text.withDefault "world"))
```

With `--name Devon` nothing is asked; without it the prompt appears on a terminal, takes the default in a script, and fails with a clear message under `--no-input` (a flag you define and map to `NonInteractive.Fail`). For a typed arg use `Matches.tryGet key m`. See `samples/Flap.Prompts`.

## Test a prompt

Give the prompt a fake terminal and scripted keys:

```fsharp
let log = ResizeArray<string>()
let term =
    { Write = log.Add; Width = (fun () -> 40); IsTty = true
      SupportsColour = false; ColourLevel = NoColour }

let input = TerminalInput.scripted true (TerminalInput.typeText "Devon" @ [ Key.Enter ]) []
let env = Ask.env term input

Ask.text env (Ask.Text.config "Name")   // Ok "Devon"
```

`Ask.Text.update`, `Ask.Text.view` and the other prompts' `update` and `view` are pure and can be called directly. `Ask.run env machine` runs any `PromptMachine` you build yourself.

## Fable

The state machines, renderers and `Ask.run` compile under Fable. `Ask.system ()` and `TerminalInput.system ()` read the real console and are .NET only; on another platform build a `TerminalInput` from your own key source.

## Related

- [Spinners](spinners.md) and [Progress bars](progress-bars.md): the same stderr and non-terminal rules
- [Report progress and ask from a use case](report-progress-and-ask-from-use-cases.md): hiding the prompt behind a port
- [API reference](../reference/api.md#ask-prompts)
