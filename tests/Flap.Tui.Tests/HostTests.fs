/// `Host.ofTerminalWith`: the real host with keys from a given source and its own raw mode, for programs whose
/// stdin carries data (keys from the controlling terminal instead). Runs the real loop on its threads, so each test
/// ends by itself: the script ends with `q`, or the input ends.
module Flap.Tui.Tests.HostTests

open System.Text
open Xunit
open Flap.Console
open Flap.Tui
open Flap.Tui.Tests.ProgramHelpers

let private bytes (s: string) = ScriptStep.Bytes(Encoding.UTF8.GetBytes s)

// A terminal that is a tty, 20 by 5, and keeps what is written.
let private terminal (sb: StringBuilder) : Terminal =
    { Terminal.system () with
        Write = fun s -> lock sb (fun () -> sb.Append s |> ignore)
        Width = fun () -> 20
        Height = fun () -> 5
        IsTty = true
        OnResize = Terminal.noResize }

let private runOn (host: Host) =
    // the facts of this process (CI set, stdout redirected) must not decide whether the loop runs
    let host =
        { host with
            Environment =
                { StdinIsTerminal = true
                  OutputIsTerminal = true
                  Ci = false
                  Term = Some "xterm-256color" } }

    Tui.runWith host { Tui.options with Mode = Mode.AlternateScreen } NoTerminal.Fail counter

[<Fact>]
let ``keys come from the given source, in its raw mode, handed back at the end`` () =
    let sb = StringBuilder()
    let log = ResizeArray<string>()

    let raw () =
        log.Add "raw on"
        Ok(fun () -> log.Add "raw off")

    let host = Host.ofTerminalWith (terminal sb) (fun () -> InputSource.scripted [ bytes "++"; bytes "q" ]) raw

    match runOn host with
    | Outcome.Quit(m, QuitReason.Requested) -> Assert.Equal(2, m.Count)
    | other -> failwith (string other)

    Assert.Equal<string list>([ "raw on"; "raw off" ], List.ofSeq log)
    Assert.Contains("Count: 2", sb.ToString())

[<Fact>]
let ``a raw mode that cannot be entered fails the run`` () =
    let host = Host.ofTerminalWith (terminal (StringBuilder())) (fun () -> InputSource.scripted []) (fun () -> Error "no tty")

    match runOn host with
    | Outcome.Failed message -> Assert.Contains("no tty", message)
    | other -> failwith (string other)

[<Fact>]
let ``the end of the input ends the run`` () =
    let host = Host.ofTerminalWith (terminal (StringBuilder())) (fun () -> InputSource.scripted [ bytes "+" ]) (fun () -> Ok ignore)

    match runOn host with
    | Outcome.Quit(m, QuitReason.InputClosed) -> Assert.Equal(1, m.Count)
    | other -> failwith (string other)

[<Fact>]
let ``a host over keys from a terminal says stdin is a terminal`` () =
    let host = Host.ofTerminalWith (terminal (StringBuilder())) (fun () -> InputSource.scripted []) (fun () -> Ok ignore)
    Assert.True host.Environment.StdinIsTerminal
    Assert.True host.Environment.OutputIsTerminal
