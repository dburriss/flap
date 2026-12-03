namespace Ops.Cli

open Flap
open Ops.Domain

/// Slice: `ops deploy <target> [--yes] [--delay ms]`.
module DeployCli =

    let name = "deploy"

    /// The domain command plus a host decision the domain never sees: whether to confirm up front.
    type Args =
        { Command: DeployApp.Command
          AssumeYes: bool }

    let command =
        Command.create name
        |> Command.about "Build, confirm, then deploy"
        |> Command.arg (Arg.create "target" |> Arg.positional 1 |> Arg.required |> Arg.help "What to deploy")
        |> Command.arg (
            Arg.create "yes"
            |> Arg.short 'y'
            |> Arg.long "yes"
            |> Arg.flag
            |> Arg.help "Confirm without asking (required when there is no terminal)"
        )
        |> Command.arg (
            Arg.create "delay"
            |> Arg.long "delay"
            |> Arg.defaultValue "600"
            |> Arg.help "Milliseconds each simulated step takes"
        )

    let map (m: Matches) : Result<Args, string> =
        Matches.getInt "delay" m
        |> Result.map (fun delay ->
            { Command =
                { Target = Matches.getString "target" m
                  DelayMs = delay }
              AssumeYes = Matches.flag "yes" m })

    let (|DeployCmd|_|) (m: Matches) : Result<Args, string> option =
        Matches.trySubcommand name m |> Option.map map

    let run (deps: Deps) (mapped: Result<Args, string>) : int =
        mapped
        |> Output.orFail (fun args ->
            let ports = if args.AssumeYes then ConsolePorts.assumeYes deps.Ports else deps.Ports

            DeployApp.handle ports deps.Cancel args.Command
            |> Output.await
            |> Output.exitCode)
