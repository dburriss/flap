namespace Ops.Cli

open Flap
open Ops.Domain

/// Slice: `ops mirror [--sites n] [--delay ms] [--fail-at n]`. Uses the mailbox host (`deps.Loop`).
module MirrorCli =

    let name = "mirror"

    let command =
        Command.create name
        |> Command.about "Mirror several sites at once, one live line each"
        |> Command.arg (
            Arg.create "sites"
            |> Arg.short 's'
            |> Arg.long "sites"
            |> Arg.defaultValue "4"
            |> Arg.validate Args.positiveInt
            |> Arg.help "How many sites to mirror at the same time"
        )
        |> Command.arg (
            Arg.create "delay"
            |> Arg.long "delay"
            |> Arg.defaultValue "300"
            |> Arg.help "Milliseconds per step for the first site (later sites are slower)"
        )
        |> Command.arg (
            Arg.create "fail-at"
            |> Arg.long "fail-at"
            |> Arg.validate Args.positiveInt
            |> Arg.help "Make this site (1-based) fail, to show a cross next to the ticks"
        )

    let map (m: Matches) : Result<MirrorSites.Command, string> =
        Matches.getInt "sites" m
        |> Result.bind (fun sites ->
            Matches.getInt "delay" m
            |> Result.bind (fun delay ->
                Matches.tryInt "fail-at" m
                |> Result.map (fun failAt ->
                    { Sites = sites
                      DelayMs = delay
                      FailAt = failAt })))

    let (|MirrorCmd|_|) (m: Matches) : Result<MirrorSites.Command, string> option =
        Matches.trySubcommand name m |> Option.map map

    let run (deps: Deps) (mapped: Result<MirrorSites.Command, string>) : int =
        mapped
        |> Output.orFail (fun cmd ->
            MirrorSites.handle deps.Loop deps.Cancel cmd
            |> Output.awaitSettled deps.Settle
            |> Output.exitCode)
