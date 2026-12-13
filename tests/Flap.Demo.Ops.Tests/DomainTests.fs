module Flap.Demo.Ops.Tests.DomainTests

open System.Collections.Generic
open System.Threading
open System.Threading.Tasks
open Xunit
open Ops.Domain

type Event =
    | Reported of Progress
    | Asked of Question

/// Fake ports: every `Report` and `Ask` goes into one ordered log, and the answers are scripted.
/// No timers and no terminal.
type Script(answers: Answer list) =
    let log = ResizeArray<Event>()
    let queue = Queue<Answer>(answers)

    member _.Log = List.ofSeq log

    member _.Ports: Ports =
        { Report = fun p -> log.Add(Reported p)

          Ask =
            fun q ->
                log.Add(Asked q)
                Task.FromResult(queue.Dequeue()) }

let private fetch jobs failAt : FetchJobs.Command =
    { Jobs = jobs
      DelayMs = 0
      FailAt = failAt }

let private deploy: DeployApp.Command = { Target = "app"; DelayMs = 0 }

[<Fact>]
let ``fetch reports start, each job, then finish`` () =
    task {
        let s = Script []
        let! result = FetchJobs.handle s.Ports CancellationToken.None (fetch 3 None)

        Assert.Equal(Ok [ "source-1"; "source-2"; "source-3" ], result)

        Assert.Equal<Event list>(
            [ Reported(Started "Fetching 3 sources")
              Reported(Advanced(1, 3))
              Reported(Advanced(2, 3))
              Reported(Advanced(3, 3))
              Reported(Finished(true, "Fetching 3 sources")) ],
            s.Log
        )
    }

[<Fact>]
let ``fetch stops at the failing job and finishes with a cross`` () =
    task {
        let s = Script []
        let! result = FetchJobs.handle s.Ports CancellationToken.None (fetch 3 (Some 2))

        Assert.Equal(Error(JobFailed 2), result)

        Assert.Equal<Event list>(
            [ Reported(Started "Fetching 3 sources")
              Reported(Advanced(1, 3))
              Reported(Finished(false, "Fetching 3 sources failed")) ],
            s.Log
        )
    }

[<Fact>]
let ``fetch reports a cancelled run as a cross`` () =
    task {
        use cts = new CancellationTokenSource()
        cts.Cancel()
        let s = Script []
        let! result = FetchJobs.handle s.Ports cts.Token (fetch 3 None)

        Assert.Equal(Error Cancelled, result)

        Assert.Equal<Event list>(
            [ Reported(Started "Fetching 3 sources")
              Reported(Finished(false, "Fetching 3 sources cancelled")) ],
            s.Log
        )
    }

[<Fact>]
let ``deploy asks between the build and the deploy`` () =
    task {
        let s = Script [ Yes ]
        let! result = DeployApp.handle s.Ports CancellationToken.None deploy

        Assert.Equal(Ok [ "app" ], result)

        Assert.Equal<Event list>(
            [ Reported(Started "Building app")
              Reported(Finished(true, "Building app"))
              Asked(Confirm "Deploy app to production?")
              Reported(Started "Deploying app")
              Reported(Finished(true, "Deploying app")) ],
            s.Log
        )
    }

[<Fact>]
let ``deploy stops when the answer is no`` () =
    task {
        let s = Script [ No ]
        let! result = DeployApp.handle s.Ports CancellationToken.None deploy

        Assert.Equal(Error Declined, result)

        Assert.Equal<Event list>(
            [ Reported(Started "Building app")
              Reported(Finished(true, "Building app"))
              Asked(Confirm "Deploy app to production?") ],
            s.Log
        )
    }

[<Fact>]
let ``deploy does not guess when nobody can answer`` () =
    task {
        let s = Script [ NoAnswer ]
        let! result = DeployApp.handle s.Ports CancellationToken.None deploy

        Assert.Equal(Error(Unanswered(Confirm "Deploy app to production?")), result)
        Assert.DoesNotContain(Reported(Started "Deploying app"), s.Log)
    }

[<Fact>]
let ``deploy treats a cancelled prompt as cancelled`` () =
    task {
        let ports =
            { Report = ignore
              Ask = fun _ -> Task.FromCanceled<Answer>(new CancellationToken(true)) }

        let! result = DeployApp.handle ports CancellationToken.None deploy

        Assert.Equal(Error Cancelled, result)
    }

