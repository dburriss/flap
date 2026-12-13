namespace Tui.Cli

open Tui.Domain

/// What every slice receives. Built once in `main` (`Deps.system`), or by a test with its own fleet.
type Deps =
    { Fleet: Fleet
      /// The width of stdout, for the `table` format of `list`.
      Width: unit -> int }

module Deps =

    /// The sample fleet and the real terminal's width.
    let system () : Deps =
        { Fleet = SampleFleet.fleet
          Width = fun () -> (Flap.Console.Terminal.system ()).Width() }
