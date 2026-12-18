/// The C# twins of the interactive parts of Flap.Console (terminal, prompts, spinners, recording) behave like the F#
/// functions they wrap. Everything runs on a fake terminal and scripted input: nothing reads the console.
module Flap.CSharp.Tests.ConsoleInteractiveTests

open System
open System.Text
open Xunit
open Flap.Console
open Flap.CSharp

/// A terminal that writes to `sb`, the same one for the F# and the C# calls.
let private fake (sb: StringBuilder) = ConsoleTerminal.Create(Action<string>(fun s -> sb.Append s |> ignore))

/// A terminal that counts as interactive, which a prompt needs before it reads keys (otherwise it takes its default).
let private fakeTty (sb: StringBuilder) = ConsoleTerminal.Create(Action<string>(fun s -> sb.Append s |> ignore), isTty = true)

let private scripted (keys: Key list) = ConsoleTerminalInput.Scripted(true, keys, [])

let private ok (r: Flap.CSharp.Result<'a, PromptError>) =
    Assert.True(r.IsOk, "expected Ok")
    r.Value

let private okFs (r: Microsoft.FSharp.Core.Result<'a, PromptError>) =
    match r with
    | Microsoft.FSharp.Core.Ok v -> v
    | Microsoft.FSharp.Core.Error e -> failwithf "expected Ok: %A" e

[<Fact>]
let ``a fake terminal writes what it is given`` () =
    let a, b = StringBuilder(), StringBuilder()
    Terminal.println (fake a) Style.empty "hello"
    ConsoleTerminal.Println(fake b, Style.empty, "hello")
    Assert.Equal(a.ToString(), b.ToString())
    Assert.Contains("hello", b.ToString())
    let struct (w, h) = ConsoleTerminal.Size(fake a)
    Assert.Equal((80, 24), (w, h))
    let struct (w, h) = ConsoleTerminal.Size(ConsoleTerminal.Create(ignore, width = 100, height = 30))
    Assert.Equal((100, 30), (w, h))

[<Fact>]
let ``a terminal made in C# has the colour it was given`` () =
    let t = ConsoleTerminal.Create(ignore, colourLevel = ColourLevel.TrueColour, isTty = true)
    Assert.True t.SupportsColour
    Assert.True t.IsTty
    Assert.False (ConsoleTerminal.Create ignore).SupportsColour

[<Fact>]
let ``a text prompt reads the typed answer`` () =
    let answer = Seq.append (ConsoleTerminalInput.TypeText "Ada") [ Key.Enter ] |> List.ofSeq
    let a, b = StringBuilder(), StringBuilder()
    let cfg = ConsoleAskText.Config "Name"
    let fs = Ask.text (Ask.env (fakeTty a) (scripted answer)) cfg
    let cs = ConsoleAsk.Text(ConsoleAsk.Env(fakeTty b, scripted answer), cfg)
    Assert.Equal("Ada", okFs fs)
    Assert.Equal("Ada", ok cs)
    Assert.Equal(a.ToString(), b.ToString())

[<Fact>]
let ``a confirm and a select prompt read their keys`` () =
    let env sb keys = ConsoleAsk.Env(fakeTty sb, scripted keys)
    Assert.False(ok (ConsoleAsk.Confirm(env (StringBuilder()) [ Key.Character 'n'; Key.Enter ], ConsoleAskConfirm.Config("Sure?", true))))
    let pick = ConsoleAskSelect.Config("Pick", Func<string, string>(id), [ "a"; "b"; "c" ])
    Assert.Equal("b", ok (ConsoleAsk.Select(env (StringBuilder()) [ Key.Down; Key.Enter ], pick)))
    Assert.Equal("c", ok (ConsoleAsk.Select(env (StringBuilder()) [ Key.Down; Key.Down; Key.Enter ], pick)))

[<Fact>]
let ``a prompt with no terminal takes its default`` () =
    let notTty = ConsoleTerminalInput.Scripted(false, [], [])
    let env =
        ConsoleAsk.WithNonInteractive(ConsoleAsk.Env(fake (StringBuilder()), notTty), NonInteractive.UseDefault)
    Assert.True(ok (ConsoleAsk.Confirm(env, ConsoleAskConfirm.Config("Sure?", true))))

[<Fact>]
let ``a prompt that is cancelled is an error with a message`` () =
    let r = ConsoleAsk.Text(ConsoleAsk.Env(fakeTty (StringBuilder()), scripted [ Key.Escape ]), ConsoleAskText.Config "Name")
    Assert.False r.IsOk
    Assert.False(String.IsNullOrEmpty(ConsoleAsk.Describe r.Error))

[<Fact>]
let ``ifMissing asks only when the value is missing`` () =
    let asked = Flap.CSharp.Result<string, PromptError>.Ok "asked"
    let neverAsked = Func<_>(fun () -> failwith "asked although the value was given")
    Assert.Equal("given", ok (ConsoleAsk.IfMissing("given", neverAsked)))
    Assert.Equal("asked", ok (ConsoleAsk.IfMissing<string>(null, Func<_>(fun () -> asked))))
    Assert.Equal(7, ok (ConsoleAsk.IfMissingStruct(Nullable 7, Func<_>(fun () -> failwith "asked"))))
    Assert.Equal(9, ok (ConsoleAsk.IfMissingStruct(Nullable<int>(), Func<_>(fun () -> Flap.CSharp.Result<int, PromptError>.Ok 9))))

[<Fact>]
let ``a task run under a spinner returns its value and draws the same`` () =
    let a, b = StringBuilder(), StringBuilder()
    let x = Driver.run (fake a) Spinner.dots "work" (fun () -> 42)
    let y = ConsoleDriver.Run(fake b, Spinner.dots, "work", Func<int>(fun () -> 42))
    Assert.Equal(x, y)
    Assert.Equal(a.ToString(), b.ToString())
    Assert.Contains("work", b.ToString())

[<Fact>]
let ``a sequence tracked with a progress line is the same sequence`` () =
    let a, b = StringBuilder(), StringBuilder()
    let x = Driver.track (fake a) "reading" (seq [ 1; 2; 3 ]) |> List.ofSeq
    let y = ConsoleDriver.Track(fake b, "reading", [ 1; 2; 3 ]) |> List.ofSeq
    Assert.Equal<int list>(x, y)
    Assert.Equal<int list>([ 1; 2; 3 ], y)
    Assert.Equal(a.ToString(), b.ToString())

[<Fact>]
let ``a recorder keeps what was written`` () =
    let recorder = ConsoleRecording.Capture(fake (StringBuilder()))
    ConsoleTerminal.Println(recorder.Terminal, Style.empty, "kept")
    Assert.Contains("kept", ConsoleRecording.Plain recorder)
    Assert.Equal(Recording.plain recorder, ConsoleRecording.Plain recorder)

[<Fact>]
let ``work that returns nothing runs under a spinner`` () =
    let sb = StringBuilder()
    let ran = ref false
    ConsoleDriver.Run(fake sb, Spinner.dots, "quiet", Action(fun () -> ran.Value <- true))
    Assert.True ran.Value
    Assert.Contains("quiet", sb.ToString())
    let task = ConsoleDriver.RunTask(fake (StringBuilder()), Spinner.dots, "later", Func<System.Threading.Tasks.Task>(fun () -> System.Threading.Tasks.Task.CompletedTask))
    task.Wait()
    Assert.True task.IsCompletedSuccessfully
    let group = Driver.group (fake (StringBuilder()))
    let suspended = ref false
    ConsoleDriver.Suspend(group, Action(fun () -> suspended.Value <- true))
    Assert.True suspended.Value

[<Fact>]
let ``work that throws under a spinner fails the line and rethrows`` () =
    let a, b = StringBuilder(), StringBuilder()
    let boom () = failwith "bad"
    Assert.Throws<Exception>(fun () -> Driver.run (fake a) Spinner.dots "boom" boom |> ignore) |> ignore
    let e = Assert.Throws<Exception>(fun () -> ConsoleDriver.Run(fake b, Spinner.dots, "boom", Func<int>(boom)) |> ignore)
    Assert.Equal("bad", e.Message)
    Assert.Equal(a.ToString(), b.ToString())
    Assert.Contains("boom", b.ToString())

[<Fact>]
let ``a tracked sequence that is abandoned early fails its line as in F#`` () =
    let a, b = StringBuilder(), StringBuilder()
    Driver.track (fake a) "copy" (seq [ 1; 2; 3 ]) |> Seq.head |> ignore
    ConsoleDriver.Track(fake b, "copy", [ 1; 2; 3 ]) |> Seq.head |> ignore
    Assert.Equal(a.ToString(), b.ToString())
    Assert.Contains("copy", b.ToString())

[<Fact>]
let ``a terminal that never resizes gives an unsubscribe that does nothing`` () =
    let called = ref false
    let unsubscribe = ConsoleTerminal.NoResize(Action<struct (int * int)>(fun _ -> called.Value <- true))
    unsubscribe.Invoke()
    Assert.False called.Value
