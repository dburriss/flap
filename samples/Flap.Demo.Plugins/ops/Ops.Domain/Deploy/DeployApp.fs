namespace Ops.Domain

open System.Threading
open System.Threading.Tasks

/// Slice: build, ask for confirmation, then deploy. The "work" is simulated with `Task.Delay`.
module DeployApp =

    type Command = { Target: string; DelayMs: int }

    /// Returns the target that was deployed.
    let handle (ports: Ports) (ct: CancellationToken) (cmd: Command) : Task<Result<string list, DomainError>> =
        let simulate (result: 'a) () : Task<Result<'a, DomainError>> =
            task {
                do! Task.Delay(cmd.DelayMs, ct)
                return Ok result
            }

        task {
            match! Ports.step ports ("Building " + cmd.Target) (simulate ()) with
            | Error e -> return Error e
            | Ok() ->
                match! Ports.confirm ports (Confirm("Deploy " + cmd.Target + " to production?")) with
                | Ok() -> return! Ports.step ports ("Deploying " + cmd.Target) (simulate [ cmd.Target ])
                | Error e -> return Error e
        }
