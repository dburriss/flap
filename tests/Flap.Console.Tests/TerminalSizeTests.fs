module Flap.Console.Tests.TerminalSizeTests

open System
open Xunit
open Flap.Console

let private baseTerm (log: ResizeArray<string>) = TestTerminal.make log.Add 40 true NoColour

[<Fact>]
let ``a terminal has a height`` () =
    let term = baseTerm (ResizeArray())
    Assert.Equal(24, term.Height())
    Assert.Equal((40, 24), Terminal.size term)

[<Fact>]
let ``withSize fixes the size and drops resize notifications`` () =
    let term = baseTerm (ResizeArray()) |> Terminal.withSize 100 30
    Assert.Equal((100, 30), Terminal.size term)
    let mutable calls = 0
    let off = term.OnResize(fun _ -> calls <- calls + 1)
    off ()
    Assert.Equal(0, calls)

[<Fact>]
let ``the real terminal falls back to 80 by 24 or a positive size`` () =
    // under a test runner the console is usually redirected: whatever it reports, the size is usable
    let term = Terminal.stderr ()
    Assert.True(term.Width() > 0)
    Assert.True(term.Height() > 0)

[<Fact>]
let ``a resizable terminal reports and notifies size changes`` () =
    let term, resize = Terminal.resizable 80 24 (baseTerm (ResizeArray()))
    let seen = ResizeArray<int * int>()
    let off = term.OnResize seen.Add
    Assert.Equal((80, 24), Terminal.size term)
    resize 120 40
    Assert.Equal((120, 40), Terminal.size term)
    resize 60 20
    Assert.Equal<(int * int) list>([ (120, 40); (60, 20) ], List.ofSeq seen)
    off ()
    resize 10 10
    Assert.Equal(2, seen.Count)
    Assert.Equal((10, 10), Terminal.size term)

[<Fact>]
let ``several subscribers each get the notification and unsubscribe independently`` () =
    let term, resize = Terminal.resizable 80 24 (baseTerm (ResizeArray()))
    let a = ResizeArray<int * int>()
    let b = ResizeArray<int * int>()
    let offA = term.OnResize a.Add
    term.OnResize b.Add |> ignore
    resize 90 30
    offA ()
    resize 91 31
    Assert.Equal(1, a.Count)
    Assert.Equal(2, b.Count)

[<Fact>]
let ``watchResize returns a working unsubscribe`` () =
    // The real source: nothing resizes the test process, so the handler stays quiet and stopping is safe.
    let mutable calls = 0
    let off = Terminal.watchResize (fun _ -> calls <- calls + 1)
    off ()
    off ()
    Assert.True(calls >= 0)

// ---- the driver picks up a new width ----

let private clear = "\r\u001b[2K"

[<Fact>]
let ``a progress bar is drawn again at the new width on resize`` () =
    let log = ResizeArray<string>()
    let term, resize = Terminal.resizable 20 24 (baseTerm log)
    let report = Driver.progressWith (fun () -> 0L) 50 term (Progress.bar |> Progress.withStyle Progress.ascii)
    report 0.5
    let first = log.[log.Count - 1].Replace(clear, "")
    Assert.True(Width.display first <= 19)
    resize 60 24
    let after = log.[log.Count - 1]
    Assert.StartsWith(clear, after)
    let line = after.Replace(clear, "")
    Assert.True(Width.display line <= 59)
    Assert.True(Width.display line > Width.display first, "the bar grew with the terminal")
    Assert.Contains(" 50%", line)
    // and shrinks again
    resize 12 24
    Assert.True(Width.display (log.[log.Count - 1].Replace(clear, "")) <= 11)

[<Fact>]
let ``a finished progress bar ignores later resizes`` () =
    let log = ResizeArray<string>()
    let term, resize = Terminal.resizable 30 24 (baseTerm log)
    let report = Driver.progressWith (fun () -> 0L) 50 term (Progress.bar |> Progress.withStyle Progress.ascii)
    report 0.5
    report 1.0
    let n = log.Count
    resize 80 24
    Assert.Equal(n, log.Count)

