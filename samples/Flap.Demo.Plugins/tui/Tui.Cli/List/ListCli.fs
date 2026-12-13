namespace Tui.Cli

open Flap
open Flap.Console
open Tui.Domain

/// Slice: `tui list [--status s] [--output fmt]`, the fleet as plain text. It is also what `tui` prints when there
/// is no terminal (piped, redirected, CI), so a script gets the data either way.
module ListCli =

    /// What `list` asks the domain: the services with this status, or all of them.
    type Query = { Status: Status option; Format: OutputFormat }

    // The mapper: what the handler got -> the query. Pure, so it can be tested without running anything.
    let map (ctx: Context) : Query =
        { Status = Context.tryGet Args.status ctx
          Format = Context.tryGet Args.output ctx |> Option.defaultValue OutputFormat.Table }

    /// The services as a table: one row each, the columns of the UI's table.
    let table (services: Service list) : Table =
        let header =
            Browse.columns
            |> List.fold (fun t c -> Table.column (Browse.columnName c) t) Table.empty
            |> Table.alignAs 3 Align.Right

        header |> Table.rows [ for s in services -> Browse.columns |> List.map (fun c -> Browse.cell c s) ]

    /// Print the services the query selects, in its format. JSON and YAML are highlighted on a terminal.
    let print (deps: Deps) (query: Query) (ctx: Context) : Result<int, HandlerError> =
        let services = deps.Fleet.Services() |> Browse.withStatus query.Status
        let text = Flap.Output.render query.Format (deps.Width()) (table services)

        let shown =
            if ctx.Look.Level = NoColour then
                text
            else
                match query.Format with
                | OutputFormat.Json -> JsonHighlight.renderThemed ctx.Theme ctx.Look.Level text
                | OutputFormat.Yaml -> YamlHighlight.renderThemed ctx.Theme ctx.Look.Level text
                | _ -> text

        ctx.Out(shown + "\n")
        Ok 0

    let command (deps: Deps) : Command =
        Command.create "list"
        |> Command.about "Print the fleet as a table, JSON or YAML (no terminal needed)"
        |> Command.argKey Args.status
        |> Command.argKey Args.output
        |> Command.example "flap-demo tui list --status degraded" "only the degraded services"
        |> Command.example "flap-demo tui list -o json" "the fleet as JSON"
        |> Command.handlerResult (fun ctx -> print deps (map ctx) ctx)
