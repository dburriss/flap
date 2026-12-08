/// The `stty` fallback for raw mode. The termios P/Invoke way moved to `Flap.Tui.RawMode`.
module Flap.TuiSpike.RawMode

/// Undoes raw mode. Safe to call twice.
type Restore = unit -> unit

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
