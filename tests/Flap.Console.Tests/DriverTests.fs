module Flap.Console.Tests.DriverTests

open System
open System.Threading.Tasks
open Xunit
open Flap.Console

let private clear = "\r\u001b[2K"
let private hide = "\u001b[?25l"
let private show = "\u001b[?25h"

/// A terminal that records everything written to it.
let private fake (isTty: bool) (colour: bool) =
    let log = ResizeArray<string>()

    let term =
        { Write = fun s -> log.Add s
          Width = fun () -> 40
          IsTty = isTty
          SupportsColour = colour
          ColourLevel = (if colour then Colour16 else NoColour) }

    term, (fun () -> String.concat "" log)

/// A ticker the test drives by hand: no timers, no sleeping.
type ManualTicker() =
    member val Callback: unit -> unit = ignore with get, set
    member val Started = false with get, set
    member val Disposed = false with get, set

    member t.Ticker: Driver.Ticker =
        fun cb ->
            t.Started <- true
            t.Callback <- cb

            { new IDisposable with
                member _.Dispose() = t.Disposed <- true }

[<Fact>]
let ``non-tty prints one start line and no escapes`` () =
    let term, out = fake false true
    let t = ManualTicker()
    let h = Driver.startWith t.Ticker term Spinner.line "Working"
    Driver.tickOnce h
    Driver.update h "Still working"
    Driver.tickOnce h
    Assert.Equal("Working...\n", out ())
    Assert.False t.Started

[<Fact>]
let ``non-tty final lines are plain`` () =
    let term, out = fake false true
    let h = Driver.startWith (ManualTicker().Ticker) term Spinner.line "Working"
    Driver.succeed h "Finished"
    Assert.Equal("Working...\ndone: Finished\n", out ())
    Assert.False((out ()).Contains('\u001b'))

[<Fact>]
let ``non-tty failure line`` () =
    let term, out = fake false false
    let h = Driver.startWith (ManualTicker().Ticker) term Spinner.line "Working"
    Driver.fail h "Broke"
    Assert.Equal("Working...\nfailed: Broke\n", out ())

[<Fact>]
let ``tty start hides the cursor and draws the first frame`` () =
    let term, out = fake true false
    let t = ManualTicker()
    Driver.startWith t.Ticker term Spinner.line "Working" |> ignore
    Assert.Equal(hide + clear + "| Working", out ())
    Assert.True t.Started

[<Fact>]
let ``tty ticks redraw the line with the next frame`` () =
    let term, out = fake true false
    let t = ManualTicker()
    Driver.startWith t.Ticker term Spinner.line "Working" |> ignore
    t.Callback()
    t.Callback()
    Assert.Equal(hide + clear + "| Working" + clear + "/ Working" + clear + "- Working", out ())

[<Fact>]
let ``update changes the message on the next tick`` () =
    let term, out = fake true false
    let t = ManualTicker()
    let h = Driver.startWith t.Ticker term Spinner.line "One"
    Driver.update h "Two"
    Driver.tickOnce h
    Assert.EndsWith(clear + "/ Two", out ())

[<Fact>]
let ``succeed stops the ticker clears the line writes the result and restores the cursor`` () =
    let term, out = fake true false
    let t = ManualTicker()
    let h = Driver.startWith t.Ticker term Spinner.line "Working"
    Driver.succeed h "Done"
    Assert.True t.Disposed
    Assert.EndsWith(clear + "✔ Done\n" + show, out ())

[<Fact>]
let ``fail writes a cross`` () =
    let term, out = fake true false
    let h = Driver.startWith (ManualTicker().Ticker) term Spinner.line "Working"
    Driver.fail h "Nope"
    Assert.EndsWith(clear + "✘ Nope\n" + show, out ())

[<Fact>]
let ``cursor hide and show are paired`` () =
    let term, out = fake true false
    let h = Driver.startWith (ManualTicker().Ticker) term Spinner.line "Working"
    Driver.succeed h "Done"
    let count (needle: string) = (out ()).Split(needle).Length - 1
    Assert.Equal(1, count hide)
    Assert.Equal(1, count show)

[<Fact>]
let ``nothing is drawn after finishing and finishing twice writes once`` () =
    let term, out = fake true false
    let t = ManualTicker()
    let h = Driver.startWith t.Ticker term Spinner.line "Working"
    Driver.succeed h "Done"
    let after = out ()
    t.Callback()
    Driver.tickOnce h
    Driver.fail h "Again"
    Driver.succeed h "Again"
    Assert.Equal(after, out ())

