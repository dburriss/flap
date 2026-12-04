module Flap.Progress.Tests.CliTests

open System
open System.Threading
open System.Threading.Tasks
open Xunit
open Flap
open Flap.Console
open Ops.Cli
open Ops.Cli.FetchCli
open Ops.Cli.DeployCli
open Ops.Domain

let private clear = "\r\u001b[2K"
let private hide = "\u001b[?25l"
let private show = "\u001b[?25h"
let private frame n msg = Driver.frameLine 40 (List.item n Spinner.dots.Frames) msg

/// A terminal that records everything written to it.
let private fakeTerm (isTty: bool) =
    let log = ResizeArray<string>()

    let term =
        { Write = fun s -> log.Add s
          Width = fun () -> 40
          IsTty = isTty
          SupportsColour = false
          ColourLevel = NoColour }

    term, (fun () -> String.concat "" log)

/// A ticker the test drives by hand: no timers, no sleeping.
type ManualTicker() =
    member val Callback: unit -> unit = ignore with get, set
    member val Started = false with get, set

    member t.Ticker: Driver.Ticker =
        fun cb ->
            t.Started <- true
            t.Callback <- cb

            { new IDisposable with
                member _.Dispose() = () }

let private typed (line: string option) : Input =
    { IsInteractive = true
      ReadLine = fun () -> line }

let private notInteractive: Input =
    { IsInteractive = false
      ReadLine = fun () -> failwith "must not read" }

let private build tty input =
    let term, out = fakeTerm tty
    let t = ManualTicker()
    let host = ConsolePorts.create t.Ticker term input CancellationToken.None
    host, t, out

// --- Report -> Driver ---

[<Fact>]
let ``report draws a spinner and ends it with a tick`` () =
    let host, t, out = build true notInteractive
    host.Ports.Report(Started "Working")
    t.Callback()
    host.Ports.Report(Finished(true, "Worked"))

    Assert.Equal(
        hide + frame 0 "Working" + frame 1 "Working" + clear + "✔ Worked\n" + show,
        out ()
    )

[<Fact>]
let ``report shows progress in the spinner line`` () =
    let host, t, out = build true notInteractive
    host.Ports.Report(Started "Working")
    host.Ports.Report(Advanced(2, 3))
    t.Callback()
    Assert.EndsWith(frame 1 "Working (2/3)", out ())

[<Fact>]
let ``report ends with a cross when the work failed`` () =
    let host, _, out = build true notInteractive
    host.Ports.Report(Started "Working")
    host.Ports.Report(Finished(false, "Working failed"))
    Assert.EndsWith(clear + "✘ Working failed\n" + show, out ())

[<Fact>]
let ``report on a non-tty prints plain lines and no escapes`` () =
    let host, t, out = build false notInteractive
    host.Ports.Report(Started "Working")
    host.Ports.Report(Advanced(1, 2))
    host.Ports.Report(Finished(true, "Worked"))
    Assert.Equal("Working...\ndone: Worked\n", out ())
    Assert.False t.Started

[<Fact>]
let ``close ends a spinner that is still open and restores the cursor`` () =
    let host, _, out = build true notInteractive
    host.Ports.Report(Started "Working")
    host.Close()
    Assert.EndsWith(clear + "✘ Working: interrupted\n" + show, out ())

[<Fact>]
let ``close does nothing when no spinner is open`` () =
    let host, _, out = build true notInteractive
    host.Close()
    Assert.Equal("", out ())

// --- Ask ---

[<Theory>]
[<InlineData("y")>]
[<InlineData("YES")>]
[<InlineData(" yes ")>]
let ``ask reads a yes`` (typedText: string) =
    task {
        let host, _, _ = build true (typed (Some typedText))
        let! answer = host.Ports.Ask(Confirm "Go?")
        Assert.Equal(Yes, answer)
    }

