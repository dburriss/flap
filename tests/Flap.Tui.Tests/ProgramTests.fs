module Flap.Tui.Tests.ProgramTests

open System
open Xunit
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

[<Fact>]
let ``flatten of none is empty`` () = Assert.Empty(Cmd.flatten Cmd.none)

[<Fact>]
let ``flatten keeps a single command`` () =
    Assert.Equal<string list>([ "Quit" ], showCmds (Cmd.flatten (Cmd.Quit: Cmd<int>)))

[<Fact>]
let ``flatten unpacks nested batches in order`` () =
    let cmd =
        Cmd.Batch [ Cmd.Print "a"; Cmd.Batch [ Cmd.After(seconds 1.0, 1); Cmd.Batch []; Cmd.Print "b" ]; Cmd.Quit ]

    Assert.Equal<string list>([ "Print a"; "After 1s 1"; "Print b"; "Quit" ], showCmds (Cmd.flatten cmd))

[<Fact>]
let ``flatten leaves no Batch`` () =
    let deep = [ 1..50 ] |> List.fold (fun acc _ -> Cmd.Batch [ acc; Cmd.Print "x" ]) Cmd.Quit

    let flat = Cmd.flatten deep
    Assert.Equal(51, flat.Length)
    Assert.All(flat, fun c -> match c with Cmd.Batch _ -> failwith "Batch left" | _ -> ())

[<Fact>]
let ``init returns the model and flat commands`` () =
    let program =
        { counter with Init = fun _ -> { Count = 7; Ticks = 0; Watching = false }, Cmd.Batch [ Cmd.Print "hi" ] }

    let model, cmds = Program.init program (size 10 5)
    Assert.Equal(7, model.Count)
    Assert.Equal<string list>([ "Print hi" ], showCmds cmds)

[<Fact>]
let ``step updates the model and returns no commands for a plain key`` () =
    let model, _ = Program.init counter (size 10 5)
    let next, cmds = Program.step counter (key "+") model
    Assert.Equal(1, next.Count)
    Assert.Empty cmds

[<Fact>]
let ``step surfaces After as data without waiting`` () =
    let model, _ = Program.init counter (size 10 5)
    let next, cmds = Program.step counter (key "l") model
    Assert.Equal(0, next.Count)
    Assert.Equal<string list>([ "After 2s Inc" ], showCmds cmds)

[<Fact>]
let ``step surfaces Run as data without running it`` () =
    let mutable called = false

    let program =
        { counter with
            Update =
                fun _ m ->
                    m,
                    Cmd.Run(fun _ ->
                        called <- true
                        Inc) }

    let model, _ = Program.init program (size 10 5)
    let _, cmds = Program.step program (key "x") model
    Assert.False called
    Assert.Equal(1, cmds.Length)

    match cmds with
    | [ Cmd.Run work ] -> Assert.Equal(Inc, work System.Threading.CancellationToken.None)
    | other -> failwithf "unexpected %d commands" other.Length

[<Fact>]
let ``step flattens a batch and surfaces Quit in place`` () =
    let model, _ = Program.init counter (size 10 5)
    let _, cmds = Program.step counter (key "b") model
    Assert.Equal<string list>([ "After 1s Inc"; "Print batched"; "Quit" ], showCmds cmds)
    Assert.True(Program.quits cmds)

[<Fact>]
let ``quits is false without Quit`` () =
    Assert.False(Program.quits [ Cmd.Print "x"; Cmd.After(TimeSpan.Zero, 1) ])
    Assert.False(Program.quits ([]: Cmd<int> list))

[<Fact>]
let ``step passes messages and events alike`` () =
    let model, _ = Program.init counter (size 10 5)
    let a, _ = Program.step counter (Input.Msg(Fetched 4)) model
    let b, _ = Program.step counter (Input.Event(Event.Tick(seconds 1.0))) a
    Assert.Equal(4, b.Count)
    Assert.Equal(1, b.Ticks)

[<Fact>]
let ``frame helpers`` () =
    let f = Frame.ofLines [ "a" ] |> Frame.withCursor 2 3
    Assert.Equal<string list>([ "a" ], f.Lines)
    Assert.Equal(Some { Row = 2; Column = 3 }, f.Cursor)
    Assert.Equal(None, (Frame.ofLines []).Cursor)

// --- ofEvents: a program with no messages of its own ------------------------------------------------------------

let private events: Program<string list, unit> =
    Program.ofEvents
        (fun _ -> [], Cmd.none)
        (fun e seen ->
            match e with
            | Event.Key p when p = KeyPress.ofChar "q" -> seen, Cmd.Quit
            | Event.Key p when p = KeyPress.ofChar "r" -> seen, Cmd.After(seconds 1.0, ())
            | Event.Key _ -> "key" :: seen, Cmd.none
            | Event.Tick _ -> "tick" :: seen, Cmd.none
            | Event.Resize s -> ("resize " + string s.Width) :: seen, Cmd.none
            | Event.Paste t -> ("paste " + t) :: seen, Cmd.none
            | Event.Mouse _ -> "mouse" :: seen, Cmd.none)
        (fun _ seen -> Frame.ofLines (List.rev seen))

[<Fact>]
let ``ofEvents hands events to update`` () =
    let model, cmds = Program.init events (size 10 5)
    Assert.Empty(model)
    Assert.Empty(cmds)

    let a, _ = Program.step events (Input.Event(Event.Tick(seconds 1.0))) model
    let b, _ = Program.step events (Input.Event(Event.Resize(size 7 3))) a
    let c, _ = Program.step events (key "x") b
    Assert.Equal<string list>([ "key"; "resize 7"; "tick" ], c)

[<Fact>]
let ``ofEvents returns commands from update`` () =
    let m, quit = Program.step events (key "q") []
    Assert.Equal<string list>([ "Quit" ], showCmds quit)
    Assert.True(Program.quits quit)
    Assert.Empty(m)

    let _, after = Program.step events (key "r") []
    Assert.Equal<string list>([ "After 1s " ], showCmds after)

[<Fact>]
let ``ofEvents ignores the unit message and has no subscriptions`` () =
    let model, cmds = Program.step events (Input.Msg()) [ "key" ]
    Assert.Equal<string list>([ "key" ], model)
    Assert.Empty(cmds)
    Assert.Empty(events.Subscribe model)
    Assert.Equal<string list>([ "key" ], (events.View (size 10 5) model).Lines)
