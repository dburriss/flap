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

type private Rig(isTty: bool, minMs: int) =
    let term, log, out = fake isTty
    let now = ref 0L
    let ticker = ManualTicker()
    let guards = ResizeArray<unit -> unit>()

    let guard: Driver.Guard =
        fun restore ->
            guards.Add restore
            { new IDisposable with member _.Dispose() = () }

    new(isTty: bool) = Rig(isTty, 50)

    member val Group = Driver.groupWith (fun () -> now.Value) ticker.Ticker guard minMs term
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

// ---- track ----

[<Fact>]
let ``track passes items through and counts them`` () =
    let r = Rig(true, 0)
    let seen = [| 10; 20; 30 |] |> Driver.trackIn r.Group "copy" |> List.ofSeq
    Assert.Equal<int list>([ 10; 20; 30 ], seen)
    Assert.Contains("3/3 eta", r.Out)
    Assert.EndsWith("✔ copy\n", r.Out)

[<Fact>]
let ``track takes the length from a list or array`` () =
    let r = Rig(true, 0)
    [ 1; 2 ] |> Driver.trackIn r.Group "a" |> Seq.length |> ignore
    Assert.Contains("2/2", r.Out)
    r.Clear()
    Set.ofList [ 1; 2; 3 ] |> Driver.trackIn r.Group "b" |> Seq.length |> ignore
    Assert.Contains("3/3", r.Out)

[<Fact>]
let ``nothing is drawn until the sequence is enumerated`` () =
    let r = Rig(true, 0)
    r.Clear()
    let s = [| 1; 2 |] |> Driver.trackIn r.Group "lazy"
    Assert.Equal("", r.Out)
    Seq.length s |> ignore
    Assert.NotEmpty r.Out

[<Fact>]
let ``an unknown length is a spinner with a count`` () =
    let r = Rig(true, 0)
    let src = seq { for i in 1..3 -> i }
    let seen = src |> Driver.trackIn r.Group "reading" |> List.ofSeq
    Assert.Equal<int list>([ 1; 2; 3 ], seen)
    Assert.Contains("⠋ reading 0 (-/s)", r.Out)
    Assert.EndsWith("✔ reading\n", r.Out)

[<Fact>]
let ``trackInN gives a length to an unknown sequence`` () =
    let r = Rig(true, 0)
    seq { for i in 1..2 -> i } |> Driver.trackInN r.Group "n" 4L |> Seq.length |> ignore
    Assert.Contains("2/4", r.Out)

[<Fact>]
let ``stopping early marks the task as stopped`` () =
    let r = Rig(true, 0)
    [| 1; 2; 3; 4; 5 |] |> Driver.trackIn r.Group "copy" |> Seq.take 2 |> List.ofSeq |> ignore
    Assert.EndsWith("✘ copy (stopped at 2/5)\n", r.Out)

[<Fact>]
let ``a throwing consumer marks the task as stopped`` () =
    let r = Rig(true, 0)

    Assert.Throws<InvalidOperationException>(fun () ->
        for x in [| 1; 2; 3 |] |> Driver.trackIn r.Group "copy" do
            if x = 2 then raise (InvalidOperationException "x"))
    |> ignore

    Assert.EndsWith("✘ copy (stopped at 2/3)\n", r.Out)

[<Fact>]
let ``a source that throws marks the task as stopped and rethrows`` () =
    let r = Rig(true, 0)
    let src = seq { yield 1; failwith "bad" }
    Assert.Throws<Exception>(fun () -> src |> Driver.trackIn r.Group "read" |> Seq.length |> ignore) |> ignore
    Assert.EndsWith("✘ read (stopped at 1)\n", r.Out)

[<Fact>]
let ``track with its own group works end to end`` () =
    let term, _, out = fake false
    let seen = [| 1; 2 |] |> Driver.track term "copy" |> List.ofSeq
    Assert.Equal<int list>([ 1; 2 ], seen)
    Assert.Equal("copy...\ndone: copy\n", out ()) // off a terminal: static lines only

[<Fact>]
let ``off a terminal track prints static lines`` () =
    let r = Rig false
    [| 1; 2 |] |> Driver.trackIn r.Group "copy" |> Seq.length |> ignore
    Assert.Equal("copy...\ndone: copy\n", r.Out)

// ---- IProgress ----

[<Fact>]
let ``asIProgress sets the position from a fraction`` () =
    let r = Rig(true, 0)
    let t = Driver.addTask r.Group [ PosLen ] "n" (Some 200L)
    let p = Driver.asIProgress t
    r.Clear()
    p.Report 0.25
    Assert.Equal(up 1 + "50/200\n", r.Out)
    r.Clear()
    p.Report 2.0 // clamped
    Assert.Equal(up 1 + "200/200\n", r.Out)
    r.Clear()
    p.Report Double.NaN // counts as 0
    Assert.Equal(up 1 + "0/200\n", r.Out)

[<Fact>]
let ``asIProgress gives a task without a length one of 100`` () =
    let r = Rig(true, 0)
    let t = Driver.addTask r.Group [ PosLen; Text " "; Percent ] "n" None
    r.Clear()
    (Driver.asIProgress t).Report 0.42
    Assert.Equal(up 1 + "42/100  42%\n", r.Out)

[<Fact>]
let ``asIProgress is ignored after the task finishes`` () =
    let r = Rig(true, 0)
    let t = Driver.addTask r.Group [ PosLen ] "n" (Some 10L)
    Driver.finish t "done"
    r.Clear()
    (Driver.asIProgress t).Report 0.5
    Assert.Equal("", r.Out)

[<Fact>]
let ``toIProgress forwards to a reporter`` () =
    let got = ResizeArray<float>()
    (Driver.toIProgress got.Add).Report 0.3
    Assert.Equal<float list>([ 0.3 ], List.ofSeq got)
