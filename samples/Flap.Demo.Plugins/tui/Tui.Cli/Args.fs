namespace Tui.Cli

open Flap
open Tui.Domain

/// The arguments several slices share, so each spells them the same way.
module Args =

    /// `--status healthy|degraded|down`: only the services with this status.
    let status: ArgKey<Status> =
        Arg.create "status"
        |> Arg.long "status"
        |> Arg.short 's'
        |> Arg.possibleValues Status.names
        |> Arg.ignoreCase
        |> Arg.help "Only the services with this status"
        |> Arg.typed (fun s ->
            match Status.tryParse s with
            | Some st -> Ok st
            | None -> Error "not a status")

    /// `--output table|json|yaml|csv|tsv|markdown`: the format of the list on stdout.
    let output: ArgKey<OutputFormat> =
        Arg.create "output"
        |> Arg.short 'o'
        |> Arg.long "output"
        |> Arg.possibleValues Flap.Output.names
        |> Arg.defaultValue "table"
        |> Arg.help "How to print the list"
        |> Arg.typedWith Flap.Output.parser
