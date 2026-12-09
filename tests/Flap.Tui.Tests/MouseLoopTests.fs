/// The loop and the mouse: nothing is asked for by default, the mouse is switched on at the start and off on every
/// way out, and a report reaches the program only when it was asked for.
module Flap.Tui.Tests.MouseLoopTests

open Xunit
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers
open Flap.Tui.Tests.FakeHost

exception Boom of string

let private mouseOn = { Tui.options with Mouse = MouseMode.Buttons }

// Records the mouse events it is given; `x` throws in Update, `r` in a Run function, `q` quits.
let private program (where: string) (seen: ResizeArray<string>) : Program<int, int> =
    { Init = fun _ -> 0, (if where = "init" then failwith "init" else Cmd.none)
      Update =
        fun input m ->
            match input with
            | Input.Event(Event.Mouse e) ->
                seen.Add(Flap.Tui.Tests.TestHelpers.showMouse e)
                m, Cmd.none
            | Input.Event(Event.Key { Code = KeyCode.Char "x" }) -> raise (Boom "update")
            | Input.Event(Event.Key { Code = KeyCode.Char "r" }) -> m, Cmd.Run(fun _ -> raise (Boom "run"))
            | Input.Event(Event.Key { Code = KeyCode.Char "q" }) -> m, Cmd.Quit
            | _ -> m, Cmd.none
      View = fun _ m -> if where = "view" && m = 0 then raise (Boom "view") else Frame.ofLines [ "x" ] 
      Subscribe = fun _ -> [] }

let private click = Signal.Event(Event.Mouse(MouseEvent.press MouseButton.Left 3 2))

let private count (needle: string) (f: Fake) = f.Log |> List.filter (fun l -> l.Contains needle) |> List.length

// The mouse went on once at the start and off once, before the screen was given back and before raw mode ended.
let private expectMouseRestored (f: Fake) =
    Assert.Equal(1, count "?1000h" f)
    Assert.Equal(1, count "?1006h" f)
    Assert.Equal(1, count "?1000l" f)
    Assert.Equal(1, count "?1006l" f)
    let off = f.Log |> List.findIndex (fun l -> l.Contains "?1000l")
    Assert.Contains("?1049l", f.Log.[off]) // the same write, before the screen is handed back
    Assert.True(f.Log.[off].IndexOf "?1000l" < f.Log.[off].IndexOf "?1049l")
    Assert.Equal("raw off", List.last f.Log)
    Assert.Equal(off, f.Log.Length - 2)

let private runWith (f: Fake) (where: string) =
    Tui.runWith f.Host mouseOn NoTerminal.Fail (program where (ResizeArray()))

[<Fact>]
let ``by default the mouse is not asked for`` () =
    let f = Fake(size 20 6)
    f.Now(key "q")
    Tui.runWith f.Host Tui.options NoTerminal.Fail (program "" (ResizeArray())) |> ignore
    Assert.Equal(0, count "?100" f)

[<Fact>]
let ``a quit turns the mouse on at the start and off at the end`` () =
    let f = Fake(size 20 6)
    f.Now(key "q")
    runWith f "" |> ignore
    Assert.Contains("?1000h", f.Log.[1]) // the first write
    expectMouseRestored f

[<Fact>]
let ``Ctrl+C, an interrupt, a SIGTERM and closed input restore the mouse`` () =
    for signal in [ ctrlC; Signal.Interrupt; Signal.Terminate; Signal.InputEnded ] do
        let f = Fake(size 20 6)
        f.Now signal
        runWith f "" |> ignore
        expectMouseRestored f

[<Fact>]
let ``an exception in Init, Update, View or a Run function restores the mouse`` () =
    for where, trigger in [ "init", None; "update", Some "x"; "view", None; "run", Some "r" ] do
        let f = Fake(size 20 6)
        trigger |> Option.iter (fun k -> f.Now(key k))
        f.At(seconds 1.0, key "q")
        Assert.ThrowsAny(fun () -> runWith f where |> ignore) |> ignore
        // an exception in Init happens after the start text, so the mouse went on and off there too
        expectMouseRestored f

[<Fact>]
let ``an emergency hand-back restores the mouse once`` () =
    let f = Fake(size 20 6)
    f.Now(Signal.Call(fun () -> f.Emergency()))
    f.Now(key "q")
    runWith f "" |> ignore
    f.Emergency()
    expectMouseRestored f

[<Fact>]
let ``a mouse report reaches the program only when the mouse was asked for`` () =
    let off = ResizeArray<string>()
    let f = Fake(size 20 6)
    f.Now click
    f.Now(key "q")
    Tui.runWith f.Host Tui.options NoTerminal.Fail (program "" off) |> ignore
    Assert.Empty off

    let on = ResizeArray<string>()
    let f = Fake(size 20 6)
    f.Now click
    f.Now(Signal.Event(Event.Mouse(MouseEvent.wheel MouseAction.WheelDown 0 0)))
    f.Now(key "q")
    Tui.runWith f.Host mouseOn NoTerminal.Fail (program "" on) |> ignore
    Assert.Equal<string list>([ "press-left@3,2"; "wheel-down@0,0" ], List.ofSeq on)

[<Fact>]
let ``inline ignores the mouse: nothing is switched on and reports are dropped`` () =
    let seen = ResizeArray<string>()
    let f = Fake(size 20 6)
    f.Now click
    f.Now(key "q")
    Tui.runWith f.Host { mouseOn with Mode = Mode.Inline } NoTerminal.Fail (program "" seen) |> ignore
    Assert.Equal(0, count "?100" f)
    Assert.Empty seen
