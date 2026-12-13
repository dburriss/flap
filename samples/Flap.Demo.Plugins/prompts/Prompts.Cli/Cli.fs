/// The root app: composes each slice's `command`, runs the wizard when there is no subcommand and adds the built-in
/// `completion` subcommand. Works standalone and as a plugin of any Flap host.
module Prompts.Cli.Cli

open Flap

let root (deps: Deps) =
    Command.create "prompts"
    |> Command.version "0.1.0-beta1"
    |> Command.about "An onboarding wizard that shows the Flap.Console prompts, spinner and progress bar"
    |> Command.subcommand (WizardCli.command deps)
    |> Command.subcommand (AskCli.command deps)
    |> Command.defaultSubcommand "wizard"
    |> App.ofCommand
    |> App.withCompletionCommand
    |> App.pluginAnyHost
