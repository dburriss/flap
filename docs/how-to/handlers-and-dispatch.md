# Handlers and dispatch

By default Flap only parses: you match on `Matches.subcommand` yourself, as with clap. This page shows the optional layer on top: attach a handler to each command and let `Command.run` pick the right one. Parsing is unchanged, `Command.tryParse` and `Command.parse` ignore handlers, so use this layer only if you want it.

## Attach a handler and run

```fsharp
open Flap

let port = Arg.create "port" |> Arg.long "port" |> Arg.defaultValue "8080" |> Arg.typed Value.int

let serve =
    Command.create "serve"
    |> Command.argKey port
    |> Command.handler (fun ctx ->
        ctx.Out("listening on " + string (Context.get port ctx) + "\n")
        0)

[<EntryPoint>]
let main argv =
    Command.create "app"
    |> Command.subcommand serve
    |> Command.run (List.ofArray argv)
```

`Command.run` parses the process arguments, prints help, version and usage errors as `Command.parse` does, runs the handler of the deepest matched command and **returns** its exit code. Return it from `main`; nothing calls `exit`.

## What a handler receives

A handler gets a `Context`:

| Member | What it is |
| --- | --- |
| `ctx.Leaf` | the `Matches` of the deepest matched command |
| `ctx.Chain` | `Leaf` first, then its parents, the root last |
| `ctx.Path` | the subcommand names from the root, `["remote"; "add"]` |
| `ctx.Command` | the definition of the deepest matched command |
| `ctx.External` | for an external subcommand: its name and tokens |
| `ctx.Out`, `ctx.Err` | write to stdout and stderr (no newline is added) |

Read values with the `Context` module. It searches the leaf first and then its parents, so a global arg is found wherever it was defined: `Context.get key ctx` and `Context.tryGet key` for [typed keys](possible-values.md), `Context.flag "verbose" ctx`, `Context.count`, `Context.tryString`, `Context.getString`, `Context.getAll`.

Write through `ctx.Out` and `ctx.Err` instead of `printfn` and the handler can be tested with captured output.

## Fail with an error

Return `Error` from `Command.handlerResult` and Flap prints `error:` (and `tip:`) in the theme on stderr and exits with the code of the error:

```fsharp
|> Command.handlerResult (fun ctx ->
    match save (Context.get file ctx) with
    | Ok () -> Ok 0
    | Error msg ->
        Error(HandlerError.fail msg |> HandlerError.withTip "check the path" |> HandlerError.withCode 74))
```

```
error: disk full

  tip: check the path
```

No usage is printed: it is a runtime failure, not a usage error. The default exit code is 1. Usage errors keep exit code 2; use `Command.error` and [custom validation](custom-validation-and-errors.md) for mistakes in what the user typed. An exception thrown by a handler prints `error: <message>` and exits 1.

## Async handlers and Ctrl+C

A handler can return a `Task` or an `Async`; both get a `CancellationToken` in `ctx.Cancel` that the **first Ctrl+C cancels**:

```fsharp
Command.create "sync"
|> Command.handlerAsync (fun ctx ->
    async {
        ctx.Out "working (Ctrl+C to stop)\n"
        do! Async.Sleep 30000          // the token the handler was started with ends the sleep
        return 0
    })

Command.create "download"
|> Command.handlerTask (fun ctx ->
    task {
        use! response = http.GetAsync(url, ctx.Cancel)   // pass the token on to anything you await
        return 0
    })
```

| Setter | Handler type |
| --- | --- |
| `Command.handlerAsync` / `handlerAsyncResult` | `Context -> Async<int>` / `Async<Result<int, HandlerError>>` |
| `Command.handlerTask` / `handlerTaskResult` | `Context -> Task<int>` / `Task<Result<int, HandlerError>>` |

`Async` handlers are started with `ctx.Cancel`, so awaiting `Async.Sleep` or any cancellable `Async` ends them. They are the same thing underneath: the run is built on `Task`, and an `Async` handler is converted with `Async.StartAsTask`.

