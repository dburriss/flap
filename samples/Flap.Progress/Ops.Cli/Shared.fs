namespace Ops.Cli

open System
open System.Threading
open System.Threading.Tasks
open Flap.Console
open Ops.Domain

/// Where answers come from. A record of functions so tests can script it.
type Input =
    {
        /// False when stdin is redirected: nobody can type an answer.
        IsInteractive: bool
        /// Blocks until a line is typed; `None` when the input is closed.
        ReadLine: unit -> string option
    }

module Input =

    let system () : Input =
        { IsInteractive = not Console.IsInputRedirected
          ReadLine = fun () -> Option.ofObj (Console.ReadLine()) }

/// The console-backed ports, plus `Close` for the `finally` in `main`.
type Host =
    { Ports: Ports
      /// Ends a spinner that is still open (an exception, a second Ctrl+C) so the cursor is restored.
      Close: unit -> unit }

/// What every slice's `run` receives. Built once in Program.fs.
type Deps =
    { /// For one piece of work at a time (`fetch`, `deploy`): the lock-based host.
      Ports: Ports
      /// For concurrent jobs (`mirror`, `rollout`): the mailbox-based host.
      Loop: ConcurrentPorts
      /// Finish drawing what the loop host has queued. A slice calls it once the use case is done and
      /// before it prints anything itself, so its output comes after the last repaint.
      Settle: unit -> unit
      /// Cancelled by Ctrl+C; passed into every use case.
      Cancel: CancellationToken }

/// Terminal escapes. `Driver` keeps its own private; both hosts here need them to hand the screen to a prompt.
module Ansi =

    let clearLine = "\r\u001b[2K"
    let hideCursor = "\u001b[?25l"
    let showCursor = "\u001b[?25h"
    let up (lines: int) = "\u001b[" + string lines + "A"

/// The prompt, shared by both hosts so a question looks the same however it is asked.
module Prompt =

    /// `? [job] Deploy to production? [y/N] `
    let text (job: string) (prompt: string) =
        "? " + (if job = "" then "" else "[" + job + "] ") + prompt + " [y/N] "

    let parse (line: string option) : Answer =
        match line |> Option.map (fun l -> l.Trim().ToLowerInvariant()) with
        | Some("y" | "yes") -> Yes
        | Some _ -> No
        | None -> NoAnswer

/// Builds the `Report` and `Ask` ports on top of the existing `Driver`. This is the only place that knows
/// about both the domain's `Progress`/`Question` and the console.
module ConsolePorts =

    /// `ticker` drives the spinner (`Driver.every 80` for real, a manual one in tests).
    let create (ticker: Driver.Ticker) (term: Terminal) (input: Input) (ct: CancellationToken) : Host =
        // One lock guards frame drawing, pausing and the prompt, so nothing is written in between.
        let sync = obj ()
        let paused = ref false
        let active: Driver.Handle option ref = ref None
        let label = ref ""

        // `Driver` has no pause. Its `Ticker` is injectable, so the host wraps it: while `paused` is set,
        // a tick draws nothing. Because the tick takes the same lock as `pause`, a frame can never land
        // after the line was cleared for a prompt.
        let gated: Driver.Ticker =
            fun tick -> ticker (fun () -> lock sync (fun () -> if not paused.Value then tick ()))

        let report (p: Progress) : unit =
            lock sync (fun () ->
                match p, active.Value with
                | Started l, None ->
                    label.Value <- l
                    active.Value <- Some(Driver.startWith gated term Spinner.dots l)
                | Started l, Some h ->
                    label.Value <- l
                    Driver.update h l
                | Advanced(completed, total), Some h ->
                    Driver.update h (label.Value + " (" + string completed + "/" + string total + ")")
                | Finished(ok, summary), Some h ->
                    (if ok then Driver.succeed h summary else Driver.fail h summary)
                    active.Value <- None
                | _ -> ())

        // Stop drawing, clear the spinner line and show the cursor so the user can see where they type.
        let pause () =
            lock sync (fun () ->
                paused.Value <- true

                if term.IsTty && active.Value.IsSome then
                    term.Write(Ansi.clearLine + Ansi.showCursor))

        // Hide the cursor again; the next tick redraws the spinner on the line below the answer.
        let resume () =
            lock sync (fun () ->
                paused.Value <- false

                if term.IsTty && active.Value.IsSome then
                    term.Write Ansi.hideCursor)

        let ask (Confirm prompt) : Task<Answer> =
            task {
                // No terminal, no animation or no stdin: never guess an answer to a confirmation.
                if not (term.IsTty && input.IsInteractive) then
                    return NoAnswer
                else
                    pause ()

                    try
                        term.Write(Prompt.text "" prompt)
                        // ReadLine can't be cancelled, so run it aside and stop waiting on Ctrl+C.
                        let! line = Task.Run<string option>(fun () -> input.ReadLine()).WaitAsync(ct)
                        return Prompt.parse line
                    finally
                        // On Ctrl+C the cursor is still on the prompt line: move off it.
                        if ct.IsCancellationRequested then
                            term.Write "\n"

                        resume ()
            }

        let close () =
            lock sync (fun () ->
                match active.Value with
                | Some h ->
                    Driver.fail h (label.Value + ": interrupted")
                    active.Value <- None
                | None -> ())

        { Ports = { Report = report; Ask = ask }
          Close = close }

    /// For `--yes`: answer every confirmation with yes, and keep reporting as before.
    let assumeYes (ports: Ports) : Ports =
        { ports with Ask = fun _ -> Task.FromResult Yes }

/// Command-line helpers shared by the slices.
module Args =

    let positiveInt (s: string) : Result<unit, string> =
        Flap.Value.int s
        |> Result.bind (fun n -> if n > 0 then Ok() else Error "must be greater than zero")

/// Console output shared by the slices. Exit codes: 0 ok, 1 declined, 2 bad input or a domain error, 130 Ctrl+C.
/// Progress is drawn by the ports while the use case runs; these helpers only print what is left.
module Output =

    let explain (e: DomainError) =
        match e with
        | JobFailed job -> "job " + string job + " failed"
        | Declined -> "deployment declined"
        | Unanswered(Confirm prompt) ->
            "cannot ask \"" + prompt + "\" without an interactive terminal; pass --yes to confirm in advance"
        | Cancelled -> "cancelled"

    let fail (message: string) : int =
        Console.Error.WriteLine("error: " + message)
        2

    /// Run `f` on a successfully mapped command; a mapping failure becomes an error message.
    let orFail (f: 'a -> int) (mapped: Result<'a, string>) : int =
        match mapped with
        | Ok a -> f a
        | Error message -> fail message

    /// Wait for a use case. Fine in `main` on a console app: there is no synchronisation context to deadlock.
    let await (t: Task<'a>) : 'a = t.GetAwaiter().GetResult()

    /// `await`, then `settle`: for the mailbox host, whose drawing may still be queued when the task ends.
    let awaitSettled (settle: unit -> unit) (t: Task<'a>) : 'a =
        let result = await t
        settle ()
        result

    /// Turn a use case result into an exit code. The success line was already drawn by the spinner.
    let exitCode (result: Result<'a, DomainError>) : int =
        match result with
        | Ok _ -> 0
        | Error Cancelled ->
            Console.Error.WriteLine "cancelled"
            130
        | Error Declined ->
            Console.Error.WriteLine("error: " + explain Declined)
            1
        | Error e -> fail (explain e)
