namespace Todo.Cli

open Flap
open Todo.Domain

/// Slice: `todo list [--all] [--priority p]`.
module ListCli =

    let private all =
        Arg.create "all" |> Arg.short 'a' |> Arg.long "all" |> Arg.flag |> Arg.help "Include completed todos"

    let private priority =
        Arg.create "priority"
        |> Arg.short 'p'
        |> Arg.long "priority"
        |> Arg.possibleValues Priorities.names
        |> Arg.help "Only show this priority"
        |> Arg.typed Priorities.parse

    let map (ctx: Context) : ListTodos.Query =
        { IncludeDone = Context.flag "all" ctx
          Priority = Context.tryGet priority ctx }

    let command (store: Store) =
        Command.create "list"
        |> Command.about "List todos"
        |> Command.alias "ls"
        |> Command.arg all
        |> Command.argKey priority
        |> Command.handler (fun ctx ->
            ListTodos.handle store (map ctx)
            |> List.iter (fun t -> ctx.Out(Output.describe t + "\n"))
            0)
