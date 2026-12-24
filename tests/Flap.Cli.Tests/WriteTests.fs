/// `flap write`: multi-line text from the person's editor (`VISUAL`, then `EDITOR`, from the injected environment).
/// The editor is a fake `Ports.Launch` that records how it was started and writes the file it was given; the real
/// thing is checked against the published binary. The result goes to stdout alone.
module Flap.Cli.Tests.WriteTests

open System.IO
open Xunit
open Flap.Console
open Flap.Cli
open Flap.Cli.Prompts
open Flap.Cli.Tests.TestCli

/// What the fake editor was started with, and the file's content when it started.
type private Call = { Program: string; Args: string list; Initial: string }

/// A launcher that records the call, then replaces the file with `content` and exits with `code`.
let private fakeEditor (content: string) (code: int) (calls: ResizeArray<Call>) =
    fun (program: string) (args: string list) ->
        let path = List.last args
        calls.Add { Program = program; Args = args; Initial = File.ReadAllText path }
        File.WriteAllText(path, content)
        Ok { Wait = (fun () -> code); Stop = ignore }

/// A person at a terminal whose editor is `myed`, pressing Enter to open it.
let private asking (content: string) (calls: ResizeArray<Call>) =
    { (world |> withTty |> withKeys [ Key.Enter ] |> withEnv [ "EDITOR", "myed" ]) with
        Launch = fakeEditor content 0 calls }

