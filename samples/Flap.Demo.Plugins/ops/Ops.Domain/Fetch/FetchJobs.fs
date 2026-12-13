namespace Ops.Domain

open System.Threading
open System.Threading.Tasks

/// Slice: fetch a few sources one after another, reporting progress. The "jobs" are simulated with `Task.Delay`.
module FetchJobs =

    type Command =
        { Jobs: int
          DelayMs: int
          /// Make this job (1-based) fail, to show the cross.
          FailAt: int option }

    /// Returns the sources that were fetched.
    let handle (ports: Ports) (ct: CancellationToken) (cmd: Command) : Task<Result<string list, DomainError>> =
        let rec runFrom (job: int) : Task<Result<string list, DomainError>> =
            task {
                if job > cmd.Jobs then
                    return Ok [ for n in 1 .. cmd.Jobs -> "source-" + string n ]
                else
                    do! Task.Delay(cmd.DelayMs, ct)

                    if cmd.FailAt = Some job then
                        return Error(JobFailed job)
                    else
                        ports.Report(Advanced(job, cmd.Jobs))
                        return! runFrom (job + 1)
            }

        Ports.step ports ("Fetching " + string cmd.Jobs + " sources") (fun () -> runFrom 1)