[<Theory>]
[<InlineData("")>]
[<InlineData("n")>]
[<InlineData("maybe")>]
let ``ask treats anything else as no`` (typedText: string) =
    task {
        let host, _, _ = build true (typed (Some typedText))
        let! answer = host.Ports.Ask(Confirm "Go?")
        Assert.Equal(No, answer)
    }

[<Fact>]
let ``ask gives no answer when the input is closed`` () =
    task {
        let host, _, _ = build true (typed None)
        let! answer = host.Ports.Ask(Confirm "Go?")
        Assert.Equal(NoAnswer, answer)
    }

[<Fact>]
let ``ask without an interactive stdin never reads or writes`` () =
    task {
        let host, _, out = build true notInteractive
        let! answer = host.Ports.Ask(Confirm "Go?")
        Assert.Equal(NoAnswer, answer)
        Assert.Equal("", out ())
    }

[<Fact>]
let ``ask on a non-tty gives no answer even when stdin is a terminal`` () =
    task {
        let host, _, out = build false (typed (Some "y"))
        let! answer = host.Ports.Ask(Confirm "Go?")
        Assert.Equal(NoAnswer, answer)
        Assert.Equal("", out ())
    }

[<Fact>]
let ``ask pauses the spinner: no frame is drawn while the prompt is open`` () =
    task {
        let term, out = fakeTerm true
        let t = ManualTicker()
        let duringPrompt = ResizeArray<string>()

        // The timer fires while the user is typing: the tick must draw nothing.
        let input =
            { IsInteractive = true
              ReadLine =
                fun () ->
                    let before = out ()
                    t.Callback()
                    duringPrompt.Add(before)
                    duringPrompt.Add(out ())
                    Some "y" }

        let host = ConsolePorts.create t.Ticker term input CancellationToken.None
        host.Ports.Report(Started "Working")
        let! answer = host.Ports.Ask(Confirm "Go?")
        t.Callback()

        Assert.Equal(Yes, answer)
        Assert.Equal(duringPrompt[0], duringPrompt[1])

        Assert.Equal(
            hide
            + frame 0 "Working"
            + clear
            + show
            + "? Go? [y/N] "
            + hide
            + frame 1 "Working",
            out ()
        )
    }

[<Fact>]
let ``ask on ctrl+c moves off the prompt line and the spinner still ends with the cursor shown`` () =
    task {
        use cts = new CancellationTokenSource()
        use release = new ManualResetEventSlim(false)
        let term, out = fakeTerm true

        let input =
            { IsInteractive = true
              ReadLine =
                fun () ->
                    release.Wait()
                    None }

        let host = ConsolePorts.create (ManualTicker().Ticker) term input cts.Token
        host.Ports.Report(Started "Working")
        let pending = host.Ports.Ask(Confirm "Go?")
        cts.Cancel()

        let! _ = Assert.ThrowsAnyAsync<OperationCanceledException>(fun () -> pending :> Task)
        host.Ports.Report(Finished(false, "Working cancelled"))
        release.Set()

        Assert.Contains("? Go? [y/N] \n", out ())
        Assert.EndsWith(clear + "✘ Working cancelled\n" + show, out ())
    }

[<Fact>]
let ``assumeYes answers without a terminal and leaves Report alone`` () =
    task {
        let host, _, out = build false notInteractive
        let ports = ConsolePorts.assumeYes host.Ports
        let! answer = ports.Ask(Confirm "Go?")
        ports.Report(Started "Working")
        Assert.Equal(Yes, answer)
        Assert.Equal("Working...\n", out ())
    }

// --- Slices: parse, map, pattern ---

let private parse args =
    match Command.tryParse args Cli.root with
    | Ok m -> m
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``fetch maps defaults`` () =
    match parse [ "fetch" ] with
    | FetchCmd(Ok cmd) ->
        let expected: FetchJobs.Command = { Jobs = 3; DelayMs = 600; FailAt = None }
        Assert.Equal(expected, cmd)
    | _ -> failwith "expected fetch"

