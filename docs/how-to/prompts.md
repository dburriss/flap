# How to ask the user questions

`Flap.Console` has prompts: ask for text, a yes/no answer, pick one or several items from a list, and read a secret. Each prompt is a pure state machine (a key and a state give a new state; a state gives lines to draw) with a thin driver that reads keys and writes the lines. The driver talks to a `Terminal` and a `TerminalInput`, both plain records, so a prompt can be tested with scripted keys and no real console.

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

## Ask yes or no with a toggle

```fsharp
Ask.toggle env (Ask.Toggle.config "Overwrite?" false)
Ask.toggle env (Ask.Toggle.config "Delete it?" false |> Ask.Toggle.withLabels "Delete" "Keep")
```

The two choices sit side by side with one highlighted (reversed; with no colour it is wrapped in brackets):

```
? Overwrite?   Yes  [No]          →   ✔ Overwrite? › No
```

Left and Right (or `h` and `l`, or Tab) move the highlight and Enter takes it. The highlight starts on the default. `y` and `n` still answer at once, whatever the labels say: the first label is the `true` answer. `Ask.Toggle.withLabels yes no` renames the two choices, and the collapsed line shows the chosen label. Without a terminal the default is taken, as for `Ask.confirm`; use `Ask.confirm` when you want the plain `[y/N]` line.

## Pick from a list

```fsharp
let regions = [ "eu-west-1"; "us-east-1"; "us-west-2" ]

Ask.select env (Ask.Select.config "Region" id regions)
// Result<string, PromptError>
```

Up and Down move (wrapping), PageUp, PageDown, Home and End jump, Enter chooses. The second argument shows an item (`id` for strings), so the items can be any type:

```fsharp
Ask.select env (Ask.Select.config "Deploy to" (fun (e: Env) -> e.Name) environments)   // Result<Env, PromptError>
```

```
? Region (use the arrow keys) ›          →   ✔ Region › eu-west-1
❯ eu-west-1
  us-east-1
  us-west-2
```

| Option | Effect |
|---|---|
| `Ask.Select.withDefault index` | Start on that item; it is also the answer when there is no terminal (otherwise the first item) |
| `Ask.Select.withPageSize n` | Show `n` rows at once (default 7); a longer list scrolls and shows `(3/20)`. On a terminal too short for `n` rows the page shrinks to what fits (with `withWrap`, a label takes as many rows as it wraps onto), and PageUp and PageDown move by the rows shown |
| `Ask.Select.withFilter` | Typing narrows the list |
| `Ask.Select.withMatcher score` | How the typed filter matches: `Viewport.searchScore` for fzf-style search |
| `Ask.Select.withWrap` | A label too wide for the terminal continues on more lines instead of being cut with `…` |

### Filter as you type

The filter is a case-insensitive substring match on the label; labels that start with what you typed come first. Backspace widens it again, Ctrl+U clears it, and when nothing matches Enter does nothing until you change the filter. Substring is simple to predict (fuzzy matching surprises people on short lists), so it is the default.

For long lists, fzf-style search is one option away: `Ask.Select.withMatcher Viewport.searchScore` (also on `MultiSelect`). The query is split on spaces and every term must match: a plain term matches fuzzily (its characters in order, gaps allowed), `'term` is an exact substring, `^term` a prefix, `term$` a suffix, and `!term` must not match. The best matches come first. Any `query -> label -> score option` function works as a matcher.

```
? Region › west
❯ eu-west-1
  us-west-2
```

### Several items

```fsharp
Ask.multiSelect env (
    Ask.MultiSelect.config "Features" id [ "auth"; "cache"; "logs" ]
    |> Ask.MultiSelect.withSelected (fun f -> f = "logs"))
// Result<string list, PromptError>, in list order
```

```
? Features (space toggles, enter confirms) ›     →   ✔ Features › auth, logs
❯ ◉ auth
  ◯ cache
  ◉ logs
```

