namespace Todo.Cli

open Todo.Domain
open Flap

/// How a priority is spelled on the command line (shared by `add` and `list`).
module Priorities =

    let cases = [ "low", Low; "normal", Normal; "high", High ]

    /// Names offered to Flap for validation and shell completion.
    let names = cases |> List.map fst

    /// Parser for `Arg.typed`: the value is checked while parsing and read back as a `Priority`.
    let parse = Flap.Value.oneOf cases

    let nameOf (p: Priority) =
        cases |> List.find (fun (_, v) -> v = p) |> fst

/// Console output shared by the slices. Exit codes: 0 ok, 2 a domain error (1 for anything unexpected, from Flap).
module Output =

    let describe (t: Todo) =
        let mark = if t.Done then "x" else " "
        "[" + mark + "] " + string t.Id + " " + t.Title + " (" + Priorities.nameOf t.Priority + ")"

    let explain (e: DomainError) =
        match e with
        | EmptyTitle -> "the title must not be empty"
        | NotFound id -> "no todo with id " + string id
        | AlreadyDone id -> "todo " + string id + " is already done"

    /// Print a use case result through the context, or turn its error into a Flap `HandlerError`
    /// (printed as `error: ...` on stderr, exit code 2).
    let report (ctx: Context) (render: 'a -> string) (result: Result<'a, DomainError>) : Result<int, HandlerError> =
        match result with
        | Ok a ->
            ctx.Out(render a + "\n")
            Ok 0
        | Error e -> Error(HandlerError.fail (explain e) |> HandlerError.withCode 2)
