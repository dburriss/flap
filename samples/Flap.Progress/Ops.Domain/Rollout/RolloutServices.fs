namespace Ops.Domain

open System.Threading
open System.Threading.Tasks

/// Slice: roll out several services at the same time. Some need a confirmation part-way through, while the
/// others keep working. Two services can ask at once; the host decides how that is shown.
module RolloutServices =

    type Command = { DelayMs: int }

    /// Each service and whether it needs a database migration confirmed before it starts.
    let services = [ "api", true; "web", false; "worker", true ]

    let private reason (e: DomainError) =
        match e with
        | Declined -> "migration declined"
        | Unanswered _ -> "needs confirmation"
        | Cancelled -> "cancelled"
        | JobFailed _ -> "failed"

    /// Returns how many services were rolled out. A declined migration stops that service only.
    let handle (ports: ConcurrentPorts) (ct: CancellationToken) (cmd: Command) : Task<Result<int, DomainError>> =
        let rollOut (index: int) (name: string, needsMigration: bool) : Task<Result<unit, DomainError>> =
            let jobPorts = ports.ForJob name

            let step label =
                Ports.step jobPorts label (fun () ->
                    task {
                        do! Task.Delay(cmd.DelayMs * (index + 1), ct)
                        return Ok()
                    })

            task {
                match! step "building" with
                | Error e -> return Error e
                | Ok() ->
                    let! confirmed =
                        if needsMigration then
                            Ports.confirm jobPorts (Confirm("Run the database migration for " + name + "?"))
                        else
                            Task.FromResult(Ok())

                    match confirmed with
                    | Error e ->
                        jobPorts.Report(Finished(false, reason e))
                        return Error e
                    | Ok() ->
                        match! step "starting" with
                        | Error e -> return Error e
                        | Ok() -> return Ok()
            }

        task {
            let! results = Task.WhenAll(services |> List.mapi rollOut |> Array.ofList)

            match results |> Array.tryPick (function Error e -> Some e | Ok() -> None) with
            | Some e -> return Error e
            | None -> return Ok services.Length
        }