[<Fact>]
let ``colour is used for the symbol only when supported`` () =
    let coloured, outC = fake true true
    Driver.succeed (Driver.startWith (ManualTicker().Ticker) coloured Spinner.line "x") "ok"
    Assert.Contains(Paint.green "✔", outC ())

    let plain, outP = fake true false
    Driver.succeed (Driver.startWith (ManualTicker().Ticker) plain Spinner.line "x") "ok"
    Assert.False((outP ()).Contains("\u001b[3", StringComparison.Ordinal))

[<Fact>]
let ``frameLine shortens the message so the line never wraps`` () =
    let line = Driver.frameLine 10 "|" "abcdefghijklmnop"
    Assert.Equal(clear + "| abcdef…", line)
    Assert.True(Width.display (line.Substring clear.Length) <= 10 - 1)

[<Fact>]
let ``run returns the result and writes a success line`` () =
    let term, out = fake true false
    let result = Driver.runWith (ManualTicker().Ticker) term Spinner.line "Working" (fun () -> 42)
    Assert.Equal(42, result)
    Assert.EndsWith(clear + "✔ Working\n" + show, out ())

[<Fact>]
let ``run writes a failure line restores the cursor and rethrows`` () =
    let term, out = fake true false
    let t = ManualTicker()

    let ex =
        Assert.Throws<InvalidOperationException>(fun () ->
            Driver.runWith t.Ticker term Spinner.line "Working" (fun () -> raise (InvalidOperationException "boom"))
            |> ignore)

    Assert.Equal("boom", ex.Message)
    Assert.True t.Disposed
    Assert.EndsWith(clear + "✘ Working: boom\n" + show, out ())

[<Fact>]
let ``run on a non-tty prints plain lines`` () =
    let term, out = fake false false
    Driver.runWith (ManualTicker().Ticker) term Spinner.line "Working" (fun () -> ()) 
    Assert.Equal("Working...\ndone: Working\n", out ())

[<Fact>]
let ``runTask keeps spinning until the task completes`` () =
    task {
        let term, out = fake true false
        let t = ManualTicker()
        let tcs = TaskCompletionSource<int>()
        let running = Driver.runTaskWith t.Ticker term Spinner.line "Working" (fun () -> tcs.Task)
        Assert.False running.IsCompleted
        Assert.DoesNotContain("✔", out ())
        tcs.SetResult 7
        let! result = running
        Assert.Equal(7, result)
        Assert.True t.Disposed
        Assert.EndsWith(clear + "✔ Working\n" + show, out ())
    }

[<Fact>]
let ``runTask writes a failure line and rethrows the original exception`` () =
    task {
        let term, out = fake true false
        let tcs = TaskCompletionSource<int>()
        let running = Driver.runTaskWith (ManualTicker().Ticker) term Spinner.line "Working" (fun () -> tcs.Task)
        tcs.SetException(InvalidOperationException "boom")
        let! ex = Assert.ThrowsAsync<InvalidOperationException>(fun () -> running :> Task)
        Assert.Equal("boom", ex.Message)
        Assert.EndsWith(clear + "✘ Working: boom\n" + show, out ())
    }

[<Fact>]
let ``runTask restores the cursor when the work function throws`` () =
    task {
        let term, out = fake true false

        let! _ =
            Assert.ThrowsAsync<InvalidOperationException>(fun () ->
                Driver.runTaskWith
                    (ManualTicker().Ticker)
                    term
                    Spinner.line
                    "Working"
                    (fun () -> raise (InvalidOperationException "sync boom"))
                :> Task)

        Assert.EndsWith(show, out ())
    }

[<Fact>]
let ``progress on a non-tty prints only the first and last line`` () =
    let term, out = fake false false
    let report = Driver.progress term (Progress.bar |> Progress.withStyle Progress.ascii)

    for p in [ 0.0; 0.0; 0.25; 0.5; 0.75; 1.0; 1.0 ] do
        report p

    let lines = (out ()).TrimEnd('\n').Split('\n')
    Assert.Equal(2, lines.Length)
    Assert.StartsWith("[", lines.[0])
    Assert.EndsWith("  0%", lines.[0])
    Assert.EndsWith("100%", lines.[1])
    Assert.False((out ()).Contains('\u001b'))

[<Fact>]
let ``progress on a tty redraws in place and ends with a newline`` () =
    let term, out = fake true false
    let report = Driver.progress term (Progress.bar |> Progress.withStyle Progress.ascii)
    report 0.5
    report 1.0
    report 0.2
    let o = out ()
    Assert.StartsWith(clear, o)
    Assert.Equal(2, o.Split(clear).Length - 1)
    Assert.EndsWith("100%\n", o)

