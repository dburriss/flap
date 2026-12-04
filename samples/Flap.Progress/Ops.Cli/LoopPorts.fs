namespace Ops.Cli

open System
open System.Threading
open System.Threading.Tasks
open Flap.Console
open Ops.Domain

// The second way to build the ports: a message loop (an F# `MailboxProcessor`) that owns the terminal.
//
// `ConsolePorts` (Shared.fs) shares the terminal between threads and guards it with a lock. That is the
// simplest thing that works for one piece of work at a time, and it reuses `Driver`. It stops working when
// several jobs report at once, because `Driver` draws exactly one line and a lock only stops writes from
// overlapping, it does not decide what the screen should look like.
//
// Here no thread touches the terminal except the loop. `Report` and `Ask` only post a message and return,
// and the loop handles one message at a time. That gives, for free:
//   - one line per job, repainted in place, from a single piece of state (`Screen`);
//   - no lock and no `paused` flag: while the loop waits for an answer it does not read its inbox, so
//     reports and ticks from other jobs simply queue up and are applied afterwards;
//   - prompts that are serialised: two jobs asking at once are asked one after the other, in order.
//
// `Ask` needs no TaskCompletionSource. The mailbox already has a way to answer a message
// (`PostAndAsyncReply` and its reply channel), so the loop replies and `Async.StartAsTask` turns that into
// the `Task` the port promises. The one thing a reply channel can't do is cancel, so cancellation is also
// a reply (`None`). A TaskCompletionSource would build the same hand-back by hand (and could cancel
// directly); it is for when there is no mailbox (a callback API, a UI event, your own thread) to do it.
// The price is a second code path, and the loop repaints its block of lines itself. This sample was written
// before `Driver.group` existed; `Driver.group` now does that repaint (several bars and spinners, `println`
// above them, throttling) behind a lock, and is the simpler choice when you only need the block. The mailbox
// is still the right shape when something else must be serialised with the screen, such as the prompts here.
// It reuses the pure `Spinner`, `Width`, `Style` and `Driver.Ticker`.

type Status =
    | Running
    | Succeeded
    | Failed

/// One job's line.
type Row =
    { Job: string
      Label: string
      Progress: (int * int) option
      Status: Status }

/// Everything the loop knows about what is on screen. Immutable: each message produces a new one.
type Screen =
    { Rows: Row list
      /// How many lines of `Rows` are currently drawn (the cursor sits on the line below them).
      Drawn: int
      Spin: SpinnerState
      Frame: string }

