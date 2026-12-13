module Ops.Cli.Program

open Flap

/// Build the dependencies once and run. Help, version, usage errors, handler errors, Ctrl+C (the first cancels the
/// use case, the second exits with 130) and `--flap-describe` are all handled by `App.run`.
[<EntryPoint>]
let main argv =
    Deps.system () |> Cli.root |> App.run (List.ofArray argv)
