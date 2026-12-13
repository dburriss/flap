/// Test doubles for the CLI edge: a terminal that records its writes, a ticker driven by hand and scripted input.
module Flap.Demo.Ops.Tests.Fakes

open System
open Flap.Console
open Ops.Cli

let clear = "\r\u001b[2K"
let hide = "\u001b[?25l"
let show = "\u001b[?25h"

/// A terminal that records everything written to it (`Terminal.stderr` in production), and the text so far.
let fakeTerm (isTty: bool) (level: ColourLevel) : Terminal * (unit -> string) =
    let log = ResizeArray<string>()
    let term = TestTerminal.make (fun s -> lock log (fun () -> log.Add s)) 60 isTty level
    term, (fun () -> lock log (fun () -> String.concat "" log))

/// A ticker the test drives by hand: no timers, no sleeping.
type ManualTicker() =
    member val Callback: unit -> unit = ignore with get, set
    member val Started = false with get, set

    member t.Ticker: Driver.Ticker =
        fun cb ->
            t.Started <- true
            t.Callback <- cb

            { new IDisposable with
                member _.Dispose() = () }

let private noGuard: Driver.Guard =
    fun _ ->
        { new IDisposable with
            member _.Dispose() = () }

/// A `Ui` on a fake terminal: time stands still and every change is drawn at once.
let buildUi (term: Terminal) (ticker: ManualTicker) (input: Input) : Ui =
    Ui.create (fun () -> Driver.groupWith (fun () -> 0L) ticker.Ticker noGuard 0 term) term input

let typed (line: string option) : Input =
    { IsInteractive = true
      ReadLine = fun () -> line }

let notInteractive: Input =
    { IsInteractive = false
      ReadLine = fun () -> failwith "must not read" }
