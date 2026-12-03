namespace Ops.Cli

open Flap
open Ops.Domain

/// Slice: `ops fetch [--jobs n] [--delay ms] [--fail-at n]`.
module FetchCli =

    let name = "fetch"

    // 1. The Flap setup.
    let command =
        Command.create name
        |> Command.about "Fetch a few sources, with a spinner and progress"
        |> Command.arg (
            Arg.create "jobs"
            |> Arg.short 'j'
            |> Arg.long "jobs"
            |> Arg.defaultValue "3"
            |> Arg.validate Args.positiveInt
            |> Arg.help "How many jobs to run"
        )
        |> Command.arg (
            Arg.create "delay"
            |> Arg.long "delay"
            |> Arg.defaultValue "600"
            |> Arg.help "Milliseconds each simulated job takes"
        )
        |> Command.arg (
            Arg.create "fail-at"
            |> Arg.long "fail-at"
            |> Arg.validate Args.positiveInt
            |> Arg.help "Make this job (1-based) fail, to show the cross"
        )

    // 2. The mapper: Matches -> domain command. Pure.
    let map (m: Matches) : Result<FetchJobs.Command, string> =
        Matches.getInt "jobs" m
        |> Result.bind (fun jobs ->
            Matches.getInt "delay" m
            |> Result.bind (fun delay ->
                Matches.tryInt "fail-at" m
                |> Result.map (fun failAt ->
                    { Jobs = jobs
                      DelayMs = delay
                      FailAt = failAt })))

    // 3. The partial active pattern.
    let (|FetchCmd|_|) (m: Matches) : Result<FetchJobs.Command, string> option =
        Matches.trySubcommand name m |> Option.map map

    // 4. Run the use case with the console-backed ports.
    let run (deps: Deps) (mapped: Result<FetchJobs.Command, string>) : int =
        mapped
        |> Output.orFail (fun cmd ->
            FetchJobs.handle deps.Ports deps.Cancel cmd |> Output.await |> Output.exitCode)
