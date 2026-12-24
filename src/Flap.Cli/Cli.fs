/// The root app of `flap`: the global options every command shares, and the command groups added to it.
/// The options are on the root and marked global, so a subcommand accepts them after its name too. The settings
/// that only the root has (the theme's environment variable and flag) are set on the `App`.
module Flap.Cli.Cli

open System
open Flap

/// The option ids, so the terminal setup (Env.fs, later) and the handlers read the same names.
module Option =
    let theme = "theme"
    let noColor = "no-color"
    let ascii = "ascii"
    let width = "width"
    let nonInteractive = "non-interactive"

/// The environment variables that set the global options.
module Variable =
    let theme = "FLAP_THEME"
    let nonInteractive = "FLAP_NON_INTERACTIVE"

let private positiveInt (value: string) : Result<unit, string> =
    match Int32.TryParse value with
    | true, n when n > 0 -> Ok()
    | _ -> Error("'" + value + "' is not a positive whole number of columns")

let private themeArg : Arg =
    Arg.create Option.theme
    |> Arg.long "theme"
    |> Arg.valueName "NAME"
    |> Arg.possibleValues Flap.Console.Theme.names
    |> Arg.help "The colour theme of the output (env FLAP_THEME; an unknown name there is ignored)"
    |> Arg.global'

let private noColorArg : Arg =
    Arg.create Option.noColor
    |> Arg.long "no-color"
    |> Arg.flag
    |> Arg.help "Print no colour (the same as NO_COLOR)"
    |> Arg.global'

let private asciiArg : Arg =
    Arg.create Option.ascii
    |> Arg.long "ascii"
    |> Arg.flag
    |> Arg.help "Draw with ASCII characters only, for terminals without Unicode"
    |> Arg.global'

let private widthArg : Arg =
    Arg.create Option.width
    |> Arg.long "width"
    |> Arg.valueName "N"
    |> Arg.validate positiveInt
    |> Arg.help "The width in columns (default: the terminal's)"
    |> Arg.global'

let private nonInteractiveArg : Arg =
    Arg.create Option.nonInteractive
    |> Arg.long "non-interactive"
    |> Arg.env Variable.nonInteractive
    |> Arg.flag
    |> Arg.help "Never wait for input: use each prompt's --default, or exit 3 when there is none"
    |> Arg.global'

/// The root command with its global options. Command groups are added here as they are built.
let private root : Command =
    Command.create "flap"
    |> Command.version "0.1.0-beta1"
    |> Command.about "Prompts, tables, panels and spinners for shell scripts"
    |> Command.arg themeArg
    |> Command.arg noColorArg
    |> Command.arg asciiArg
    |> Command.arg widthArg
    |> Command.arg nonInteractiveArg

/// The `flap` program: the root command, with the theme chosen by `--theme` or `FLAP_THEME`.
let app : App =
    root
    |> App.ofCommand
    |> App.themeFlag Option.theme
    |> App.themeFromEnv Variable.theme
