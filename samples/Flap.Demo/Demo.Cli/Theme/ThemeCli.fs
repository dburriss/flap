namespace Demo.Cli

open Flap
open Flap.Console
open Demo.Domain

/// Slice: `flap-demo theme` (pick with a live preview), `theme list`, `theme set <name>` and
/// `theme preview [NAMES...]` (compare several).
module ThemeCli =

    let private known = Theme.names

    // ---- theme set <name> -----------------------------------------------------------------------------

    let private name =
        Arg.create "name"
        |> Arg.positional 1
        |> Arg.required
        |> Arg.valueName "THEME"
        |> Arg.possibleValues known
        |> Arg.help "The theme to use from now on"
        |> Arg.typed Value.string

    let mapSet (ctx: Context) : ChooseTheme.Command = { Name = Context.get name ctx; Known = known }

    let private set (deps: Deps) =
        Command.create "set"
        |> Command.about "Choose the theme without a prompt"
        |> Command.argKey name
        |> Command.handlerResult (fun ctx ->
            ChooseTheme.handle deps.Settings (mapSet ctx)
            |> Output.report ctx (fun n -> "theme set to " + n))

    // ---- theme list -----------------------------------------------------------------------------------

    let private list (deps: Deps) =
        Command.create "list"
        |> Command.alias "ls"
        |> Command.about "List the themes; * marks the chosen one"
        |> Command.handler (fun ctx ->
            let current = ChooseTheme.current deps.Settings
            for t in Theme.all do
                ctx.Out(ThemePreview.row current ctx.Look.Level t + "\n")
            0)

    // ---- theme preview [NAMES...] ---------------------------------------------------------------------

    let private names =
        Arg.create "names"
        |> Arg.positional 1
        |> Arg.numArgs 0 System.Int32.MaxValue
        |> Arg.valueName "THEME"
        |> Arg.possibleValues known
        |> Arg.help "Themes to show; without any, choose them from a list"
        |> Arg.typed Value.string

    let private preview (deps: Deps) =
        Command.create "preview"
        |> Command.about "Show what themes look like, side by side"
        |> Command.argKey names
        |> Command.handlerResult (fun ctx ->
            let chosen =
                match Context.getAll names ctx with
                | [] -> Ask.run deps.Prompt (ThemePreview.chooser (ChooseTheme.current deps.Settings))
                | given -> Ok(given |> List.choose Theme.tryFind)
            match chosen with
            | Error e -> Error(Output.promptError "name the themes: flap-demo theme preview winter sand" e)
            | Ok themes ->
                themes
                |> List.iteri (fun i t ->
                    if i > 0 then ctx.Out "\n"
                    for line in ThemePreview.lines t ctx.Look.Level ctx.Look.Glyphs do
                        ctx.Out(line + "\n"))
                Ok 0)

    // ---- theme ----------------------------------------------------------------------------------------

    /// `theme` alone asks, with the theme under the cursor previewed; it never guesses without a terminal.
    let command (deps: Deps) =
        Command.create "theme"
        |> Command.about "Choose the theme of flap-demo and its plugins"
        |> Command.longAbout
            "Choose the theme of flap-demo and its plugins. Without a subcommand it asks, showing each theme as you move to it. The choice is saved and used from the next run; FLAP_DEMO_THEME overrides it for one run."
        |> Command.subcommand (list deps)
        |> Command.subcommand (set deps)
        |> Command.subcommand (preview deps)
        |> Command.handlerResult (fun ctx ->
            let prompt = { deps.Prompt with NonInteractive = NonInteractive.Fail }
            match Ask.run prompt (ThemePreview.picker (ChooseTheme.current deps.Settings)) with
            | Error e -> Error(Output.promptError "choose one without a prompt: flap-demo theme set <THEME> (see flap-demo theme list)" e)
            | Ok theme ->
                ChooseTheme.handle deps.Settings { Name = theme.Name; Known = known }
                |> Output.report ctx (fun n -> "theme set to " + n))
