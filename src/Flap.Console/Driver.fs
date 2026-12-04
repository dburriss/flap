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
        let mutable state = Spinner.start spinner
        let mutable text = message
        let mutable finished = false
        let mutable ticker: IDisposable = null
        let mutable guard: IDisposable = null

        let draw () =
            let next, frame = Spinner.tick state
            state <- next
            term.Write(frameLine (term.Width()) frame text)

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
                        let style = Style.empty |> Style.fg (if ok then Green else Red)
                        let symbol = Style.renderIf term.SupportsColour style (if ok then "✔" else "✘")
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

        fun (p: float) ->
            lock sync (fun () ->
                if not finished.Value then
                    let p = Progress.clamp p
                    let line () = Progress.render bar p (max 1 (term.Width() - 1))

                    if term.IsTty then
                        let now = clock ()
                        let final = p >= 1.0

                        if final || not started.Value || now - lastDraw.Value >= int64 minIntervalMs then
                            let l = line ()

                            if final || not started.Value || l <> lastLine.Value then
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
                        finished.Value <- true)

    /// A progress reporter for `bar`; call it with 0.0 to 1.0 (clamped). On a terminal it redraws the line
    /// in place, at most every 50 ms (the first and final updates are always drawn), and ends it with a
    /// newline at 1.0, so reporting from a tight loop does not flood the terminal. Otherwise it prints one
    /// line at 0% and one at 100%, so logs are not flooded either. Calls after completion are ignored.
    let progress (term: Terminal) (bar: ProgressBar) : float -> unit =
        progressWith systemClock 50 term bar
#endif
