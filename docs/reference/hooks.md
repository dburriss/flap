# Hooks and middleware reference

Hooks are part of the optional [handlers layer](../how-to/handlers-and-dispatch.md). They run around the handler that `Command.run` picked; parsing never sees them.

## The model: middleware

One primitive, **middleware**: a function that gets the `Context` and `next`, and returns the exit code.

```fsharp
Command.middleware (fun ctx next ->
    let clock = System.Diagnostics.Stopwatch.StartNew()
    let code = next ctx                       // run what is inside: other middleware, then the handler
    ctx.Err("took " + string clock.ElapsedMilliseconds + " ms\n")
    code)
```

Compared with separate before and after functions, middleware can scope a resource (`try/finally`, `use`), measure a command, see and change the exit code, and stop the run by not calling `next`. `before` and `after` exist for the common one-liners and are built on the same pipeline.

| Function | Applies to | Signature |
| --- | --- | --- |
| `Command.middleware` | this command's handler **and every subcommand below** (cobra's `PersistentPreRun`) | `Context -> (Context -> int) -> int` |
| `Command.middlewareHere` | this command's own handler only (cobra's `PreRun`) | same |
| `Command.middlewareTask` / `middlewareTaskHere` | as above | `Context -> (Context -> Task<int>) -> Task<int>` |
| `Command.middlewareAsync` / `middlewareAsyncHere` | as above | `Context -> (Context -> Async<int>) -> Async<int>` |
| `Command.before` | handler and every subcommand below | `Context -> Result<unit, HandlerError>` |
| `Command.after` | handler and every subcommand below | `Context -> int -> int` (the exit code so far, returns the final one) |

## Order

For `app remote add`, the pieces wrap like this, outermost first:

1. the root's persistent middleware, in the order they were added;
2. `remote`'s persistent middleware;
3. `add`'s middleware (persistent or not);
4. the handler of `add`.

They unwind in reverse. Middleware added with `middlewareHere` on `app` or `remote` is **not** part of that chain; it only wraps `app`'s or `remote`'s own handler when that is the command that matched.

## Short-circuit and errors

- Not calling `next` stops the run: the handler does not run, and the middleware's exit code is the result.
- A `before` hook returning `Error e` stops the run: the error is printed like a handler error (`error:` and `tip:`, no usage) and the exit code is `e.Code`. The handler and `after` do not run.
- A handler's `Error` is printed, then reaches the middleware as its exit code, so `after` and your `try/finally` see it as a number.
- An exception in a handler or middleware prints `error: <message>` and exits 1. Use `try/finally` for cleanup that must always run; `after` does not run when something threw.

## When hooks run

Only when a handler is about to run. Help, version, `completion`, usage errors, and a command without a handler (which prints its help) skip them.

`Command.tryRun` reports the chain in `Invocation.Middleware` without running anything.

## Sync, `Task` and `Async`

- A pipeline with only sync pieces runs synchronously, with no `Task` created.
- `before` and `after` work around sync and async handlers without blocking.
- A **sync** `middleware` around a `Task` or `Async` handler blocks a thread while `next` runs on .NET (fine for a command line tool). Use `middlewareTask` or `middlewareAsync` to avoid it. Under Fable blocking is impossible, so it is an error there.
- While any `Task` piece runs, Ctrl+C cancels `ctx.Cancel` ([details](../how-to/handlers-and-dispatch.md#async-handlers-and-ctrlc)).

## Examples

Set up logging from `-v` for every subcommand:

```fsharp
Command.create "app"
|> Command.arg verbose                          // a global flag
|> Command.before (fun ctx ->
    Logging.setLevel (if Context.flag "verbose" ctx then Debug else Info)
    Ok())
```

Require a login for everything under one command:

```fsharp
Command.create "cloud"
|> Command.before (fun _ -> if loggedIn () then Ok() else Error(HandlerError.fail "not logged in" |> HandlerError.withTip "run `app login`" |> HandlerError.withCode 77))
```

Clean up whatever the command did:

```fsharp
|> Command.middleware (fun ctx next ->
    let temp = createTempDir ()
    try next ctx finally deleteDir temp)
```
