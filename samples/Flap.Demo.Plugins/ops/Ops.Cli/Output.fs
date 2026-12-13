namespace Ops.Cli

open Flap
open Flap.Console
open Ops.Domain

/// What a slice prints and how a domain error ends the run. Progress is drawn by the ports while the use
/// case runs; this is only the result, on stdout. Exit codes: 0 ok, 1 declined, 2 any other domain error,
/// 130 cancelled (1 for anything unexpected, from Flap).
module Output =

    let explain (e: DomainError) : string =
        match e with
        | JobFailed job -> "job " + string job + " failed"
        | Declined -> "declined"
        | Unanswered(Confirm prompt) ->
            "cannot ask \"" + prompt + "\" without an interactive terminal; pass --yes to confirm in advance"
        | Cancelled -> "cancelled"

    let private exitCode (e: DomainError) : int =
        match e with
        | Declined -> 1
        | Cancelled -> 130
        | _ -> 2

    /// One row per item a command handled: `command`, `item`.
    let items (command: string) (names: string list) : Table =
        Table.empty
        |> Table.column "command"
        |> Table.column "item"
        |> Table.rows [ for n in names -> [ command; n ] ]

    // `--output json|yaml` on a terminal is highlighted in the run's theme. `ctx.Look.Level` is `NoColour` when
    // stdout is piped or redirected, `NO_COLOR` is set or the terminal is `dumb`: the text is then exactly the data.
    let private highlight (ctx: Context) (format: OutputFormat) (text: string) : string =
        if ctx.Look.Level = NoColour then
            text
        else
            match format with
            | OutputFormat.Json -> JsonHighlight.renderThemed ctx.Theme ctx.Look.Level text
            | OutputFormat.Yaml -> YamlHighlight.renderThemed ctx.Theme ctx.Look.Level text
            | _ -> text

    /// Print a use case result in the format asked for (`--output`), or turn its error into a Flap `HandlerError`
    /// (printed as `error: ...` on stderr, with the exit code above).
    let report (ctx: Context) (deps: Deps) (toTable: 'a -> Table) (result: Result<'a, DomainError>) : Result<int, HandlerError> =
        match result with
        | Ok a ->
            let format = Context.get Args.output ctx
            let text = Flap.Output.render format (deps.Width()) (toTable a)
            ctx.Out(highlight ctx format text + "\n")
            Ok 0
        | Error e -> Error(HandlerError.fail (explain e) |> HandlerError.withCode (exitCode e))
