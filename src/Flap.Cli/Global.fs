/// The global options every `flap` command shares: their ids, their environment variables and their definitions.
/// They are on the root and marked global, so a subcommand accepts them after its name too. `Env` reads them to
/// build the terminals a handler draws with; `Cli` puts them on the root.
module Flap.Cli.Global

open System
open Flap

/// The option ids, so `Env` and the handlers read the same names.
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

/// The global options, in the order help lists them.
let args : Arg list = [ themeArg; noColorArg; asciiArg; widthArg; nonInteractiveArg ]
