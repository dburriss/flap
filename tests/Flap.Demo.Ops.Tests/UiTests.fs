module Flap.Demo.Ops.Tests.UiTests

open System
open System.Threading
open System.Threading.Tasks
open Xunit
open Flap.Console
open Ops.Cli
open Ops.Domain
open Flap.Demo.Ops.Tests.Fakes

// The console-backed ports, on a `Driver.Group` over a fake terminal and a ticker driven by hand.

let private build tty input =
    let term, out = fakeTerm tty NoColour
    let t = ManualTicker()
    let ui = buildUi term t input
    ui, t, out

let private noToken = CancellationToken.None

// --- Report -> Group ---

[<Fact>]
let ``report draws a spinner row and ends it with a tick`` () =
    let ui, t, out = build true notInteractive
    let ports = Ui.ports ui noToken
    ports.Report(Started "Working")
    t.Callback()
    ports.Report(Finished(true, "Worked"))
    ui.Close()

    let o = out ()
    Assert.StartsWith(hide, o)
    Assert.Contains("⠋ Working", o)
    Assert.Contains("⠙ Working", o)
    Assert.Contains("✔ Worked", o)
    Assert.EndsWith(show, o)

[<Fact>]
let ``report shows progress in the row`` () =
    let ui, _, out = build true notInteractive
    let ports = Ui.ports ui noToken
    ports.Report(Started "Working")
    ports.Report(Advanced(2, 3))
    Assert.Contains("Working (2/3)", out ())

[<Fact>]
let ``report ends with a cross when the work failed`` () =
    let ui, _, out = build true notInteractive
    let ports = Ui.ports ui noToken
    ports.Report(Started "Working")
    ports.Report(Finished(false, "Working failed"))
    Assert.Contains("✘ Working failed", out ())

[<Fact>]
let ``report on a non-tty prints plain lines and no escapes`` () =
    let ui, t, out = build false notInteractive
    let ports = Ui.ports ui noToken
    ports.Report(Started "Working")
    ports.Report(Advanced(1, 2))
    ports.Report(Finished(true, "Worked"))
    ui.Close()
    Assert.Equal("Working...\ndone: Worked\n", out ())
    Assert.False t.Started

[<Fact>]
let ``nothing is written until something is reported`` () =
    let ui, t, out = build true notInteractive
    ui.Close()
    Assert.Equal("", out ())
    Assert.False t.Started

// --- Several jobs: one row each ---

[<Fact>]
let ``jobs get one row each, named after the job`` () =
    let ui, _, out = build true notInteractive
    let jobs = Ui.jobs ui noToken
    jobs.ForJob("a").Report(Started "x")
    jobs.ForJob("b").Report(Started "y")
    jobs.ForJob("a").Report(Finished(true, "done"))
    jobs.ForJob("b").Report(Finished(false, "broke"))
    ui.Close()

    let o = out ()
    Assert.Contains("✔ a: done", o)
    Assert.Contains("✘ b: broke", o)
    Assert.EndsWith(show, o)

[<Fact>]
let ``a job that starts again gets a new row`` () =
    let ui, _, out = build false notInteractive
    let a = (Ui.jobs ui noToken).ForJob "a"
    a.Report(Started "building")
    a.Report(Finished(true, "building"))
    a.Report(Started "starting")
    a.Report(Finished(true, "starting"))
    Assert.Equal("a: building...\ndone: a: building\na: starting...\ndone: a: starting\n", out ())

[<Fact>]
let ``jobs on a non-tty print plain lines, no escapes and no timer`` () =
    let ui, t, out = build false notInteractive
    let a = (Ui.jobs ui noToken).ForJob "a"
    a.Report(Started "x")
    a.Report(Advanced(1, 2))
    a.Report(Finished(true, "done"))
    Assert.Equal("a: x...\ndone: a: done\n", out ())
    Assert.False t.Started

[<Fact>]
let ``a finish with no row open is shown as a row of its own`` () =
    let ui, _, out = build false notInteractive
    (Ui.jobs ui noToken).ForJob("a").Report(Finished(false, "refused"))
    Assert.Equal("a: refused...\nfailed: a: refused\n", out ())

// --- Close ---

