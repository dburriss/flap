namespace Ops.Cli

open System.Collections.Generic
open System.Threading
open System.Threading.Tasks
open Flap.Console
open Ops.Domain

/// What the CLI offers the use cases: console-backed `Report` and `Ask` ports, and a way to close the display.
/// This is the only place that knows both the domain's `Progress`/`Question` and the console.
type Ui =
    {
        /// The ports of one job (`""` for work that is one thing at a time). `Ask` stops waiting when the token is cancelled.
        ForJob: CancellationToken -> string -> Ports
        /// Ends whatever is still running (an exception, a second Ctrl+C), draws the final state and restores
        /// the cursor. Safe to call twice. Call it before printing anything else, so that output lands below the block.
        Close: unit -> unit
    }

module Ui =

    /// `? [job] Deploy to production? [y/N] `
    let private promptText (job: string) (prompt: string) =
        "? " + (if job = "" then "" else "[" + job + "] ") + prompt + " [y/N] "

    let private parseAnswer (line: string option) : Answer =
        match line |> Option.map (fun l -> l.Trim().ToLowerInvariant()) with
        | Some("y" | "yes") -> Yes
        | Some _ -> No
        | None -> NoAnswer

    // `job: label`, or just the label for work with no job name.
    let private rowText (job: string) (message: string) =
        if job = "" then message else job + ": " + message

    /// The ports on a `Driver.Group`: one spinner row per piece of work, all redrawn as one block. `newGroup` is
    /// called on the first report or question, so a command that never reports (`--help`) never touches the
    /// terminal. Real: `fun () -> Driver.group term`; a test passes `Driver.groupWith` with a manual ticker.
    ///
    /// `Group` does what this sample once did by hand with a lock host and a message loop: it draws several
    /// rows at once, takes the drawing lock for every update, and `Driver.suspend` clears the block and shows the
    /// cursor while a prompt is open. A prompt is asked from a pool thread inside `suspend`, so it holds the group's
    /// lock: two questions are asked one after the other, and other jobs' reports wait until the answer is in.
    let create (newGroup: unit -> Driver.Group) (term: Terminal) (input: Input) : Ui =
        let sync = obj ()
        let group = lazy (newGroup ())
        // The open row of each job and the label it started with (the count is added to it).
        let rows = Dictionary<string, Driver.TaskHandle * string>()

        let report (job: string) (p: Progress) : unit =
            lock sync (fun () ->
                let g = group.Value

                match p, rows.TryGetValue job with
                | Started label, (true, (h, _)) ->
                    Driver.setMessage h (rowText job label)
                    rows[job] <- (h, label)
                | Started label, _ -> rows[job] <- (Driver.addSpinner g (rowText job label), label)
                | Advanced(completed, total), (true, (h, label)) ->
                    Driver.setMessage h (rowText job label + " (" + string completed + "/" + string total + ")")
                | Advanced _, _ -> ()
                | Finished(ok, summary), (true, (h, _)) ->
                    (if ok then Driver.finish h (rowText job summary) else Driver.failTask h (rowText job summary))
                    rows.Remove job |> ignore
                | Finished(ok, summary), _ ->
                    // Ended without a row open (a refusal between two steps): show it as a row of its own.
                    let h = Driver.addSpinner g (rowText job summary)
                    (if ok then Driver.finish h (rowText job summary) else Driver.failTask h (rowText job summary)))

        let ask (job: string) (ct: CancellationToken) (Confirm prompt) : Task<Answer> =
            // No terminal, no animation or no stdin: never guess an answer to a confirmation.
            if not (term.IsTty && input.IsInteractive) then
                Task.FromResult NoAnswer
            else
                // On a pool thread, so a question never blocks the job that asked from starting the others.
                Task.Run<Answer>(fun () ->
                    Driver.suspend group.Value (fun () ->
                        // A question that waited behind another one when Ctrl+C came must not be asked.
                        ct.ThrowIfCancellationRequested()
                        term.Write(promptText job prompt)
                        // `ReadLine` can't be cancelled, so read aside and stop waiting on Ctrl+C.
                        let read = Task.Run<string option>(fun () -> input.ReadLine())

                        try
                            read.Wait ct |> ignore
                            // An answer that arrived together with Ctrl+C is not taken either.
                            ct.ThrowIfCancellationRequested()
                            parseAnswer read.Result
                        with :? System.OperationCanceledException ->
                            // The cursor is still on the prompt line: move off it.
                            term.Write "\n"
                            reraise ()))

        let close () =
            lock sync (fun () ->
                for KeyValue(job, (h, label)) in List.ofSeq rows do
                    Driver.failTask h (rowText job label + ": interrupted")

                rows.Clear()

                if group.IsValueCreated then
                    Driver.dispose group.Value)

        { ForJob = fun ct job -> { Report = report job; Ask = ask job ct }
          Close = close }

    /// The ports for work that is one thing at a time (`fetch`, `deploy`).
    let ports (ui: Ui) (ct: CancellationToken) : Ports = ui.ForJob ct ""

    /// The ports for work that runs concurrently (`mirror`, `rollout`): one row per job.
    let jobs (ui: Ui) (ct: CancellationToken) : ConcurrentPorts = { ForJob = ui.ForJob ct }

    /// For `--yes`: answer every confirmation with yes, and keep reporting as before.
    let assumeYes (ports: Ports) : Ports =
        { ports with Ask = fun _ -> Task.FromResult Yes }

    /// `assumeYes` for every job.
    let assumeYesJobs (jobs: ConcurrentPorts) : ConcurrentPorts =
        { ForJob = fun job -> assumeYes (jobs.ForJob job) }

    /// Run a use case and close the display when it ends, however it ends. Output printed after this lands
    /// below the last row, not in the middle of the block.
    let session (ui: Ui) (work: unit -> Task<'a>) : Task<'a> =
        task {
            try
                return! work ()
            finally
                ui.Close()
        }
