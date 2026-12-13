namespace Ops.Cli

open Flap
open Ops.Domain

/// Slice: `ops rollout [--yes] [--delay ms]`. Several jobs at once, two of which ask a question while the third keeps working.
module RolloutCli =

    let private delay = Args.delay "700" "Milliseconds per step for the first service (later ones are slower)"

    let map (ctx: Context) : RolloutServices.Command = { DelayMs = Context.get delay ctx }

    let command (deps: Deps) =
        Command.create "rollout"
        |> Command.about "Roll out several services at once; some ask for confirmation while the others work"
        |> Command.arg Args.yes
        |> Command.argKey delay
        |> Command.argKey Args.output
        |> Command.handlerTaskResult (fun ctx ->
            task {
                let jobs = Ui.jobs deps.Ui ctx.Cancel
                let jobs = if Context.flag Args.yes.Id ctx then Ui.assumeYesJobs jobs else jobs

                let! result = Ui.session deps.Ui (fun () -> RolloutServices.handle jobs ctx.Cancel (map ctx))
                return Output.report ctx deps (Output.items "rollout") result
            })