/// The pure half of the loop: state changes and the text to write. No I/O, so it is tested without a terminal.
module Screen =

    let empty: Screen =
        let spin, frame = Spinner.tick (Spinner.start Spinner.dots)

        { Rows = []
          Drawn = 0
          Spin = spin
          Frame = frame }

    let private upsert (job: string) (change: Row -> Row) (s: Screen) : Screen =
        if s.Rows |> List.exists (fun r -> r.Job = job) then
            { s with
                Rows = s.Rows |> List.map (fun r -> if r.Job = job then change r else r) }
        else
            let fresh =
                { Job = job
                  Label = ""
                  Progress = None
                  Status = Running }

            { s with Rows = s.Rows @ [ change fresh ] }

    /// Apply one job's `Progress`. A row keeps its place; `Started` on an existing row relabels it.
    let update (job: string) (p: Progress) (s: Screen) : Screen =
        match p with
        | Started label ->
            s
            |> upsert job (fun r ->
                { r with
                    Label = label
                    Progress = None
                    Status = Running })
        | Advanced(completed, total) -> s |> upsert job (fun r -> { r with Progress = Some(completed, total) })
        | Finished(ok, summary) ->
            s
            |> upsert job (fun r ->
                { r with
                    Label = summary
                    Progress = None
                    Status = if ok then Succeeded else Failed })

    let isAnimating (s: Screen) : bool =
        s.Rows |> List.exists (fun r -> r.Status = Running)

    let tick (s: Screen) : Screen =
        let spin, frame = Spinner.tick s.Spin
        { s with Spin = spin; Frame = frame }

    /// Anything still running when the host closes did not finish.
    let interrupt (s: Screen) : Screen =
        { s with
            Rows =
                s.Rows
                |> List.map (fun r ->
                    if r.Status = Running then
                        { r with
                            Label = "interrupted"
                            Progress = None
                            Status = Failed }
                    else
                        r) }

    /// How many terminal rows `text` takes up at `width` columns.
    let rowsOf (width: int) (text: string) : int =
        max 1 ((Width.display text + width - 1) / width)

    let private rowLine (width: int) (colour: bool) (frame: string) (r: Row) : string =
        let mark (ok: bool) =
            Style.renderIf colour (Style.empty |> Style.fg (if ok then Green else Red)) (if ok then "✔" else "✘")

        let symbol =
            match r.Status with
            | Running -> frame
            | Succeeded -> mark true
            | Failed -> mark false

        let progress =
            match r.Progress with
            | Some(completed, total) -> " (" + string completed + "/" + string total + ")"
            | None -> ""

        // Never wider than the terminal: a wrapped line would break the "move up N lines" arithmetic.
        let room = width - 1 - 2
        symbol + " " + (if room > 0 then Width.truncate room (r.Job + ": " + r.Label + progress) else "")

    /// The text that repaints the block of rows in place, and the screen to carry on with.
    ///
    /// `extraUp` is how many terminal rows below the block (a prompt and its answer) are taken over, and
    /// `log` is the text that replaces them, printed above the block where it stays. The log must take as
    /// many rows as `extraUp`, which holds when it is the very text that was on screen.
    let repaint (width: int) (colour: bool) (extraUp: int) (log: string list) (s: Screen) : string * Screen =
        let up = s.Drawn + extraUp

        let text =
            (if up > 0 then Ansi.up up else "")
            + (log |> List.map (fun l -> Ansi.clearLine + l + "\n") |> String.concat "")
            + (s.Rows
               |> List.map (fun r -> Ansi.clearLine + rowLine width colour s.Frame r + "\n")
               |> String.concat "")

        text, { s with Drawn = s.Rows.Length }

/// The mailbox-based host: ports for concurrent jobs, plus `Close`.
type LoopHost =
    { Jobs: ConcurrentPorts
      /// Wait for queued messages to be drawn, end anything still running and restore the cursor. Call it
      /// before printing anything else (an error message would otherwise land in the middle of the block),
      /// and again if you like: only the first call does anything.
      Close: unit -> unit }

