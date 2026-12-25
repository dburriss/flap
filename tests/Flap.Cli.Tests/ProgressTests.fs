/// `flap progress` draws a bar from the progress lines on stdin (`N/TOTAL`, `N` with `--total`, `42%`), and
/// `flap track` passes stdin to stdout while counting the lines on a bar. Both draw on stderr, and only when it is
/// a terminal that can redraw (and not under CI or with `--non-interactive`). The ticker is a no-op and the clock is
/// fixed in the test ports, so a bar is drawn when it starts and when it ends.
module Flap.Cli.Tests.ProgressTests

open Xunit
open Flap
open Flap.Cli
open Flap.Cli.Activity
open Flap.Cli.Tests.TestCli

/// A coloured terminal on every stream.
let private colourTty = world |> withTty |> withEnv [ "COLORTERM", "truecolor"; "TERM", "xterm-256color" ]

/// stdin piped in, stderr a coloured terminal, stdout captured.
let private piped (lines: string list) =
    { (colourTty |> withStdin lines) with OutTty = false }

let private plain (w: World) = w |> withEnv [ "NO_COLOR", "1" ]

let private isSgr (text: string) =
    System.Text.RegularExpressions.Regex.IsMatch(text, "\u001b\\[[0-9;]*m")

let private hide = "\u001b[?25l"
let private show = "\u001b[?25h"

// ---- the lines `progress` reads -----------------------------------------------------------------------------

[<Fact>]
let ``a progress line is N/TOTAL, N or a percentage`` () =
    Assert.Equal(Some(ProgressCmd.Of(3L, 10L)), ProgressCmd.tryParse "3/10")
    Assert.Equal(Some(ProgressCmd.Of(3L, 10L)), ProgressCmd.tryParse "  3 / 10  ")
    Assert.Equal(Some(ProgressCmd.Count 7L), ProgressCmd.tryParse " 7 ")
    Assert.Equal(Some(ProgressCmd.Percent 42.0), ProgressCmd.tryParse "42%")
    Assert.Equal(Some(ProgressCmd.Percent 42.5), ProgressCmd.tryParse "42.5 %")
    Assert.Equal(Some(ProgressCmd.Percent 100.0), ProgressCmd.tryParse "250%")

[<Fact>]
let ``anything else is not a progress line`` () =
    for line in [ ""; "  "; "abc"; "-3"; "1/0"; "a/b"; "3/"; "/3"; "%"; "-5%"; "NaN%"; "1.5"; "1/2/3"; "12 done" ] do
        Assert.Equal(None, ProgressCmd.tryParse line)

// ---- progress: the bar ---------------------------------------------------------------------------------------