- **First Ctrl+C**: cancels `ctx.Cancel`. The handler may clean up and return normally (its own exit code is kept) or end with `OperationCanceledException`, which gives exit code **130** (the shell's code for SIGINT) and prints nothing.
- **Second Ctrl+C**: exits the process at once with 130, for a handler that ignores the token.
- Handlers that return an exit code directly never touch Ctrl+C: Flap only subscribes while a `Task` or `Async` handler runs, and `ctx.Cancel` is never cancelled for the others.

Run an async app with `Command.runAsync` or `Command.runTask` from an async `main`, or just call `Command.run`, which waits for the handler on .NET:

```fsharp
[<EntryPoint>]
let main argv = Command.run (List.ofArray argv) root          // blocks until the handler is done
// or: Command.runTask (List.ofArray argv) root |> fun t -> t.GetAwaiter().GetResult()
```

### Testing cancellation

`RunIo.OnInterrupt` is how Ctrl+C reaches Flap, so a test supplies its own and presses it by hand: no signals are involved.

```fsharp
let handlers = ResizeArray<unit -> unit>()
let io = { Env = (fun _ -> None); Out = ignore; Err = ignore; OutTty = false; ErrTty = false
           OnInterrupt = (fun f -> handlers.Add f; fun () -> handlers.Remove f |> ignore)
           Exit = ignore }
let run = Command.runTaskWith io [ "wait" ] app    // start it, wait until the handler runs
handlers |> Seq.iter (fun f -> f ())               // first Ctrl+C: ctx.Cancel is cancelled
// run.Result = 130
```

### Under Fable

`Task`, `Async`, `CancellationTokenSource` and `Async.StartAsTask` compile under Fable (a `Task` is a JavaScript promise), so `Command.runTaskWith` and `Command.runAsyncWith` work there, with `Context.Cancel` from the token source. What is .NET only is the Ctrl+C subscription (`Console.CancelKeyPress`) and the blocking `Command.run` / `runWith` on a `Task` handler (a definition error under Fable: use `runTaskWith`). On Node, subscribe yourself, for example `process.on("SIGINT", f)`, and pass that as `RunIo.OnInterrupt`.

## Commands without a handler

- A command **with subcommands** and no handler prints its help to stdout and exits 0 (`app remote` shows the help of `remote`). With `Command.subcommandRequired` the usual "a subcommand is required" error comes first.
- A **leaf** command without a handler is a definition error (`error: invalid command definition: no handler for 'app x'`, exit 2).
- The parent's handler is **not** used as a fallback, so `app remote` never silently runs the root.

`argRequiredElseHelp`, help, version and the `completion` subcommand work as they do with `Command.parse`; their output is printed and no handler runs.

## External subcommands

With `Command.allowExternalSubcommands` the handler of that command receives the unknown subcommand in `ctx.External`:

```fsharp
Command.create "app"
|> Command.allowExternalSubcommands
|> Command.handler (fun ctx ->
    match ctx.External with
    | Some(name, tokens) -> runPlugin name tokens
    | None -> ctx.Out "no plugin given\n"; 0)
```

A declared subcommand always wins over an external one. Without a handler, an external subcommand is an error (exit 2).

## Test dispatch without running anything

`Command.tryRun` is pure: it parses and returns an `Invocation` (the `Context` and the chosen handler) without calling it.

```fsharp
match Command.tryRun [ "remote"; "add"; "x" ] app with
| Ok inv -> Assert.Equal<string list>([ "remote"; "add" ], inv.Context.Path)
| Error e -> failwith (ParseError.render e)
```

To run handlers and look at what they print, use `Command.runWith` with a `RunIo` that captures the output:

```fsharp
let out = System.Text.StringBuilder()
let io = { Env = (fun _ -> None); Out = (out.Append >> ignore); Err = ignore; OutTty = false; ErrTty = false
           OnInterrupt = (fun _ -> ignore); Exit = ignore }
let code = Command.runWith io [ "serve"; "--port"; "9" ] app
```

`runWith` is available under Fable; `Command.run` is .NET only, like `Command.parse`.

## Run code before and after

`Command.before`, `Command.after` and `Command.middleware` wrap every handler below the command they are added to: set up logging from `-v`, time a command, check a login, clean up. See the [Hooks reference](../reference/hooks.md).

See [Structure an application](structure-an-application.md) for a whole app built this way and [Compose an application without a DI container](compose-without-di.md) for passing dependencies to handlers.
