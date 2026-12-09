/// `TuiCommand`: a `Program` as the handler of a Flap command, run through `Cli.run` on a fake host (never the real
/// terminal), so exit codes, the no-terminal message, the fallback, hooks and help are pinned with no pty.
module Flap.Tui.Tests.TuiCommandTests

open Xunit
open Flap
open Flap.Testing
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers
open Flap.Tui.Tests.FakeHost

let private screen = size 20 6

let private noTerminal: Environment =
    { StdinIsTerminal = false
      OutputIsTerminal = true
      Ci = false
      Term = Some "xterm" }

/// An app whose `tui` command runs the counter on `fake`, the way `TuiCommand.handler` does on the real terminal.
let private appOn (fake: Fake) (without: TuiCommand.WithoutTerminal) (build: Command -> Command) =
    Command.create "tui"
    |> Command.about "Open the UI"
    |> Command.handlerResult (fun ctx -> TuiCommand.run fake.Host Tui.options without (fun _ -> counter) (fun m -> m.Count) ctx)
    |> build
    |> fun tui -> Command.create "tool" |> Command.subcommand tui |> App.ofCommand

let private go (app: App) (argv: string list) = Cli.run Cli.defaults argv app

[<Fact>]
let ``the exit code is the one the exit function gives for the last model`` () =
    let f = Fake(screen)
    f.Now(key "+")
    f.Now(key "+")
    f.Now(key "q")
    let r = go (appOn f TuiCommand.Fail id) [ "tui" ]
    Assert.Equal(2, r.ExitCode)
    Assert.Equal("", r.Stderr)
    Assert.Contains("raw off", f.Log)

[<Fact>]
let ``the exit code says how the UI ended: 130 for Ctrl+C and SIGINT, 143 for SIGTERM, the exit function otherwise`` () =
    let code (signals: Signal list) =
        let f = Fake(screen)
        signals |> List.iter f.Now
        (go (appOn f TuiCommand.Fail id) [ "tui" ]).ExitCode
    let plus = Signal.Event(Event.Key(KeyPress.ofChar "+"))
    let q = Signal.Event(Event.Key(KeyPress.ofChar "q"))
    let ctrlC = Signal.Event(Event.Key(KeyPress.withCtrl (KeyPress.ofChar "c")))
    Assert.Equal(1, code [ plus; q ])
    Assert.Equal(130, code [ plus; ctrlC ])
    Assert.Equal(130, code [ plus; Signal.Interrupt ])
    Assert.Equal(143, code [ plus; Signal.Terminate ])
    // closed input is a finished UI, not a cancelled one
    Assert.Equal(1, code [ plus; Signal.InputEnded ])

[<Fact>]
let ``without a terminal it fails with the message on stderr and exit code 1`` () =
    let f = Fake(noTerminal, screen)
    let r = go (appOn f TuiCommand.Fail id) [ "tui" ]
    Assert.Equal(1, r.ExitCode)
    Assert.Equal("error: An interactive terminal is needed (stdin is not a terminal).\n", r.Stderr)
    Assert.Equal("", r.Stdout)
    Assert.Empty(f.Log)

[<Fact>]
let ``without a terminal the fallback is an ordinary handler`` () =
    let f = Fake(noTerminal, screen)
    let fallback (ctx: Context) = ctx.Out "plain\n"; Ok 0
    let r = go (appOn f (TuiCommand.Fallback fallback) id) [ "tui" ]
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("plain\n", r.Stdout)
    Assert.Empty(f.Log)

[<Fact>]
let ``the fallback can fail with its own code`` () =
    let f = Fake(noTerminal, screen)
    let fallback (_: Context) = Error(HandlerError.fail "no data" |> HandlerError.withCode 3)
    let r = go (appOn f (TuiCommand.Fallback fallback) id) [ "tui" ]
    Assert.Equal(3, r.ExitCode)
    Assert.Equal("error: no data\n", r.Stderr)

[<Fact>]
let ``a static view is printed and the exit code is 0`` () =
    let f = Fake(noTerminal, screen)
    let r = go (appOn f (TuiCommand.StaticView screen) id) [ "tui" ]
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("", r.Stderr)
    Assert.Contains("> ", f.Log |> String.concat "")