[<Fact>]
let ``fetch maps options`` () =
    match parse [ "fetch"; "--jobs"; "5"; "--delay"; "10"; "--fail-at"; "2" ] with
    | FetchCmd(Ok cmd) ->
        let expected: FetchJobs.Command = { Jobs = 5; DelayMs = 10; FailAt = Some 2 }
        Assert.Equal(expected, cmd)
    | _ -> failwith "expected fetch"

[<Fact>]
let ``fetch rejects zero jobs`` () =
    Assert.True(Result.isError (Command.tryParse [ "fetch"; "--jobs"; "0" ] Cli.root))

[<Fact>]
let ``deploy maps the target and the yes flag`` () =
    match parse [ "deploy"; "web"; "--yes" ] with
    | DeployCmd(Ok args) ->
        Assert.Equal("web", args.Command.Target)
        Assert.True args.AssumeYes
    | _ -> failwith "expected deploy"

[<Fact>]
let ``a slice pattern does not match another command`` () =
    match parse [ "deploy"; "web" ] with
    | FetchCmd _ -> failwith "fetch must not match deploy"
    | DeployCmd(Ok args) -> Assert.False args.AssumeYes
    | _ -> failwith "expected deploy"

// --- The mailbox host: Screen (pure) ---

let private rows (screen: Screen) = screen.Rows |> List.map (fun r -> r.Job, r.Status)

[<Fact>]
let ``screen keeps one row per job in the order they started`` () =
    let s =
        Screen.empty
        |> Screen.update "b" (Started "x")
        |> Screen.update "a" (Started "y")
        |> Screen.update "b" (Advanced(1, 2))

    Assert.Equal<(string * Status) list>([ "b", Running; "a", Running ], rows s)

[<Fact>]
let ``screen finishes a row without moving it`` () =
    let s =
        Screen.empty
        |> Screen.update "a" (Started "x")
        |> Screen.update "b" (Started "y")
        |> Screen.update "a" (Finished(true, "done"))

    Assert.Equal<(string * Status) list>([ "a", Succeeded; "b", Running ], rows s)
    Assert.True(Screen.isAnimating s)
    Assert.False(Screen.isAnimating (Screen.update "b" (Finished(false, "no")) s))

[<Fact>]
let ``screen interrupt fails only what is still running`` () =
    let s =
        Screen.empty
        |> Screen.update "a" (Started "x")
        |> Screen.update "b" (Started "y")
        |> Screen.update "a" (Finished(true, "done"))
        |> Screen.interrupt

    Assert.Equal<(string * Status) list>([ "a", Succeeded; "b", Failed ], rows s)

[<Fact>]
let ``repaint draws the rows, then moves up over them the next time`` () =
    let s = Screen.empty |> Screen.update "a" (Started "x")
    let first, s = Screen.repaint 40 false 0 [] s
    Assert.Equal(clear + "⠋ a: x\n", first)
    Assert.Equal(1, s.Drawn)

    let s = Screen.update "b" (Started "y") s
    let second, s = Screen.repaint 40 false 0 [] s
    Assert.Equal("\u001b[1A" + clear + "⠋ a: x\n" + clear + "⠋ b: y\n", second)
    Assert.Equal(2, s.Drawn)

[<Fact>]
let ``repaint replaces a prompt with a log line above the block`` () =
    let s = { (Screen.empty |> Screen.update "a" (Started "x")) with Drawn = 1 }
    let text, s = Screen.repaint 40 false 1 [ "? asked" ] s
    // up over the block (1) and the prompt line (1), log line, then the block again
    Assert.Equal("\u001b[2A" + clear + "? asked\n" + clear + "⠋ a: x\n", text)
    Assert.Equal(1, s.Drawn)

