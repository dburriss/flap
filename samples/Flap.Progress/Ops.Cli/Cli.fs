/// The root command: just composes each slice's `command`.
module Ops.Cli.Cli

open Flap

let root =
    Command.create "ops"
    |> Command.version "0.1.0"
    |> Command.about "Shows spinners, progress and prompts driven from use cases through ports"
    |> Command.subcommandRequired
    |> Command.subcommand FetchCli.command
    |> Command.subcommand DeployCli.command
    |> Command.subcommand MirrorCli.command
    |> Command.subcommand RolloutCli.command
