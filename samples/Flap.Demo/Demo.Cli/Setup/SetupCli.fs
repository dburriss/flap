namespace Demo.Cli

open Flap
open Demo.Domain

/// Slice: `flap-demo setup [--force]`, install the default plugins (tui, prompts, ops) that are missing.
module SetupCli =

    let private force =
        Arg.create "force" |> Arg.long "force" |> Arg.flag |> Arg.help "Install them again even when installed"

    let map (ctx: Context) : SetupDefaults.Command =
        { Plugins = DefaultPlugins.all
          Force = Context.flag "force" ctx }

    let private summary (outcomes: (DefaultPlugin * SetupDefaults.Outcome) list) : Result<int, HandlerError> =
        let failed =
            outcomes
            |> List.choose (fun (p, o) ->
                match o with
                | SetupDefaults.Failed _ -> Some p.Name
                | _ -> None)
        match failed with
        | [] -> Ok 0
        | _ ->
            Error(
                HandlerError.fail (string failed.Length + " of " + string outcomes.Length + " default plugins were not installed: " + String.concat ", " failed)
                |> HandlerError.withTip "run 'flap-demo setup' again once the cause is fixed; 'flap-demo plugin install' installs one"
            )

    /// `installerFor` makes the plugin manager for a run, given how to suspend the progress block.
    let command (deps: Deps) (installerFor: ((unit -> int) -> int) -> PluginInstaller) =
        Command.create "setup"
        |> Command.about "Install the default plugins: tui, prompts and ops"
        |> Command.longAbout
            "Install the default plugins that are missing: tui (a NuGet tool), prompts (a GitHub release) and ops (a GitHub release, downloaded with the gh CLI). Each goes through 'flap-demo plugin install', so 'plugin list', 'upgrade' and 'uninstall' manage them afterwards."
        |> Command.arg force
        |> Command.handlerResult (fun ctx ->
            let status = SetupStatus.create deps.Status
            SetupDefaults.handle (installerFor status.Suspend) status.Progress (map ctx) |> summary)
