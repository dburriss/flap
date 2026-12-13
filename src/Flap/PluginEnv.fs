namespace Flap

open System
open System.Threading.Tasks

#if !FABLE_COMPILER
/// The real `PluginEnv`, on .NET: the process environment, `System.IO` and `System.Diagnostics.Process`.
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module PluginEnv =

    let private start (path: string) (args: ProcessArgs) (vars: (string * string) list) (redirect: bool) : System.Diagnostics.Process =
        let psi = System.Diagnostics.ProcessStartInfo(path)
        match args with
        | Arguments xs ->
            for a in xs do
                psi.ArgumentList.Add a
        | RawCommandLine line -> psi.Arguments <- line
        psi.UseShellExecute <- false
        if redirect then
            psi.RedirectStandardInput <- true
            psi.RedirectStandardOutput <- true
            psi.RedirectStandardError <- true
        for (k, v) in vars do
            psi.Environment.[k] <- v
        System.Diagnostics.Process.Start psi

    let private isExecutable (path: string) : bool =
        System.IO.File.Exists path
#if NET7_0_OR_GREATER
        && (System.OperatingSystem.IsWindows()
            || (System.IO.File.GetUnixFileMode path
                &&& (System.IO.UnixFileMode.UserExecute ||| System.IO.UnixFileMode.GroupExecute ||| System.IO.UnixFileMode.OtherExecute))
               <> enum 0)
#endif

    // `chmod +x` for the owner, the group and others, where a file has permissions at all.
    let private makeExecutable (path: string) : unit =
#if NET7_0_OR_GREATER
        if not (System.OperatingSystem.IsWindows()) then
            System.IO.File.SetUnixFileMode(
                path,
                System.IO.File.GetUnixFileMode path
                ||| System.IO.UnixFileMode.UserExecute
                ||| System.IO.UnixFileMode.GroupExecute
                ||| System.IO.UnixFileMode.OtherExecute
            )
#else
        ()
#endif

    // The running program's own path; `dotnet app.dll` has none that a plugin could call back.
    let private hostBin () : string option =
#if NET6_0_OR_GREATER
        match System.Environment.ProcessPath with
        | null -> None
        | p when System.IO.Path.GetFileNameWithoutExtension p = "dotnet" -> None
        | p -> Some p
#else
        None
#endif

#if NET6_0_OR_GREATER
    module private Native =
        [<System.Runtime.InteropServices.DllImport("libc", EntryPoint = "kill")>]
        extern int kill(int pid, int signal)

    // Start the one plugin this host runs, and forward SIGTERM to it, so `kill <host pid>` stops the plugin (which can
    // then restore the terminal) instead of orphaning it. The handler is registered before the plugin starts: a SIGTERM
    // in between is held and sent as soon as the plugin exists, never allowed to kill the host. There is no managed way
    // to send SIGTERM (`Process.Kill` is SIGKILL), hence libc `kill`. SIGINT and SIGHUP need no forwarding: the terminal
    // and the kernel signal the whole process group. Not on Windows. Dispose when the plugin has exited.
    let private startForwardingTerm (start: unit -> System.Diagnostics.Process) : System.Diagnostics.Process * IDisposable =
        if System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform System.Runtime.InteropServices.OSPlatform.Windows then
            start (),
            { new IDisposable with
                member _.Dispose() = () }
        else
            let gate = obj ()
            let child = ref (null: System.Diagnostics.Process)
            let pending = ref false

            let send (p: System.Diagnostics.Process) =
                try
                    if not p.HasExited then Native.kill (p.Id, 15) |> ignore
                with _ ->
                    ()

            let registration =
                System.Runtime.InteropServices.PosixSignalRegistration.Create(
                    System.Runtime.InteropServices.PosixSignal.SIGTERM,
                    fun ctx ->
                        // Keep the host alive: it waits for the plugin and returns its exit code.
                        ctx.Cancel <- true

                        lock gate (fun () ->
                            match child.Value with
                            | null -> pending.Value <- true
                            | p -> send p)
                )

            let p =
                try
                    start ()
                with _ ->
                    registration.Dispose()
                    reraise ()

            lock gate (fun () ->
                child.Value <- p
                if pending.Value then send p)

            p, (registration :> IDisposable)
