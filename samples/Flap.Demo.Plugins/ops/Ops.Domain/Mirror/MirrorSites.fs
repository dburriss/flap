namespace Ops.Domain

open System.Threading
open System.Threading.Tasks

/// Slice: mirror several sites at the same time. Each site is its own job with its own progress, so the
/// host can show one line per site. The work is simulated with `Task.Delay`.
module MirrorSites =

    type Command =
        { Sites: int
          DelayMs: int
          /// Make this site (1-based) fail, to show a cross next to the others' ticks.
          FailAt: int option }

    /// Returns the sites that were mirrored. If any failed, the others still run to the end.
    let handle (ports: ConcurrentPorts) (ct: CancellationToken) (cmd: Command) : Task<Result<string list, DomainError>> =
        let steps = 3

        let mirror (site: int) : Task<Result<unit, DomainError>> =
            let jobPorts = ports.ForJob("site-" + string site)

            let rec runFrom (k: int) : Task<Result<unit, DomainError>> =
                task {
                    if k > steps then
                        return Ok()
                    else
                        // Later sites take longer, so the lines finish at different times.
                        do! Task.Delay(cmd.DelayMs * site, ct)

                        if cmd.FailAt = Some site && k = 2 then
                            return Error(JobFailed site)
                        else
                            jobPorts.Report(Advanced(k, steps))
                            return! runFrom (k + 1)
                }

            Ports.step jobPorts "mirroring" (fun () -> runFrom 1)

        task {
            let! results = Task.WhenAll [| for site in 1 .. cmd.Sites -> mirror site |]

            match results |> Array.tryPick (function Error e -> Some e | Ok() -> None) with
            | Some e -> return Error e
            | None -> return Ok [ for site in 1 .. cmd.Sites -> "site-" + string site ]
        }