[<Fact>]
let ``progress clamps out of range values`` () =
    let term, out = fake false false
    let report = Driver.progress term (Progress.bar |> Progress.withStyle Progress.ascii)
    report 5.0
    Assert.Contains("100%", out ())

/// A clock the test sets by hand.
type ManualClock() =
    member val Now = 0L with get, set
    member c.Clock: Driver.Clock = fun () -> c.Now

let private redraws (o: string) = o.Split(clear).Length - 1

[<Fact>]
let ``progress on a tty skips updates sooner than the interval`` () =
    let term, out = fake true false
    let clock = ManualClock()
    let report = Driver.progressWith clock.Clock 50 term (Progress.bar |> Progress.withStyle Progress.ascii)
    report 0.1 // first update: drawn
    clock.Now <- 10L
    report 0.2 // too soon: skipped
    clock.Now <- 49L
    report 0.3 // still too soon
    Assert.Equal(1, redraws (out ()))
    clock.Now <- 50L
    report 0.4 // interval elapsed: drawn with the latest value
    Assert.Equal(2, redraws (out ()))
    Assert.Contains(" 40%", out ())
    Assert.DoesNotContain(" 20%", out ())

[<Fact>]
let ``progress on a tty always draws the final update`` () =
    let term, out = fake true false
    let clock = ManualClock()
    let report = Driver.progressWith clock.Clock 50 term (Progress.bar |> Progress.withStyle Progress.ascii)
    report 0.5
    report 1.0 // same instant, but final
    Assert.Equal(2, redraws (out ()))
    Assert.EndsWith("100%\n", out ())

[<Fact>]
let ``progress on a tty does not rewrite an unchanged line`` () =
    let term, out = fake true false
    let clock = ManualClock()
    let report = Driver.progressWith clock.Clock 50 term (Progress.bar |> Progress.withStyle Progress.ascii)
    report 0.5
    clock.Now <- 100L
    report 0.5001 // renders the same line as 0.5
    Assert.Equal(1, redraws (out ()))

[<Fact>]
let ``progress from a tight loop writes a bounded number of lines`` () =
    let term, out = fake true false
    let clock = ManualClock()
    let report = Driver.progressWith clock.Clock 50 term (Progress.bar |> Progress.withStyle Progress.ascii)
    let n = 100000
    for i in 0..n do
        clock.Now <- int64 i / 100L // 1,000 ms in total
        report (float i / float n)
    // one per 50 ms window at most, plus the final line
    Assert.InRange(redraws (out ()), 2, 22)
    Assert.EndsWith("100%\n", out ())

/// A guard the test fires by hand, standing in for Ctrl+C or process exit.
type ManualGuard() =
    member val Restore: unit -> unit = ignore with get, set
    member val Registered = false with get, set
    member val Disposed = false with get, set

    member g.Guard: Driver.Guard =
        fun restore ->
            g.Registered <- true
            g.Restore <- restore

            { new IDisposable with
                member _.Dispose() = g.Disposed <- true }

[<Fact>]
let ``an interrupt while a spinner runs shows the cursor again`` () =
    let term, out = fake true false
    let g = ManualGuard()
    let _ = Driver.startWithGuard (ManualTicker().Ticker) g.Guard term Spinner.line "Working"
    Assert.True g.Registered
    Assert.DoesNotContain(show, out ())
    g.Restore()
    Assert.EndsWith(show, out ())

[<Fact>]
let ``stopping the spinner unregisters the guard`` () =
    let term, _ = fake true false
    let g = ManualGuard()
    let h = Driver.startWithGuard (ManualTicker().Ticker) g.Guard term Spinner.line "Working"
    Driver.succeed h "Done"
    Assert.True g.Disposed

[<Fact>]
let ``a late interrupt after the spinner finished writes nothing`` () =
    let term, out = fake true false
    let g = ManualGuard()
    let h = Driver.startWithGuard (ManualTicker().Ticker) g.Guard term Spinner.line "Working"
    Driver.succeed h "Done"
    let before = out ()
    g.Restore()
    Assert.Equal(before, out ())

[<Fact>]
let ``non-tty never registers the guard`` () =
    let term, _ = fake false false
    let g = ManualGuard()
    let _ = Driver.startWithGuard (ManualTicker().Ticker) g.Guard term Spinner.line "Working"
    Assert.False g.Registered

[<Fact>]
let ``the real guard registers and unregisters without throwing`` () =
    let d = Driver.interruptGuard ignore
    d.Dispose()
