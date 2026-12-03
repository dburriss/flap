namespace Ops.Cli

open Flap
open Ops.Domain

/// Slice: `ops rollout [--yes] [--delay ms]`. Uses the mailbox host (`deps.Loop`).
module RolloutCli =

    let name = "rollout"

    type Args =
        { Command: RolloutServices.Command
          AssumeYes: bool }

    let command =
        Command.create name
        |> Command.about "Roll out several services at once; some ask for confirmation while the others work"
        |> Command.arg (
            Arg.create "yes"
            |> Arg.short 'y'
            |> Arg.long "yes"
            |> Arg.flag
            |> Arg.help "Confirm every migration without asking (required when there is no terminal)"
        )
        |> Command.arg (
            Arg.create "delay"
            |> Arg.long "delay"
            |> Arg.defaultValue "700"
            |> Arg.help "Milliseconds per step for the first service (later ones are slower)"
        )

    let map (m: Matches) : Result<Args, string> =
        Matches.getInt "delay" m
        |> Result.map (fun delay ->
            { Command = { DelayMs = delay }
              AssumeYes = Matches.flag "yes" m })

    let (|RolloutCmd|_|) (m: Matches) : Result<Args, string> option =
        Matches.trySubcommand name m |> Option.map map

    let run (deps: Deps) (mapped: Result<Args, string>) : int =
        mapped
        |> Output.orFail (fun args ->
            let jobs = if args.AssumeYes then LoopPorts.assumeYes deps.Loop else deps.Loop
            RolloutServices.handle jobs deps.Cancel args.Command
            |> Output.awaitSettled deps.Settle
            |> Output.exitCode)
