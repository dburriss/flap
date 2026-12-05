module Flap.Tests.AsyncHandlerTests

open System
open System.Threading
open System.Threading.Tasks
open Xunit
open Flap

/// A fake Ctrl+C: `Press` calls every subscriber, `Subscribers` says how many are listening, `Exits` records `Exit`.
type FakeInterrupt() =
    let handlers = System.Collections.Generic.List<unit -> unit>()
    member val Exits = System.Collections.Generic.List<int>()
    member _.Subscribers = handlers.Count
    member _.Press() = handlers.ToArray() |> Array.iter (fun f -> f ())
    member this.Io(out: Text.StringBuilder, err: Text.StringBuilder) : RunIo =
        { Env = fun _ -> None
          Out = fun s -> out.Append s |> ignore
          Err = fun s -> err.Append s |> ignore
          OutTty = false
          ErrTty = false
          OnInterrupt =
            fun f ->
                handlers.Add f
                fun () -> handlers.Remove f |> ignore
          Exit = fun c -> this.Exits.Add c }

let wait (t: Task<'a>) : 'a =
    Assert.True(t.Wait 5000, "the run did not finish")
    t.Result

let started () = TaskCompletionSource<unit>(TaskCreationOptions.RunContinuationsAsynchronously)

let app (build: Command -> Command) = Command.create "app" |> build

[<Fact>]
let ``handlerTask: the task result is the exit code`` () =
    let cmd = app (Command.handlerTask (fun ctx -> task { ctx.Out "hi\n"; return 4 }))
    let out, err = Text.StringBuilder(), Text.StringBuilder()
    let code = Command.runTaskWith (FakeInterrupt().Io(out, err)) [] cmd |> wait
    Assert.Equal(4, code)
    Assert.Equal("hi\n", out.ToString())

[<Fact>]
let ``handlerAsync: the async result is the exit code`` () =
    let cmd = app (Command.handlerAsync (fun _ -> async { do! Async.Sleep 1
                                                          return 6 }))
    let code = Command.runAsyncWith (FakeInterrupt().Io(Text.StringBuilder(), Text.StringBuilder())) [] cmd |> Async.RunSynchronously
    Assert.Equal(6, code)

[<Fact>]
let ``handlerTaskResult and handlerAsyncResult: an Error prints and exits with its code`` () =
    let fail = Error(HandlerError.fail "no" |> HandlerError.withCode 9)
    for build in
        [ Command.handlerTaskResult (fun _ -> Task.FromResult fail)
          Command.handlerAsyncResult (fun _ -> async { return fail }) ] do
        let out, err = Text.StringBuilder(), Text.StringBuilder()
        let code = Command.runTaskWith (FakeInterrupt().Io(out, err)) [] (app build) |> wait
        Assert.Equal(9, code)
        Assert.Equal("error: no\n", err.ToString())

[<Fact>]
let ``an exception in a task handler is an error with exit code 1`` () =
    let cmd = app (Command.handlerTask (fun _ ->
        task {
            if true then failwith "kaput"
            return 0
        }))
    let out, err = Text.StringBuilder(), Text.StringBuilder()
    let code = Command.runTaskWith (FakeInterrupt().Io(out, err)) [] cmd |> wait
    Assert.Equal(1, code)
    Assert.Equal("error: kaput\n", err.ToString())

[<Fact>]
let ``runWith: waits for a task handler`` () =
    let cmd = app (Command.handlerTask (fun _ -> task { do! Task.Delay 5
                                                        return 3 }))
    Assert.Equal(3, Command.runWith (FakeInterrupt().Io(Text.StringBuilder(), Text.StringBuilder())) [] cmd)

[<Fact>]
let ``the first Ctrl+C cancels the token and the run ends with 130`` () =
    let running = started ()
    let cmd =
        app (Command.handlerTask (fun ctx ->
            task {
                running.SetResult()
                do! Task.Delay(Timeout.Infinite, ctx.Cancel)
                return 0
            }))
    let fake = FakeInterrupt()
    let run = Command.runTaskWith (fake.Io(Text.StringBuilder(), Text.StringBuilder())) [] cmd
    wait running.Task
    Assert.Equal(1, fake.Subscribers)
    fake.Press()
    Assert.Equal(130, wait run)
    Assert.Empty fake.Exits
    Assert.Equal(0, fake.Subscribers)

[<Fact>]
let ``an async handler is cancelled by the first Ctrl+C`` () =
    let running = started ()
    let cmd =
        app (Command.handlerAsync (fun _ ->
            async {
                running.SetResult()
                do! Async.Sleep Timeout.Infinite
                return 0
            }))
    let fake = FakeInterrupt()
    let run = Command.runTaskWith (fake.Io(Text.StringBuilder(), Text.StringBuilder())) [] cmd
    wait running.Task
    fake.Press()
    Assert.Equal(130, wait run)

[<Fact>]
let ``a handler that finishes after cancellation keeps its own exit code`` () =
    let running = started ()
    let cmd =
        app (Command.handlerTask (fun ctx ->
            task {
                running.SetResult()
                try
                    do! Task.Delay(Timeout.Infinite, ctx.Cancel)
                with :? OperationCanceledException -> ()
                return 5
            }))
    let fake = FakeInterrupt()
    let run = Command.runTaskWith (fake.Io(Text.StringBuilder(), Text.StringBuilder())) [] cmd
    wait running.Task
    fake.Press()
    Assert.Equal(5, wait run)

[<Fact>]
let ``the second Ctrl+C exits at once with 130`` () =
    let running = started ()
    let release = started ()
    let cmd =
        app (Command.handlerTask (fun ctx ->
            task {
                running.SetResult()
                do! release.Task // ignores the token: stuck until released
                return ctx.Cancel.IsCancellationRequested |> function true -> 2 | false -> 0
            }))
    let fake = FakeInterrupt()
    let run = Command.runTaskWith (fake.Io(Text.StringBuilder(), Text.StringBuilder())) [] cmd
    wait running.Task
    fake.Press()
    Assert.Empty fake.Exits
    fake.Press()
    Assert.Equal<int list>([ 130 ], List.ofSeq fake.Exits)
    release.SetResult()
    Assert.Equal(2, wait run)

[<Fact>]
let ``a sync handler never subscribes to Ctrl+C and its token is never cancelled`` () =
    let fake = FakeInterrupt()
    let seen = ref -1
    let cmd =
        app (Command.handler (fun ctx ->
            seen.Value <- fake.Subscribers
            if ctx.Cancel.IsCancellationRequested then 1 else 0))
    Assert.Equal(0, Command.runWith (fake.Io(Text.StringBuilder(), Text.StringBuilder())) [] cmd)
    Assert.Equal(0, seen.Value)

[<Fact>]
let ``tryRun picks a task handler without running it`` () =
    let ran = ref false
    let cmd = app (Command.handlerTask (fun _ -> task { ran.Value <- true; return 0 }))
    match Command.tryRun [] cmd with
    | Ok inv ->
        Assert.True(match inv.Handler with Some(TaskHandler _) -> true | _ -> false)
        Assert.False ran.Value
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``help is printed by runTaskWith without subscribing`` () =
    let fake = FakeInterrupt()
    let out = Text.StringBuilder()
    let cmd = app (Command.handlerTask (fun _ -> task { return 0 }))
    let code = Command.runTaskWith (fake.Io(out, Text.StringBuilder())) [ "--help" ] cmd |> wait
    Assert.Equal(0, code)
    Assert.Contains("Usage: app", out.ToString())
