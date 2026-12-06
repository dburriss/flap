/// The root app: composes each slice's `command` and adds the built-in `completion` subcommand.
module Todo.Cli.Cli

open Flap

let root (store: Todo.Domain.Store) =
    Command.create "todo"
    |> Command.version "0.1.0"
    |> Command.about "A tiny todo list, showing a recommended Flap architecture"
    |> Command.subcommandRequired
    |> Command.subcommand (AddCli.command store)
    |> Command.subcommand (CompleteCli.command store)
    |> Command.subcommand (ListCli.command store)
    |> App.ofCommand
    |> App.withCompletionCommand
