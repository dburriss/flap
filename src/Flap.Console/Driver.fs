namespace Flap.Console

#if !FABLE_COMPILER
open System
open System.Threading
open System.Threading.Tasks

/// The effectful layer: drives a spinner or progress bar on a `Terminal`. .NET only (not compiled under
/// Fable). On a terminal it redraws the current line; when output is not a terminal (pipe, redirect,
/// `TERM=dumb`) it never animates and prints only a start line and a final line, so logs stay clean.
/// Pass `Terminal.stderr ()` so spinners and progress stay out of stdout, which is for data.
module Driver =

    let private clearLine = "\r\u001b[2K"
    let private hideCursor = "\u001b[?25l"
    let private showCursor = "\u001b[?25h"

    /// The text to draw for one spinner frame: clear the line, then the frame and the message, shortened
    /// so the line never wraps. Pure.
    let frameLine (width: int) (frame: string) (message: string) : string =
        let room = width - 1 - Width.display frame - 1
        clearLine + frame + " " + (if room > 0 then Width.truncate room message else "")

    // Like `frameLine`, with the ellipsis of a glyph set for a message that is shortened.
    let private frameLineFor (glyphs: GlyphSet) (width: int) (frame: string) (message: string) : string =
        let room = width - 1 - Width.display frame - 1

        clearLine
        + frame
        + " "
        + (if room > 0 then Width.truncateWith (Symbols.glyph glyphs Symbol.Ellipsis) room message else "")

    /// Starts a repeating callback and returns a disposer that stops it. Injected so tests never sleep.
    type Ticker = (unit -> unit) -> IDisposable

    /// A ticker backed by `System.Threading.Timer`.
    let every (intervalMs: int) : Ticker =
        fun callback ->
            new Timer(TimerCallback(fun _ -> callback ()), null, intervalMs, intervalMs) :> IDisposable

    /// Registers a callback that runs if the process is interrupted (Ctrl+C) or exits while a spinner is
    /// active, and returns a disposer that unregisters it. Injected so tests can fire it by hand.
    type Guard = (unit -> unit) -> IDisposable

    /// The real guard: runs the callback on `Console.CancelKeyPress` and `AppDomain.ProcessExit`. It never
    /// cancels the interrupt, so Ctrl+C still ends the program as usual. Reflection free and AOT safe.
    let interruptGuard: Guard =
        fun restore ->
            let onCancel = ConsoleCancelEventHandler(fun _ _ -> restore ())
            let onExit = EventHandler(fun _ _ -> restore ())
            Console.CancelKeyPress.AddHandler onCancel
            AppDomain.CurrentDomain.ProcessExit.AddHandler onExit

            { new IDisposable with
                member _.Dispose() =
                    Console.CancelKeyPress.RemoveHandler onCancel
                    AppDomain.CurrentDomain.ProcessExit.RemoveHandler onExit }

    /// A running spinner. Stop it with `succeed` or `fail`.
    [<Sealed>]
    type Handle internal (term: Terminal, spinner: Spinner, message: string) =
        let sync = obj ()
        let mutable state = Spinner.start (Spinner.forGlyphs term.Glyphs spinner)
        let mutable text = message
        let mutable finished = false
        let mutable ticker: IDisposable = null
        let mutable guard: IDisposable = null

        let draw () =
            let next, frame = Spinner.tick state
            state <- next
            term.Write(frameLineFor term.Glyphs (term.Width()) frame text)

        let tick () =
            lock sync (fun () ->
                if not finished && term.IsTty then
                    draw ())

        // Run on Ctrl+C or process exit while the spinner is active: the terminal must not keep a hidden cursor.
        let restoreCursor () =
            lock sync (fun () -> if not finished then term.Write showCursor)

        member internal _.Begin(attach: Ticker, protect: Guard) =
            lock sync (fun () ->
                if term.IsTty then
                    term.Write hideCursor
                    guard <- protect restoreCursor
                    draw ()
                    ticker <- attach tick
                else
                    term.Write(message + "...\n"))

        member internal _.Tick() = tick ()

        member internal _.Update(m: string) = lock sync (fun () -> text <- m)

        member internal _.Finish(ok: bool, final: string) =
            lock sync (fun () ->
                if not finished then
                    finished <- true

                    if not (isNull ticker) then
                        ticker.Dispose()

                    if not (isNull guard) then
                        guard.Dispose()

                    if term.IsTty then
                        let symbol =
                            Symbols.paint
                                term.ColourLevel
                                term.Theme
                                term.Glyphs
                                (if ok then Symbol.Success else Symbol.Failure)

                        term.Write(clearLine + symbol + " " + final + "\n" + showCursor)
                    else
                        term.Write((if ok then "done: " else "failed: ") + final + "\n"))

    /// Like `startWith`, but with an explicit `guard` that restores the cursor when the process is
    /// interrupted or exits before the spinner is stopped. On a non-terminal the guard is never registered.
    let startWithGuard (ticker: Ticker) (guard: Guard) (term: Terminal) (spinner: Spinner) (message: string) : Handle =
        let h = Handle(term, spinner, message)
        h.Begin(ticker, guard)
        h

    /// Start a spinner, drawing frames from `ticker`. On a terminal: hides the cursor, draws the first
    /// frame and arranges for the cursor to be shown again if the process is interrupted (Ctrl+C) or exits
    /// before the spinner is stopped. Otherwise: prints `message...` once and never schedules the ticker.
    let startWith (ticker: Ticker) (term: Terminal) (spinner: Spinner) (message: string) : Handle =
        startWithGuard ticker interruptGuard term spinner message

    /// Start a spinner that advances every 80 ms.
    let start (term: Terminal) (spinner: Spinner) (message: string) : Handle =
        startWith (every 80) term spinner message

    /// Change the message shown next to the spinner. Has no effect on a non-terminal, where output stays static.
    let update (handle: Handle) (message: string) : unit = handle.Update message

    /// Advance one frame and redraw now. The timer calls this; tests can call it directly.
    let tickOnce (handle: Handle) : unit = handle.Tick()

    /// Stop the spinner, clear its line, restore the cursor and write a final success line. Safe to call twice.
    let succeed (handle: Handle) (message: string) : unit = handle.Finish(true, message)

    /// Like `succeed`, but writes a failure line.
    let fail (handle: Handle) (message: string) : unit = handle.Finish(false, message)

    /// Run `work` under a spinner using `ticker`. Writes a success line on return, or a failure line
    /// (`message: <error>`) and re-raises if `work` throws. The cursor is always restored.
    let runWith (ticker: Ticker) (term: Terminal) (spinner: Spinner) (message: string) (work: unit -> 'a) : 'a =
        let h = startWith ticker term spinner message

        try
            let result = work ()
            succeed h message
            result
        with ex ->
            fail h (message + ": " + ex.Message)
            reraise ()

    /// `runWith` with the 80 ms timer.
    let run (term: Terminal) (spinner: Spinner) (message: string) (work: unit -> 'a) : 'a =
        runWith (every 80) term spinner message work

    /// The `Task` version of `runWith`: the spinner runs until the task completes, faults or is cancelled.
    /// The original exception is re-thrown with its stack trace.
    let runTaskWith
        (ticker: Ticker)
        (term: Terminal)
        (spinner: Spinner)
        (message: string)
        (work: unit -> Task<'a>)
        : Task<'a> =
        task {
            let h = startWith ticker term spinner message

            try
                let! result = work ()
                succeed h message
                return result
            with ex ->
                fail h (message + ": " + ex.Message)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex).Throw()
                return Unchecked.defaultof<'a>
        }

    /// `runTaskWith` with the 80 ms timer.
    let runTask (term: Terminal) (spinner: Spinner) (message: string) (work: unit -> Task<'a>) : Task<'a> =
        runTaskWith (every 80) term spinner message work

    /// Returns the current time in milliseconds, from any fixed starting point. Injected so tests control time.
    type Clock = unit -> int64

    /// A monotonic clock backed by `System.Diagnostics.Stopwatch`.
    let systemClock: Clock =
        let perMs = max 1L (Diagnostics.Stopwatch.Frequency / 1000L)
        fun () -> Diagnostics.Stopwatch.GetTimestamp() / perMs

    /// Like `progress`, but with an explicit `clock` and the minimum time between redraws, in milliseconds.
    /// On a terminal the first update and the final one (1.0) are always drawn; an update sooner than
    /// `minIntervalMs` after the last redraw is skipped without rendering, and a redraw that would write the
    /// same line again is skipped too. A skipped update shows on the next one that is drawn.
    let progressWith (clock: Clock) (minIntervalMs: int) (term: Terminal) (bar: ProgressBar) : float -> unit =
        let sync = obj ()
        let started = ref false
        let finished = ref false
        let lastDraw = ref 0L
        let lastLine = ref ""
        let lastProgress = ref 0.0
        let unsubscribe: (unit -> unit) ref = ref ignore

        // The bar is as wide as the terminal was when it was drawn: on a resize it is drawn again at the new
        // width straight away, instead of waiting for the next update.
        let onResize (_: int * int) =
            lock sync (fun () ->
                if started.Value && not finished.Value && term.IsTty then
                    let l = Progress.renderFor term.Glyphs bar lastProgress.Value (max 1 (term.Width() - 1))
                    lastLine.Value <- l
                    term.Write(clearLine + l))

        fun (p: float) ->
            lock sync (fun () ->
                if not finished.Value then
                    let p = Progress.clamp p
                    lastProgress.Value <- p
                    let line () = Progress.renderFor term.Glyphs bar p (max 1 (term.Width() - 1))

                    if term.IsTty then
                        let now = clock ()
                        let final = p >= 1.0

                        if final || not started.Value || now - lastDraw.Value >= int64 minIntervalMs then
                            let l = line ()

                            if final || not started.Value || l <> lastLine.Value then
                                if not started.Value then unsubscribe.Value <- term.OnResize onResize
                                started.Value <- true
                                lastDraw.Value <- now
                                lastLine.Value <- l
                                term.Write(clearLine + l + (if final then "\n" else ""))
                    elif p <= 0.0 && not started.Value then
                        started.Value <- true
                        term.Write(line () + "\n")
                    elif p >= 1.0 then
                        term.Write(line () + "\n")

                    if p >= 1.0 then
                        finished.Value <- true
                        unsubscribe.Value ())

    /// A progress reporter for `bar`; call it with 0.0 to 1.0 (clamped). On a terminal it redraws the line
    /// in place, at most every 50 ms (the first and final updates are always drawn), and ends it with a
    /// newline at 1.0, so reporting from a tight loop does not flood the terminal. Otherwise it prints one
    /// line at 0% and one at 100%, so logs are not flooded either. Calls after completion are ignored.
    let progress (term: Terminal) (bar: ProgressBar) : float -> unit =
        progressWith systemClock 50 term bar

    // ---- several bars and spinners at once ----

    type internal TaskState =
        { Id: int
          mutable Columns: LineColumn list
          mutable Message: string
          mutable Pos: int64
          mutable Len: int64 option
          mutable Unit: ProgressUnit
          Started: int64
          mutable Ended: int64 option
          mutable Outcome: (bool * string) option }

    /// A block of bars and spinners drawn together. Safe to use from several threads or tasks: one lock covers
    /// all state and all writes. Make one with `group`, add tasks with `addBar`, `addSpinner` or `addTask`,
    /// and `dispose` it (or `use` it) when done. Log with `println` or `suspend`, never with `printfn`.
    [<Sealed>]
    type Group internal (term: Terminal, clock: Clock, minIntervalMs: int) =
        let sync = obj ()
        let tasks = ResizeArray<TaskState>()
        let mutable nextId = 0
        let mutable drawn = 0
        let mutable lastLines: string list = []
        let mutable lastDraw = 0L
        let mutable everDrew = false
        let mutable tick = 0
        let mutable disposed = false
        let mutable ticker: IDisposable = null
        let mutable guard: IDisposable = null
        let mutable resizeWatch: unit -> unit = ignore

        let lines () =
            let now = clock ()

            tasks
            |> Seq.map (fun t ->
                { Columns = t.Columns
                  Outcome = t.Outcome
                  View =
                    { Message = t.Message
                      Pos = t.Pos
                      Len = t.Len
                      Unit = t.Unit
                      ElapsedMs = (defaultArg t.Ended now) - t.Started
                      Finished = t.Outcome.IsSome
                      Tick = tick } })
            |> List.ofSeq
            |> fun ts -> Multi.renderFor term.Glyphs term.Theme term.ColourLevel ts (max 1 (term.Width() - 1))

        // Redraw the block. Unless forced, skipped when too soon after the last redraw or when nothing changed.
        let draw (force: bool) =
            if term.IsTty && (force || not disposed) then
                let now = clock ()

                if force || not everDrew || now - lastDraw >= int64 minIntervalMs then
                    let ls = lines ()

                    if force || not everDrew || ls <> lastLines then
                        term.Write(Multi.redraw drawn ls)
                        drawn <- ls.Length
                        lastLines <- ls
                        lastDraw <- now
                        everDrew <- true

        let find (id: int) = tasks |> Seq.tryFind (fun t -> t.Id = id)

        member internal _.Begin(attach: Ticker, protect: Guard) =
            lock sync (fun () ->
                if term.IsTty then
                    term.Write hideCursor
                    guard <- protect (fun () -> lock sync (fun () -> if not disposed then term.Write showCursor))
                    // lines are laid out for the width at draw time: draw them again at the new width
                    resizeWatch <- term.OnResize(fun _ -> lock sync (fun () -> if not disposed && everDrew then draw true))

                    ticker <-
                        attach (fun () ->
                            lock sync (fun () ->
                                if not disposed then
                                    tick <- tick + 1
                                    draw false)))

        member internal _.Add(columns: LineColumn list, message: string, len: int64 option) : int =
            lock sync (fun () ->
                let id = nextId
                nextId <- nextId + 1

                tasks.Add
                    { Id = id
                      Columns = columns
                      Message = message
                      Pos = 0L
                      Len = len
                      Unit = Items
                      Started = clock ()
                      Ended = None
                      Outcome = None }

                if term.IsTty then draw true else term.Write(message + "...\n")
                id)

        member internal _.Update(id: int, change: TaskState -> unit) =
            lock sync (fun () ->
                match find id with
                | None -> ()
                | Some t ->
                    if t.Outcome.IsNone then
                        change t
                        draw false)

        member internal _.Finish(id: int, ok: bool, message: string) =
            lock sync (fun () ->
                match find id with
                | None -> ()
                | Some t ->
                    if t.Outcome.IsNone then
                        t.Outcome <- Some(ok, message)
                        t.Ended <- Some(clock ())

                        if term.IsTty then
                            draw true
                        else
                            term.Write((if ok then "done: " else "failed: ") + message + "\n"))

        member internal _.Remove(id: int) =
            lock sync (fun () ->
                if tasks.RemoveAll(fun t -> t.Id = id) > 0 then
                    draw true)

        member internal _.Println(text: string) =
            lock sync (fun () ->
                if term.IsTty && not disposed then
                    let ls = lines ()
                    term.Write(Multi.erase drawn + text + "\n" + Multi.redraw 0 ls)
                    drawn <- ls.Length
                    lastLines <- ls
                else
                    term.Write(text + "\n"))

        member internal _.Suspend(work: unit -> 'a) : 'a =
            lock sync (fun () ->
                if term.IsTty && not disposed then
                    term.Write(Multi.erase drawn + showCursor)
                    drawn <- 0

                    try
                        work ()
                    finally
                        term.Write hideCursor
                        draw true
                else
                    work ())

        member internal _.Close() =
            lock sync (fun () ->
                if not disposed then
                    if not (isNull ticker) then ticker.Dispose()
                    if not (isNull guard) then guard.Dispose()
                    resizeWatch ()
                    resizeWatch <- ignore
                    draw true
                    disposed <- true
                    if term.IsTty then term.Write showCursor)

        interface IDisposable with
            member g.Dispose() = g.Close()

    /// One bar or spinner in a `Group`.
    [<Sealed>]
    type TaskHandle internal (group: Group, id: int) =
        member internal _.Group = group
        member internal _.Id = id

    /// Like `group`, with an explicit clock, ticker and guard (for tests), and the minimum time between
    /// redraws in milliseconds. On a terminal: hides the cursor and animates spinners from `ticker`; the guard
    /// restores the cursor on Ctrl+C. Otherwise nothing animates.
    let groupWith (clock: Clock) (ticker: Ticker) (guard: Guard) (minIntervalMs: int) (term: Terminal) : Group =
        let g = new Group(term, clock, minIntervalMs)
        g.Begin(ticker, guard)
        g

    /// A group that redraws at most every 50 ms and advances spinners every 80 ms. On a terminal it redraws the
    /// whole block in place (cursor up and clear). Otherwise it prints `message...` when a task is added and
    /// `done: message` or `failed: message` when it finishes, and never redraws. Pass `Terminal.stderr ()`.
    let group (term: Terminal) : Group =
        groupWith systemClock (every 80) interruptGuard 50 term

    /// Add a task drawn with `columns` (see `Line`). `len` is the total, if known. The first line it draws
    /// shows position 0.
    let addTask (g: Group) (columns: LineColumn list) (message: string) (len: int64 option) : TaskHandle =
        TaskHandle(g, g.Add(columns, message, len))

    /// Add a bar for `len` steps drawn as `Line.classic`: `message [███░░░]  42%`.
    let addBar (g: Group) (message: string) (len: int64) : TaskHandle =
        addTask g Line.classic message (Some len)

    /// Add a spinner with a message, drawn as `Line.spinner`.
    let addSpinner (g: Group) (message: string) : TaskHandle =
        addTask g Line.spinner message None

    /// Set the position.
    let setPos (h: TaskHandle) (pos: int64) : unit =
        h.Group.Update(h.Id, fun t -> t.Pos <- max 0L pos)

    /// Add to the position.
    let incBy (h: TaskHandle) (delta: int64) : unit =
        h.Group.Update(h.Id, fun t -> t.Pos <- max 0L (t.Pos + delta))

    /// Change the message.
    let setMessage (h: TaskHandle) (message: string) : unit =
        h.Group.Update(h.Id, fun t -> t.Message <- message)

    /// Set or clear the length.
    let setLen (h: TaskHandle) (len: int64 option) : unit =
        h.Group.Update(h.Id, fun t -> t.Len <- len)

    /// Show counts as bytes (`12.3 MiB`) or items.
    let setUnit (h: TaskHandle) (unit: ProgressUnit) : unit =
        h.Group.Update(h.Id, fun t -> t.Unit <- unit)

    /// Replace the line with `✔ message`; it stays in the block. Safe to call twice.
    let finish (h: TaskHandle) (message: string) : unit = h.Group.Finish(h.Id, true, message)

    /// Like `finish`, with `✘ message`.
    let failTask (h: TaskHandle) (message: string) : unit = h.Group.Finish(h.Id, false, message)

    /// Take the task out of the block.
    let remove (h: TaskHandle) : unit = h.Group.Remove h.Id

    /// Write a line above the block without corrupting it: the block is cleared, the text printed and the
    /// block redrawn. When not a terminal it is just a line. Use this instead of `printfn` while a group is active.
    let println (g: Group) (text: string) : unit = g.Println text

    /// Run `work` with the block cleared and the cursor shown, for anything that writes to the terminal on its
    /// own (a prompt, a child process); the block is redrawn afterwards, even if `work` throws.
    let suspend (g: Group) (work: unit -> 'a) : 'a = g.Suspend work

    /// Draw the final state, leave the block on screen and restore the cursor. Safe to call twice.
    let dispose (g: Group) : unit = g.Close()

    // ---- wrapping a sequence ----

    let private lengthOf (source: seq<'a>) : int64 option =
        match box source with
        | :? System.Collections.Generic.ICollection<'a> as c -> Some(int64 c.Count)
        | :? System.Collections.Generic.IReadOnlyCollection<'a> as c -> Some(int64 c.Count)
        | _ -> None

    // The shared core. `acquire` runs when enumeration starts and says whether we own (and so dispose) the group.
    let private trackCore
        (acquire: unit -> Group * bool)
        (message: string)
        (len: int64 option)
        (source: seq<'a>)
        : seq<'a> =
        seq {
            let g, own = acquire ()
            let h = addTask g (Line.defaultTrack len) message len
            let n = ref 0L
            let completed = ref false

            try
                for x in source do
                    n.Value <- n.Value + 1L
                    incBy h 1L
                    yield x

                completed.Value <- true
            finally
                if completed.Value then
                    finish h message
                else
                    let total =
                        match len with
                        | Some l -> "/" + string l
                        | None -> ""

                    failTask h (message + " (stopped at " + string n.Value + total + ")")

                if own then dispose g
        }

    /// Add a progress display to a sequence, tqdm style: `items |> Driver.trackIn group "copy"`. Items pass
    /// through unchanged. The length is taken from the sequence when it has one (arrays, lists, sets, any
    /// `ICollection` or `IReadOnlyCollection`) and the task is a bar with ETA; otherwise it is a spinner with a
    /// running count and rate. The position counts the items handed out so far. The task ends as `✔ message`
    /// when the sequence is exhausted, or as `✘ message (stopped at n/len)` when the consumer stops early or throws.
    let trackIn (g: Group) (message: string) (source: seq<'a>) : seq<'a> =
        trackCore (fun () -> g, false) message (lengthOf source) source

    /// Like `trackIn`, with the length given for a sequence that does not know its own.
    let trackInN (g: Group) (message: string) (len: int64) (source: seq<'a>) : seq<'a> =
        trackCore (fun () -> g, false) message (Some len) source

    /// Like `trackIn`, on a group of its own that lives while the sequence is enumerated (it is created when
    /// enumeration starts and disposed when it ends). `files |> Driver.track (Terminal.stderr ()) "copy"`.
    let track (term: Terminal) (message: string) (source: seq<'a>) : seq<'a> =
        trackCore (fun () -> group term, true) message (lengthOf source) source

    /// Like `track`, with the length given for a sequence that does not know its own.
    let trackN (term: Terminal) (message: string) (len: int64) (source: seq<'a>) : seq<'a> =
        trackCore (fun () -> group term, true) message (Some len) source

    // ---- IProgress ----

    /// An `IProgress<float>` for a task, for APIs that report progress that way (`HttpClient` helpers, your
    /// own libraries). `Report p` takes 0.0 to 1.0 (clamped) and sets the position to `round (p * length)`; a
    /// task with no length gets one of 100, so the bar and percentage work. Reports are applied on the calling
    /// thread (unlike `System.Progress<T>`, which posts to a synchronization context), and are ignored once
    /// the task is finished.
    let asIProgress (h: TaskHandle) : IProgress<float> =
        { new IProgress<float> with
            member _.Report(p: float) =
                h.Group.Update(
                    h.Id,
                    fun t ->
                        let len =
                            match t.Len with
                            | Some l when l > 0L -> l
                            | _ ->
                                t.Len <- Some 100L
                                100L

                        t.Pos <- int64 (Math.Floor(Progress.clamp p * float len + 0.5))) }

    /// An `IProgress<float>` from a reporter such as `Driver.progress term bar`.
    let toIProgress (report: float -> unit) : IProgress<float> =
        { new IProgress<float> with
            member _.Report(p: float) = report p }
#endif
