namespace Ops.Cli

open Flap
open Ops.Domain

/// Slice: `ops fetch [--jobs n] [--delay ms] [--fail-at n]`. One piece of work at a time: one spinner row with a count.
module FetchCli =

    let private jobs =
        Arg.create "jobs"
        |> Arg.short 'j'
        |> Arg.long "jobs"
        |> Arg.defaultValue "3"
        |> Arg.help "How many jobs to run"
        |> Arg.typed Args.positiveInt

    let private delay = Args.delay "600" "Milliseconds each simulated job takes"

    let private failAt =
        Arg.create "fail-at"
        |> Arg.long "fail-at"
        |> Arg.help "Make this job (1-based) fail, to show the cross"
        |> Arg.typed Args.positiveInt

    // The mapper: what the handler got -> domain command. Pure, so it can be tested without running anything.
    let map (ctx: Context) : FetchJobs.Command =
        { Jobs = Context.get jobs ctx
          DelayMs = Context.get delay ctx
          FailAt = Context.tryGet failAt ctx }

    let command (deps: Deps) =
        Command.create "fetch"
        |> Command.about "Fetch a few sources, with a spinner and progress"
        |> Command.argKey jobs
        |> Command.argKey delay
        |> Command.argKey failAt
        |> Command.argKey Args.output
        |> Command.handlerTaskResult (fun ctx ->
            task {
                let! result =
                    Ui.session deps.Ui (fun () -> FetchJobs.handle (Ui.ports deps.Ui ctx.Cancel) ctx.Cancel (map ctx))

                return Output.report ctx deps (Output.items "fetch") result
            })