[<Fact>]
let ``write prints the edited text on stdout and draws the prompt on stderr`` () =
    let calls = ResizeArray()
    let r = run (asking "line one\nline two\n" calls) [ "write"; "Notes?" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("line one\nline two\n", r.Stdout)
    Assert.Contains("Notes?", r.Stderr)
    Assert.Equal(1, calls.Count)
    Assert.Equal("myed", calls[0].Program)
    Assert.EndsWith(".txt", List.last calls[0].Args)

[<Fact>]
let ``the temp file is deleted afterwards`` () =
    let calls = ResizeArray()
    run (asking "x" calls) [ "write" ] Cli.app |> ignore
    Assert.False(File.Exists(List.last calls[0].Args))

[<Fact>]
let ``VISUAL wins over EDITOR and the editor command may have arguments`` () =
    let calls = ResizeArray()
    let w = asking "x" calls |> withEnv [ "VISUAL", "code --wait" ]
    let r = run w [ "write" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("code", calls[0].Program)
    Assert.Equal<string list>([ "--wait" ], calls[0].Args |> List.take 1)

[<Fact>]
let ``with neither VISUAL nor EDITOR the editor is vi`` () =
    let calls = ResizeArray()
    let w = { asking "x" calls with Env = [] }
    run w [ "write" ] Cli.app |> ignore
    Assert.Equal("vi", calls[0].Program)

[<Fact>]
let ``--default is what the file starts with`` () =
    let calls = ResizeArray()
    let r = run (asking "edited" calls) [ "write"; "--default"; "draft text" ] Cli.app
    Assert.Equal("draft text", calls[0].Initial)
    Assert.Equal("edited\n", r.Stdout)

[<Theory>]
[<InlineData(".md")>]
[<InlineData("md")>]
let ``--extension names the temp file`` (ext: string) =
    let calls = ResizeArray()
    run (asking "x" calls) [ "write"; "--extension"; ext ] Cli.app |> ignore
    Assert.EndsWith(".md", List.last calls[0].Args)

[<Fact>]
let ``an editor that exits with an error is exit 1 with an error line and nothing on stdout`` () =
    let calls = ResizeArray()
    let w = { asking "ignored" calls with Launch = fakeEditor "ignored" 1 calls }
    let r = run w [ "write" ] Cli.app
    Assert.Equal(1, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.Contains("error: myed exited with code 1", r.Stderr)

[<Fact>]
let ``an editor that cannot be started is exit 1 with an error line`` () =
    let w = { asking "x" (ResizeArray()) with Launch = fun p _ -> Error("could not start " + p) }
    let r = run w [ "write" ] Cli.app
    Assert.Equal(1, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.Contains("error: ", r.Stderr)
    Assert.Contains("could not start myed", r.Stderr)

[<Fact>]
let ``Escape before the editor opens cancels with 130`` () =
    let calls = ResizeArray()
    let r = run { asking "x" calls with Keys = [ Key.Escape ] } [ "write" ] Cli.app
    Assert.Equal(130, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.DoesNotContain("error:", r.Stderr)
    Assert.Equal(0, calls.Count)

[<Fact>]
let ``the editor gets the terminal when stdin is piped`` () =
    let calls = ResizeArray()
    let w = asking "x" calls |> withStdin [ "ignored" ]
    let r = run w [ "write" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("sh", calls[0].Program)
    Assert.Equal<string list>([ "-c"; Write.terminalScript; "sh"; "myed" ], calls[0].Args |> List.take 4)
    Assert.Contains("/dev/tty", Write.terminalScript)

[<Fact>]
let ``the editor is started directly when stdin and stdout are terminals`` () =
    let calls = ResizeArray()
    run (asking "x" calls) [ "write" ] Cli.app |> ignore
    Assert.Equal("myed", calls[0].Program)

[<Fact>]
let ``the editor gets the terminal when stdout is captured`` () =
    let calls = ResizeArray()
    let w = { asking "x" calls with OutTty = false }
    run w [ "write" ] Cli.app |> ignore
    Assert.Equal("sh", calls[0].Program)

// ---- nobody to ask ----------------------------------------------------------------------------------------

let private nobody : (string * World * string list) list =
    [ "no terminal", world, []
      "--non-interactive", world |> withTty, [ "--non-interactive" ]
      "CI", world |> withTty |> withEnv [ "CI", "1" ], []
      "dumb terminal", world |> withTty |> withEnv [ "TERM", "dumb" ], [] ]

[<Fact>]
let ``with nobody to ask the default is printed and the editor never starts`` () =
    for (name, w, extra) in nobody do
        let calls = ResizeArray()
        let w = { w with Launch = fakeEditor "x" 0 calls } |> withEnv [ "EDITOR", "myed" ]
        let r = run w ([ "write"; "Notes?"; "--default"; "some\ntext" ] @ extra) Cli.app
        Assert.True((r.ExitCode = 0), name)
        Assert.Equal("some\ntext\n", r.Stdout)
        Assert.Equal("", r.Stderr)
        Assert.Equal(0, calls.Count)

[<Fact>]
let ``with nobody to ask and no default it exits 3 with one error line`` () =
    for (name, w, extra) in nobody do
        let r = run w ([ "write"; "Notes?" ] @ extra) Cli.app
        Assert.True((r.ExitCode = 3), name)
        Assert.Equal("", r.Stdout)
        Assert.StartsWith("error: ", r.Stderr)
        Assert.Equal(1, r.Stderr.TrimEnd('\n').Split('\n').Length)
        Assert.False(hasEscape r.Stderr)

[<Fact>]
let ``--fail-if-no-tty exits 3 even with a default`` () =
    let r = run world [ "write"; "--default"; "d"; "--fail-if-no-tty" ] Cli.app
    Assert.Equal(3, r.ExitCode)
    Assert.Equal("", r.Stdout)

[<Fact>]
let ``--fail-if-no-tty still opens the editor at a terminal`` () =
    let calls = ResizeArray()
    let r = run (asking "typed" calls) [ "write"; "--fail-if-no-tty"; "--default"; "d" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("typed\n", r.Stdout)

// ---- --answers-from-stdin ---------------------------------------------------------------------------------

[<Fact>]
let ``--answers-from-stdin takes all of stdin as the answer`` () =
    let w = world |> withStdin [ "first"; ""; "third" ]
    let r = run w [ "write"; "--answers-from-stdin" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("first\n\nthird\n", r.Stdout)

[<Fact>]
let ``--answers-from-stdin does not open the editor even at a terminal`` () =
    let calls = ResizeArray()
    let w = asking "x" calls |> withStdin [ "piped" ]
    let r = run { w with StdinTty = false } [ "write"; "--answers-from-stdin" ] Cli.app
    Assert.Equal("piped\n", r.Stdout)
    Assert.Equal(0, calls.Count)

[<Fact>]
let ``--answers-from-stdin with nothing on stdin is exit 1`` () =
    let r = run world [ "write"; "--answers-from-stdin"; "--default"; "d" ] Cli.app
    Assert.Equal(1, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.StartsWith("error: ", r.Stderr)

[<Fact>]
let ``--answers-from-stdin and --fail-if-no-tty conflict`` () =
    let r = run world [ "write"; "--answers-from-stdin"; "--fail-if-no-tty" ] Cli.app
    Assert.Equal(2, r.ExitCode)