// --- Concurrent jobs: one Script per job, so each job's log is asserted on its own ---

/// Fake concurrent ports. Jobs run side by side, so only the order *within* a job is asserted.
type JobScripts(answers: (string * Answer) list) =
    let scripts = System.Collections.Concurrent.ConcurrentDictionary<string, Script>()

    member _.Log(job: string) : Event list =
        match scripts.TryGetValue job with
        | true, s -> s.Log
        | _ -> []

    member _.Jobs = scripts.Keys |> Seq.sort |> List.ofSeq

    member _.Ports: ConcurrentPorts =
        { ForJob =
            fun job ->
                let mine = answers |> List.filter (fun (j, _) -> j = job) |> List.map snd
                scripts.GetOrAdd(job, fun _ -> Script mine).Ports }

[<Fact>]
let ``mirror gives every site its own ports and its own progress`` () =
    task {
        let jobs = JobScripts []

        let! result =
            MirrorSites.handle jobs.Ports CancellationToken.None { Sites = 2; DelayMs = 0; FailAt = None }

        Assert.Equal(Ok [ "site-1"; "site-2" ], result)
        Assert.Equal<string list>([ "site-1"; "site-2" ], jobs.Jobs)

        for site in [ "site-1"; "site-2" ] do
            Assert.Equal<Event list>(
                [ Reported(Started "mirroring")
                  Reported(Advanced(1, 3))
                  Reported(Advanced(2, 3))
                  Reported(Advanced(3, 3))
                  Reported(Finished(true, "mirroring")) ],
                jobs.Log site
            )
    }

[<Fact>]
let ``mirror lets the other sites finish when one fails`` () =
    task {
        let jobs = JobScripts []

        let! result =
            MirrorSites.handle jobs.Ports CancellationToken.None { Sites = 3; DelayMs = 0; FailAt = Some 2 }

        Assert.Equal(Error(JobFailed 2), result)
        Assert.Equal(Reported(Finished(false, "mirroring failed")), List.last (jobs.Log "site-2"))
        Assert.Equal(Reported(Finished(true, "mirroring")), List.last (jobs.Log "site-1"))
        Assert.Equal(Reported(Finished(true, "mirroring")), List.last (jobs.Log "site-3"))
    }

[<Fact>]
let ``rollout asks only the services that need a migration`` () =
    task {
        let jobs = JobScripts [ "api", Yes; "worker", Yes ]
        let! result = RolloutServices.handle jobs.Ports CancellationToken.None { DelayMs = 0 }

        Assert.Equal(Ok [ "api"; "web"; "worker" ], result)

        let asked job =
            jobs.Log job |> List.exists (function Asked _ -> true | _ -> false)

        Assert.True(asked "api")
        Assert.True(asked "worker")
        Assert.False(asked "web")

        // The question sits between the build and the start, in that job's own log.
        Assert.Equal<Event list>(
            [ Reported(Started "building")
              Reported(Finished(true, "building"))
              Reported(Started "waiting for approval")
              Asked(Confirm "Run the database migration for api?")
              Reported(Finished(true, "migration approved"))
              Reported(Started "starting")
              Reported(Finished(true, "starting")) ],
            jobs.Log "api"
        )
    }

[<Fact>]
let ``rollout stops only the service whose migration was declined`` () =
    task {
        let jobs = JobScripts [ "api", No; "worker", Yes ]
        let! result = RolloutServices.handle jobs.Ports CancellationToken.None { DelayMs = 0 }

        Assert.Equal(Error Declined, result)
        Assert.Equal(Reported(Finished(false, "migration declined")), List.last (jobs.Log "api"))
        Assert.DoesNotContain(Reported(Started "starting"), jobs.Log "api")
        Assert.Equal(Reported(Finished(true, "starting")), List.last (jobs.Log "web"))
        Assert.Equal(Reported(Finished(true, "starting")), List.last (jobs.Log "worker"))
    }

[<Fact>]
let ``rollout reports unanswered questions without guessing`` () =
    task {
        let jobs = JobScripts [ "api", NoAnswer; "worker", NoAnswer ]
        let! result = RolloutServices.handle jobs.Ports CancellationToken.None { DelayMs = 0 }

        Assert.True(Result.isError result)
        Assert.Equal(Reported(Finished(false, "needs confirmation")), List.last (jobs.Log "api"))
    }
