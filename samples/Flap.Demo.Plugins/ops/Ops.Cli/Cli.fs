/// The root app: composes each slice's `command` and declares the program a plugin.
module Ops.Cli.Cli

open Flap

/// `ops` as a plugin of any Flap host (`flap-demo ops ...`): `App.pluginAnyHost` adds the hidden `--flap-describe`
/// flag and takes the host's name, colour choice and theme from the contract it is started with.
let root (deps: Deps) : App =
    Command.create "ops"
    |> Command.version "0.1.0-beta1"
    |> Command.about "Progress, prompts and results from use cases, through ports (a demo plugin)"
    |> Command.subcommandRequired
    |> Command.subcommand (FetchCli.command deps)
    |> Command.subcommand (DeployCli.command deps)
    |> Command.subcommand (MirrorCli.command deps)
    |> Command.subcommand (RolloutCli.command deps)
    |> App.ofCommand
    |> App.pluginAnyHost
