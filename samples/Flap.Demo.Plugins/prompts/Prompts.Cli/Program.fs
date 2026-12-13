module Prompts.Cli.Program

open System
open Flap
open Flap.Console

[<EntryPoint>]
let main argv =
    // Prompts, spinners and bars are status output: stderr, so stdout stays clean for pipes.
    let term = Terminal.stderr ()
    let report, close = ConsolePorts.report term

    // Ctrl+C inside a prompt is a key (the prompt reports "cancelled"). Ctrl+C while the spinner runs arrives
    // here: put the cursor back and leave with the conventional code.
    Console.CancelKeyPress.Add(fun e ->
        e.Cancel <- true
        close ()
        if term.IsTty then term.Write "\u001b[?25h"
        exit 130)

    // The ports are built once and handed to every slice.
    let deps: Deps = { Ask = ConsolePorts.ask (Ask.system ()); Report = report }

    try
        Cli.root deps |> App.run (List.ofArray argv)
    finally
        close ()
