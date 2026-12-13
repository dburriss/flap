module Flap.Tests.PluginSignalTests

// A real child process and a real signal, so no fake `PluginEnv`. The test process signals itself: the host's
// SIGTERM registration swallows it and forwards it to the child, so the test run survives. Every test that does this
// is in this one module (one class, run serially), so no other `exec` is registered meanwhile.

open System
open System.IO
open System.Runtime.InteropServices
open System.Threading
open System.Threading.Tasks
open Xunit
open Flap

module private Native =
    [<DllImport("libc", EntryPoint = "kill")>]
    extern int kill(int pid, int signal)

let private unix = not (RuntimeInformation.IsOSPlatform OSPlatform.Windows)

// A plugin that writes `ready`, then waits; on SIGTERM it writes `got-term` and exits with 7.
let private withPlugin (body: string -> string -> unit) =
    let dir = Path.Combine(Path.GetTempPath(), "flap-sigterm-" + Guid.NewGuid().ToString "N")
    Directory.CreateDirectory dir |> ignore
    try
        let marker = Path.Combine(dir, "marker")
        let script = Path.Combine(dir, "plugin.sh")
        File.WriteAllText(
            script,
            "#!/bin/sh\ntrap 'echo got-term >> \"$1\"; exit 7' TERM\necho ready >> \"$1\"\nwhile true; do sleep 0.1; done\n"
        )
        File.SetUnixFileMode(script, UnixFileMode.UserRead ||| UnixFileMode.UserWrite ||| UnixFileMode.UserExecute)
        body script marker
    finally
        try Directory.Delete(dir, true) with _ -> ()

let private ready (marker: string) =
    File.Exists marker && (File.ReadAllText marker).Contains "ready"

let private waitReady (marker: string) =
    let deadline = DateTime.UtcNow.AddSeconds 20.0
    while not (ready marker) && DateTime.UtcNow < deadline do
        Thread.Sleep 20
    Assert.True(ready marker, "the plugin did not start")

let private termSelf () =
    Assert.Equal(0, Native.kill (Environment.ProcessId, 15))

[<Fact>]
let ``Exec forwards SIGTERM to the plugin and returns its exit code`` () =
    if unix then
        withPlugin (fun script marker ->
            let env = PluginEnv.system ()
            let run = Task.Run(fun () -> env.Exec script (Arguments [ marker ]) [])
            waitReady marker
            termSelf ()
            Assert.True(run.Wait(TimeSpan.FromSeconds 20.0), "the host did not return")
            Assert.Equal(7, run.Result)
            Assert.Contains("got-term", File.ReadAllText marker))

[<Fact>]
let ``ExecTask forwards SIGTERM to the plugin and returns its exit code`` () =
    if unix then
        withPlugin (fun script marker ->
            let env = PluginEnv.system ()
            let run = env.ExecTask.Value script (Arguments [ marker ]) []
            waitReady marker
            termSelf ()
            Assert.True(run.Wait(TimeSpan.FromSeconds 20.0), "the host did not return")
            Assert.Equal(7, run.Result)
            Assert.Contains("got-term", File.ReadAllText marker))
