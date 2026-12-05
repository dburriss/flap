namespace Todo.Cli

open Flap
open Todo.Domain

/// Slice: `todo complete <id>`.
module CompleteCli =

    /// Shell completion for `<id>`: the open todos, read from the store when Tab is pressed.
    let private openTodos (store: Store) (partial: string) : Candidate list =
        store.Load()
        |> List.filter (fun t -> not t.Done && (string t.Id).StartsWith partial)
        |> List.map (fun t -> { Value = string t.Id; Help = Some t.Title })

    let private id' (store: Store) =
        Arg.create "id"
        |> Arg.positional 1
        |> Arg.required
        |> Arg.help "Id of the todo"
        |> Arg.completer (openTodos store)
        |> Arg.typed Value.int

    let map (key: ArgKey<int>) (ctx: Context) : CompleteTodo.Command = { Id = Context.get key ctx }

    let command (store: Store) =
        let key = id' store
        Command.create "complete"
        |> Command.about "Mark a todo as done"
        |> Command.argKey key
        |> Command.handlerResult (fun ctx ->
            CompleteTodo.handle store (map key ctx)
            |> Output.report ctx (fun t -> "completed " + Output.describe t))
