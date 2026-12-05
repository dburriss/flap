module Flap.Tests.MiddlewareTests

open System
open System.Threading
open System.Threading.Tasks
open Xunit
open Flap
open Flap.Tests.HandlerTests

let log = ResizeArray<string>()

/// A middleware that records entering and leaving, and passes the exit code through.
let tracing (name: string) =
    Command.middleware (fun ctx next ->
        log.Add(name + ":in")
        let code = next ctx
        log.Add(name + ":out " + string code)
        code)

let leaf name code =
    Command.create name
    |> Command.handler (fun _ ->
        log.Add(name + ":handler")
        code)

let runLogged argv cmd =
    log.Clear()
    let code, out, err = run argv cmd
    code, out, err, List.ofSeq log

[<Fact>]
let ``middleware runs outermost first and unwinds in reverse`` () =
    let app =
        Command.create "app"
        |> tracing "root"
        |> Command.subcommand (leaf "sub" 5 |> tracing "sub1" |> tracing "sub2")
    let code, _, _, events = runLogged [ "sub" ] app
    Assert.Equal(5, code)
    Assert.Equal<string list>(
        [ "root:in"; "sub1:in"; "sub2:in"; "sub:handler"; "sub2:out 5"; "sub1:out 5"; "root:out 5" ],
        events
    )

[<Fact>]
let ``persistent middleware wraps the handlers of nested subcommands`` () =
    let app =
        Command.create "app"
        |> tracing "root"
        |> Command.subcommand (Command.create "remote" |> tracing "remote" |> Command.subcommand (leaf "add" 0))
    let _, _, _, events = runLogged [ "remote"; "add" ] app
    Assert.Equal<string list>(
        [ "root:in"; "remote:in"; "add:handler"; "remote:out 0"; "root:out 0" ],
        events
    )

[<Fact>]
let ``middlewareHere wraps only the command's own handler`` () =
    let here =
        Command.middlewareHere (fun ctx next ->
            log.Add "here:in"
            next ctx)
    let app =
        Command.create "app"
        |> here
        |> Command.handler (fun _ ->
            log.Add "root:handler"
            0)
        |> Command.subcommand (leaf "sub" 0)
    let _, _, _, own = runLogged [] app
    Assert.Equal<string list>([ "here:in"; "root:handler" ], own)
    let _, _, _, sub = runLogged [ "sub" ] app
    Assert.Equal<string list>([ "sub:handler" ], sub)

[<Fact>]
let ``middleware can short-circuit with its own exit code`` () =
    let app =
        Command.create "app"
        |> Command.middleware (fun _ _ ->
            log.Add "gate"
            42)
        |> Command.subcommand (leaf "sub" 0)
    let code, _, _, events = runLogged [ "sub" ] app
    Assert.Equal(42, code)
    Assert.Equal<string list>([ "gate" ], events)

[<Fact>]
let ``middleware can change the exit code`` () =
    let app =
        Command.create "app"
        |> Command.middleware (fun ctx next -> if next ctx = 0 then 0 else 99)
        |> Command.subcommand (leaf "sub" 3)
    Assert.Equal(99, (let c, _, _ = run [ "sub" ] app in c))

[<Fact>]
let ``middleware sees the context of the leaf and its globals`` () =
    let seen = ref ""
    let app =
        Command.create "app"
        |> Command.arg verbose
        |> Command.middleware (fun ctx next ->
            seen.Value <- String.concat "/" ctx.Path + (if Context.flag "verbose" ctx then " verbose" else "")
            next ctx)
        |> Command.subcommand (leaf "sub" 0)
    run [ "-v"; "sub" ] app |> ignore
    Assert.Equal("sub verbose", seen.Value)

[<Fact>]
let ``cleanup in a middleware runs when the handler fails with an error`` () =
    let cleaned = ref false
    let app =
        Command.create "app"
        |> Command.middleware (fun ctx next ->
            try
                next ctx
            finally
                cleaned.Value <- true)
        |> Command.handlerResult (fun _ -> Error(HandlerError.fail "bad" |> HandlerError.withCode 4))
    let code, _, err = run [] app
    Assert.Equal(4, code)
    Assert.Equal("error: bad\n", err)
    Assert.True cleaned.Value

[<Fact>]
let ``the middleware sees a handler error as an exit code after it was printed`` () =
    let seen = ref -1
    let app =
        Command.create "app"
        |> Command.after (fun _ code ->
            seen.Value <- code
            code)
        |> Command.handlerResult (fun _ -> Error(HandlerError.fail "bad" |> HandlerError.withCode 4))
    let code, _, err = run [] app
    Assert.Equal(4, code)
    Assert.Equal(4, seen.Value)
    Assert.Equal("error: bad\n", err)

[<Fact>]
let ``an exception in a middleware is an error with exit code 1`` () =
    let app =
        Command.create "app"
        |> Command.middleware (fun _ _ -> failwith "mw broke")
        |> Command.handler (fun _ -> 0)
    let code, _, err = run [] app
    Assert.Equal(1, code)
    Assert.Equal("error: mw broke\n", err)