[<Fact>]
let ``repaint truncates rows so they never wrap`` () =
    let s = Screen.empty |> Screen.update "job" (Started(String('x', 100)))
    let text, _ = Screen.repaint 20 false 0 [] s
    Assert.True((text.Replace(clear, "").TrimEnd('\n') |> Flap.Console.Width.display) <= 19)

// --- The mailbox host: LoopPorts. `Close` waits for the loop, so the output is complete after it. ---

/// The loop attaches its ticker when it handles the first report, on its own thread: wait for that.
let private waitForTicker (t: ManualTicker) =
    let deadline = DateTime.UtcNow.AddSeconds 5.0

    while not t.Started && DateTime.UtcNow < deadline do
        Thread.Sleep 1

    Assert.True(t.Started, "the loop never started its ticker")

let private buildLoop tty input =
    let term, out = fakeTerm tty
    let t = ManualTicker()
    let host = LoopPorts.create t.Ticker term input CancellationToken.None
    host, t, out

[<Fact>]
let ``loop draws one line per job and ends with the cursor shown`` () =
    let host, _, out = buildLoop true notInteractive
    let a = host.Jobs.ForJob "a"
    let b = host.Jobs.ForJob "b"
    a.Report(Started "x")
    b.Report(Started "y")
    a.Report(Finished(true, "done"))
    b.Report(Finished(false, "broke"))
    host.Close()

    let o = out ()
    Assert.StartsWith(hide, o)
    Assert.Contains("✔ a: done", o)
    Assert.Contains("✘ b: broke", o)
    Assert.EndsWith(show, o)

[<Fact>]
let ``loop animates every running row on a tick`` () =
    let host, t, out = buildLoop true notInteractive
    host.Jobs.ForJob("a").Report(Started "x")
    host.Jobs.ForJob("b").Report(Started "y")
    waitForTicker t
    t.Callback()
    host.Close()
    Assert.Contains("⠙ a: x", out ())
    Assert.Contains("⠙ b: y", out ())

[<Fact>]
let ``loop on a non-tty prints plain lines, no escapes and no timer`` () =
    let host, t, out = buildLoop false notInteractive
    let a = host.Jobs.ForJob "a"
    a.Report(Started "x")
    a.Report(Advanced(1, 2))
    a.Report(Finished(true, "done"))
    host.Close()
    Assert.Equal("a: x...\ndone: a: done\n", out ())
    Assert.False t.Started

[<Fact>]
let ``loop close is safe to call twice and ends running rows`` () =
    let host, _, out = buildLoop true notInteractive
    host.Jobs.ForJob("a").Report(Started "x")
    host.Close()
    host.Close()
    Assert.Contains("✘ a: interrupted", out ())

[<Fact>]
let ``loop ask without a terminal gives no answer and writes nothing`` () =
    task {
        let host, _, out = buildLoop false (typed (Some "y"))
        let! answer = host.Jobs.ForJob("a").Ask(Confirm "Go?")
        host.Close()
        Assert.Equal(NoAnswer, answer)
        Assert.Equal("", out ())
    }

[<Fact>]
let ``loop ask moves the question above the block and keeps working jobs queued`` () =
    task {
        let term, out = fakeTerm true
        let t = ManualTicker()
        let mutable host = Unchecked.defaultof<LoopHost>
        let mutable atPrompt = ""

        // While the user is typing, another job reports and the timer fires. Neither may be drawn yet.
        let input =
            { IsInteractive = true
              ReadLine =
                fun () ->
                    host.Jobs.ForJob("b").Report(Started "later")
                    t.Callback()
                    Thread.Sleep 50
                    atPrompt <- out ()
                    Some "y" }

        host <- LoopPorts.create t.Ticker term input CancellationToken.None
        host.Jobs.ForJob("a").Report(Started "x")
        let! answer = host.Jobs.ForJob("a").Ask(Confirm "Go?")
        host.Close()

        let o = out ()
        Assert.Equal(Yes, answer)
        // Nothing from job b appeared while the prompt was open ...
        Assert.DoesNotContain("later", atPrompt)
        Assert.EndsWith("? [a] Go? [y/N] ", atPrompt)
        // ... and it is drawn afterwards, below the answered question.
        Assert.True(o.IndexOf("later") > o.IndexOf("[y/N] y"))
        Assert.Contains("\u001b[2A" + clear + "? [a] Go? [y/N] y\n", o)
    }

