namespace Prompts.Cli

open Flap
open Prompts.Domain

/// What every slice's `command` receives. Built once in Program.fs (or by a test, with scripted ports).
type Deps = { Ask: Ask; Report: Report }

/// Console output shared by the slices. Exit codes: 0 ok, 1 declined, 2 a rejected or missing value, 130 Ctrl+C.
module Output =

    let explain (e: DomainError) : string =
        match e with
        | Invalid(field, reason) -> "invalid " + field + ": " + reason
        | InputNeeded(field, how) -> "no " + field + " given and nobody to ask (" + how + ")"
        | Declined -> "not confirmed, nothing was created"
        | Stopped Cancelled -> "cancelled"
        | Stopped(Unavailable how) -> how

    let exitCode (e: DomainError) : int =
        match e with
        | Declined -> 1
        | Stopped Cancelled -> 130
        | _ -> 2

    /// Turn a use case error into a Flap `HandlerError` (`error: ...` on stderr and the exit code above).
    let fail (e: DomainError) : HandlerError =
        HandlerError.fail (explain e) |> HandlerError.withCode (exitCode e)

    let report (ctx: Context) (render: Context -> 'a -> string) (result: Result<'a, DomainError>) : Result<int, HandlerError> =
        match result with
        | Ok a ->
            ctx.Out(render ctx a + "\n")
            Ok 0
        | Error e -> Error(fail e)