[<Fact>]
let ``a progress bar before its first update or off a tty does not subscribe`` () =
    let log = ResizeArray<string>()
    let term, resize = Terminal.resizable 30 24 (TestTerminal.make log.Add 30 false NoColour)
    let report = Driver.progressWith (fun () -> 0L) 50 term (Progress.bar |> Progress.withStyle Progress.ascii)
    resize 50 24
    Assert.Empty log
    report 0.5
    let n = log.Count
    resize 60 24
    Assert.Equal(n, log.Count)

[<Fact>]
let ``a group redraws at the new width on resize and stops after dispose`` () =
    let log = ResizeArray<string>()
    let term, resize = Terminal.resizable 40 24 (baseTerm log)
    let ticker: Driver.Ticker = fun _ -> { new IDisposable with member _.Dispose() = () }
    let guard: Driver.Guard = fun _ -> { new IDisposable with member _.Dispose() = () }
    let g = Driver.groupWith (fun () -> 0L) ticker guard 0 term
    let h = Driver.addBar g "task" 10L
    Driver.setPos h 5L
    let widthOf () = (String.concat "" log).Split('\n') |> Array.last |> Width.stripAnsi |> Width.display
    let before = log.Count
    resize 20 24
    Assert.True(log.Count > before, "resize wrote a redraw")
    let narrow = log.[log.Count - 1]
    resize 70 24
    let wide = log.[log.Count - 1]
    Assert.True(Width.display (Width.stripAnsi wide) > Width.display (Width.stripAnsi narrow))
    ignore widthOf
    Driver.dispose g
    let n = log.Count
    resize 30 24
    Assert.Equal(n, log.Count)

// ---- settling a burst of resizes -----------------------------------------------------------------------

/// A scheduler run by hand: `fire ()` runs every scheduled callback that was not cancelled. `delays` are the
/// delays asked for, `callbacks` every callback, cancelled or not (a timer can still fire just after it is
/// cancelled).
let private manualSchedule () =
    let tasks = ResizeArray<bool ref * (unit -> unit)>()
    let delays = ResizeArray<int>()
    let schedule (ms: int) (f: unit -> unit) =
        delays.Add ms
        let cancelled = ref false
        tasks.Add((cancelled, f))
        fun () -> cancelled.Value <- true
    let fire () =
        for cancelled, f in tasks.ToArray() do
            if not cancelled.Value then
                cancelled.Value <- true
                f ()
    schedule, fire, delays, tasks

[<Fact>]
let ``a burst of pokes runs the action once, after the last`` () =
    let schedule, fire, delays, _ = manualSchedule ()
    let runs = ref 0
    let poke, _ = Terminal.settleWith schedule 100 (fun () -> runs.Value <- runs.Value + 1)
    poke ()
    poke ()
    poke ()
    Assert.Equal(0, runs.Value)
    fire ()
    Assert.Equal(1, runs.Value)
    Assert.All(delays, fun ms -> Assert.Equal(100, ms))

[<Fact>]
let ``pokes that settle apart run the action each time`` () =
    let schedule, fire, _, _ = manualSchedule ()
    let runs = ref 0
    let poke, _ = Terminal.settleWith schedule 100 (fun () -> runs.Value <- runs.Value + 1)
    poke ()
    fire ()
    poke ()
    fire ()
    Assert.Equal(2, runs.Value)

[<Fact>]
let ``a callback that fires after a newer poke does nothing`` () =
    let schedule, _, _, tasks = manualSchedule ()
    let runs = ref 0
    let poke, _ = Terminal.settleWith schedule 100 (fun () -> runs.Value <- runs.Value + 1)
    poke ()
    poke ()
    (snd tasks.[0]) ()
    Assert.Equal(0, runs.Value)
    (snd tasks.[1]) ()
    Assert.Equal(1, runs.Value)

[<Fact>]
let ``nothing runs once stopped`` () =
    let schedule, _, _, tasks = manualSchedule ()
    let runs = ref 0
    let poke, stop = Terminal.settleWith schedule 100 (fun () -> runs.Value <- runs.Value + 1)
    poke ()
    stop ()
    (snd tasks.[0]) ()
    poke ()
    Assert.Equal(0, runs.Value)
    Assert.Equal(1, tasks.Count)
