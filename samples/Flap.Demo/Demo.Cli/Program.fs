module Demo.Cli.Program

open Flap

/// Build the dependencies once, then parse, run the matched command or plugin, and return its exit code.
[<EntryPoint>]
let main argv =
    Cli.root (DemoSystem.deps ()) |> Plugins.run (List.ofArray argv)
