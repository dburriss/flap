namespace Ops.Cli

open Flap

/// The arguments several slices share, so each spells them the same way.
module Args =

    let positiveInt (s: string) : Result<int, string> =
        Value.int s
        |> Result.bind (fun n -> if n > 0 then Ok n else Error "must be greater than zero")

    let milliseconds (s: string) : Result<int, string> =
        Value.int s
        |> Result.bind (fun n -> if n >= 0 then Ok n else Error "must not be negative")

    /// `--delay ms`: how long each simulated step takes. The default and the help differ per slice.
    let delay (defaultMs: string) (help: string) : ArgKey<int> =
        Arg.create "delay"
        |> Arg.long "delay"
        |> Arg.defaultValue defaultMs
        |> Arg.help help
        |> Arg.typed milliseconds

    /// `--output table|json|yaml|csv|tsv|markdown`: the format of what a command prints on stdout.
    let output: ArgKey<OutputFormat> =
        Arg.create "output"
        |> Arg.short 'o'
        |> Arg.long "output"
        |> Arg.possibleValues Flap.Output.names
        |> Arg.defaultValue "table"
        |> Arg.help "How to print the result (json and yaml are highlighted on a terminal)"
        |> Arg.typedWith Flap.Output.parser

    /// `--yes`: a host decision (it swaps the `Ask` port), so it is a flag of the CLI and never reaches the domain.
    let yes: Arg =
        Arg.create "yes"
        |> Arg.short 'y'
        |> Arg.long "yes"
        |> Arg.flag
        |> Arg.help "Confirm every question without asking (required when there is no terminal)"
