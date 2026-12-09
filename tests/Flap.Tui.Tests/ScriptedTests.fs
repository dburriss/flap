module Flap.Tui.Tests.ScriptedTests

open System
open Xunit
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

let private alt = { ScreenSize = size 20 6; Mode = Mode.AlternateScreen }
let private inl = { ScreenSize = size 20 6; Mode = Mode.Inline }

let private run (options: ScriptOptions) (program: Program<'m, 'g>) (cues: Cue<'g> list) = Scripted.run options program cues

let private countOf (r: ScriptResult<Counter, CounterMsg>) = r.Model.Count

// --- the counter: inputs, frames, quitting --------------------------------------------------------------------

[<Fact>]
let ``init is drawn before any input`` () =
    let r = run alt counter []
    Assert.Equal<string list>([ "Count: 0"; "Ticks: 0" ], (List.head r.Frames).Lines)
    Assert.Equal(1, r.Frames.Length)
    Assert.False r.Quit

[<Fact>]
let ``keys update the model and each input draws a frame`` () =
    let r = run alt counter (typed "++-+")
    Assert.Equal(2, countOf r)
    Assert.Equal<string list>([ "Count: 0"; "Count: 1"; "Count: 2"; "Count: 1"; "Count: 2" ], r.Frames |> List.map (fun f -> f.Lines.Head))

[<Fact>]
let ``only changed rows are written`` () =
    let r = run alt counter (typed "+")
    // setup, the first frame, then the one row that changed
    Assert.Equal(3, r.Output.Length)
    Assert.Contains("Count: 1", r.Output.[2])
    Assert.DoesNotContain("Ticks", r.Output.[2])

[<Fact>]
let ``an input that changes nothing draws a frame but writes nothing`` () =
    let r = run alt counter (typed "z")
    Assert.Equal(2, r.Frames.Length)
    Assert.Equal(2, r.Output.Length)

[<Fact>]
let ``Quit stops the run and ignores the rest of the script`` () =
    let r = run alt counter (typed "+q++")
    Assert.True r.Quit
    Assert.Equal(1, countOf r)
    Assert.Equal<string list>([ "Quit" ], showCmds r.Cmds)
    // Init, "+", and the frame of the update that quit
    Assert.Equal(3, r.Frames.Length)

[<Fact>]
let ``Quit from Init stops before any input`` () =
    let program = { counter with Init = fun _ -> { Count = 0; Ticks = 0; Watching = false }, Cmd.Quit }
    let r = run alt program (typed "+++")
    Assert.True r.Quit
    Assert.Equal(0, countOf r)
    Assert.Equal(1, r.Frames.Length)

[<Fact>]
let ``the output ends with what hands the terminal back`` () =
    let r = run alt counter (typed "q")
    Assert.Equal(Render.leave Mode.AlternateScreen (Render.initial (size 20 6)), r.Leave)
    Assert.Equal(Render.enter Mode.AlternateScreen, r.Output.Head)

// --- After, Run, Batch ------------------------------------------------------------------------------------------

[<Fact>]
let ``After is delivered when the clock reaches it`` () =
    let r = run alt counter (typed "l" @ [ Cue.Advance(seconds 1.0) ])
    Assert.Equal(0, countOf r)
    let later = run alt counter (typed "l" @ [ Cue.Advance(seconds 1.0); Cue.Advance(seconds 1.0) ])
    Assert.Equal(1, countOf later)
    // the frame for the delivered message is drawn
    Assert.Equal<string>("Count: 1", (List.last later.Frames).Lines.Head)

[<Fact>]
let ``After does not fire without time passing`` () =
    let r = run alt counter (typed "l+")
    Assert.Equal(1, countOf r)

[<Fact>]
let ``Afters fire in the order they fall due`` () =
    let order = ResizeArray<string>()

    let program: Program<string list, string> =
        { Init = fun _ -> [], Cmd.Batch [ Cmd.After(seconds 3.0, "c"); Cmd.After(seconds 1.0, "a"); Cmd.After(seconds 2.0, "b"); Cmd.After(seconds 2.0, "b2") ]
          Update =
            fun input m ->
                match input with
                | Input.Msg x ->
                    order.Add x
                    m @ [ x ], Cmd.none
                | _ -> m, Cmd.none
          View = fun _ m -> Frame.ofLines [ String.concat "" m ]
          Subscribe = fun _ -> [] }

    let r = run alt program [ Cue.Advance(seconds 10.0) ]
    Assert.Equal<string list>([ "a"; "b"; "b2"; "c" ], List.ofSeq order)
    Assert.Equal<string list>([ "a"; "b"; "b2"; "c" ], r.Model)

[<Fact>]
let ``an After with no delay fires as soon as the input is handled`` () =
    let program: Program<int, int> =
        { Init = fun _ -> 0, Cmd.After(TimeSpan.Zero, 5)
          Update = fun input m -> (match input with Input.Msg n -> m + n | _ -> m), Cmd.none
          View = fun _ m -> Frame.ofLines [ string m ]
          Subscribe = fun _ -> [] }

    let r = run alt program []
    Assert.Equal(5, r.Model)

[<Fact>]
let ``an After chain that never ends is stopped`` () =
    let program: Program<int, unit> =
        { Init = fun _ -> 0, Cmd.After(TimeSpan.Zero, ())
          Update = fun _ m -> m + 1, Cmd.After(TimeSpan.Zero, ())
          View = fun _ m -> Frame.ofLines [ string m ]
          Subscribe = fun _ -> [] }

    let ex = Assert.Throws<Exception>(fun () -> run alt program [] |> ignore)
    Assert.Contains("keeps asking", ex.Message)

[<Fact>]
let ``Run is called in place and its result delivered`` () =
    let r = run alt counter (typed "f")
    Assert.Equal(10, countOf r)
    Assert.True(r.Cmds |> List.exists (fun c -> match c with Cmd.Run _ -> true | _ -> false))

[<Fact>]
let ``Run gets a token that is not cancelled`` () =
    let seen = ref None

    let program: Program<int, int> =
        { Init = fun _ -> 0, Cmd.Run(fun token -> seen.Value <- Some token.IsCancellationRequested; 1)
          Update = fun input m -> (match input with Input.Msg n -> m + n | _ -> m), Cmd.none
          View = fun _ m -> Frame.ofLines [ string m ]
          Subscribe = fun _ -> [] }

    let r = run alt program []
    Assert.Equal(Some false, seen.Value)
    Assert.Equal(1, r.Model)

[<Fact>]
let ``a Batch with Quit stops the run and drops what was still pending`` () =
    let r = run inl counter (typed "b" @ [ Cue.Advance(seconds 5.0) ])
    Assert.True r.Quit
    // the After in the batch never fires
    Assert.Equal(0, countOf r)
    Assert.Equal<string list>([ "After 1s Inc"; "Print batched"; "Quit" ], showCmds r.Cmds)

[<Fact>]
let ``commands after a Quit in the same batch are recorded but not acted on`` () =
    let program =
        { counter with Update = fun _ m -> m, Cmd.Batch [ Cmd.Quit; Cmd.Print "late"; Cmd.After(TimeSpan.Zero, Inc) ] }

    let r = run inl program (typed "x")
    Assert.Equal(3, r.Cmds.Length)
    Assert.DoesNotContain(r.Output, fun w -> w.Contains "late")
    Assert.Equal(0, countOf r)

// --- ticks -------------------------------------------------------------------------------------------------------

[<Fact>]
let ``a tick subscription delivers a tick every interval`` () =
    let r = run alt counter (typed "t" @ [ Cue.Advance(seconds 3.5) ])
    Assert.Equal(3, r.Model.Ticks)

[<Fact>]
let ``ticks carry the interval`` () =
    let seen = ResizeArray<TimeSpan>()

    let program =
        { counter with
            Update =
                fun input m ->
                    match input with
                    | Input.Event(Event.Tick t) -> seen.Add t; m, Cmd.none
                    | _ -> { m with Watching = true }, Cmd.none }

    run alt program (typed "x" @ [ Cue.Advance(seconds 2.0) ]) |> ignore
    Assert.Equal<TimeSpan list>([ seconds 1.0; seconds 1.0 ], List.ofSeq seen)

[<Fact>]
let ``ticks stop when the subscription goes away`` () =
    let r = run alt counter (typed "t" @ [ Cue.Advance(seconds 2.0) ] @ typed "t" @ [ Cue.Advance(seconds 5.0) ])
    Assert.Equal(2, r.Model.Ticks)

[<Fact>]
let ``a subscription that comes back starts counting from then`` () =
    let r =
        run alt counter (typed "t" @ [ Cue.Advance(seconds 1.5) ] @ typed "t" @ [ Cue.Advance(seconds 0.4) ] @ typed "t" @ [ Cue.Advance(seconds 0.7) ])
    // one tick at 1.0; resubscribed at 1.9 so the next is at 2.9, which 1.9 + 0.7 = 2.6 does not reach
    Assert.Equal(1, r.Model.Ticks)

[<Fact>]
let ``a subscription that stays keeps its phase`` () =
    // 0.6 s then 0.6 s: the tick at 1.0 s falls in the second advance although neither alone is a second
    let r = run alt counter (typed "t" @ [ Cue.Advance(seconds 0.6); Cue.Advance(seconds 0.6) ])
    Assert.Equal(1, r.Model.Ticks)

[<Fact>]
let ``After and ticks due together: After first`` () =
    let order = ResizeArray<string>()

    let program: Program<unit, string> =
        { Init = fun _ -> (), Cmd.After(seconds 1.0, "after")
          Update =
            fun input () ->
                match input with
                | Input.Msg x -> order.Add x
                | Input.Event(Event.Tick _) -> order.Add "tick"
                | _ -> ()

                (), Cmd.none
          View = fun _ () -> Frame.ofLines []
          Subscribe = fun () -> [ Sub.Tick(seconds 1.0) ] }

    run alt program [ Cue.Advance(seconds 1.0) ] |> ignore
    Assert.Equal<string list>([ "after"; "tick" ], List.ofSeq order)

[<Fact>]
let ``a tick of zero is ignored`` () =
    let program = { counter with Subscribe = fun _ -> [ Sub.Tick TimeSpan.Zero ] }
    let r = run alt program [ Cue.Advance(seconds 5.0) ]
    Assert.Equal(0, r.Model.Ticks)

// --- resize and Print ---------------------------------------------------------------------------------------------

[<Fact>]
let ``a resize reaches the program and the next view uses the new size`` () =
    let program = listProgram [ "a"; "b"; "c"; "d"; "e" ]
    let r = run alt program [ send (Input.Event(Event.Resize(size 20 3))) ]
    Assert.Equal(6, (r.Frames.[0]).Lines.Length)
    // a filter line and two rows at height 3
    Assert.Equal(3, (r.Frames.[1]).Lines.Length)
    Assert.Equal(3, r.Model.Height)

[<Fact>]
let ``a resize redraws the whole screen`` () =
    let r = run alt counter [ send (Input.Event(Event.Resize(size 30 8))) ]
    Assert.Contains(Render.enter Mode.AlternateScreen, r.Output.Head)
    Assert.Contains("\u001b[2J", r.Output.[2])
    Assert.Contains("Count: 0", r.Output.[2])

[<Fact>]
let ``Print is written above the UI inline and the UI redrawn`` () =
    let r = run inl counter (typed "+p")
    let printed = r.Output |> List.findIndex (fun w -> w.Contains "count is 1")
    // a draw follows the print and holds the whole UI again
    Assert.Contains("Count: 1", r.Output.[printed + 1])
    Assert.Contains("Ticks: 0", r.Output.[printed + 1])

[<Fact>]
let ``Print writes nothing in the alternate screen`` () =
    let r = run alt counter (typed "p")
    Assert.DoesNotContain(r.Output, fun w -> w.Contains "count is")
    Assert.Equal<string list>([ "Print count is 0" ], showCmds r.Cmds)

// --- a list built on Viewport -----------------------------------------------------------------------------------

let private fruit = [ "apple"; "apricot"; "banana"; "blueberry"; "cherry"; "date"; "elderberry"; "fig" ]

[<Fact>]
let ``list: the window follows the cursor`` () =
    let program = listProgram fruit
    let r = run { alt with ScreenSize = size 20 4 } program [ send (press KeyCode.End) ]
    let last = (List.last r.Frames).Lines
    Assert.Equal<string list>([ "Filter: "; "  date"; "  elderberry"; "> fig" ], last)
    Assert.Equal(7, r.Model.Cursor)

[<Fact>]
let ``list: typing filters and puts the cursor after the text`` () =
    let r = run alt (listProgram fruit) (typed "ap")
    let last = List.last r.Frames
    Assert.Equal<string list>([ "Filter: ap"; "> apple"; "  apricot" ], last.Lines)
    Assert.Equal(Some { Row = 0; Column = 10 }, last.Cursor)

[<Fact>]
let ``list: Enter chooses the row under the cursor and quits`` () =
    let r = run alt (listProgram fruit) (typed "b" @ [ send (press KeyCode.Down); send (press KeyCode.Enter); send (press KeyCode.Down) ])
    Assert.True r.Quit
    Assert.Equal(Some "blueberry", r.Model.Chosen)

[<Fact>]
let ``list: wide characters keep the cursor in the right column`` () =
    let r = run alt (listProgram [ "日本"; "日記" ]) (typed "日")
    Assert.Equal(Some { Row = 0; Column = 10 }, (List.last r.Frames).Cursor)

[<Fact>]
let ``list: Escape quits without choosing`` () =
    let r = run alt (listProgram fruit) [ send (press KeyCode.Escape) ]
    Assert.True r.Quit
    Assert.Equal(None, r.Model.Chosen)