Space toggles the item under the cursor and Ctrl+A selects every visible item (or clears them when all are selected). Navigation, `withPageSize` and `withFilter` work as for `select`; a selection survives changing the filter, and Space always toggles, so it cannot be typed into a filter. Without a terminal the answer is the items selected by default.

The cursor is hidden while a list is shown and always restored, on Enter, Ctrl+C, end of input or an exception.

## Ask for a secret

```fsharp
Ask.password env (Ask.Password.config "Token")
// Result<string, PromptError>
```

Typed characters are shown as `•` (`Ask.Password.withMask '*'` changes it, `Ask.Password.silent` shows nothing, not even the length) and the answer collapses to `✔ Token › ********`, whatever its length.

```
? Token › ••••••••               →   ✔ Token › ********
```

To make sure it was typed right, ask twice:

```fsharp
Ask.password env (Ask.Password.config "Token" |> Ask.Password.withConfirm)
```

```
? Token (again) › ••••
✘ the values do not match, try again      (and it starts over from the first question)
```

`Ask.Password.withConfirmMessage "Repeat it"` rewords the second question. `Ask.Password.withValidation` takes a `string -> Result<string, string>` for rules such as a minimum length; a rejected answer is cleared and the error shown.

**A secret is never taken from a default.** With no terminal (or in CI) the prompt fails with `PromptError.NotInteractive` whatever the policy, naming the prompt and saying to pass it as an argument or an environment variable. Combine it with `Ask.ifMissing` and an arg that reads its environment variable (`Arg.env "TOKEN"`) so scripts have a way in:

```fsharp
Ask.ifMissing (Matches.tryString "token" m) (fun () -> Ask.password env (Ask.Password.config "Token"))
```

## Write several lines in an editor (.NET)

```fsharp
Ask.editor env (Ask.Editor.config "Release notes" |> Ask.Editor.withExtension ".md")
// Result<string, PromptError>
```

```
? Release notes (press Enter to open the editor) ›     →   ✔ Release notes › edited in your editor
```

Press Enter and it opens `$VISUAL`, then `$EDITOR` (`notepad` on Windows, `vi` elsewhere; a command with arguments such as `code -w` works) on a temp file. Save and quit and you get the text, without the single trailing newline editors add. `Ask.Editor.withInitial` pre-fills the file and `withExtension` sets its extension so the editor picks a syntax. The temp file is always deleted.

An editor needs a terminal: with none (or in CI) it fails with `PromptError.NotInteractive` and never starts, whatever the policy. If the editor cannot start or exits non-zero you get `PromptError.EditorFailed` with the reason. Escape before opening it cancels. For tests, `Ask.Editor.askWith launcher command env cfg` takes the function that runs the editor.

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

With `--name Devon` nothing is asked; without it the prompt appears on a terminal, takes the default in a script, and fails with a clear message under `--no-input` (a flag you define and map to `NonInteractive.Fail`). For a typed arg use `Matches.tryGet key m`. See [`samples/Flap.Demo.Plugins/prompts`](../../samples/Flap.Demo.Plugins/prompts).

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

`Ask.Text.update`, `Ask.Text.view` and the other prompts' `update` and `view` (`Ask.Select`, `Ask.MultiSelect`, `Ask.Confirm`, `Ask.Toggle`) are pure and can be called directly. `Ask.run env machine` runs any `PromptMachine` you build yourself. Its `Update` and `View` are given the terminal's width and height on every key and redraw (on a pipe, where nothing is redrawn, the height is `Int32.MaxValue`): a prompt that pages should show no more rows than fit, since a taller frame is cut. `Viewport.windowLines` picks which rows fit when they take different numbers of lines.

## Fable

The state machines, renderers and `Ask.run` compile under Fable. `Ask.system ()`, `TerminalInput.system ()` and `Ask.editor` read the real console or start a process and are .NET only; on another platform build a `TerminalInput` from your own key source.

## Related

- [Spinners](spinners.md) and [Progress bars](progress-bars.md): the same stderr and non-terminal rules
- [Report progress and ask from a use case](report-progress-and-ask-from-use-cases.md): hiding the prompt behind a port
- [API reference](../reference/api.md#ask-prompts)
