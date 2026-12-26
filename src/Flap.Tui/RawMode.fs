namespace Flap.Tui

#if !FABLE_COMPILER

open System
open System.Runtime.InteropServices

/// Puts a terminal (stdin's, or any descriptor's) in raw mode, so key presses arrive one at a time, unechoed and unprocessed (Ctrl+C
/// is the byte 3, not a signal). .NET only.
///
/// Unix (macOS, Linux) uses `tcgetattr`, `cfmakeraw` and `tcsetattr` through P/Invoke: no child process, and it
/// works under Native AOT. The `termios` struct is an opaque buffer that libc edits, because its layout differs
/// by platform. Windows is not implemented yet and returns an error.
[<RequireQualifiedAccess>]
module RawMode =

    module private Native =
        [<DllImport("libc", EntryPoint = "tcgetattr")>]
        extern int tcgetattr(int fd, nativeint termios)

        [<DllImport("libc", EntryPoint = "tcsetattr")>]
        extern int tcsetattr(int fd, int actions, nativeint termios)

        [<DllImport("libc", EntryPoint = "cfmakeraw")>]
        extern void cfmakeraw(nativeint termios)

    // The real struct is 60 bytes (Linux) or 72 (macOS); leave room.
    let private termiosSize = 256

    /// Switch the terminal open as descriptor `fd` to raw mode (see `enter`; `ControllingTerminal` uses it for
    /// `/dev/tty`).
    let enterOn (fd: int) : Result<unit -> unit, string> =
        if RuntimeInformation.IsOSPlatform OSPlatform.Windows then
            Error "raw mode is not implemented on Windows yet"
        else
            let saved = Marshal.AllocHGlobal termiosSize
            let raw = Marshal.AllocHGlobal termiosSize

            let free () =
                Marshal.FreeHGlobal saved
                Marshal.FreeHGlobal raw

            try
                if Native.tcgetattr (fd, saved) <> 0 then
                    free ()
                    Error((if fd = 0 then "stdin" else "descriptor " + string fd) + " is not a terminal (tcgetattr failed)")
                else
                    let copy: byte[] = Array.zeroCreate termiosSize
                    Marshal.Copy(saved, copy, 0, termiosSize)
                    Marshal.Copy(copy, 0, raw, termiosSize)
                    Native.cfmakeraw raw

                    if Native.tcsetattr (fd, 0, raw) <> 0 then
                        free ()
                        Error "tcsetattr failed"
                    else
                        let gate = obj ()
                        let mutable restored = false
                        let mutable hook: UnhandledExceptionEventHandler = null

                        let restore () =
                            lock gate (fun () ->
                                if not restored then
                                    restored <- true
                                    Native.tcsetattr (fd, 0, saved) |> ignore
                                    free ()

                                    if not (isNull hook) then
                                        AppDomain.CurrentDomain.UnhandledException.RemoveHandler hook)

                        hook <- UnhandledExceptionEventHandler(fun _ _ -> restore ())
                        AppDomain.CurrentDomain.UnhandledException.AddHandler hook
                        Ok restore
            with e ->
                free ()
                Error("raw mode failed: " + e.Message)

    /// Switch stdin (fd 0) to raw mode. On success returns a restore function that puts the terminal back as it
    /// was. The restore is idempotent and lock-guarded, so it is safe to call from a `finally`, a signal handler
    /// and again by hand; it also runs by itself on `AppDomain.UnhandledException`, because an unhandled
    /// exception ends the process without running `finally` blocks. It cannot run on SIGKILL. The error is a
    /// message when stdin is not a terminal or the platform is not supported.
    let enter () : Result<unit -> unit, string> = enterOn 0
#endif