#else
    // netstandard2.1 cannot register for signals: SIGTERM is not forwarded.
    let private startForwardingTerm (start: unit -> System.Diagnostics.Process) : System.Diagnostics.Process * IDisposable =
        start (),
        { new IDisposable with
            member _.Dispose() = () }
#endif

    /// Run with stdio inherited and wait; the exit code (`128 + n` when a signal `n` ended it, as the shell reports).
    let private exec (path: string) (args: ProcessArgs) (vars: (string * string) list) : int =
        let p, forward = startForwardingTerm (fun () -> start path args vars false)
        use p = p
        use _forward = forward
        p.WaitForExit()
        p.ExitCode

    let private execTask (path: string) (args: ProcessArgs) (vars: (string * string) list) : Task<int> =
        // `Process.WaitForExitAsync` is not in netstandard2.1: wait for the `Exited` event instead.
        let done' = TaskCompletionSource<int>()
        let p, forward = startForwardingTerm (fun () -> start path args vars false)
        p.EnableRaisingEvents <- true
        p.Exited.Add(fun _ ->
            let code = p.ExitCode
            forward.Dispose()
            p.Dispose()
            done'.TrySetResult code |> ignore)
        done'.Task

    // Stdin closed, stdout read, stderr drained (so a chatty plugin cannot block); killed after `timeout`.
    let private capture (path: string) (args: ProcessArgs) (vars: (string * string) list) (timeout: TimeSpan) : Result<string, string> =
        try
            use p = start path args vars true
            p.StandardInput.Close()
            let out = p.StandardOutput.ReadToEndAsync()
            let err = p.StandardError.ReadToEndAsync()
            if p.WaitForExit(int timeout.TotalMilliseconds) then
                p.WaitForExit()
                err.Wait()
                if p.ExitCode = 0 then Ok out.Result else Error("exited with code " + string p.ExitCode)
            else
                (try
#if NET5_0_OR_GREATER
                    p.Kill true
#else
                    p.Kill()
#endif
                 with _ -> ())
                Error("no answer within " + string (int timeout.TotalMilliseconds) + " ms")
        with ex ->
            Error ex.Message

    /// The real environment, files and processes. `Plugins.run` and `runTask` use it.
    let system () : PluginEnv =
        { Env =
            fun name ->
                match System.Environment.GetEnvironmentVariable name with
                | null -> None
                | v -> Some v
          ListDir =
            fun dir ->
                try
                    if System.IO.Directory.Exists dir then
                        System.IO.Directory.GetFileSystemEntries dir |> Array.map System.IO.Path.GetFileName |> List.ofArray
                    else
                        []
                with _ ->
                    []
          IsExecutable = isExecutable
          Stat =
            fun path ->
                try
                    let f = System.IO.FileInfo path
                    if f.Exists then Some { Size = f.Length; Modified = f.LastWriteTimeUtc.Ticks } else None
                with _ ->
                    None
          ReadFile =
            fun path ->
                try
                    if System.IO.File.Exists path then Some(System.IO.File.ReadAllText path) else None
                with _ ->
                    None
          WriteFile =
            fun path text ->
                match System.IO.Path.GetDirectoryName path with
                | null | "" -> ()
                | dir -> System.IO.Directory.CreateDirectory dir |> ignore
                System.IO.File.WriteAllText(path, text)
          CreateDirectory = fun dir -> System.IO.Directory.CreateDirectory dir |> ignore
          CopyFile =
            fun source target ->
                match System.IO.Path.GetDirectoryName target with
                | null | "" -> ()
                | dir -> System.IO.Directory.CreateDirectory dir |> ignore
                System.IO.File.Copy(source, target, true)
          DeleteDirectory = fun dir -> if System.IO.Directory.Exists dir then System.IO.Directory.Delete(dir, true)
          MakeExecutable = makeExecutable
          Exec = exec
          ExecTask = Some execTask
          Capture = capture
          HostBin = hostBin ()
          Os = Dirs.currentOs () }
#endif
