namespace Flap.Cli

open System
open System.IO
open System.Runtime.InteropServices
open Flap.Console
open Flap.Tui

/// Prompt keys from the controlling terminal (`/dev/tty`) instead of stdin, so `ls | flap choose` reads its data
/// on stdin and its keys from the person at the terminal.
///
/// The decoding is `Flap.Tui`'s: the bytes go through its `EventReader` (and `Decoder`), and each key press becomes a
/// `Flap.Console.Key` with `KeyPress.toKey`. What is left here is thin: opening `/dev/tty`, waiting on it with a
/// timeout (`select`), and raw mode on that descriptor (`RawMode` in `Flap.Tui` only does stdin).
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

    // ---- the real terminal (Unix) ------------------------------------------------------------------------

    module private Native =
        [<DllImport("libc", EntryPoint = "tcgetattr")>]
        extern int tcgetattr(int fd, nativeint termios)

        [<DllImport("libc", EntryPoint = "tcsetattr")>]
        extern int tcsetattr(int fd, int actions, nativeint termios)

        [<DllImport("libc", EntryPoint = "cfmakeraw")>]
        extern void cfmakeraw(nativeint termios)

        // `select`, not `poll`: macOS's `poll` does not work on terminal devices (it reports POLLNVAL). The sets and
        // the timeout are byte buffers (see `source`); a null timeout waits for as long as it takes.
        [<DllImport("libc", EntryPoint = "select", SetLastError = true)>]
        extern int select(int nfds, byte[] readfds, nativeint writefds, nativeint errorfds, byte[] timeout)

    // The real struct is 60 bytes (Linux) or 72 (macOS); leave room.
    let private termiosSize = 256
    // An fd_set is 1024 bits on macOS and Linux, and on little-endian machines bit n is bit n % 8 of byte n / 8 on
    // both (their words are 32 and 64 bits). A timeval is 16 bytes on both 64-bit platforms: seconds as 64 bits,
    // then microseconds (32 bits on macOS, 64 on Linux; the high half is zero either way).
    let private fdSetSize = 128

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

    /// Raw mode on `fd`, with the restore. When it cannot be entered the restore does nothing (keys still arrive,
    /// only echoed and line by line).
    let private rawMode (fd: int) () : unit -> unit =
        let saved = Marshal.AllocHGlobal termiosSize
        let raw = Marshal.AllocHGlobal termiosSize
        let free () =
            Marshal.FreeHGlobal saved
            Marshal.FreeHGlobal raw

        if Native.tcgetattr (fd, saved) <> 0 then
            free ()
            ignore
        else
            let copy: byte[] = Array.zeroCreate termiosSize
            Marshal.Copy(saved, copy, 0, termiosSize)
            Marshal.Copy(copy, 0, raw, termiosSize)
            Native.cfmakeraw raw

            if Native.tcsetattr (fd, 0, raw) <> 0 then
                free ()
                ignore
            else
                let mutable restored = false
                let back () =
                    lock gate (fun () ->
                        if not restored then
                            restored <- true
                            Native.tcsetattr (fd, 0, saved) |> ignore
                            free ()
                            active <- None)
                lock gate (fun () -> active <- Some back)
                back

    /// `fd` as a byte source: `select` waits up to the timeout, then one `read` takes what arrived.
    let private source (stream: FileStream) (fd: int) : InputSource =
        let buffer: byte[] = Array.zeroCreate 1024
        let rec read (timeoutMs: int) : ReadResult =
            let set: byte[] = Array.zeroCreate fdSetSize
            set.[fd / 8] <- byte (1 <<< (fd % 8))
            let timeval =
                if timeoutMs < 0 then
                    null
                else
                    let t: byte[] = Array.zeroCreate 16
                    BitConverter.GetBytes(int64 (timeoutMs / 1000)).CopyTo(t, 0)
                    BitConverter.GetBytes(int32 ((timeoutMs % 1000) * 1000)).CopyTo(t, 8)
                    t
            let n = Native.select (fd + 1, set, 0n, 0n, timeval)
            if n = 0 then
                ReadResult.TimedOut
            elif n < 0 then
                // EINTR (4 on macOS and Linux): a signal, such as a resize, arrived while waiting
                if Marshal.GetLastPInvokeError() = 4 then read timeoutMs else ReadResult.EndOfInput
            else
                let got = stream.Read(buffer, 0, buffer.Length)
                if got <= 0 then ReadResult.EndOfInput else ReadResult.Data(Array.sub buffer 0 got)
        { Read = read }

    /// The controlling terminal, opened for reading keys, or `None` when the process has none (`setsid`, a daemon,
    /// most CI) or this is Windows. The descriptor stays open for the life of the process.
    let open' () : (InputSource * (unit -> (unit -> unit))) option =
        if RuntimeInformation.IsOSPlatform OSPlatform.Windows then
            None
        else
            try
                let stream = new FileStream("/dev/tty", FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1, false)
                let fd = int (stream.SafeFileHandle.DangerousGetHandle())
                if fd >= fdSetSize * 8 || not BitConverter.IsLittleEndian then
                    failwith "the terminal's descriptor does not fit an fd_set"
                AppDomain.CurrentDomain.ProcessExit.Add(fun _ -> restore ())
                AppDomain.CurrentDomain.UnhandledException.Add(fun _ -> restore ())
                // A signal that ends the process skips `finally` and (under Native AOT) `ProcessExit`. SIGINT is
                // left to `Program.fs` (Console.CancelKeyPress), which calls `restore` too.
                signals <-
                    [ PosixSignal.SIGTERM; PosixSignal.SIGHUP; PosixSignal.SIGQUIT ]
                    |> List.map (fun signal -> PosixSignalRegistration.Create(signal, fun _ -> restore ()))
                Some(source stream fd, rawMode fd)
            with _ ->
                None
