namespace Ops.Domain

open System
open System.Threading.Tasks

/// What a use case tells the outside world about long-running work. It says nothing about spinners.
type Progress =
    | Started of label: string
    | Advanced of completed: int * total: int
    | Finished of ok: bool * summary: string

/// What a use case may ask the user.
type Question = Confirm of prompt: string

type Answer =
    | Yes
    | No
    /// Nobody could answer: no interactive terminal, or the input was closed.
    | NoAnswer

/// The ports: what the domain needs from its host. The CLI supplies console-backed ones, tests supply fakes.
type Ports =
    { Report: Progress -> unit
      Ask: Question -> Task<Answer> }

/// Ports for work that runs concurrently: each job gets its own `Ports`, so every `Report` and `Ask` is
/// tied to the job it came from. The use case never sees how the host tells the jobs apart.
type ConcurrentPorts = { ForJob: string -> Ports }

/// Why a use case stopped. The CLI turns each into a message and an exit code.
type DomainError =
    | JobFailed of job: int
    | Declined
    | Unanswered of Question
    | Cancelled

module Ports =

    /// Ask a yes/no question: `Ok ()` on yes, otherwise the reason it stopped. A cancelled prompt is `Cancelled`.
    let confirm (ports: Ports) (question: Question) : Task<Result<unit, DomainError>> =
        task {
            try
                match! ports.Ask question with
                | Yes -> return Ok()
                | No -> return Error Declined
                | NoAnswer -> return Error(Unanswered question)
            with :? OperationCanceledException ->
                return Error Cancelled
        }

    /// Run `work` as one reported step (`work` is a function so nothing starts before `Started` is reported): `Started label`, then `Finished` with a tick or a cross.
    /// Cancellation becomes `Error Cancelled`, so the step still ends with a `Finished` the host can draw.
    let step (ports: Ports) (label: string) (work: unit -> Task<Result<'a, DomainError>>) : Task<Result<'a, DomainError>> =
        task {
            ports.Report(Started label)

            let! result =
                task {
                    try
                        return! work ()
                    with :? OperationCanceledException ->
                        return Error Cancelled
                }

            match result with
            | Ok _ -> ports.Report(Finished(true, label))
            | Error Cancelled -> ports.Report(Finished(false, label + " cancelled"))
            | Error _ -> ports.Report(Finished(false, label + " failed"))

            return result
        }