[<Fact>]
let ``close ends a row that is still open and restores the cursor`` () =
    let ui, _, out = build true notInteractive
    (Ui.ports ui noToken).Report(Started "Working")
    ui.Close()
    let o = out ()
    Assert.Contains("✘ Working: interrupted", o)
    Assert.EndsWith(show, o)

[<Fact>]
let ``close is safe to call twice`` () =
    let ui, _, out = build true notInteractive
    (Ui.ports ui noToken).Report(Started "Working")
    ui.Close()
    let once = out ()
    ui.Close()
    Assert.Equal(once, out ())

[<Fact>]
let ``session closes the display when the use case throws`` () =
    task {
        let ui, _, out = build true notInteractive
        (Ui.ports ui noToken).Report(Started "Working")

        let! _ = Assert.ThrowsAsync<InvalidOperationException>(fun () ->
                     Ui.session ui (fun () -> Task.FromException<int>(InvalidOperationException "boom")) :> Task)

        Assert.EndsWith(show, out ())
    }

// --- Ask ---

[<Theory>]
[<InlineData("y")>]
[<InlineData("YES")>]
[<InlineData(" yes ")>]
let ``ask reads a yes`` (typedText: string) =
    task {
        let ui, _, _ = build true (typed (Some typedText))
        let! answer = (Ui.ports ui noToken).Ask(Confirm "Go?")
        Assert.Equal(Yes, answer)
    }

[<Theory>]
[<InlineData("")>]
[<InlineData("n")>]
[<InlineData("maybe")>]
let ``ask treats anything else as no`` (typedText: string) =
    task {
        let ui, _, _ = build true (typed (Some typedText))
        let! answer = (Ui.ports ui noToken).Ask(Confirm "Go?")
        Assert.Equal(No, answer)
    }

[<Fact>]
let ``ask gives no answer when the input is closed`` () =
    task {
        let ui, _, _ = build true (typed None)
        let! answer = (Ui.ports ui noToken).Ask(Confirm "Go?")
        Assert.Equal(NoAnswer, answer)
    }

[<Fact>]
let ``ask without an interactive stdin never reads or writes`` () =
    task {
        let ui, _, out = build true notInteractive
        let! answer = (Ui.ports ui noToken).Ask(Confirm "Go?")
        Assert.Equal(NoAnswer, answer)
        Assert.Equal("", out ())
    }

[<Fact>]
let ``ask on a non-tty gives no answer even when stdin is a terminal`` () =
    task {
        let ui, _, out = build false (typed (Some "y"))
        let! answer = (Ui.ports ui noToken).Ask(Confirm "Go?")
        Assert.Equal(NoAnswer, answer)
        Assert.Equal("", out ())
    }

[<Fact>]
let ``ask moves the prompt off the block, shows the cursor and draws the block again after`` () =
    task {
        let ui, _, out = build true (typed (Some "y"))
        let ports = Ui.ports ui noToken
        ports.Report(Started "Working")
        let! answer = ports.Ask(Confirm "Go?")
        Assert.Equal(Yes, answer)

        let o = out ()
        // the block is cleared and the cursor shown for the prompt ...
        Assert.Contains(show + "? Go? [y/N] ", o)
        // ... and hidden again, with the block drawn after the question, once it is answered
        let prompt = o.IndexOf "? Go? [y/N] "
        let after = o.Substring prompt
        Assert.True(after.IndexOf hide > 0)
        Assert.True(after.IndexOf "Working" > after.IndexOf hide)
    }

[<Fact>]
let ``ask names the job that asks`` () =
    task {
        let ui, _, out = build true (typed (Some "y"))
        let! _ = (Ui.jobs ui noToken).ForJob("api").Ask(Confirm "Go?")
        Assert.Contains("? [api] Go? [y/N] ", out ())
    }

[<Fact>]
let ``a tick during a prompt draws nothing until it is answered`` () =
    task {
        let term, out = fakeTerm true NoColour
        let t = ManualTicker()
        let duringPrompt = ResizeArray<string>()
        let mutable tick: Task = Task.CompletedTask

        // The timer fires on its own thread while the user is typing: it waits for the group's lock.
        let input =
            { IsInteractive = true
              ReadLine =
                fun () ->
                    let before = out ()
                    tick <- Task.Run(fun () -> t.Callback())
                    Thread.Sleep 50
                    duringPrompt.Add before
                    duringPrompt.Add(out ())
                    Some "y" }

        let ui = buildUi term t input
        let ports = Ui.ports ui noToken
        ports.Report(Started "Working")
        let! answer = ports.Ask(Confirm "Go?")
        do! tick

        Assert.Equal(Yes, answer)
        Assert.Equal(duringPrompt[0], duringPrompt[1])
    }

