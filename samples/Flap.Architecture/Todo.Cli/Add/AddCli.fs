namespace Todo.Cli

open Flap
open Todo.Domain

/// Slice: `todo add <title> [--priority p]`.
module AddCli =

    // 1. The Flap setup: typed keys, so the handler reads values without string ids.
    let private title =
        Arg.create "title" |> Arg.positional 1 |> Arg.required |> Arg.help "What needs doing" |> Arg.typed Value.string

    let private priority =
        Arg.create "priority"
        |> Arg.short 'p'
        |> Arg.long "priority"
        |> Arg.possibleValues Priorities.names
        |> Arg.defaultValue "normal"
        |> Arg.help "How important it is"
        |> Arg.typed Priorities.parse

    // 2. The mapper: what the handler got -> domain command. Pure, so it can be tested without running anything.
    let map (ctx: Context) : AddTodo.Command =
        { Title = Context.get title ctx
          Priority = Context.get priority ctx }

    // 3. The command with its handler: run the domain use case and render the result. The store is closed over.
    let command (store: Store) =
        Command.create "add"
        |> Command.about "Add a todo"
        |> Command.argKey title
        |> Command.argKey priority
        |> Command.handlerResult (fun ctx ->
            AddTodo.handle store (map ctx)
            |> Output.report ctx (fun t -> "added " + Output.describe t))