[<Fact>]
let ``progress draws the percentages on stderr and writes nothing to stdout`` () =
    let r = run (piped [ "0%"; "50%"; "100%" ]) [ "progress" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.StartsWith(hide, r.Stderr)
    Assert.EndsWith(show, r.Stderr)
    Assert.Contains("100%", r.Stderr)

[<Fact>]
let ``N needs --total and N/TOTAL does not`` () =
    let r = run (piped [ "5" ] |> plain) [ "progress"; "--total"; "10" ] Cli.app
    Assert.Contains("50%", r.Stderr)
    let r = run (piped [ "1/4"; "3/4" ] |> plain) [ "progress" ] Cli.app
    Assert.Contains("75%", r.Stderr)

[<Fact>]
let ``a later total replaces an earlier one`` () =
    let r = run (piped [ "1/2"; "10/20"; "15/20" ] |> plain) [ "progress" ] Cli.app
    Assert.Contains("75%", r.Stderr)

[<Fact>]
let ``--title is the label of the bar`` () =
    let r = run (piped [ "1/2" ] |> plain) [ "progress"; "--title"; "Upload" ] Cli.app
    Assert.Contains("Upload", r.Stderr)

[<Fact>]
let ``lines that are not progress are ignored and stdout stays empty`` () =
    let r = run (piped [ "starting"; "1/2"; "oops"; ""; "2/2" ] |> plain) [ "progress" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.Contains("100%", r.Stderr)
    Assert.DoesNotContain("starting", r.Stderr)

[<Fact>]
let ``N with no total shows a count`` () =
    let r = run (piped [ "3"; "42" ] |> plain) [ "progress" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("42", r.Stderr)

[<Fact>]
let ``--template draws the line it describes`` () =
    let r = run (piped [ "5/10" ] |> plain) [ "progress"; "--template"; "{pos} of {len} ({percent})" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("5 of 10 ( 50%)", r.Stderr)

[<Fact>]
let ``with --total the bar is drawn at 0 before any line`` () =
    let r = run (piped [ "oops" ] |> plain) [ "progress"; "--total"; "10" ] Cli.app
    Assert.Contains("0%", r.Stderr)

[<Fact>]
let ``with nothing to show nothing is drawn`` () =
    let r = run (piped [ "oops" ]) [ "progress" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("", r.Stderr)

[<Fact>]
let ``the bar has colour only when stderr has`` () =
    Assert.True(isSgr (run (piped [ "1/2" ]) [ "progress" ] Cli.app).Stderr)
    Assert.False(isSgr (run (piped [ "1/2" ] |> plain) [ "progress" ] Cli.app).Stderr)
    Assert.False(isSgr (run (piped [ "1/2" ]) [ "--no-color"; "progress" ] Cli.app).Stderr)

[<Fact>]
let ``--ascii draws an ASCII bar`` () =
    let r = run (piped [ "1/2" ] |> plain) [ "--ascii"; "progress" ] Cli.app
    Assert.Contains("#", r.Stderr)
    Assert.DoesNotContain("█", r.Stderr)

[<Fact>]
let ``progress draws nothing without a terminal that can redraw`` () =
    for setup, argv in
        [ (fun (w: World) -> { w with ErrTty = false }), [ "progress" ]
          (fun w -> w |> withEnv [ "TERM", "dumb" ]), [ "progress" ]
          (fun w -> w |> withEnv [ "CI", "true" ]), [ "progress" ]
          id, [ "--non-interactive"; "progress" ] ] do
        let r = run (setup { piped [ "1/2"; "2/2" ] with Env = [ "COLORTERM", "truecolor" ] }) argv Cli.app
        Assert.Equal(0, r.ExitCode)
        Assert.Equal("", r.Stdout)
        Assert.Equal("", r.Stderr)

// ---- progress: usage errors ----------------------------------------------------------------------------------

[<Fact>]
let ``a bad --template is a usage error`` () =
    let r = run (piped [ "1/2" ]) [ "progress"; "--template"; "{nope}" ] Cli.app
    Assert.Equal(ExitCode.usage, r.ExitCode)
    Assert.StartsWith("error: ", r.Stderr)
    Assert.Contains("nope", r.Stderr)
    Assert.DoesNotContain(hide, r.Stderr)

[<Fact>]
let ``a bad template is an error even where nothing is drawn`` () =
    let r = run ({ piped [ "1/2" ] with ErrTty = false }) [ "progress"; "--template"; "{bar" ] Cli.app
    Assert.Equal(ExitCode.usage, r.ExitCode)

[<Fact>]
let ``--total must be a positive whole number`` () =
    for bad in [ "0"; "-1"; "x"; "1.5" ] do
        let r = run (piped [ "1" ]) [ "progress"; "--total"; bad ] Cli.app
        Assert.Equal(ExitCode.usage, r.ExitCode)
        Assert.Contains("--total", r.Stderr)

[<Fact>]
let ``nothing piped in from a terminal is a usage error`` () =
    for cmd in [ "progress"; "track" ] do
        let r = run colourTty [ cmd ] Cli.app
        Assert.Equal(ExitCode.usage, r.ExitCode)
        Assert.StartsWith("error: ", r.Stderr)

// ---- track ---------------------------------------------------------------------------------------------------

let private lines = [ "one"; ""; "  two  "; "tab\there"; "ünï" ]

[<Fact>]
let ``track passes every line through to stdout unchanged`` () =
    let r = run (piped lines) [ "track" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(String.concat "" (lines |> List.map (fun l -> l + "\n")), r.Stdout)

[<Fact>]
let ``track with no terminal is a plain pass-through`` () =
    for setup, argv in
        [ (fun (w: World) -> { w with ErrTty = false }), [ "track" ]
          (fun w -> w |> withEnv [ "TERM", "dumb" ]), [ "track"; "--total"; "5" ]
          (fun w -> w |> withEnv [ "CI", "true" ]), [ "track" ]
          id, [ "--non-interactive"; "track" ] ] do
        let r = run (setup { piped lines with Env = [ "COLORTERM", "truecolor" ] }) argv Cli.app
        Assert.Equal(0, r.ExitCode)
        Assert.Equal(String.concat "" (lines |> List.map (fun l -> l + "\n")), r.Stdout)
        Assert.Equal("", r.Stderr)

[<Fact>]
let ``track counts the lines on stderr`` () =
    let r = run (piped [ "a"; "b"; "c" ] |> plain) [ "track" ] Cli.app
    Assert.Equal("a\nb\nc\n", r.Stdout)
    Assert.StartsWith(hide, r.Stderr)
    Assert.EndsWith(show, r.Stderr)
    Assert.Contains("lines (3)", r.Stderr)
    Assert.False(hasEscape r.Stdout)

[<Fact>]
let ``track --total draws a bar with the count of the total`` () =
    let r = run (piped [ "a"; "b"; "c" ] |> plain) [ "track"; "--total"; "3"; "--title"; "copy" ] Cli.app
    Assert.Equal("a\nb\nc\n", r.Stdout)
    Assert.Contains("copy", r.Stderr)
    Assert.Contains("copy (3/3)", r.Stderr)

[<Fact>]
let ``track with the terminal on stdout still passes the lines through`` () =
    let w = colourTty |> withStdin [ "a"; "b" ]
    let r = run w [ "track" ] Cli.app
    Assert.Equal("a\nb\n", r.Stdout)
    Assert.False(hasEscape r.Stdout)
    Assert.EndsWith(show, r.Stderr)

[<Fact>]
let ``track has colour only when stderr has`` () =
    Assert.True(isSgr (run (piped [ "a" ]) [ "track" ] Cli.app).Stderr)
    Assert.False(isSgr (run (piped [ "a" ] |> plain) [ "track" ] Cli.app).Stderr)

[<Fact>]
let ``track with no input prints nothing on stdout`` () =
    let r = run (piped []) [ "track" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("", r.Stdout)

[<Fact>]
let ``track --total must be a positive whole number`` () =
    let r = run (piped [ "a" ]) [ "track"; "--total"; "0" ] Cli.app
    Assert.Equal(ExitCode.usage, r.ExitCode)
    Assert.Equal("", r.Stdout)

// ---- Ctrl+C that ends the pipe -------------------------------------------------------------------------------
// In `producer | flap track`, Ctrl+C reaches both: the producer dies, stdin ends, and the loop can finish before
// flap's own Ctrl+C handler has run. `Ports.Interrupted` says whether one arrived, so the result is still 130.

let private interrupted (w: World) = { w with Interrupted = true }

[<Theory>]
[<InlineData("track")>]
[<InlineData("progress")>]
let ``stdin ended by a Ctrl+C is exit 130`` (command: string) =
    let r = run (piped [ "1/2" ] |> interrupted) [ command ] Cli.app
    Assert.Equal(ExitCode.cancelled, r.ExitCode)
    Assert.EndsWith(show, r.Stderr)

[<Theory>]
[<InlineData("track")>]
[<InlineData("progress")>]
let ``stdin ended by a Ctrl+C is exit 130 with nothing drawn`` (command: string) =
    let r = run ({ world with Interrupted = true } |> withStdin [ "1/2" ]) [ command ] Cli.app
    Assert.Equal(ExitCode.cancelled, r.ExitCode)

// The help of `progress` and `track` is pinned with every other command's in snapshots/help (HelpTests).
