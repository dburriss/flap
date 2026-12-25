/// `flap spin -- CMD ARGS...`: runs a program under a spinner drawn on stderr. Its stdout is flap's stdout (so
/// `x=$(flap spin -- cmd)` captures it), flap exits with its exit code, and a program that cannot be found is the
/// shell's 127. The program is started through `Ports.Spawn`, a fake here that records what it was asked and
/// writes its output to the sinks it was given.
module Flap.Cli.Tests.SpinTests

open Xunit
open Flap
open Flap.Testing
open Flap.Cli
open Flap.Cli.Tests.TestCli

/// A fake program: what it writes to stdout and stderr, its exit code and the signal flap passed on (if any).
type private Fake =
    { Stdout: string list
      Stderr: string list
      Code: int
      Signal: int option }

let private fake : Fake = { Stdout = []; Stderr = []; Code = 0; Signal = None }

let private write (sink: Sink) (text: string) =
    match sink with
    | Shared w
    | Piped w -> w text

/// A world whose launcher runs `program`, and the specs it was asked to start.
let private launching (program: Fake) (w: World) : World * ResizeArray<LaunchSpec> =
    let calls = ResizeArray<LaunchSpec>()

    { w with
        Spawn =
            fun spec ->
                calls.Add spec
                Ok
                    { Wait =
                        fun () ->
                            for o in program.Stdout do
                                write spec.Out o
                            for e in program.Stderr do
                                write spec.Err e
                            { Code = program.Code; Signal = program.Signal } } },
    calls

/// No program by that name.
let private notFound (w: World) : World =
    { w with Spawn = fun spec -> Error(LaunchFailure.NotFound spec.Program) }

/// A coloured terminal on every stream.
let private colourTty = world |> withTty |> withEnv [ "COLORTERM", "truecolor"; "TERM", "xterm-256color" ]

/// stdout captured (`x=$(flap spin -- cmd)`), stderr a coloured terminal.
let private captured = { colourTty with OutTty = false }

let private isSgr (text: string) =
    System.Text.RegularExpressions.Regex.IsMatch(text, "\u001b\\[[0-9;]*m")

// ---- the command line ----------------------------------------------------------------------------------------

