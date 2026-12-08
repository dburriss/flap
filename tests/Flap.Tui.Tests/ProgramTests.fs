module Flap.Tui.Tests.ProgramTests

open System
open Xunit
open Flap.Tui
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
    let next, cmds = Program.step counter (char "+") model
    Assert.Equal(1, next.Count)
    Assert.Empty cmds

[<Fact>]
let ``step surfaces After as data without waiting`` () =
    let model, _ = Program.init counter (size 10 5)
    let next, cmds = Program.step counter (char "l") model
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
    let _, cmds = Program.step program (char "x") model
    Assert.False called
    Assert.Equal(1, cmds.Length)

    match cmds with
    | [ Cmd.Run work ] -> Assert.Equal(Inc, work System.Threading.CancellationToken.None)
    | other -> failwithf "unexpected %d commands" other.Length

[<Fact>]
let ``step flattens a batch and surfaces Quit in place`` () =
    let model, _ = Program.init counter (size 10 5)
    let _, cmds = Program.step counter (char "b") model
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
