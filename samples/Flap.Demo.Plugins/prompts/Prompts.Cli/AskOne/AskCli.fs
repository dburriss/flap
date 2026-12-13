namespace Prompts.Cli

open Flap
open Prompts.Domain

/// Slice: `flap-demo-prompts ask <kind>`, one prompt on its own.
module AskCli =

    // 1. The Flap setup.
    let private kind =
        Arg.create "kind"
        |> Arg.positional 1
        |> Arg.required
        |> Arg.possibleValues AskOne.names
        |> Arg.help "Which prompt to try"
        |> Arg.typed (Value.oneOf AskOne.kinds)

    // 2. The mapper.
    let map (ctx: Context) : AskOne.Command = { Kind = Context.get kind ctx }

    // 3. The command with its handler.
    let command (deps: Deps) =
        Command.create "ask"
        |> Command.about "Try one prompt on its own and print the answer"
        |> Command.argKey kind
        |> Command.handlerResult (fun ctx ->
            AskOne.handle deps.Ask (map ctx) |> Output.report ctx (fun _ answer -> answer))