[<Fact>]
let ``spin -- passes the program its own flags`` () =
    let w, calls = launching fake world
    let r = run w [ "spin"; "--"; "ls"; "-la" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    let spec = Assert.Single calls
    Assert.Equal("ls", spec.Program)
    Assert.Equal<string list>([ "-la" ], spec.Args)

[<Fact>]
let ``spin without -- takes everything after the program verbatim`` () =
    let w, calls = launching fake world
    let r = run w [ "spin"; "--title"; "Listing"; "ls"; "-la"; "--title"; "x" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    let spec = Assert.Single calls
    Assert.Equal("ls", spec.Program)
    Assert.Equal<string list>([ "-la"; "--title"; "x" ], spec.Args)

[<Fact>]
let ``spin with no program is a usage error`` () =
    let w, calls = launching fake world
    let r = run w [ "spin" ] Cli.app
    Assert.Equal(ExitCode.usage, r.ExitCode)
    Assert.Empty calls

[<Fact>]
let ``spin with an unknown spinner is a usage error`` () =
    let w, _ = launching fake world
    let r = run w [ "spin"; "--spinner"; "nope"; "--"; "true" ] Cli.app
    Assert.Equal(ExitCode.usage, r.ExitCode)

// ---- stdout, stderr and the exit code -------------------------------------------------------------------------

[<Fact>]
let ``with no terminal the program shares stdout and stderr and flap adds nothing`` () =
    let w, calls = launching { fake with Stdout = [ "hi\n" ]; Stderr = [ "warn\n" ] } world
    let r = run w [ "spin"; "--title"; "Working"; "--"; "echo"; "hi" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("hi\n", r.Stdout)
    Assert.Equal("warn\n", r.Stderr)
    let spec = Assert.Single calls
    Assert.True(spec.Out.IsShared)
    Assert.True(spec.Err.IsShared)

[<Fact>]
let ``stdout passes through when it is captured and stderr shows the spinner`` () =
    let w, calls = launching { fake with Stdout = [ "hi\n" ] } captured
    let r = run w [ "spin"; "--"; "echo"; "hi" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("hi\n", r.Stdout)
    Assert.True((Assert.Single calls).Out.IsShared, "a captured stdout is handed to the program as it is")
    Assert.Contains("echo hi", r.Stderr)

[<Fact>]
let ``the exit code is the program's`` () =
    let w, _ = launching { fake with Code = 7 } world
    let r = run w [ "spin"; "--"; "sh"; "-c"; "exit 7" ] Cli.app
    Assert.Equal(7, r.ExitCode)
    Assert.Equal("", r.Stderr)

[<Fact>]
let ``a program that cannot be found exits 127 with an error`` () =
    let r = run (notFound world) [ "spin"; "--"; "nosuchcmd" ] Cli.app
    Assert.Equal(127, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.StartsWith("error: ", r.Stderr)
    Assert.Contains("nosuchcmd", r.Stderr)

[<Fact>]
let ``a program that cannot be run exits 126 with an error`` () =
    let w = { world with Spawn = fun spec -> Error(LaunchFailure.CannotRun(spec.Program, "permission denied")) }
    let r = run w [ "spin"; "--"; "./script" ] Cli.app
    Assert.Equal(126, r.ExitCode)
    Assert.StartsWith("error: ", r.Stderr)

[<Fact>]
let ``a program that cannot be found clears the spinner first`` () =
    let r = run (notFound colourTty) [ "spin"; "--"; "nosuchcmd" ] Cli.app
    Assert.Equal(127, r.ExitCode)
    Assert.DoesNotContain("\u001b[?25l", r.Stderr)

[<Fact>]
let ``an interrupted program exits 130, or the program's own failure code`` () =
    let w, _ = launching { fake with Code = 0; Signal = Some 2 } world
    Assert.Equal(130, (run w [ "spin"; "--"; "sleep"; "10" ] Cli.app).ExitCode)
    let w, _ = launching { fake with Code = 0; Signal = Some 15 } world
    Assert.Equal(143, (run w [ "spin"; "--"; "sleep"; "10" ] Cli.app).ExitCode)
    let w, _ = launching { fake with Code = 3; Signal = Some 2 } world
    Assert.Equal(3, (run w [ "spin"; "--"; "sleep"; "10" ] Cli.app).ExitCode)

// ---- the spinner ---------------------------------------------------------------------------------------------

[<Fact>]
let ``at a terminal the spinner draws on stderr, hides the cursor and puts it back`` () =
    let w, _ = launching { fake with Stdout = [ "out\n" ] } colourTty
    let r = run w [ "spin"; "--title"; "Building"; "--"; "make" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("out\n", r.Stdout)
    Assert.Contains("Building", r.Stderr)
    Assert.StartsWith("\u001b[?25l", r.Stderr)
    Assert.EndsWith("\r\u001b[2K\u001b[?25h", r.Stderr)
    Assert.False(hasEscape r.Stdout)

[<Fact>]
let ``the title defaults to the command line`` () =
    let w, _ = launching fake colourTty
    let r = run w [ "spin"; "--"; "make"; "build" ] Cli.app
    Assert.Contains("make build", r.Stderr)

[<Fact>]
let ``--spinner picks the frames`` () =
    let w, _ = launching fake (colourTty |> withEnv [ "NO_COLOR", "1" ])
    let r = run w [ "spin"; "--spinner"; "line"; "--"; "make" ] Cli.app
    Assert.Contains("| make", r.Stderr)

[<Fact>]
let ``--ascii swaps a Unicode spinner for an ASCII one`` () =
    let w, _ = launching fake (colourTty |> withEnv [ "NO_COLOR", "1" ])
    let r = run w [ "--ascii"; "spin"; "--spinner"; "dots"; "--"; "make" ] Cli.app
    Assert.Contains("| make", r.Stderr)

[<Fact>]
let ``with colour the frame is painted, with NO_COLOR it is not`` () =
    let w, _ = launching fake colourTty
    Assert.True(isSgr (run w [ "spin"; "--"; "make" ] Cli.app).Stderr)
    let w, _ = launching fake (colourTty |> withEnv [ "NO_COLOR", "1" ])
    let r = run w [ "spin"; "--"; "make" ] Cli.app
    Assert.False(isSgr r.Stderr)
    Assert.Contains("make", r.Stderr)
    let w, _ = launching fake colourTty
    Assert.False(isSgr (run w [ "--no-color"; "spin"; "--"; "make" ] Cli.app).Stderr)

[<Fact>]
let ``TERM=dumb, CI and --non-interactive draw no spinner`` () =
    for setup, argv in
        [ (fun w -> w |> withEnv [ "TERM", "dumb" ]), [ "spin"; "--"; "make" ]
          (fun w -> w |> withEnv [ "CI", "true" ]), [ "spin"; "--"; "make" ]
          id, [ "--non-interactive"; "spin"; "--"; "make" ] ] do
        let w, calls = launching { fake with Stderr = [ "warn\n" ] } (setup { colourTty with Env = [] })
        let r = run w argv Cli.app
        Assert.Equal(0, r.ExitCode)
        Assert.Equal("warn\n", r.Stderr)
        Assert.True((Assert.Single calls).Err.IsShared)

[<Fact>]
let ``at a terminal the program's stderr is held and printed after the spinner is cleared`` () =
    let w, calls = launching { fake with Stderr = [ "warn 1\n"; "warn 2\n" ] } colourTty
    let r = run w [ "spin"; "--"; "make" ] Cli.app
    Assert.True((Assert.Single calls).Err.IsPiped)
    Assert.EndsWith("\r\u001b[2K\u001b[?25hwarn 1\nwarn 2\n", r.Stderr)

[<Fact>]
let ``--show-output streams the program's stderr above the spinner`` () =
    let w, _ = launching { fake with Stderr = [ "warn 1\n" ] } colourTty
    let r = run w [ "spin"; "--show-output"; "--title"; "T"; "--"; "make" ] Cli.app
    let shown = r.Stderr.IndexOf "warn 1\n"
    Assert.True(shown > 0)
    // The spinner line is cleared before the text and drawn again after it.
    Assert.EndsWith("\r\u001b[2K", r.Stderr.Substring(0, shown))
    Assert.Contains("T", r.Stderr.Substring(shown))
    Assert.EndsWith("\r\u001b[2K\u001b[?25h", r.Stderr)

[<Fact>]
let ``with stdout at the terminal the program's output is written above the spinner`` () =
    let w, calls = launching { fake with Stdout = [ "line 1\n"; "part"; "ial\n" ] } colourTty
    let r = run w [ "spin"; "--"; "make" ] Cli.app
    Assert.True((Assert.Single calls).Out.IsPiped)
    Assert.Equal("line 1\npartial\n", r.Stdout)

// The help of `spin` is pinned with every other command's in snapshots/help/flap-spin.*.txt (HelpTests).

// ---- --tail ----------------------------------------------------------------------------------------------------

/// A plain terminal on every stream (no colour), so the drawing reads as text.
let private plainTty = world |> withTty |> withEnv [ "NO_COLOR", "1"; "TERM", "xterm" ]

/// What was drawn after the last write that starts with `marker` (the frame and its tail at that moment).
let private lastDrawWith (marker: string) (stderr: string) =
    stderr.Substring(stderr.LastIndexOf marker)

[<Fact>]
let ``--tail shows the last N lines of the output under the spinner`` () =
    let w, _ = launching { fake with Stderr = [ "one\n"; "two\n"; "three\n" ] } plainTty
    let r = run w [ "spin"; "--tail"; "2"; "--title"; "Build"; "--"; "make" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    let last = lastDrawWith "Build" r.Stderr
    Assert.Contains("Build\n  two\n  three", last)
    Assert.DoesNotContain("one", last)

[<Fact>]
let ``--tail clears the tail with the spinner and prints nothing when the command succeeds`` () =
    let w, _ = launching { fake with Stderr = [ "one\n"; "two\n" ] } plainTty
    let r = run w [ "spin"; "--tail"; "2"; "--"; "make" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    // up two lines to the spinner, erase to the end of the screen, show the cursor
    Assert.EndsWith("\u001b[2A\r\u001b[J\u001b[?25h", r.Stderr)

[<Fact>]
let ``--tail prints all of the output when the command fails`` () =
    let w, _ = launching { fake with Stderr = [ "one\n"; "two\n"; "three" ]; Code = 2 } plainTty
    let r = run w [ "spin"; "--tail"; "1"; "--"; "make" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.EndsWith("\u001b[?25hone\ntwo\nthree\n", r.Stderr)

[<Fact>]
let ``--tail shows stdout too when it is the terminal, and leaves captured stdout alone`` () =
    let w, calls = launching { fake with Stdout = [ "built\n" ] } plainTty
    let r = run w [ "spin"; "--tail"; "3"; "--"; "make" ] Cli.app
    Assert.True((Assert.Single calls).Out.IsPiped)
    Assert.Equal("", r.Stdout)
    Assert.Contains("\n  built", r.Stderr)
    let w, calls = launching { fake with Stdout = [ "data\n" ] } { plainTty with OutTty = false }
    let r = run w [ "spin"; "--tail"; "3"; "--"; "make" ] Cli.app
    Assert.True((Assert.Single calls).Out.IsShared)
    Assert.Equal("data\n", r.Stdout)

[<Fact>]
let ``--tail shows a line still being written, and only what follows its last carriage return`` () =
    let w, _ = launching { fake with Stderr = [ "10%\r50%\r"; "90%" ] } plainTty
    let r = run w [ "spin"; "--tail"; "2"; "--title"; "T"; "--"; "make" ] Cli.app
    let last = lastDrawWith "T" r.Stderr
    Assert.Contains("T\n  90%", last)
    Assert.DoesNotContain("10%", last)

[<Fact>]
let ``tailLine drops escape codes and cuts the line to fit`` () =
    Assert.Equal("ok", Flap.Cli.Activity.Spin.tailLine Flap.Console.GlyphSet.Unicode 10 "\u001b[32mok\u001b[0m")
    Assert.Equal("abcd…", Flap.Cli.Activity.Spin.tailLine Flap.Console.GlyphSet.Unicode 5 "abcdefgh")

[<Fact>]
let ``--tail with nothing to animate runs the command as if flap were not there`` () =
    let w, calls = launching { fake with Stderr = [ "warn\n" ] } world
    let r = run w [ "spin"; "--tail"; "2"; "--"; "make" ] Cli.app
    Assert.Equal("warn\n", r.Stderr)
    Assert.True((Assert.Single calls).Err.IsShared)

[<Fact>]
let ``--tail conflicts with --show-output and must be at least 1`` () =
    let w, _ = launching fake plainTty
    Assert.Equal(2, (run w [ "spin"; "--tail"; "2"; "--show-output"; "--"; "make" ] Cli.app).ExitCode)
    Assert.Equal(2, (run w [ "spin"; "--tail"; "0"; "--"; "make" ] Cli.app).ExitCode)
