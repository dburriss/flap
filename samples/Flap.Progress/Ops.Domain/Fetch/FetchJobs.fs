namespace Ops.Domain

open System.Threading
open System.Threading.Tasks

/// Slice: fetch a few things, reporting progress. The "jobs" are simulated with `Task.Delay`.
module FetchJobs =

    type Command =
        { Jobs: int
          DelayMs: int
          /// Make this job (1-based) fail, to show the cross.
          FailAt: int option }

    /// Returns how many jobs completed.
    let handle (ports: Ports) (ct: CancellationToken) (cmd: Command) : Task<Result<int, DomainError>> =
        let rec runFrom (job: int) : Task<Result<int, DomainError>> =
            task {
                if job > cmd.Jobs then
                    return Ok cmd.Jobs
                else
                    do! Task.Delay(cmd.DelayMs, ct)

                    if cmd.FailAt = Some job then
                        return Error(JobFailed job)
                    else
                        ports.Report(Advanced(job, cmd.Jobs))
                        return! runFrom (job + 1)
            }

        Ports.step ports ("Fetching " + string cmd.Jobs + " sources") (fun () -> runFrom 1)