[<Fact>]
let ``on a terminal every no-terminal mode runs the UI and never the fallback`` () =
    let modes =
        [ TuiCommand.Fail
          TuiCommand.StaticView screen
          TuiCommand.Fallback(fun ctx -> ctx.Out "plain\n"; Ok 9) ]
    for mode in modes do
        let f = Fake(screen)
        f.Now(key "+")
        f.Now(key "q")
        let r = go (appOn f mode id) [ "tui" ]
        Assert.Equal(1, r.ExitCode)
        Assert.Equal("", r.Stdout)
        Assert.Contains("raw off", f.Log)

[<Fact>]
let ``the mode is the command's alone: a fallback is not run for a failure or a static view, and a static view is not printed for a fallback`` () =
    let ran = ref false
    let fallback (ctx: Context) = ran.Value <- true; ctx.Out "plain\n"; Ok 0
    let outcome mode =
        let f = Fake(noTerminal, screen)
        let r = go (appOn f mode id) [ "tui" ]
        r, f.Log
    let failed, failLog = outcome TuiCommand.Fail
    Assert.Equal(1, failed.ExitCode)
    Assert.Empty failLog
    let printed, _ = outcome (TuiCommand.StaticView screen)
    Assert.Equal(0, printed.ExitCode)
    Assert.False ran.Value
    let custom, customLog = outcome (TuiCommand.Fallback fallback)
    Assert.Equal("plain\n", custom.Stdout)
    Assert.Empty customLog
    Assert.True ran.Value

[<Fact>]
let ``the program is built from the context of the run`` () =
    let f = Fake(screen)
    f.Now(key "q")
    let mutable seen = ""
    let tui =
        Command.create "tui"
        |> Command.arg (Arg.create "name" |> Arg.long "name")
        |> Command.handlerResult (fun ctx ->
            let build (c: Context) = seen <- Context.getString "name" c; counter
            TuiCommand.run f.Host Tui.options TuiCommand.Fail build (fun m -> m.Count) ctx)
    let r = go (Command.create "tool" |> Command.subcommand tui |> App.ofCommand) [ "tui"; "--name"; "Ada" ]
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("Ada", seen)

[<Fact>]
let ``an exception from the program is reported after the terminal is handed back`` () =
    let f = Fake(screen)
    f.Now(key "q")
    let boom = { counter with Update = fun _ _ -> failwith "boom" }
    let tui = Command.create "tui" |> Command.handlerResult (fun ctx -> TuiCommand.run f.Host Tui.options TuiCommand.Fail (fun _ -> boom) (fun _ -> 0) ctx)
    let r = go (Command.create "tool" |> Command.subcommand tui |> App.ofCommand) [ "tui" ]
    Assert.Equal(1, r.ExitCode)
    Assert.Equal("error: boom\n", r.Stderr)
    Assert.Contains("raw off", f.Log)

[<Fact>]
let ``before and after hooks run around the UI`` () =
    let f = Fake(screen)
    f.Now(key "+")
    f.Now(key "q")
    let order = System.Collections.Generic.List<string>()
    let app =
        appOn f TuiCommand.Fail (fun c ->
            c
            |> Command.before (fun _ -> order.Add "before"; Ok())
            |> Command.after (fun _ code -> order.Add("after " + string code); code))
    let r = go app [ "tui" ]
    Assert.Equal(1, r.ExitCode)
    Assert.Equal<string list>([ "before"; "after 1" ], List.ofSeq order)

[<Fact>]
let ``a failing before hook stops the UI from opening`` () =
    let f = Fake(screen)
    let app = appOn f TuiCommand.Fail (fun c -> c |> Command.before (fun _ -> Error(HandlerError.fail "not logged in")))
    let r = go app [ "tui" ]
    Assert.Equal(1, r.ExitCode)
    Assert.Empty(f.Log)

[<Fact>]
let ``help, version and completions never open the UI`` () =
    // the real handler: it must not run, so it must not touch the terminal
    let tui = Command.create "tui" |> Command.about "Open the UI" |> TuiCommand.handlerWith (fun _ -> Ok 0) Tui.options (fun _ -> counter) (fun _ -> 0)
    let app = Command.create "tool" |> Command.version "1.2.3" |> Command.subcommand tui |> App.ofCommand
    let help = go app [ "tui"; "--help" ]
    Assert.Equal(0, help.ExitCode)
    Assert.Contains("Open the UI", help.Stdout)
    Assert.Equal(0, (go app [ "--version" ]).ExitCode)
    Assert.Equal(0, (go app [ "--help" ]).ExitCode)
