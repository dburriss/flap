# Compose an application without a DI container

An F# command line tool rarely needs a dependency injection container. A handler is a function, so it can close over whatever it needs; the **composition root** is `main`, where you build the dependencies once and hand them to the commands.

## Close over dependencies

Make each command a function of the things it needs:

```fsharp
module AddCli =
    let command (store: Store) (clock: unit -> System.DateTime) =
        Command.create "add"
        |> Command.argKey title
        |> Command.handlerResult (fun ctx ->
            AddTodo.handle store clock { Title = Context.get title ctx }
            |> Output.report ctx (fun t -> "added " + t.Title))
```

`store` and `clock` are ordinary values captured by the handler. There is no registration, no lifetime, no reflection: the compiler tells you when a dependency is missing, and it stays Native AOT and Fable compatible.

## The composition root

```fsharp
[<EntryPoint>]
let main argv =
    // Build every dependency here, once.
    let store = FileStore.store
    let clock = fun () -> System.DateTime.UtcNow

    Command.create "app"
    |> Command.subcommand (AddCli.command store clock)
    |> Command.subcommand (ListCli.command store)
    |> Command.run (List.ofArray argv)
```

The sample app does exactly this: [`Cli.root`](../../samples/Flap.Architecture/Todo.Cli/Cli.fs) takes the `Store` and gives it to each slice.

## When there are many dependencies

If a slice needs several, group them in a record and pass that, or pass the few functions it actually calls rather than a whole service:

```fsharp
type Deps = { Store: Store; Clock: unit -> System.DateTime; Log: string -> unit }
```

Passing functions keeps slices easy to test: a test supplies `fun _ -> fixedTime` and an in-memory store, then calls `Command.runWith` with a captured `RunIo` ([Handlers and dispatch](handlers-and-dispatch.md)).

## Setup that depends on the command line

Dependencies that depend on a flag (a verbose logger, a `--config` path) are built after parsing. Use a `Command.before` hook on the root to set them up from `-v` ([Hooks reference](../reference/hooks.md)), or build them inside the handler from `Context.flag "verbose" ctx`.

## When a container is still the right choice

If the tool is a host for a larger application that already uses `Microsoft.Extensions.DependencyInjection` (a generic host, a worker), keep using it: build the service provider in `main` and let handlers resolve from it. Flap does not stand in the way, but note that most containers use reflection and are not Native AOT or Fable friendly.
