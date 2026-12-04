module Flap.Console.Tests.MultiTests

open System
open System.Threading.Tasks
open Xunit
open Flap.Console
open Flap.Console.Tests.DriverTests

let private hide = "\u001b[?25l"
let private show = "\u001b[?25h"
let private up (n: int) = "\r\u001b[" + string n + "A\u001b[0J"

let private fake (isTty: bool) =
    let log = ResizeArray<string>()

    let term =
        { Write = fun s -> log.Add s
          Width = fun () -> 40
          IsTty = isTty
          SupportsColour = false
          ColourLevel = NoColour }

    term, log, (fun () -> String.concat "" log)

type private Rig(isTty: bool) =
    let term, log, out = fake isTty
    let now = ref 0L
    let ticker = ManualTicker()
    let guards = ResizeArray<unit -> unit>()

    let guard: Driver.Guard =
        fun restore ->
            guards.Add restore
            { new IDisposable with member _.Dispose() = () }

    member val Group = Driver.groupWith (fun () -> now.Value) ticker.Ticker guard 50 term
    member _.Out = out ()
    member _.Log = log
    member _.Ticker = ticker
    member _.Guards = guards
    member _.Now with get () = now.Value and set v = now.Value <- v
    member _.Clear() = log.Clear()

// What `Line.classic` draws for a task labelled `label` at `p`, in the 39 columns the 40-wide fake allows.
let private bar (label: string) (p: float) =
    Progress.render (Progress.bar |> Progress.withLabel label) p 39

// ---- pure ----

let private view =
    { Message = "work"
      Pos = 0L
      Len = None
      Unit = Items
      ElapsedMs = 0L
      Finished = false
      Tick = 0 }

[<Fact>]
let ``render draws one line per task`` () =
    let tasks =
        [ { Columns = Line.classic
            View = { view with Message = "a"; Len = Some 10L; Pos = 5L }
            Outcome = None }
          { Columns = Line.spinner
            View = { view with Tick = 1 }
            Outcome = None }
          { Columns = Line.spinner
            View = view
            Outcome = Some(true, "done it") }
          { Columns = Line.spinner
            View = view
            Outcome = Some(false, "broke") } ]

    let lines = Multi.render NoColour tasks 30
    Assert.Equal<string list>([ Progress.render (Progress.bar |> Progress.withLabel "a") 0.5 30; "⠙ work"; "✔ done it"; "✘ broke" ], lines)

[<Fact>]
let ``finished lines are coloured and shortened`` () =
    Assert.Equal("\u001b[32m✔\u001b[0m done", Multi.finishedLine Colour16 true "done" 20)
    Assert.Equal("\u001b[31m✘\u001b[0m fail", Multi.finishedLine Colour16 false "fail" 20)
    Assert.Equal("✔ abc…", Multi.finishedLine NoColour true "abcdefgh" 6)

[<Fact>]
let ``redraw erases the old block and ends below the new one`` () =
    Assert.Equal("a\nb\n", Multi.redraw 0 [ "a"; "b" ])
    Assert.Equal(up 2 + "c\n", Multi.redraw 2 [ "c" ])
    Assert.Equal(up 2, Multi.redraw 2 [])
    Assert.Equal("", Multi.erase 0)

// ---- a group on a terminal ----

[<Fact>]
let ``adding tasks draws the block`` () =
    let r = Rig true
    let a = Driver.addBar r.Group "Build" 100L
    Assert.Equal(hide + bar "Build" 0.0 + "\n", r.Out)
    r.Clear()
    let _ = Driver.addSpinner r.Group "work"
    Assert.Equal(up 1 + bar "Build" 0.0 + "\n" + "⠋ work\n", r.Out)
    ignore a

[<Fact>]
let ``updates are throttled by the clock and unchanged blocks are skipped`` () =
    let r = Rig true
    let a = Driver.addBar r.Group "Build" 100L
    r.Clear()
    r.Now <- 10L
    Driver.setPos a 50L
    Assert.Equal("", r.Out) // too soon
    r.Now <- 60L
    Driver.setPos a 60L
    Assert.Equal(up 1 + bar "Build" 0.6 + "\n", r.Out) // shows the latest value, not 50
    r.Clear()
    r.Now <- 200L
    Driver.setPos a 60L
    Assert.Equal("", r.Out) // same line again

[<Fact>]
let ``the ticker advances spinners`` () =
    let r = Rig true
    let _ = Driver.addSpinner r.Group "work"
    r.Clear()
    r.Now <- 80L
    r.Ticker.Callback()
    Assert.Equal(up 1 + "⠙ work\n", r.Out)

[<Fact>]
let ``incBy, setMessage, setLen and setUnit`` () =
    let r = Rig true
    let t = Driver.addTask r.Group [ Message; Text " "; PosLen ] "copy" None
    Driver.incBy t 2048L
    Driver.setLen t (Some 4096L)
    Driver.setUnit t Bytes
    Driver.setMessage t "copying"
    r.Clear()
    r.Now <- 100L
    Driver.incBy t 0L
    Assert.Equal(up 1 + "copying 2.0 KiB/4.0 KiB\n", r.Out)

[<Fact>]
let ``elapsed comes from the clock`` () =
    let r = Rig true
    r.Now <- 1000L
    let t = Driver.addTask r.Group [ Elapsed ] "x" None
    r.Clear()
    r.Now <- 66000L
    Driver.setPos t 1L
    Assert.Equal(up 1 + "1:05\n", r.Out)

