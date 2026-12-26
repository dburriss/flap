/// The root app of `flap`: the global options every command shares (`Global`), and the command groups added to
/// it. The settings that only the root has (the theme's environment variable and flag) are set on the `App`.
module Flap.Cli.Cli

open Flap
open Flap.Cli.Activity
open Flap.Cli.Display
open Flap.Cli.Meta
open Flap.Cli.Prompts

/// The root command with its global options. Command groups are added here as they are built, each given the
/// ports.
let private root (ports: Ports) (app: unit -> App) : Command =
    Global.args
    |> List.fold (fun cmd arg -> cmd |> Command.arg arg) (
        Command.create "flap"
        |> Command.version "0.1.0-beta1"
        |> Command.about "Prompts, tables, panels and spinners for shell scripts"
    )
    |> Command.subcommand (ThemeCmd.command ports)
    |> Command.subcommands (Simple.commands ports)
    |> Command.subcommands (Choose.commands ports)
    |> Command.subcommand (FileCmd.command ports)
    |> Command.subcommands (Write.commands ports)
    |> Command.subcommands (Text.commands ports)
    |> Command.subcommand (ImageCmd.command ports)
    |> Command.subcommands (Data.commands ports)
    |> Command.subcommands (Highlight.commands ports)
    |> Command.subcommand (Pager.command ports)
    |> Command.subcommand (Log.command ports)
    |> Command.subcommand (Spin.command ports)
    |> Command.subcommands (ProgressCmd.commands ports)
    |> Command.subcommand (DocsCmd.command ports app)
    |> Command.subcommand (ConfigCmd.command ports)
    |> ConfigCmd.guard ports

/// The `flap` program over these ports (`Ports.system ()` in `Program.fs`, fakes in tests): the root command,
/// with the theme chosen by `--theme` or `FLAP_THEME`, and `completions SHELL` for the shells Flap writes.
let rec app (ports: Ports) : App =
    root ports (fun () -> app ports)
    |> App.ofCommand
    |> App.withCompletionCommandWith (CompletionOptions.named "completions")
    |> App.themeFlag Global.Option.theme
    |> App.themeFromEnv Global.Variable.theme
