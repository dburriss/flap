module Flap.Cli.Program

open Flap

[<EntryPoint>]
let main argv = Cli.app |> App.run (List.ofArray argv)