module LoopPorts =

    type private Msg =
        | Reported of job: string * Progress
        // The mailbox's own reply channel carries the answer back: no TaskCompletionSource needed.
        // A channel can only `Reply` a value, and `PostAndAsyncReply` is not cancellable while it waits
        // (FSharp.Core only notices a cancelled token once a reply arrives). So cancellation is a reply
        // too: `None` means "cancelled", and `Ask` turns it into an OperationCanceledException.
        | AskUser of job: string * Question * AsyncReplyChannel<Answer option>
        | Tick
        | Stop of AsyncReplyChannel<unit>

    /// `ticker` drives the spinner frames (`Driver.every 80` for real, a manual one in tests).
    let create (ticker: Driver.Ticker) (term: Terminal) (input: Input) (ct: CancellationToken) : LoopHost =
        let interactive = term.IsTty && input.IsInteractive

        let box =
            MailboxProcessor<Msg>.Start(fun inbox ->
                let width () = max 1 (term.Width())

                let paint extraUp log screen =
                    let text, next = Screen.repaint (width ()) term.SupportsColour extraUp log screen
                    term.Write text
                    next

                // `Console.ReadLine` can't be cancelled, so read aside and stop waiting on Ctrl+C.
                // None = cancelled, Some None = input closed, Some (Some line) = typed.
                let readLine () : Async<string option option> =
                    async {
                        let read = Task.Run<string option>(fun () -> input.ReadLine())

                        // A TaskCompletionSource is right here: `ct.Register` is a callback, not a message the
                        // mailbox can answer, and we want a Task to wait on next to the read.
                        let cancelled =
                            TaskCompletionSource<unit>(TaskCreationOptions.RunContinuationsAsynchronously)

                        use _registration = ct.Register(fun () -> cancelled.TrySetResult() |> ignore)
                        let! _ = Task.WhenAny [| read :> Task; cancelled.Task :> Task |] |> Async.AwaitTask
                        return (if read.IsCompleted then Some read.Result else None)
                    }

                let rec loop (screen: Screen) (timer: IDisposable option) : Async<unit> =
                    async {
                        match! inbox.Receive() with
                        | Reported(job, p) when term.IsTty ->
                            if screen.Rows.IsEmpty then
                                term.Write Ansi.hideCursor

                            // Frames are only needed once there is something to animate.
                            let timer =
                                match timer with
                                | None -> Some(ticker (fun () -> inbox.Post Tick))
                                | t -> t

                            return! loop (paint 0 [] (Screen.update job p screen)) timer
                        | Reported(job, p) ->
                            // Not a terminal: plain lines, no escapes, no frames.
                            match p with
                            | Started label -> term.Write(job + ": " + label + "...\n")
                            | Advanced _ -> ()
                            | Finished(ok, summary) ->
                                term.Write((if ok then "done: " else "failed: ") + job + ": " + summary + "\n")

                            return! loop screen timer
                        | Tick ->
                            let next =
                                if Screen.isAnimating screen then
                                    paint 0 [] (Screen.tick screen)
                                else
                                    screen

                            return! loop next timer
                        | AskUser(_, _, reply) when ct.IsCancellationRequested ->
                            reply.Reply None
                            return! loop screen timer
                        | AskUser(_, _, reply) when not interactive ->
                            // Never guess an answer to a confirmation: no terminal means no answer.
                            reply.Reply(Some NoAnswer)
                            return! loop screen timer
                        | AskUser(job, Confirm prompt, reply) ->
                            // The block of rows ends on the line above the cursor, so the prompt goes
                            // right below it. The loop awaits the answer here and receives nothing else:
                            // other jobs keep running, but their reports wait in the inbox. Nothing can
                            // be drawn over the prompt because nothing is drawn.
                            let text = Prompt.text job prompt
                            term.Write(Ansi.showCursor + text)
                            let! typed = readLine ()

                            let shown, answer =
                                match typed with
                                | None -> "(cancelled)", None
                                | Some None -> "(no input)", Some NoAnswer
                                | Some(Some line) -> line, Some(Prompt.parse (Some line))

                            // Move the question and its answer above the block, then repaint the block
                            // below it. Whatever queued up during the prompt is applied after this.
                            let log = text + shown
                            let next = paint (Screen.rowsOf (width ()) log) [ log ] screen
                            term.Write Ansi.hideCursor

                            reply.Reply answer // None = cancelled

                            return! loop next timer
                        | Stop reply ->
                            timer |> Option.iter (fun t -> t.Dispose())

                            if term.IsTty && not screen.Rows.IsEmpty then
                                paint 0 [] (Screen.interrupt screen) |> ignore
                                term.Write Ansi.showCursor

                            reply.Reply()
                    }

                loop Screen.empty None)

        let forJob (job: string) : Ports =
            { Report = fun p -> box.Post(Reported(job, p))
              Ask =
                fun q ->
                    // The use case wants a `Task`; the mailbox gives an `Async`. `StartAsTask` bridges them.
                    // Passing `ct` to it would not help: the wait for the reply can't be cancelled from
                    // outside, so the loop replies `None` on Ctrl+C and we raise here.
                    async {
                        match! box.PostAndAsyncReply(fun reply -> AskUser(job, q, reply)) with
                        | Some answer -> return answer
                        | None -> return raise (OperationCanceledException ct)
                    }
                    |> Async.StartAsTask }

        let closed = ref 0

        { Jobs = { ForJob = forJob }
          Close =
            fun () ->
                // The loop ends at `Stop`, so a second one would never be answered.
                if Interlocked.Exchange(closed, 1) = 0 then
                    // Everything posted before this is handled first. A timeout means the loop died;
                    // there is nothing left to restore then.
                    try
                        box.PostAndReply((fun ch -> Stop ch), 5000)
                    with :? TimeoutException ->
                        () }

    /// For `--yes`: answer every confirmation with yes, whichever job asks.
    let assumeYes (jobs: ConcurrentPorts) : ConcurrentPorts =
        { ForJob = fun job -> ConsolePorts.assumeYes (jobs.ForJob job) }
