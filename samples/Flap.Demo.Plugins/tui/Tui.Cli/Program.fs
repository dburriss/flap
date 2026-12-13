module Tui.Cli.Program

open Flap

/// Build the dependencies once and run. Help, version, usage errors, `--flap-describe`, the terminal check and
/// Ctrl+C (exit code 130) are all handled by `App.run` and `TuiCommand`.
[<EntryPoint>]
let main argv =
    Deps.system () |> Cli.root |> App.run (List.ofArray argv)