[<Fact>]
let ``loop asks one question at a time when two jobs ask together`` () =
    task {
        let term, _ = fakeTerm true
        let mutable inFlight = 0
        let mutable maxInFlight = 0
        let order = ResizeArray<string>()

        let input =
            { IsInteractive = true
              ReadLine =
                fun () ->
                    let now = Interlocked.Increment(&inFlight)
                    maxInFlight <- max maxInFlight now
                    Thread.Sleep 30
                    Interlocked.Decrement(&inFlight) |> ignore
                    Some "y" }

        let host = LoopPorts.create (ManualTicker().Ticker) term input CancellationToken.None
        let first = host.Jobs.ForJob("a").Ask(Confirm "one?")
        let second = host.Jobs.ForJob("b").Ask(Confirm "two?")
        let! answers = Task.WhenAll [| first; second |]
        host.Close()

        order.AddRange(answers |> Array.map string)
        Assert.Equal(1, maxInFlight)
        Assert.Equal<string list>([ "Yes"; "Yes" ], List.ofSeq order)
    }

[<Fact>]
let ``loop ask on ctrl+c cancels the task and leaves the screen consistent`` () =
    task {
        use cts = new CancellationTokenSource()
        use release = new ManualResetEventSlim(false)
        let term, out = fakeTerm true

        let input =
            { IsInteractive = true
              ReadLine =
                fun () ->
                    release.Wait()
                    None }

        let host = LoopPorts.create (ManualTicker().Ticker) term input cts.Token
        let job = host.Jobs.ForJob "a"
        job.Report(Started "x")
        let pending = job.Ask(Confirm "Go?")
        Thread.Sleep 50
        cts.Cancel()

        let! _ = Assert.ThrowsAnyAsync<OperationCanceledException>(fun () -> pending :> Task)
        job.Report(Finished(false, "cancelled"))
        host.Close()
        release.Set()

        let o = out ()
        Assert.Contains("(cancelled)", o)
        Assert.EndsWith(show, o)
    }

[<Fact>]
let ``loop assumeYes answers for every job`` () =
    task {
        let host, _, out = buildLoop false notInteractive
        let jobs = LoopPorts.assumeYes host.Jobs
        let! answer = jobs.ForJob("a").Ask(Confirm "Go?")
        host.Close()
        Assert.Equal(Yes, answer)
        Assert.Equal("", out ())
    }

// --- The mailbox slices ---

[<Fact>]
let ``mirror maps defaults and options`` () =
    match parse [ "mirror" ] with
    | MirrorCli.MirrorCmd(Ok cmd) ->
        let expected: MirrorSites.Command = { Sites = 4; DelayMs = 300; FailAt = None }
        Assert.Equal(expected, cmd)
    | _ -> failwith "expected mirror"

    match parse [ "mirror"; "--sites"; "2"; "--fail-at"; "1" ] with
    | MirrorCli.MirrorCmd(Ok cmd) ->
        Assert.Equal(2, cmd.Sites)
        Assert.Equal(Some 1, cmd.FailAt)
    | _ -> failwith "expected mirror"

[<Fact>]
let ``mirror rejects zero sites`` () =
    Assert.True(Result.isError (Command.tryParse [ "mirror"; "--sites"; "0" ] Cli.root))

[<Fact>]
let ``rollout maps the yes flag`` () =
    match parse [ "rollout"; "-y" ] with
    | RolloutCli.RolloutCmd(Ok args) ->
        Assert.True args.AssumeYes
        Assert.Equal(700, args.Command.DelayMs)
    | _ -> failwith "expected rollout"
