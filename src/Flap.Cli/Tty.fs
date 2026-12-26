namespace Flap.Cli

open System
open System.Runtime.InteropServices
open Flap.Console
open Flap.Tui

/// Prompt keys from the controlling terminal (`/dev/tty`) instead of stdin, so `ls | flap choose` reads its data
/// on stdin and its keys from the person at the terminal.
///
/// The decoding is `Flap.Tui`'s: the bytes go through its `EventReader` (and `Decoder`), and each key press becomes a
/// `Flap.Console.Key` with `KeyPress.toKey`. Opening `/dev/tty`, waiting on it and its raw mode are `Flap.Tui`'s
/// `ControllingTerminal` too; what is left here is turning events into prompt keys and putting the terminal back on
/// the ways out that skip `finally`.
///
/// Raw mode is held only while a key is awaited, like `Console.ReadKey`: a prompt draws between keys, and drawing
/// needs the terminal's normal output processing (`\n` back to column 0), which raw mode turns off. Ctrl+C typed
/// while a key is awaited is the byte 3, so the prompt sees `Ctrl 'c'`.
module Tty =

    /// Keys from `source`, decoded. `raw ()` enters raw mode and returns the function that leaves it; it is called
    /// only when bytes must be read (a key already decoded is handed out without it), and the terminal is always put
    /// back, also when reading fails. Key presses that `Key` cannot say (function keys, Alt, Shift, Ctrl with
    /// anything but a letter) are skipped; a bracketed paste types its printable characters. `None` at the end of
    /// the input. Not thread-safe.
    let readKey (raw: unit -> (unit -> unit)) (source: InputSource) : unit -> Key option =
        let pending = Collections.Generic.Queue<Key>()
        // Raw mode starts lazily, with the first read the decoder makes, and lasts until the key is found.
        let mutable restore: (unit -> unit) option = None

        let guarded =
            { Read =
                fun timeout ->
                    if restore.IsNone then restore <- Some(raw ())
                    source.Read timeout }

        let events = EventReader.create EventReader.defaultEscapeTimeoutMs guarded

        let enqueue (e: Event) =
            match e with
            | Event.Key press ->
                match KeyPress.toKey press with
                | Some k -> pending.Enqueue k
                | None -> ()
            | Event.Paste text ->
                for c in text do
                    if not (Char.IsControl c) then pending.Enqueue(Key.Character c)
            | _ -> ()

        let rec next () : Key option =
            if pending.Count > 0 then
                Some(pending.Dequeue())
            else
                match events () with
                | Some e ->
                    enqueue e
                    next ()
                | None -> None

        fun () ->
            try
                next ()
            finally
                match restore with
                | Some r ->
                    restore <- None
                    r ()
                | None -> ()

    /// The `TerminalInput` for prompts. `terminal` is the controlling terminal as a byte source and its raw mode,
    /// or `None` when there is none: then `IsInputTty` is false (prompts fall back to their non-interactive
    /// behaviour) and `ReadKey` gives `None`. `TERM=dumb` counts as no terminal, as for `TerminalInput.system`.
    /// Lines (`ReadLine`) come from `readLine`, which is stdin.
    let input
        (terminal: (InputSource * (unit -> (unit -> unit))) option)
        (term: string option)
        (readLine: unit -> string option)
        : TerminalInput =
        match terminal with
        | Some(source, raw) when Capability.supportsAnimation true term ->
            { IsInputTty = true
              ReadKey = readKey raw source
              ReadLine = readLine }
        | _ ->
            { IsInputTty = false
              ReadKey = fun () -> None
              ReadLine = readLine }

    /// Ask the terminal something: send `query` with `write` and return what comes back (a character a byte), up to
    /// where `isComplete` says the answer ends, or as much as came within `timeoutMs`. Raw mode is held meanwhile,
    /// so the answer is neither shown nor held back until Enter, and always put back. A key pressed at that moment
    /// arrives in the answer and is lost. Not for use while a key is awaited: both read the same terminal.
    let ask
        (raw: unit -> (unit -> unit))
        (source: InputSource)
        (write: string -> unit)
        (timeoutMs: int)
        (query: string)
        (isComplete: string -> bool)
        : string =
        let answer = Text.StringBuilder()
        let clock = Diagnostics.Stopwatch.StartNew()
        let restore = raw ()

        let rec read () =
            let left = timeoutMs - int clock.ElapsedMilliseconds

            if left > 0 then
                match source.Read left with
                | ReadResult.Data bytes ->
                    answer.Append(Text.Encoding.Latin1.GetString bytes) |> ignore
                    if not (isComplete (answer.ToString())) then read ()
                | ReadResult.TimedOut
                | ReadResult.EndOfInput -> ()

        try
            write query
            read ()
        finally
            restore ()

        answer.ToString()

    // ---- the real terminal (Unix) ------------------------------------------------------------------------

    module private Native =
        [<DllImport("libc", EntryPoint = "tcgetpgrp")>]
        extern int tcgetpgrp(int fd)

        [<DllImport("libc", EntryPoint = "getpgrp")>]
        extern int getpgrp()

    /// Whether this process is in the foreground of the terminal on stdout. The system stops a background job
    /// (`flap ... &`) that reads from its terminal or changes its mode.
    let private isForeground () : bool = Native.tcgetpgrp 1 = Native.getpgrp ()

    /// `ask` on the controlling terminal, waiting up to a second (an answer over a slow connection takes a while,
    /// and nearly every terminal gives one). `None` when it cannot be asked: a background job, or it cannot be
    /// written to.
    let askTerminal
        (source: InputSource, raw: unit -> (unit -> unit))
        (query: string)
        (isComplete: string -> bool)
        : string option =
        try
            if not (isForeground ()) then
                None
            else
                use out = new IO.FileStream("/dev/tty", IO.FileMode.Open, IO.FileAccess.Write, IO.FileShare.ReadWrite, 1, false)

                let write (text: string) =
                    out.Write(ReadOnlySpan(Text.Encoding.ASCII.GetBytes text))
                    out.Flush()

                Some(ask raw source write 1000 query isComplete)
        with
        | :? IO.IOException
        | :? UnauthorizedAccessException -> None

    let private gate = obj ()

    /// The restore of the raw mode in force, if any.
    let mutable private active: (unit -> unit) option = None

    /// Kept so the handlers stay registered.
    let mutable private signals: PosixSignalRegistration list = []

    /// Put the terminal back if a key read left it in raw mode: for exits that skip `finally` (Ctrl+C sent as a
    /// signal, the process ending). Safe to call at any time and more than once.
    let restore () : unit =
        let r = lock gate (fun () -> active)
        match r with
        | Some r -> r ()
        | None -> ()

    /// Raw mode from `enter` (`RawMode.enterOn` the terminal's descriptor), recorded for `restore`. When it cannot
    /// be entered the restore does nothing (keys still arrive, only echoed and line by line).
    let private tracked (enter: unit -> Result<unit -> unit, string>) () : unit -> unit =
        match enter () with
        | Error _ -> ignore
        | Ok back ->
            let undo () =
                back ()
                lock gate (fun () -> active <- None)
            lock gate (fun () -> active <- Some undo)
            undo

    /// The controlling terminal, opened for reading keys (`ControllingTerminal` in `Flap.Tui`), or `None` when the
    /// process has none (`setsid`, a daemon, most CI) or this is Windows. The descriptor stays open for the life of
    /// the process.
    let open' () : (InputSource * (unit -> (unit -> unit))) option =
        match ControllingTerminal.open' () with
        | None -> None
        | Some(source, enter) ->
            AppDomain.CurrentDomain.ProcessExit.Add(fun _ -> restore ())
            AppDomain.CurrentDomain.UnhandledException.Add(fun _ -> restore ())
            // A signal that ends the process skips `finally` and (under Native AOT) `ProcessExit`. SIGINT is
            // left to `Program.fs` (Console.CancelKeyPress), which calls `restore` too.
            signals <-
                [ PosixSignal.SIGTERM; PosixSignal.SIGHUP; PosixSignal.SIGQUIT ]
                |> List.map (fun signal -> PosixSignalRegistration.Create(signal, fun _ -> restore ()))
            Some(source, tracked enter)