[<Fact>]
let ``before runs first, after gets the exit code and can change it`` () =
    let app =
        Command.create "app"
        |> Command.before (fun _ ->
            log.Add "before"
            Ok())
        |> Command.after (fun _ code ->
            log.Add("after " + string code)
            code + 1)
        |> Command.handler (fun _ ->
            log.Add "handler"
            2)
    let code, _, _, events = runLogged [] app
    Assert.Equal(3, code)
    Assert.Equal<string list>([ "before"; "handler"; "after 2" ], events)

[<Fact>]
let ``a failing before stops the run: error printed, handler and after do not run`` () =
    let app =
        Command.create "app"
        |> Command.before (fun _ -> Error(HandlerError.fail "not logged in" |> HandlerError.withTip "run app login" |> HandlerError.withCode 77))
        |> Command.after (fun _ code ->
            log.Add "after"
            code)
        |> Command.handler (fun _ ->
            log.Add "handler"
            0)
    let code, out, err, events = runLogged [] app
    Assert.Equal(77, code)
    Assert.Equal("", out)
    Assert.Equal("error: not logged in\n\n  tip: run app login\n", err)
    Assert.Empty events

[<Fact>]
let ``before in the root applies to every subcommand`` () =
    let app =
        Command.create "app"
        |> Command.arg verbose
        |> Command.before (fun ctx ->
            log.Add("log level " + (if Context.flag "verbose" ctx then "debug" else "info"))
            Ok())
        |> Command.subcommand (leaf "a" 0)
        |> Command.subcommand (leaf "b" 0)
    let _, _, _, a = runLogged [ "-v"; "a" ] app
    Assert.Equal<string list>([ "log level debug"; "a:handler" ], a)
    let _, _, _, b = runLogged [ "b" ] app
    Assert.Equal<string list>([ "log level info"; "b:handler" ], b)

[<Fact>]
let ``middleware does not run for help, version, usage errors or a missing handler`` () =
    let app =
        (Command.create "app"
         |> Command.version "1.0"
         |> Command.middleware (fun ctx next ->
             log.Add "mw"
             next ctx)
         |> Command.subcommand (leaf "sub" 0)
         |> Command.subcommand (Command.create "bare"))
    for argv in [ [ "--help" ]; [ "--version" ]; [ "nope" ]; [ "bare" ] ] do
        let _, _, _, events = runLogged argv app
        Assert.Empty events

[<Fact>]
let ``tryRun lists the middleware that would wrap the handler, outermost first`` () =
    let app =
        Command.create "app"
        |> tracing "root"
        |> Command.middlewareHere (fun ctx next -> next ctx)
        |> Command.subcommand (Command.create "sub" |> tracing "sub" |> Command.handler (fun _ -> 0))
    match Command.tryRun [ "sub" ] app with
    | Ok inv -> Assert.Equal(2, inv.Middleware.Length) // root persistent + sub's own; root's `Here` is excluded
    | Error e -> failwith (ParseError.render e)

// ---- with Task and Async handlers ----

[<Fact>]
let ``hooks and sync middleware wrap a task handler`` () =
    let app =
        Command.create "app"
        |> tracing "sync"
        |> Command.before (fun _ ->
            log.Add "before"
            Ok())
        |> Command.handlerTask (fun _ ->
            task {
                do! Task.Delay 1
                log.Add "handler"
                return 8
            })
    let code, _, _, events = runLogged [] app
    Assert.Equal(8, code)
    Assert.Equal<string list>([ "sync:in"; "before"; "handler"; "sync:out 8" ], events)

[<Fact>]
let ``task and async middleware wrap handlers in order`` () =
    let app =
        Command.create "app"
        |> Command.middlewareTask (fun ctx next ->
            task {
                log.Add "task:in"
                let! code = next ctx
                log.Add "task:out"
                return code
            })
        |> Command.middlewareAsync (fun ctx next ->
            async {
                log.Add "async:in"
                let! code = next ctx
                log.Add "async:out"
                return code + 1
            })
        |> Command.handlerAsync (fun _ -> async { return 1 })
    let code, _, _, events = runLogged [] app
    Assert.Equal(2, code)
    Assert.Equal<string list>([ "task:in"; "async:in"; "async:out"; "task:out" ], events)

[<Fact>]
let ``a task middleware around a sync handler works`` () =
    let app =
        Command.create "app"
        |> Command.middlewareTask (fun ctx next -> task { return! next ctx })
        |> Command.handler (fun _ -> 6)
    Assert.Equal(6, (let c, _, _ = run [] app in c))

[<Fact>]
let ``Ctrl+C cancels through async middleware to the handler`` () =
    let running = TaskCompletionSource<unit>(TaskCreationOptions.RunContinuationsAsynchronously)
    let app =
        Command.create "app"
        |> Command.middlewareAsync (fun ctx next -> next ctx)
        |> Command.handlerTask (fun ctx ->
            task {
                running.SetResult()
                do! Task.Delay(Timeout.Infinite, ctx.Cancel)
                return 0
            })
    let fake = Flap.Tests.AsyncHandlerTests.FakeInterrupt()
    let t = Command.runTaskWith (fake.Io(Text.StringBuilder(), Text.StringBuilder())) [] app
    Assert.True(running.Task.Wait 5000)
    fake.Press()
    Assert.Equal(130, Flap.Tests.AsyncHandlerTests.wait t)
