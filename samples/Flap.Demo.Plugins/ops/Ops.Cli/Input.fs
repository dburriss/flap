namespace Ops.Cli

open System

/// Where answers come from. A record of functions so tests can script it.
type Input =
    {
        /// False when stdin is redirected: nobody can type an answer.
        IsInteractive: bool
        /// Blocks until a line is typed; `None` when the input is closed.
        ReadLine: unit -> string option
    }

module Input =

    let system () : Input =
        { IsInteractive = not Console.IsInputRedirected
          ReadLine = fun () -> Option.ofObj (Console.ReadLine()) }
