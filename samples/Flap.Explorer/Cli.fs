/// The command line: `explorer list` prints the entries and works anywhere, `explorer tui` opens the UI and, with no
/// terminal, does what `list` does.
module Flap.Explorer.Cli

open Flap
open Flap.Console
open Flap.Tui
open Flap.Explorer.Data

let private filter =
    Arg.create "filter" |> Arg.long "filter" |> Arg.short 'f' |> Arg.valueName "TEXT" |> Arg.noConfig
    |> Arg.help "Only entries with TEXT in any column (the UI starts with it in the filter box)"

let private level =
    Arg.create "level" |> Arg.long "level" |> Arg.short 'l' |> Arg.noConfig
    |> Arg.possibleValues Level.names |> Arg.ignoreCase |> Arg.help "Only entries at this level"

// `--theme NAME` (or EXPLORER_THEME) and `--ascii` are global: help, errors and the UI follow them.
let private theme =
    Arg.create "theme" |> Arg.long "theme" |> Arg.valueName "NAME" |> Arg.noConfig |> Arg.possibleValues Theme.names |> Arg.ignoreCase
    |> Arg.global' |> Arg.help "Colour theme (or set EXPLORER_THEME)"

let private ascii =
    Arg.create "ascii" |> Arg.long "ascii" |> Arg.flag |> Arg.global' |> Arg.help "Draw with ASCII symbols and borders"

let private json = Arg.create "json" |> Arg.long "json" |> Arg.flag |> Arg.help "Print JSON instead of a table"

let private selected (ctx: Context) : Level option * string =
    Context.tryString "level" ctx |> Option.bind Level.tryParse,
    Context.tryString "filter" ctx |> Option.defaultValue ""

let private table (items: Entry list) : Table =
    let t =
        Table.empty
        |> Table.column "#"
        |> Table.alignAs 0 Align.Right
        |> Table.column "Time"
        |> Table.column "Level"
        |> Table.column "Service"
        |> Table.column "Message"

    items |> List.fold (fun t e -> Table.row (cells e) t) t

/// What `list` prints: the entries that match, as a table (themed when stdout is a coloured terminal) or JSON.
let listEntries (ctx: Context) : Result<int, HandlerError> =
    let lvl, text = selected ctx
    let items = matching lvl text entries

    if Context.flag "json" ctx then
        ctx.Out(Output.render OutputFormat.Json 100 (table items) + "\n")
    else
        ctx.Out(Output.render OutputFormat.Table 100 (table items) + "\n")

    Ok 0

/// How the UI draws: the run's look (`Context.Look`: colour level, `--theme` and `EXPLORER_THEME`, glyphs from the
/// locale), with ASCII glyphs when `--ascii` is given, which is the app's own choice, not Flap's.
let lookOf (ctx: Context) : Look =
    if Context.flag "ascii" ctx then { ctx.Look with Glyphs = GlyphSet.Ascii } else ctx.Look

let private common (c: Command) : Command =
    c |> Command.arg filter |> Command.arg level |> Command.arg json

// A hook for checking, on the published binary, that the terminal is handed back when something throws: with
// EXPLORER_CRASH=update (or run, or pool) the key `!` throws in Update, in a Cmd.Run function, or on a pool thread.
// It is not part of the UI (`Ui.program`) and does nothing unless the variable is set.
let private withCrashHook (program: Program<Ui.Model, unit>) : Program<Ui.Model, unit> =
    match System.Environment.GetEnvironmentVariable "EXPLORER_CRASH" with
    | null
    | "" -> program
    | mode ->
        { program with
            Update =
                fun input m ->
                    match input with
                    | Input.Event(Event.Key p) when p = KeyPress.ofChar "!" ->
                        match mode with
                        | "run" -> m, Cmd.Run(fun _ -> failwith "crash in a Run function")
                        | "pool" ->
                            System.Threading.ThreadPool.QueueUserWorkItem(fun _ -> failwith "crash on a pool thread") |> ignore
                            m, Cmd.none
                        | _ -> failwith "crash in Update"
                    | _ -> program.Update input m }

let list: Command =
    Command.create "list"
    |> Command.about "Print the log entries that match"
    |> common
    |> Command.example "explorer list --level error" "only the errors"
    |> Command.example "explorer list -f billing --json" "billing entries as JSON"
    |> Command.handlerResult listEntries

let tui: Command =
    Command.create "tui"
    |> Command.about "Browse the log entries in a full-screen UI"
    |> Command.longAbout "Opens a UI with a filter box, a table, a level list and tabs. Needs a terminal: when stdin or stdout is piped it does what `list` does, so `explorer tui --json | jq` works."
    |> common
    |> Command.example "explorer tui -f auth" "start with `auth` in the filter box"
    |> TuiCommand.handlerWith
        listEntries
        { Tui.options with Mouse = MouseMode.Buttons }
        (fun ctx ->
            let lvl, text = selected ctx
            Ui.program (lookOf ctx) { Filter = text; Level = lvl } |> withCrashHook)
        (fun _ -> 0)

let app: App =
    Command.create "explorer"
    |> Command.about "A log explorer: the first client of Flap.Tui"
    |> Command.version "0.1.0"
    |> Command.arg theme
    |> Command.arg ascii
    |> Command.subcommand tui
    |> Command.subcommand list
    |> App.ofCommand
    |> App.themeFlag "theme"
    |> App.themeFromEnv "EXPLORER_THEME"
    |> App.withCompletionCommand
