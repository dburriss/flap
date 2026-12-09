/// The real loop (`Tui.runWith`) on a fake host: quitting, Ctrl+C, signals, resize, timers, `Cmd.Run` results,
/// `Cmd.Print`, and the terminal handed back on every way out.
module Flap.Tui.Tests.TuiTests

open System
open System.Threading
open Xunit
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers
open Flap.Tui.Tests.FakeHost
open Flap.Tui.Tests.TestHelpers

let private alt = { Tui.options with Mode = Mode.AlternateScreen }
let private inl = { Tui.options with Mode = Mode.Inline }
let private screen = size 20 6

let private fake () = Fake(screen)

let private runNo (noTerminal: NoTerminal) (options: Options) (fake: Fake) (program: Program<'m, 'g>) : Outcome<'m> =
    Tui.runWith fake.Host options noTerminal program

let private run (options: Options) (fake: Fake) (program: Program<'m, 'g>) : Outcome<'m> = runNo NoTerminal.Fail options fake program

let private model (outcome: Outcome<'m>) : 'm =
    match outcome with
    | Outcome.Quit(m, _) -> m
    | other -> failwith ("expected the loop to run and quit, got " + string (other.GetType().Name))

let private reason (outcome: Outcome<'m>) : QuitReason =
    match outcome with
    | Outcome.Quit(_, r) -> r
    | other -> failwith ("expected the loop to run and quit, got " + string (other.GetType().Name))

let private count (outcome: Outcome<Counter>) = (model outcome).Count

let private stops (fake: Fake) = fake.Log |> List.filter (fun l -> l.Contains "?2004l") |> List.length
let private rawOff (fake: Fake) = fake.Log |> List.filter (fun l -> l = "raw off") |> List.length

// --- quitting -----------------------------------------------------------------------------------------------

[<Fact>]
let ``q quits and the terminal is handed back`` () =
    let f = fake ()
    f.Now(key "+")
    f.Now(key "q")
    let outcome = run alt f counter
    Assert.Equal(1, count outcome)
    verify "tui/loop-quit-alt.txt" (logText f)

[<Fact>]
let ``inline: the setup and hand back`` () =
    let f = fake ()
    f.Now(key "+")
    f.Now(key "q")
    run inl f counter |> ignore
    verify "tui/loop-quit-inline.txt" (logText f)

[<Fact>]
let ``the raw mode is entered before anything is written and left after the last write`` () =
    let f = fake ()
    f.Now(key "q")
    run alt f counter |> ignore
    Assert.Equal("raw on", List.head f.Log)
    Assert.Equal("raw off", List.last f.Log)
    Assert.Contains("?2004h", f.Log.[1])
    Assert.Contains("?2004l", f.Log.[f.Log.Length - 2])

[<Fact>]
let ``the frame of the update that quits is still drawn`` () =
    let f = fake ()
    f.Now(key "+")
    f.Now(key "q")
    run alt f counter |> ignore
    Assert.True(f.Log |> List.exists (fun l -> l.Contains "Count: 1"))

[<Fact>]
let ``Ctrl+C quits without the program seeing it`` () =
    let f = fake ()
    f.Now(key "+")
    f.Now ctrlC
    f.Now(key "+")
    Assert.Equal(1, count (run alt f counter))
    Assert.Equal(1, stops f)

[<Fact>]
let ``Ctrl+C is delivered when the options say so`` () =
    let seen = ResizeArray<string>()

    let program: Program<int, unit> =
        { Init = fun _ -> 0, Cmd.none
          Update =
            fun input m ->
                match input with
                | Input.Event(Event.Key k) ->
                    seen.Add(showPress k)
                    m, (if k.Code = KeyCode.Char "q" then Cmd.Quit else Cmd.none)
                | _ -> m, Cmd.none
          View = fun _ _ -> Frame.ofLines [ "x" ]
          Subscribe = fun _ -> [] }

    let f = fake ()
    f.Now ctrlC
    f.Now(key "q")
    run { alt with CtrlCQuits = false } f program |> ignore
    Assert.Equal<string list>([ "Ctrl+c"; "q" ], List.ofSeq seen)

[<Fact>]
let ``an interrupt from outside quits`` () =
    let f = fake ()
    f.Now Signal.Interrupt
    f.Now(key "+")
    Assert.Equal(0, count (run alt f counter))
    Assert.Equal(1, stops f)
    Assert.Equal(1, rawOff f)

[<Fact>]
let ``closed input quits`` () =
    let f = fake ()
    f.Now(key "+")
    f.Now Signal.InputEnded
    Assert.Equal(1, count (run alt f counter))
    Assert.Equal(1, stops f)

[<Fact>]
let ``Init can quit`` () =
    let program =
        { counter with Init = fun _ -> { Count = 5; Ticks = 0; Watching = false }, Cmd.Quit }

    let f = fake ()
    Assert.Equal(5, count (run alt f program))
    Assert.Equal(1, stops f)

// --- resize -------------------------------------------------------------------------------------------------

[<Fact>]
let ``a resize reaches the program and the next draw uses the new size`` () =
    let f = fake ()
    f.Now(Signal.Event(Event.Resize(size 30 9)))
    f.Now(key "q")
    let m = model (run alt f (listProgram [ "a"; "b"; "c"; "d"; "e"; "f"; "g" ]))
    Assert.Equal(9, m.Height)
    verify "tui/loop-resize-alt.txt" (logText f)

// --- timers -------------------------------------------------------------------------------------------------

[<Fact>]
let ``After delivers its message when the clock gets there`` () =
    let f = fake ()
    f.Now(key "l")
    f.At(seconds 5.0, key "q")
    Assert.Equal(1, count (run alt f counter))
    Assert.Equal(seconds 5.0, f.Clock)

[<Fact>]
let ``After does not fire before its time`` () =
    let f = fake ()
    f.Now(key "l")
    f.At(seconds 1.0, key "q")
    Assert.Equal(0, count (run alt f counter))

[<Fact>]
let ``a tick subscription ticks while the model lists it`` () =
    let f = fake ()
    f.Now(key "t")
    f.At(seconds 3.5, key "q")
    Assert.Equal(3, (model (run alt f counter)).Ticks)

[<Fact>]
let ``a tick subscription stops when the model stops listing it`` () =
    let f = fake ()
    f.Now(key "t")
    f.At(seconds 2.5, key "t")
    f.At(seconds 6.0, key "q")
    Assert.Equal(2, (model (run alt f counter)).Ticks)

[<Fact>]
let ``a program that keeps asking for zero-delay work does not starve input`` () =
    let program: Program<int, unit> =
        { Init = fun _ -> 0, Cmd.After(TimeSpan.Zero, ())
          Update =
            fun input m ->
                match input with
                | Input.Msg() -> m + 1, Cmd.After(TimeSpan.Zero, ())
                | Input.Event(Event.Key _) -> m, Cmd.Quit
                | _ -> m, Cmd.none
          View = fun _ m -> Frame.ofLines [ string m ]
          Subscribe = fun _ -> [] }

    let f = fake ()
    f.Now(key "q")
    let n = model (run alt f program)
    Assert.True(n < 10, "the key was handled promptly, after " + string n)

// --- Cmd.Run ------------------------------------------------------------------------------------------------

[<Fact>]
let ``a Run result comes back as a message`` () =
    let f = fake ()
    f.Now(key "f")
    f.At(seconds 1.0, key "q")
    Assert.Equal(10, count (run alt f counter))

type private Captured() =
    member val Token = CancellationToken.None with get, set

let private runProgram (captured: Captured) : Program<int, int> =
    { Init =
        fun _ ->
            0,
            Cmd.Run(fun token ->
                captured.Token <- token
                7)
      Update =
        fun input m ->
            match input with
            | Input.Msg n -> n, Cmd.none
            | Input.Event(Event.Key _) -> m, Cmd.Quit
            | _ -> m, Cmd.none
      View = fun _ m -> Frame.ofLines [ string m ]
      Subscribe = fun _ -> [] }

[<Fact>]
let ``a Run result that arrives after Quit is dropped and the token was cancelled`` () =
    let captured = Captured()
    let f = fake ()
    f.Deferred <- true
    f.Now(key "q")
    let m = model (run alt f (runProgram captured))
    // the loop ended without waiting for the function, which has not even started
    Assert.Equal(0, m)
    Assert.False captured.Token.CanBeCanceled
    f.RunDeferred()
    Assert.True captured.Token.IsCancellationRequested
    Assert.Equal(1, stops f)

[<Fact>]
let ``a Run result queued behind Quit is not delivered`` () =
    let captured = Captured()
    let f = fake ()
    f.Now(key "q")
    // the function runs at once (not deferred) and posts its result after the key
    Assert.Equal(0, model (run alt f (runProgram captured)))

[<Fact>]
let ``a Run result before Quit is delivered`` () =
    let captured = Captured()
    let f = fake ()
    f.At(seconds 1.0, key "q")
    Assert.Equal(7, model (run alt f (runProgram captured)))

// --- Cmd.Print ----------------------------------------------------------------------------------------------

[<Fact>]
let ``Print inline writes the line above the UI`` () =
    let f = fake ()
    f.Now(key "+")
    f.Now(key "p")
    f.Now(key "+")
    f.Now(key "q")
    run inl f counter |> ignore
    verify "tui/loop-print-inline.txt" (logText f)

[<Fact>]
let ``Print in the alternate screen writes nothing`` () =
    let f = fake ()
    f.Now(key "p")
    f.Now(key "q")
    run alt f counter |> ignore
    Assert.False(f.Log |> List.exists (fun l -> l.Contains "count is"))

// --- every way out restores ---------------------------------------------------------------------------------

exception Boom of string

let private throwing (where: string) : Program<int, int> =
    { Init = fun _ -> 0, (if where = "init" then failwith "init" else Cmd.none)
      Update =
        fun input m ->
            match input with
            | Input.Event(Event.Key { Code = KeyCode.Char "x" }) when where = "update" -> raise (Boom "update")
            | Input.Event(Event.Key { Code = KeyCode.Char "r" }) when where = "run" ->
                m, Cmd.Run(fun _ -> raise (Boom "run"))
            | Input.Event(Event.Key { Code = KeyCode.Char "q" }) -> m, Cmd.Quit
            | _ -> m, Cmd.none
      View = fun _ m -> if where = "view" && m = 0 then raise (Boom "view") else Frame.ofLines [ "x" ]
      Subscribe = fun _ -> [] }

let private expectRestored (f: Fake) =
    Assert.Equal(1, stops f)
    Assert.Equal(1, rawOff f)
    Assert.Equal("raw off", List.last f.Log)

[<Fact>]
let ``an exception in Update restores the terminal and propagates`` () =
    let f = fake ()
    f.Now(key "x")
    let e = Assert.Throws<Boom>(fun () -> run alt f (throwing "update") |> ignore)
    Assert.Equal(Boom "update", e)
    expectRestored f
    verify "tui/loop-exception-update.txt" (logText f)

[<Fact>]
let ``an exception in a Run function restores the terminal and is rethrown on the loop`` () =
    let f = fake ()
    f.Now(key "r")
    f.At(seconds 1.0, key "q")
    Assert.Throws<Boom>(fun () -> run alt f (throwing "run") |> ignore) |> ignore
    expectRestored f

[<Fact>]
let ``an exception in View restores the terminal`` () =
    let f = fake ()
    Assert.Throws<Boom>(fun () -> run alt f (throwing "view") |> ignore) |> ignore
    expectRestored f

[<Fact>]
let ``an exception in Init restores the terminal`` () =
    let f = fake ()
    Assert.Throws<Exception>(fun () -> run inl f (throwing "init") |> ignore) |> ignore
    expectRestored f

[<Fact>]
let ``an emergency hand-back mid-run restores once and later draws write nothing`` () =
    let f = fake ()
    f.Now(Signal.Call(fun () -> f.Emergency()))
    f.Now(key "+")
    f.Now(key "q")
    run alt f counter |> ignore
    // a second call, as the unhandled-exception hook would make after the finally
    f.Emergency()
    expectRestored f
    // nothing after the stop but the raw mode coming off
    Assert.Equal("raw off", List.last f.Log)
    Assert.Contains("?2004l", f.Log.[f.Log.Length - 2])

// --- no terminal --------------------------------------------------------------------------------------------

let private piped =
    { StdinIsTerminal = false
      OutputIsTerminal = true
      Ci = false
      Term = Some "xterm" }

[<Fact>]
let ``without a terminal the default is to fail and nothing is touched`` () =
    let f = Fake(piped, screen)

    match run alt f counter with
    | Outcome.Failed message -> Assert.Equal("An interactive terminal is needed (stdin is not a terminal).", message)
    | other -> failwith ("expected Failed, got " + string (other.GetType().Name))

    Assert.Empty f.Log

[<Fact>]
let ``without a terminal a static view is written once`` () =
    let f = Fake({ piped with Ci = true }, screen)

    match runNo (NoTerminal.StaticView(size 12 3)) alt f counter with
    | Outcome.Printed -> ()
    | other -> failwith ("expected Printed, got " + string (other.GetType().Name))

    Assert.Equal<string list>([ "> Count: 0\\n\nTicks: 0\\n\n" ], f.Log)

[<Fact>]
let ``without a terminal a custom fallback is handed back to the caller`` () =
    let f = Fake({ piped with Term = Some "dumb" }, screen)

    match runNo NoTerminal.Custom alt f counter with
    | Outcome.UseCustom -> ()
    | other -> failwith ("expected UseCustom, got " + string (other.GetType().Name))

    Assert.Empty f.Log

[<Fact>]
let ``when raw mode cannot be entered the run fails and writes nothing`` () =
    let f = fake ()
    f.StartError <- Some "raw mode failed"

    match run alt f counter with
    | Outcome.Failed "raw mode failed" -> ()
    | other -> failwith ("expected Failed, got " + string (other.GetType().Name))

    Assert.Empty f.Log

[<Fact>]
let ``the outcome says why the loop ended`` () =
    let why (signals: Signal list) =
        let f = fake ()
        signals |> List.iter f.Now
        reason (run alt f counter)
    Assert.Equal(QuitReason.Requested, why [ Signal.Event(Event.Key(KeyPress.ofChar "q")) ])
    Assert.Equal(QuitReason.CtrlC, why [ ctrlC ])
    Assert.Equal(QuitReason.Interrupted, why [ Signal.Interrupt ])
    Assert.Equal(QuitReason.Terminated, why [ Signal.Terminate ])
    Assert.Equal(QuitReason.InputClosed, why [ Signal.InputEnded ])

[<Fact>]
let ``the first reason wins`` () =
    let f = fake ()
    f.Now Signal.Terminate
    f.Now Signal.Interrupt
    Assert.Equal(QuitReason.Terminated, reason (run alt f counter))

[<Fact>]
let ``a SIGTERM restores the terminal like any other way out`` () =
    let f = fake ()
    f.Now Signal.Terminate
    run alt f counter |> ignore
    Assert.Equal(1, stops f)
    Assert.Equal(1, rawOff f)