[<Fact>]
let ``a finished task stays in the block and ignores later updates`` () =
    let r = Rig true
    let a = Driver.addBar r.Group "Build" 100L
    let b = Driver.addSpinner r.Group "work"
    r.Clear()
    Driver.finish a "built"
    Assert.Equal(up 2 + "✔ built\n⠋ work\n", r.Out)
    r.Clear()
    r.Now <- 500L
    Driver.setPos a 10L
    Driver.finish a "again"
    Assert.Equal("", r.Out)
    Driver.failTask b "boom"
    Assert.Equal(up 2 + "✔ built\n✘ boom\n", r.Out)

[<Fact>]
let ``removing a task takes its line away`` () =
    let r = Rig true
    let a = Driver.addBar r.Group "Build" 100L
    let _ = Driver.addSpinner r.Group "work"
    r.Clear()
    Driver.remove a
    Assert.Equal(up 2 + "⠋ work\n", r.Out)
    r.Clear()
    Driver.setPos a 5L // a removed task is ignored
    Assert.Equal("", r.Out)

[<Fact>]
let ``println writes above the block and redraws it`` () =
    let r = Rig true
    let _ = Driver.addBar r.Group "Build" 100L
    let _ = Driver.addSpinner r.Group "work"
    r.Clear()
    Driver.println r.Group "resolved 14 packages"
    Assert.Equal(up 2 + "resolved 14 packages\n" + bar "Build" 0.0 + "\n⠋ work\n", r.Out)
    r.Clear()
    // the block is now exactly where redraw expects it
    r.Now <- 100L
    r.Ticker.Callback()
    Assert.Equal(up 2 + bar "Build" 0.0 + "\n⠙ work\n", r.Out)

[<Fact>]
let ``println is one write so it cannot interleave`` () =
    let r = Rig true
    let _ = Driver.addSpinner r.Group "work"
    r.Clear()
    Driver.println r.Group "x"
    Assert.Equal(1, r.Log.Count)

[<Fact>]
let ``suspend clears the block, shows the cursor and redraws after`` () =
    let r = Rig true
    let _ = Driver.addSpinner r.Group "work"
    r.Clear()
    let mutable seen = ""

    let result =
        Driver.suspend r.Group (fun () ->
            seen <- r.Out
            42)

    Assert.Equal(42, result)
    Assert.Equal(up 1 + show, seen)
    Assert.Equal(up 1 + show + hide + "⠋ work\n", r.Out)

[<Fact>]
let ``suspend redraws even when the work throws`` () =
    let r = Rig true
    let _ = Driver.addSpinner r.Group "work"
    r.Clear()
    Assert.Throws<InvalidOperationException>(fun () ->
        Driver.suspend r.Group (fun () -> raise (InvalidOperationException "x")) |> ignore)
    |> ignore
    Assert.EndsWith(hide + "⠋ work\n", r.Out)

[<Fact>]
let ``dispose draws the final state, restores the cursor and stops the ticker`` () =
    let r = Rig true
    let a = Driver.addBar r.Group "Build" 100L
    Driver.finish a "built"
    r.Clear()
    Driver.dispose r.Group
    Driver.dispose r.Group
    Assert.True r.Ticker.Disposed
    Assert.Equal(up 1 + "✔ built\n" + show, r.Out)
    r.Clear()
    r.Ticker.Callback() // a late tick does nothing
    Driver.println r.Group "after"
    Assert.Equal("after\n", r.Out)

[<Fact>]
let ``the guard restores the cursor on interrupt`` () =
    let r = Rig true
    let _ = Driver.addSpinner r.Group "work"
    r.Clear()
    r.Guards.[0] ()
    Assert.Equal(show, r.Out)

[<Fact>]
let ``long lines never wrap`` () =
    let r = Rig true
    let _ = Driver.addSpinner r.Group (String.replicate 100 "x")
    let line = r.Out.Substring(r.Out.IndexOf "⠋").TrimEnd('\n')
    Assert.True(Width.display line <= 39)

// ---- not a terminal ----

[<Fact>]
let ``off a terminal there is no animation or escape code`` () =
    let r = Rig false
    let a = Driver.addBar r.Group "Build" 100L
    let b = Driver.addSpinner r.Group "work"
    Driver.setPos a 50L
    r.Ticker.Callback() |> ignore
    Driver.println r.Group "log line"
    Driver.finish a "built"
    Driver.failTask b "broke"
    Driver.dispose r.Group
    Assert.Equal("Build...\nwork...\nlog line\ndone: built\nfailed: broke\n", r.Out)
    Assert.False(r.Ticker.Started)
    Assert.Empty r.Guards

[<Fact>]
let ``off a terminal suspend just runs the work`` () =
    let r = Rig false
    Assert.Equal(7, Driver.suspend r.Group (fun () -> 7))
    Assert.Equal("", r.Out)

// ---- threads ----

[<Fact>]
let ``several threads can update one group`` () =
    let r = Rig true
    let t = Driver.addTask r.Group [ PosLen ] "n" (Some 8000L)
    let other = Driver.addSpinner r.Group "log"

    Parallel.For(0, 8, fun _ ->
        for i in 1..1000 do
            Driver.incBy t 1L
            if i % 250 = 0 then Driver.println r.Group "tick")
    |> ignore

    Driver.dispose r.Group
    ignore other
    Assert.EndsWith("8000/8000\n⠋ log\n" + show, r.Out)
    Assert.Equal(32, r.Out.Split("tick").Length - 1)
