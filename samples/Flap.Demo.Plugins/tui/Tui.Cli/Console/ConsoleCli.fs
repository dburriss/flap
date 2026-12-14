namespace Tui.Cli

open Flap
open Flap.Console
open Flap.Tui
open Tui.Cli.Console

/// Slice: `tui [--tab name] [--ascii]`, the full-screen fleet console. It is the root command's own handler, so
/// `flap-demo tui` opens it. Without a terminal (piped, redirected, CI) it prints what `tui list` prints instead.
module ConsoleCli =

    let private tabNames = [ "overview", OverviewTab; "table", TableTab; "deploy", DeployTab; "manifest", ManifestTab; "guide", GuideTab ]

    let private tab: ArgKey<Tab> =
        Arg.create "tab"
        |> Arg.long "tab"
        |> Arg.short 't'
        |> Arg.possibleValues (List.map fst tabNames)
        |> Arg.ignoreCase
        |> Arg.defaultValue "overview"
        |> Arg.help "The tab to start on"
        |> Arg.typed (fun s ->
            match tabNames |> List.tryFind (fun (n, _) -> n = s.ToLowerInvariant()) with
            | Some(_, t) -> Ok t
            | None -> Error "not a tab")

    /// `--ascii`: how the UI draws is the program's choice, so it is the CLI's flag (not Flap's).
    let private ascii: Arg =
        Arg.create "ascii"
        |> Arg.long "ascii"
        |> Arg.flag
        |> Arg.help "Draw with ASCII symbols and borders"

    // The mapper: what the handler got -> what the UI starts with. Pure, so it can be tested without running anything.
    let map (ctx: Context) : Start = { Tab = Context.get tab ctx }

    /// How the UI draws: the run's look (the colour level of stdout, the theme the host passed, the locale's
    /// glyphs), with ASCII glyphs when `--ascii` is given.
    let lookOf (ctx: Context) : Look =
        if Context.flag "ascii" ctx then { ctx.Look with Glyphs = GlyphSet.Ascii } else ctx.Look

    /// The mouse is on: click tabs, panes, rows, headers, fields, buttons and the menu; the wheel scrolls.
    let options: Options = { Tui.options with Mouse = MouseMode.Buttons }

    /// The UI for a run.
    let program (deps: Deps) (ctx: Context) : Program<Model, unit> =
        Ui.program { Look = lookOf ctx; Fleet = deps.Fleet.Services() } (map ctx)

    /// What the root does without a terminal: print the fleet as `tui list` does.
    let fallback (deps: Deps) (ctx: Context) : Result<int, HandlerError> =
        ListCli.print deps { Status = None; Format = OutputFormat.Table } ctx

    /// Make `cmd` (the root) open the console; without a terminal it lists the fleet.
    let configure (deps: Deps) (cmd: Command) : Command =
        cmd
        |> Command.argKey tab
        |> Command.arg ascii
        |> Command.example "flap-demo tui" "open the fleet console"
        |> Command.example "flap-demo tui --tab manifest --ascii" "start on the manifests, drawn in ASCII"
        |> TuiCommand.handlerWith (fallback deps) options
            (program deps)
            (fun _ -> 0)
