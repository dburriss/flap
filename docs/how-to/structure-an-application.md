# How to structure an application

This is a recommended layout for a Flap-based tool that does real work: a domain project that knows nothing about the command line, and a CLI project that translates arguments into domain commands and runs them with handlers. Both are organised by slice (one folder per command), not by layer.

The complete, runnable version is the [architecture sample](../../samples/Flap.Architecture): a todo tool with [`Todo.Domain`](../../samples/Flap.Architecture/Todo.Domain) and [`Todo.Cli`](../../samples/Flap.Architecture/Todo.Cli), published as Native AOT. Read it alongside this page.

## Layout

```
Todo.Domain/                 no reference to Flap
  Shared.fs                  only what slices share (types, the Store port)
  Add/AddTodo.fs             command type + use case (`handle`)
  Complete/CompleteTodo.fs
  List/ListTodos.fs

Todo.Cli/                    references Todo.Domain and Flap
  Shared.fs                  shared priority parsing, console output helpers
  Add/AddCli.fs              Flap definition + mapper + handler
  Complete/CompleteCli.fs
  List/ListCli.fs
  Cli.fs                     root app, composes each slice's `command`
  Program.fs                 `App.run`
```

Adding a feature means adding a folder to each project and one line in `Cli.fs`.

## Write a slice

Each CLI slice is one module with three parts. This one is [`Add/AddCli.fs`](../../samples/Flap.Architecture/Todo.Cli/Add/AddCli.fs) from the sample.

```fsharp
module AddCli =

    // 1. The Flap setup: typed keys, so the handler reads values without string ids.
    let private title = Arg.create "title" |> Arg.positional 1 |> Arg.required |> Arg.typed Value.string
    let private priority =
        Arg.create "priority" |> Arg.long "priority"
        |> Arg.possibleValues Priorities.names |> Arg.defaultValue "normal"
        |> Arg.typed Priorities.parse

    // 2. The mapper: what the handler got -> domain command. Pure, so it can be tested without running anything.
    let map (ctx: Context) : AddTodo.Command =
        { Title = Context.get title ctx; Priority = Context.get priority ctx }

    // 3. The command with its handler: run the domain use case and render the result.
    let command (store: Store) =
        Command.create "add"
        |> Command.argKey title
        |> Command.argKey priority
        |> Command.handlerResult (fun ctx ->
            AddTodo.handle store (map ctx)
            |> Output.report ctx (fun t -> "added " + Output.describe t))
```

The handler closes over `store`, so nothing needs a container: see [Compose an application without a DI container](compose-without-di.md). A domain error becomes a `HandlerError`, which Flap prints as `error: ...` on stderr and turns into the exit code.

## Run it

[`Program.fs`](../../samples/Flap.Architecture/Todo.Cli/Program.fs) is the whole entry point:

```fsharp
[<EntryPoint>]
let main argv =
    Cli.root FileStore.store |> App.run (List.ofArray argv)
```

`App.run` parses, prints help, version and usage errors, answers shell completion requests, finds the handler of the deepest matched subcommand and returns its exit code. See [Handlers and dispatch](handlers-and-dispatch.md) for what happens when a command has no handler, how errors map to exit codes and how to test dispatch without running anything.

## Exit codes

Map each domain error to a code in one place (`Output.fs` in the sample plugins) and return it as a `HandlerError` with `HandlerError.withCode`. The convention the demo plugins follow:

| Code | Meaning |
|---|---|
| 0 | Ok |
| 1 | General failure: the user declined, or an unexpected error (an exception from a handler) |
| 2 | Invalid input or a domain rejection (a usage error is also 2) |
| 130 | Ctrl+C (SIGINT) |
| 143 | SIGTERM (a [`Flap.Tui`](../explanation/tui-design.md) command returns it; other handlers get the runtime's default) |

[`Ops.Cli/Output.fs`](../../samples/Flap.Demo.Plugins/ops/Ops.Cli/Output.fs) is the mapping from a domain error to a code.

## Commands that don't reach the domain

Some commands are not about the domain at all. `todo completion <shell>` comes from `App.withCompletionCommand`, which prints the script for the app; there is no slice for it. A CLI-only command of your own is just a slice whose handler never calls the domain.

## Try it

```
dotnet run --project samples/Flap.Architecture/Todo.Cli -- add "buy milk" --priority high
dotnet run --project samples/Flap.Architecture/Todo.Cli -- list
dotnet publish samples/Flap.Architecture/Todo.Cli -c Release -r osx-arm64   # Native AOT
```

The sample stores todos in `./todo.txt` (override with `TODO_FILE`).

See [Shell completions](shell-completions.md) for the `completion` subcommand and [AOT and Fable](aot-and-fable.md) for the project settings.
