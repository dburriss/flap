/// The root app: composes each slice's `command`, turns plugins on and applies the saved theme.
module Demo.Cli.Cli

open Flap
open Flap.Console
open Demo.Domain

/// Where plugins come from: NuGet tools, GitHub releases (over HTTPS, or with the `gh` CLI) and local files, shown
/// under `Commands:` like the built-in commands.
let hostOptions (deps: Deps) : PluginHostOptions =
    PluginHostOptions.create Host.Name
    |> PluginHostOptions.installers deps.Installers
    |> PluginHostOptions.asCommands

let private setupHint (missing: DefaultPlugin list) =
    "the default plugins are not installed yet ("
    + (missing |> List.map (fun p -> p.Name) |> String.concat ", ")
    + "): run 'flap-demo setup'."

let private welcome (missing: DefaultPlugin list) (ctx: Context) =
    ctx.Out(
        "flap-demo: a tour of Flap. Try:\n"
        + "  flap-demo theme          choose a theme, with a live preview\n"
        + "  flap-demo view FILE      show JSON, YAML or Markdown, highlighted\n"
        + "  flap-demo setup          install the default plugins\n"
        + "Run 'flap-demo --help' for every command.\n"
    )
    if not missing.IsEmpty then ctx.Err("tip: " + setupHint missing + "\n")
    0

/// The app for these dependencies. Recursive because setup installs through the app's own `plugin install`.
let rec root (deps: Deps) : App =
    let options = hostOptions deps
    let installerFor suspend = PluginManager.installer deps.PluginEnv options (fun () -> root deps) suspend
    let missing = SetupDefaults.missing (installerFor (fun work -> work ())) DefaultPlugins.all
    let savedTheme = deps.Settings.Load().Theme |> Option.bind Theme.tryFind |> Option.defaultValue Theme.defaultTheme
    Command.create Host.Name
    |> Command.version Host.Version
    |> Command.about "A tour of Flap: themes, highlighted JSON, YAML and Markdown, progress and plugins"
    |> (if missing.IsEmpty then id else Command.afterHelp ("Note: " + setupHint missing))
    |> Command.subcommand (ThemeCli.command deps)
    |> Command.subcommand (ViewCli.command deps)
    |> Command.subcommand (SetupCli.command deps installerFor)
    |> Command.handler (welcome missing)
    |> App.ofCommand
    |> App.theme savedTheme
    |> App.themeFromEnv Host.ThemeVariable
    |> App.withCompletionCommand
    |> Plugins.enable options
