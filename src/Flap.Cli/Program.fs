module Flap.Cli.Program

open System
open Flap

[<EntryPoint>]
let main argv =
    // Ctrl+C inside a prompt is a key (the prompt reports "cancelled" and the handler exits 130). Ctrl+C anywhere
    // else (a spinner, a bar, reading stdin) arrives here: put the cursor back, which a spinner or a list prompt
    // hides, and leave with the conventional code.
    Console.CancelKeyPress.Add(fun e ->
        e.Cancel <- true
        // A key read holds the terminal in raw mode (where Ctrl+C is a key, not a signal); a SIGINT sent from
        // elsewhere can still land then.
        Tty.restore ()
        if Flap.Console.Terminal.isErrorTty () then
            Console.Error.Write "\u001b[?25h"
            Console.Error.Flush()
        exit ExitCode.cancelled)

    Cli.app (Ports.system ()) |> App.run (List.ofArray argv)
