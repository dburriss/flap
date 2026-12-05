module Todo.Cli.Program

open Flap

/// Parse, dispatch to the handler of the matched command, and return its exit code. Help, version, usage errors,
/// handler errors, unexpected exceptions and shell completion are all handled by `Command.run`.
[<EntryPoint>]
let main argv =
    Cli.root FileStore.store |> Command.run (List.ofArray argv)
