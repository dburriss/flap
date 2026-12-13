namespace Ops.Cli

open Flap
open Ops.Domain

/// Slice: `ops deploy <target> [--yes] [--delay ms]`. A spinner, a question through `Ask`, then a second spinner.
module DeployCli =

    let private target =
        Arg.create "target"
        |> Arg.positional 1
        |> Arg.required
        |> Arg.help "What to deploy"
        |> Arg.typed Value.string

    let private delay = Args.delay "600" "Milliseconds each simulated step takes"

    let map (ctx: Context) : DeployApp.Command =
        { Target = Context.get target ctx
          DelayMs = Context.get delay ctx }

    let command (deps: Deps) =
        Command.create "deploy"
        |> Command.about "Build, confirm, then deploy"
        |> Command.argKey target
        |> Command.arg Args.yes
        |> Command.argKey delay
        |> Command.argKey Args.output
        |> Command.handlerTaskResult (fun ctx ->
            task {
                // `--yes` is the host's decision: it swaps the `Ask` port. The use case is unchanged.
                let ports = Ui.ports deps.Ui ctx.Cancel
                let ports = if Context.flag Args.yes.Id ctx then Ui.assumeYes ports else ports

                let! result = Ui.session deps.Ui (fun () -> DeployApp.handle ports ctx.Cancel (map ctx))
                return Output.report ctx deps (Output.items "deploy") result
            })
