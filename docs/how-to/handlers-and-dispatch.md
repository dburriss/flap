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
let io = { Env = (fun _ -> None); Out = (out.Append >> ignore); Err = ignore; OutTty = false; ErrTty = false }
let code = Command.runWith io [ "serve"; "--port"; "9" ] app
```

`runWith` is available under Fable; `Command.run` is .NET only, like `Command.parse`.

See [Structure an application](structure-an-application.md) for a whole app built this way and [Compose an application without a DI container](compose-without-di.md) for passing dependencies to handlers.