[<Fact>]
let ``questions from two jobs are asked one at a time`` () =
    task {
        let term, _ = fakeTerm true NoColour
        let mutable inFlight = 0
        let mutable maxInFlight = 0

        let input =
            { IsInteractive = true
              ReadLine =
                fun () ->
                    let now = Interlocked.Increment(&inFlight)
                    maxInFlight <- max maxInFlight now
                    Thread.Sleep 30
                    Interlocked.Decrement(&inFlight) |> ignore
                    Some "y" }

        let ui = buildUi term (ManualTicker()) input
        let jobs = Ui.jobs ui noToken
        let first = jobs.ForJob("a").Ask(Confirm "one?")
        let second = jobs.ForJob("b").Ask(Confirm "two?")
        let! answers = Task.WhenAll [| first; second |]

        Assert.Equal(1, maxInFlight)
        Assert.Equal<Answer[]>([| Yes; Yes |], answers)
    }

[<Fact>]
let ``ask on ctrl+c cancels the task, moves off the prompt line and the cursor is shown`` () =
    task {
        use cts = new CancellationTokenSource()
        use release = new ManualResetEventSlim(false)
        let term, out = fakeTerm true NoColour

        let input =
            { IsInteractive = true
              ReadLine =
                fun () ->
                    release.Wait()
                    None }

        let ui = buildUi term (ManualTicker()) input
        let ports = Ui.ports ui cts.Token
        ports.Report(Started "Working")
        let pending = ports.Ask(Confirm "Go?")
        Thread.Sleep 50
        cts.Cancel()

        let! _ = Assert.ThrowsAnyAsync<OperationCanceledException>(fun () -> pending :> Task)
        ports.Report(Finished(false, "Working cancelled"))
        ui.Close()
        release.Set()

        let o = out ()
        Assert.Contains("? Go? [y/N] \n", o)
        Assert.Contains("✘ Working cancelled", o)
        Assert.EndsWith(show, o)
    }

[<Fact>]
let ``a question that waited behind another when ctrl+c came is not asked`` () =
    task {
        use cts = new CancellationTokenSource()
        use release = new ManualResetEventSlim(false)
        let term, out = fakeTerm true NoColour
        let reads = ref 0

        let input =
            { IsInteractive = true
              ReadLine =
                fun () ->
                    Interlocked.Increment reads |> ignore
                    release.Wait()
                    Some "y" }

        let ui = buildUi term (ManualTicker()) input
        let jobs = Ui.jobs ui cts.Token
        let first = jobs.ForJob("a").Ask(Confirm "one?")
        // wait until the first is reading (it holds the lock), however slow the machine is
        Assert.True(SpinWait.SpinUntil((fun () -> reads.Value = 1), 5000))
        // the second waits for the group's lock, which the first holds while it reads
        let second = jobs.ForJob("b").Ask(Confirm "two?")
        Thread.Sleep 50
        cts.Cancel()
        release.Set()

        let! _ = Assert.ThrowsAnyAsync<OperationCanceledException>(fun () -> first :> Task)
        let! _ = Assert.ThrowsAnyAsync<OperationCanceledException>(fun () -> second :> Task)
        Assert.Equal(1, reads.Value)
        Assert.DoesNotContain("two?", out ())
    }

// --- --yes ---

[<Fact>]
let ``assumeYes answers without a terminal and leaves Report alone`` () =
    task {
        let ui, _, out = build false notInteractive
        let ports = Ui.assumeYes (Ui.ports ui noToken)
        let! answer = ports.Ask(Confirm "Go?")
        ports.Report(Started "Working")
        Assert.Equal(Yes, answer)
        Assert.Equal("Working...\n", out ())
    }

[<Fact>]
let ``assumeYesJobs answers for every job`` () =
    task {
        let ui, _, out = build false notInteractive
        let jobs = Ui.assumeYesJobs (Ui.jobs ui noToken)
        let! answer = jobs.ForJob("a").Ask(Confirm "Go?")
        Assert.Equal(Yes, answer)
        Assert.Equal("", out ())
    }
