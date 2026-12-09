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

    /// What `Tui.runWith` returned, as a handler's result: `Quit` is the exit code `exit` gives for the last model
    /// when the program quit (`QuitReason.Requested`) or stdin closed, 130 for Ctrl+C typed or SIGINT and 143 for
    /// SIGTERM (a script that wraps the tool can tell a cancelled UI from a finished one; `exit` is not asked),
    /// `Printed` is 0, `Failed` is an error (`error: ...` on stderr in the theme, exit code 1), and `UseCustom` runs
    /// `fallback` (an error when there is none).
    let result
        (exit: 'model -> int)
        (fallback: (Context -> Result<int, HandlerError>) option)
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
            match fallback with
            | Some f -> f ctx
            | None -> Error(HandlerError.fail "There is no terminal and no fallback handler for this command.")

    /// The handler's body on a given `Host`: build the program from `ctx`, run it, and map the outcome with
    /// `result`. `handler` and `handlerWith` call this with `Host.system`; a test calls it with a fake host.
    let run
        (host: Host)
        (options: Options)
        (program: Context -> Program<'model, 'msg>)
        (exit: 'model -> int)
        (fallback: (Context -> Result<int, HandlerError>) option)
        (ctx: Context)
        : Result<int, HandlerError> =
        Tui.runWith host options (program ctx) |> result exit fallback ctx

    /// Make the command's handler run `program` on the real terminal. `exit` turns the last model into the exit
    /// code. Without a terminal (stdin or stdout piped, `CI`, `TERM=dumb`) the run fails with
    /// `error: An interactive terminal is needed (...)` and exit code 1, unless `options.NoTerminal` says
    /// otherwise (`StaticView`). Use `handlerWith` for a fallback that does the work without a terminal.
    let handler
        (options: Options)
        (program: Context -> Program<'model, 'msg>)
        (exit: 'model -> int)
        (cmd: Command)
        : Command =
        cmd |> Command.handlerResult (fun ctx -> run (Host.system ()) options program exit None ctx)

    /// Like `handler`, but without a terminal `fallback` runs instead. It is a normal handler body, so `mytool tui
    /// --json` or a pipe can print the same data as text. `options.NoTerminal` is set to `NoTerminal.Custom`.
    let handlerWith
        (fallback: Context -> Result<int, HandlerError>)
        (options: Options)
        (program: Context -> Program<'model, 'msg>)
        (exit: 'model -> int)
        (cmd: Command)
        : Command =
        let options = { options with NoTerminal = NoTerminal.Custom }
        cmd |> Command.handlerResult (fun ctx -> run (Host.system ()) options program exit (Some fallback) ctx)
#endif
