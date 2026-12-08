/// Raw mode on Unix, two ways, so both can be tried under Native AOT.
module Flap.TuiSpike.RawMode

open System.Runtime.InteropServices

module private Native =
    // termios layout differs between macOS and Linux, so the struct is an opaque byte buffer and the layout
    // work is left to libc: tcgetattr to read, cfmakeraw to edit, tcsetattr to apply.
    [<DllImport("libc", EntryPoint = "tcgetattr")>]
    extern int tcgetattr(int fd, nativeint termios)

    [<DllImport("libc", EntryPoint = "tcsetattr")>]
    extern int tcsetattr(int fd, int actions, nativeint termios)

    [<DllImport("libc", EntryPoint = "cfmakeraw")>]
    extern void cfmakeraw(nativeint termios)

/// Undoes raw mode. Safe to call twice.
type Restore = unit -> unit

/// Way 1: tcgetattr / cfmakeraw / tcsetattr through P/Invoke.
let enterPInvoke () : Result<Restore, string> =
    let size = 256 // the real struct is 60 (Linux) or 72 (macOS) bytes
    let saved = Marshal.AllocHGlobal size
    let raw = Marshal.AllocHGlobal size

    if Native.tcgetattr (0, saved) <> 0 then
        Marshal.FreeHGlobal saved
        Marshal.FreeHGlobal raw
        Error "tcgetattr failed (stdin is not a terminal?)"
    else
        // copy the saved attributes, then make the copy raw
        let tmp: byte[] = Array.zeroCreate size
        Marshal.Copy(saved, tmp, 0, size)
        Marshal.Copy(tmp, 0, raw, size)
        Native.cfmakeraw raw

        if Native.tcsetattr (0, 0, raw) <> 0 then
            Error "tcsetattr failed"
        else
            let mutable restored = false
            let gate = obj ()

            Ok(fun () ->
                lock gate (fun () ->
                    if not restored then
                        restored <- true
                        Native.tcsetattr (0, 0, saved) |> ignore))

/// Run `stty args` against our own terminal (the child inherits stdin) and return its stdout.
let private stty (args: string) : string option =
    try
        let psi = System.Diagnostics.ProcessStartInfo("stty", args)
        psi.RedirectStandardOutput <- true
        psi.UseShellExecute <- false
        use p = System.Diagnostics.Process.Start psi
        let out = p.StandardOutput.ReadToEnd()
        p.WaitForExit()
        if p.ExitCode = 0 then Some(out.Trim()) else None
    with _ ->
        None

/// Way 2: `stty -g` to save, `stty raw -echo` to enter, `stty <saved>` to restore.
let enterStty () : Result<Restore, string> =
    match stty "-g" with
    | None -> Error "stty -g failed (no stty, or stdin is not a terminal)"
    | Some saved ->
        match stty "raw -echo" with
        | None -> Error "stty raw -echo failed"
        | Some _ ->
            let mutable restored = false
            let gate = obj ()

            Ok(fun () ->
                lock gate (fun () ->
                    if not restored then
                        restored <- true
                        stty saved |> ignore))
