namespace Ops.Cli

open Flap.Console

/// What every slice receives. Built once in `main` (`Deps.system`), or by a test with a fake terminal.
type Deps =
    { Ui: Ui
      /// The width of stdout, for the `table` format of a result.
      Width: unit -> int }

module Deps =

    /// Spinners, progress and prompts are status output: stderr, so stdout stays clean for pipes.
    let system () : Deps =
        let term = Terminal.stderr ()

        { Ui = Ui.create (fun () -> Driver.group term) term (Input.system ())
          Width = fun () -> (Terminal.system ()).Width() }
