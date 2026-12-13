namespace Ops.Cli

open Flap
open Ops.Domain

/// Slice: `ops mirror [--sites n] [--delay ms] [--fail-at n]`. Several jobs at once, one live row each.
module MirrorCli =

    let private sites =
        Arg.create "sites"
        |> Arg.short 's'
        |> Arg.long "sites"
        |> Arg.defaultValue "4"
        |> Arg.help "How many sites to mirror at the same time"
        |> Arg.typed Args.positiveInt

    let private delay = Args.delay "300" "Milliseconds per step for the first site (later sites are slower)"

    let private failAt =
        Arg.create "fail-at"
        |> Arg.long "fail-at"
        |> Arg.help "Make this site (1-based) fail, to show a cross next to the ticks"
        |> Arg.typed Args.positiveInt

    let map (ctx: Context) : MirrorSites.Command =
        { Sites = Context.get sites ctx
          DelayMs = Context.get delay ctx
          FailAt = Context.tryGet failAt ctx }

    let command (deps: Deps) =
        Command.create "mirror"
        |> Command.about "Mirror several sites at once, one live line each"
        |> Command.argKey sites
        |> Command.argKey delay
        |> Command.argKey failAt
        |> Command.argKey Args.output
        |> Command.handlerTaskResult (fun ctx ->
            task {
                let! result =
                    Ui.session deps.Ui (fun () -> MirrorSites.handle (Ui.jobs deps.Ui ctx.Cancel) ctx.Cancel (map ctx))

                return Output.report ctx deps (Output.items "mirror") result
            })
