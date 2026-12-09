module Flap.Explorer.Program

open Flap

[<EntryPoint>]
let main argv = App.run (List.ofArray argv) Cli.app
