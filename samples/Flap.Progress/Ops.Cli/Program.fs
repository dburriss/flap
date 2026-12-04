module Ops.Cli.Program

open System
open System.Threading
open Flap
open Flap.Console
open Ops.Cli.FetchCli
open Ops.Cli.DeployCli
open Ops.Cli.MirrorCli
open Ops.Cli.RolloutCli

/// One line per command: a slice's partial active pattern matches and maps, its `run` executes.
let private dispatch (deps: Deps) (m: Matches) : int =
    match m with
    | FetchCmd cmd -> FetchCli.run deps cmd
    | DeployCmd cmd -> DeployCli.run deps cmd
    | MirrorCmd cmd -> MirrorCli.run deps cmd
    | RolloutCmd cmd -> RolloutCli.run deps cmd
    | _ -> Output.fail "unknown command"

[<EntryPoint>]
let main argv =
    // Spinners, progress and prompts are status output: stderr, so stdout stays clean for pipes.
    let term = Terminal.stderr ()
    use cts = new CancellationTokenSource()

    // First Ctrl+C asks the use case to stop, so it can finish its spinner and restore the cursor.
    // A second one is the way out of a stuck run: show the cursor, then let the runtime kill us.
    Console.CancelKeyPress.Add(fun e ->
        if cts.IsCancellationRequested then
            if term.IsTty then
                term.Write Ansi.showCursor
        else
            e.Cancel <- true
            cts.Cancel())

    // Both hosts are built once and handed to every slice; a slice uses whichever fits. Only one command
    // runs, so only one of them ever writes. An idle loop costs a parked thread and no timer.
    let input = Input.system ()
    let host = ConsolePorts.create (Driver.every 80) term input cts.Token
    let loop = LoopPorts.create (Driver.every 80) term input cts.Token

    let deps =
        { Ports = host.Ports
          Loop = loop.Jobs
          Settle = loop.Close
          Cancel = cts.Token }

    let closeAll () =
        host.Close()
        loop.Close()

    try
        try
            match Command.tryParse (List.ofArray argv) Cli.root with
            | Ok m -> dispatch deps m
            | Error e ->
                let text = ParseError.render e
                let exitCode = ParseError.exitCode e
                if exitCode = 0 then Console.WriteLine text else Console.Error.WriteLine text
                exitCode
        with ex ->
            closeAll ()
            Console.Error.WriteLine("ops: unexpected error: " + ex.Message)
            1
    finally
        closeAll ()
