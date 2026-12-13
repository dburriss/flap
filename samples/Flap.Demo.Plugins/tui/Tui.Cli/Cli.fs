/// The root app: the console as the root's own handler, the `list` slice beside it, declared a plugin.
module Tui.Cli.Cli

open Flap

/// `tui` as a plugin of any Flap host (`flap-demo tui`): `App.pluginAnyHost` adds the hidden `--flap-describe`
/// flag and takes the host's name, colour choice and theme from the contract it is started with, so
/// `flap-demo theme set ...` restyles the UI too.
let root (deps: Deps) : App =
    Command.create "tui"
    |> Command.version "0.1.0-beta1"
    |> Command.about "A full-screen fleet console: overview, sortable table, deploy form, highlighted manifests"
    |> Command.longAbout
        "Opens a full-screen UI over a made-up fleet of services. Mouse and keyboard both work: press ? inside for the keys. With no terminal (piped, redirected, CI) it prints the fleet as a table instead, as 'list' does."
    |> ConsoleCli.configure deps
    |> Command.subcommand (ListCli.command deps)
    |> App.ofCommand
    |> App.pluginAnyHost
