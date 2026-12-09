namespace Flap.Tui

#if !FABLE_COMPILER

open Flap

/// Run a full-screen `Program` as the handler of a Flap command. `--help`, `--version`, completions and generated
/// docs never reach a handler, so a command that opens a UI is documented like any other, and middleware and the
/// `before` / `after` hooks run around it as for any handler.
///
/// The program is built from the `Context` of the run, so it can read the parsed args and `Context.Theme` (the
/// theme help and errors use, at stdout's colour level).
[<RequireQualifiedAccess>]
module TuiCommand =

    /// The conventional exit code of a process ended by SIGINT (128 + 2).
    [<Literal>]
    let InterruptedCode = 130

    /// The conventional exit code of a process ended by SIGTERM (128 + 15).
    [<Literal>]
    let TerminatedCode = 143

    /// What the command does when there is no terminal (stdin or stdout piped, `CI`, `TERM=dumb`). The command owns
    /// this choice: `Options` has no say in it, so there is one place to set it and no combination that is wrong.
    type WithoutTerminal =
        /// Fail with `error: An interactive terminal is needed (...)` and exit code 1. What `handler` does.
        | Fail
        /// Write the program's first view once at this size and exit 0. What `handlerStatic` does.
        | StaticView of Size
        /// Run an ordinary handler body instead, so `mytool tui --json` or a pipe still works. What `handlerWith` does.
        | Fallback of (Context -> Result<int, HandlerError>)

    let private toNoTerminal (without: WithoutTerminal) : NoTerminal =
        match without with
        | Fail -> NoTerminal.Fail
        | StaticView size -> NoTerminal.StaticView size
        | Fallback _ -> NoTerminal.Custom

    /// What `Tui.runWith` returned, as a handler's result: `Quit` is the exit code `exit` gives for the last model
    /// when the program quit (`QuitReason.Requested`) or stdin closed, 130 for Ctrl+C typed or SIGINT and 143 for
    /// SIGTERM (a script that wraps the tool can tell a cancelled UI from a finished one; `exit` is not asked),
    /// `Printed` is 0, `Failed` is an error (`error: ...` on stderr in the theme, exit code 1), and `UseCustom` runs
    /// the `Fallback` handler.
    let result
        (exit: 'model -> int)
        (without: WithoutTerminal)
        (ctx: Context)
        (outcome: Outcome<'model>)
        : Result<int, HandlerError> =
        match outcome with
        | Outcome.Quit(model, reason) ->
            match reason with
            | QuitReason.Requested
            | QuitReason.InputClosed -> Ok(exit model)
            | QuitReason.CtrlC
            | QuitReason.Interrupted -> Ok InterruptedCode
            | QuitReason.Terminated -> Ok TerminatedCode
        | Outcome.Printed -> Ok 0
        | Outcome.Failed message -> Error(HandlerError.fail message)
        | Outcome.UseCustom ->
            match without with
            | Fallback f -> f ctx
            // not reachable: only `Fallback` asks the driver for `UseCustom`
            | Fail
            | StaticView _ -> Error(HandlerError.fail "There is no terminal.")

    /// The handler's body on a given `Host`: build the program from `ctx`, run it, and map the outcome with
    /// `result`. `handler`, `handlerStatic` and `handlerWith` call this with `Host.system`; a test calls it with a
    /// fake host.
    let run
        (host: Host)
        (options: Options)
        (without: WithoutTerminal)
        (program: Context -> Program<'model, 'msg>)
        (exit: 'model -> int)
        (ctx: Context)
        : Result<int, HandlerError> =
        Tui.runWith host options (toNoTerminal without) (program ctx) |> result exit without ctx

    let private attach (without: WithoutTerminal) options program exit (cmd: Command) : Command =
        cmd |> Command.handlerResult (fun ctx -> run (Host.system ()) options without program exit ctx)

    /// Make the command's handler run `program` on the real terminal. `exit` turns the last model into the exit
    /// code. Without a terminal the run fails with `error: An interactive terminal is needed (...)` and exit code 1.
    /// Use `handlerWith` for a fallback that does the work without a terminal, or `handlerStatic` for a printed view.
    let handler
        (options: Options)
        (program: Context -> Program<'model, 'msg>)
        (exit: 'model -> int)
        (cmd: Command)
        : Command =
        attach Fail options program exit cmd

    /// Like `handler`, but without a terminal the program's first view is written once at `size` and the exit code
    /// is 0.
    let handlerStatic
        (size: Size)
        (options: Options)
        (program: Context -> Program<'model, 'msg>)
        (exit: 'model -> int)
        (cmd: Command)
        : Command =
        attach (StaticView size) options program exit cmd

    /// Like `handler`, but without a terminal `fallback` runs instead. It is a normal handler body, so `mytool tui
    /// --json` or a pipe can print the same data as text.
    let handlerWith
        (fallback: Context -> Result<int, HandlerError>)
        (options: Options)
        (program: Context -> Program<'model, 'msg>)
        (exit: 'model -> int)
        (cmd: Command)
        : Command =
        attach (Fallback fallback) options program exit cmd
#endif
