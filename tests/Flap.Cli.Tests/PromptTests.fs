/// The simple prompts: `input`, `password`, `confirm` and `toggle`. The answer goes to stdout (nothing for
/// `confirm`, whose answer is its exit code), the prompt is drawn on stderr. Keys come from a scripted terminal,
/// answers from stdin with `--answers-from-stdin`, and with nobody to ask the `--default` is taken or the run
/// exits 3.
module Flap.Cli.Tests.PromptTests

open System.IO
open Xunit
open Flap.Console
open Flap.Testing
open Flap.Cli
open Flap.Cli.Tests.TestCli

let private snapshots = Path.Combine(__SOURCE_DIRECTORY__, "snapshots")
let private plain = Snapshot.options snapshots

/// A person at a terminal (no colour advertised), pressing these keys.
let private keys (ks: Key list) = world |> withTty |> withKeys ks

let private typed (text: string) = TerminalInput.typeText text

// ---- input -----------------------------------------------------------------------------------------------

[<Fact>]
let ``input prints the typed answer on stdout and draws the prompt on stderr`` () =
    let r = run (keys (typed "bob" @ [ Key.Enter ])) [ "input"; "Name?" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("bob\n", r.Stdout)
    Assert.Contains("Name?", r.Stderr)

[<Fact>]
let ``input takes the default on Enter`` () =
    let r = run (keys [ Key.Enter ]) [ "input"; "Name?"; "--default"; "alice" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("alice\n", r.Stdout)

[<Fact>]
let ``input with an empty answer and no default prints an empty line`` () =
    let r = run (keys [ Key.Enter ]) [ "input"; "Name?" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("\n", r.Stdout)

[<Fact>]
let ``input --required asks again after an empty answer`` () =
    let r = run (keys ([ Key.Enter ] @ typed "x" @ [ Key.Enter ])) [ "input"; "Name?"; "--required" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("x\n", r.Stdout)
    Assert.Contains("a value is required", r.Stderr)

[<Fact>]
let ``input --pattern asks again until the whole answer matches`` () =
    let ks = typed "12a" @ [ Key.Enter; Key.Ctrl 'u' ] @ typed "123" @ [ Key.Enter ]
    let r = run (keys ks) [ "input"; "Port?"; "--pattern"; "[0-9]+" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("123\n", r.Stdout)
    Assert.Contains("[0-9]+", r.Stderr)

[<Fact>]
let ``an invalid --pattern is a usage error`` () =
    let r = run (keys [ Key.Enter ]) [ "input"; "--pattern"; "([a-" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Equal("", r.Stdout)

[<Fact>]
let ``input --placeholder shows the placeholder while nothing is typed`` () =
    let r = run (keys (typed "b" @ [ Key.Enter ])) [ "input"; "Name?"; "--placeholder"; "your name" ] Cli.app
    Assert.Equal("b\n", r.Stdout)
    Assert.Contains("your name", r.Stderr)

[<Fact>]
let ``Escape cancels with exit 130 and prints nothing on stdout`` () =
    let r = run (keys [ Key.Escape ]) [ "input"; "Name?"; "--default"; "alice" ] Cli.app
    Assert.Equal(130, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.Contains("cancelled", r.Stderr)
    Assert.DoesNotContain("error:", r.Stderr)

[<Fact>]
let ``Ctrl+C cancels with exit 130`` () =
    let r = run (keys [ Key.Ctrl 'c' ]) [ "input" ] Cli.app
    Assert.Equal(130, r.ExitCode)

[<Fact>]
let ``stdout carries only the answer even on a coloured terminal`` () =
    let w = keys (typed "bob" @ [ Key.Enter ]) |> withEnv [ "COLORTERM", "truecolor" ]
    let r = run w [ "input"; "Name?" ] Cli.app
    Assert.Equal("bob\n", r.Stdout)
    Assert.True(hasEscape r.Stderr)

// ---- password --------------------------------------------------------------------------------------------

[<Fact>]
let ``password prints the secret on stdout and never draws it`` () =
    let r = run (keys (typed "s3cret" @ [ Key.Enter ])) [ "password"; "Token?" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("s3cret\n", r.Stdout)
    Assert.DoesNotContain("s3cret", r.Stderr)

[<Fact>]
let ``password --confirm asks twice and requires both to match`` () =
    let ks = typed "a" @ [ Key.Enter ] @ typed "b" @ [ Key.Enter ] @ typed "c" @ [ Key.Enter ] @ typed "c" @ [ Key.Enter ]
    let r = run (keys ks) [ "password"; "--confirm" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("c\n", r.Stdout)
    Assert.Contains("do not match", r.Stderr)

[<Fact>]
let ``password --required asks again after an empty answer`` () =
    let r = run (keys ([ Key.Enter ] @ typed "x" @ [ Key.Enter ])) [ "password"; "--required" ] Cli.app
    Assert.Equal("x\n", r.Stdout)

[<Fact>]
let ``password has no --default`` () =
    let r = run (keys [ Key.Enter ]) [ "password"; "--default"; "x" ] Cli.app
    Assert.Equal(2, r.ExitCode)

// ---- confirm ---------------------------------------------------------------------------------------------

[<Theory>]
[<InlineData('y', 0)>]
[<InlineData('Y', 0)>]
[<InlineData('n', 1)>]
let ``confirm exits 0 for yes and 1 for no, printing nothing on stdout`` (key: char, code: int) =
    let r = run (keys [ Key.Character key ]) [ "confirm"; "Deploy?" ] Cli.app
    Assert.Equal(code, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.Contains("Deploy?", r.Stderr)

[<Theory>]
[<InlineData("", 1)>]
[<InlineData("yes", 0)>]
[<InlineData("no", 1)>]
let ``confirm takes the default on Enter, no when none is given`` (defaultValue: string, code: int) =
    let args = [ "confirm"; "Deploy?" ] @ (if defaultValue = "" then [] else [ "--default"; defaultValue ])
    let r = run (keys [ Key.Enter ]) args Cli.app
    Assert.Equal(code, r.ExitCode)

[<Fact>]
let ``confirm Escape exits 130`` () =
    let r = run (keys [ Key.Escape ]) [ "confirm"; "--default"; "yes" ] Cli.app
    Assert.Equal(130, r.ExitCode)

[<Fact>]
let ``confirm --default takes only yes or no`` () =
    let r = run (keys [ Key.Enter ]) [ "confirm"; "--default"; "maybe" ] Cli.app
    Assert.Equal(2, r.ExitCode)

// ---- toggle ----------------------------------------------------------------------------------------------

[<Fact>]
let ``toggle prints the highlighted label, the first by default`` () =
    let r = run (keys [ Key.Enter ]) [ "toggle"; "Mode?" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("Yes\n", r.Stdout)

[<Fact>]
let ``toggle with the labels moved to the second prints it and still exits 0`` () =
    let r = run (keys [ Key.Right; Key.Enter ]) [ "toggle"; "Mode?"; "--affirmative"; "Fast"; "--negative"; "Safe" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("Safe\n", r.Stdout)

[<Fact>]
let ``toggle --default starts on the named label`` () =
    let r = run (keys [ Key.Enter ]) [ "toggle"; "--affirmative"; "Fast"; "--negative"; "Safe"; "--default"; "safe" ] Cli.app
    Assert.Equal("Safe\n", r.Stdout)

[<Fact>]
let ``toggle --default that is not a label is a usage error`` () =
    let r = run (keys [ Key.Enter ]) [ "toggle"; "--default"; "Maybe" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Contains("Maybe", r.Stderr)

[<Fact>]
let ``toggle Escape exits 130`` () =
    let r = run (keys [ Key.Escape ]) [ "toggle" ] Cli.app
    Assert.Equal(130, r.ExitCode)
    Assert.Equal("", r.Stdout)

// ---- toggle --option ------------------------------------------------------------------------------------

let private three = [ "toggle"; "Then?"; "--option"; "Retry"; "--option"; "Skip"; "--option"; "Abort" ]

[<Fact>]
let ``toggle --option offers every label and prints the chosen one`` () =
    let r = run (keys [ Key.Right; Key.Right; Key.Enter ]) three Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("Abort\n", r.Stdout)
    let drawn = Width.stripAnsi r.Stderr
    Assert.Contains("Retry", drawn)
    Assert.Contains("Skip", drawn)

[<Fact>]
let ``toggle --option wraps around both ends`` () =
    let r = run (keys [ Key.Left; Key.Enter ]) three Cli.app
    Assert.Equal("Abort\n", r.Stdout)
    let r = run (keys [ Key.Right; Key.Right; Key.Right; Key.Enter ]) three Cli.app
    Assert.Equal("Retry\n", r.Stdout)

[<Fact>]
let ``toggle --option takes a label at once from its first letter when only one starts with it`` () =
    let r = run (keys [ Key.Character 's' ]) three Cli.app
    Assert.Equal("Skip\n", r.Stdout)

[<Fact>]
let ``toggle --option ignores a letter that starts more than one label`` () =
    let r = run (keys [ Key.Character 'a'; Key.Enter ]) [ "toggle"; "--option"; "alpha"; "--option"; "apex" ] Cli.app
    Assert.Equal("alpha\n", r.Stdout)

[<Fact>]
let ``toggle --option --default starts on that label, any case`` () =
    let r = run (keys [ Key.Enter ]) (three @ [ "--default"; "skip" ]) Cli.app
    Assert.Equal("Skip\n", r.Stdout)

[<Fact>]
let ``toggle --option with a --default that is not a label is a usage error`` () =
    let r = run (keys [ Key.Enter ]) (three @ [ "--default"; "Later" ]) Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Contains("Later", r.Stderr)

[<Fact>]
let ``toggle with one --option is a usage error`` () =
    let r = run (keys [ Key.Enter ]) [ "toggle"; "--option"; "only" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Contains("at least two", r.Stderr)

[<Fact>]
let ``toggle --option conflicts with --affirmative`` () =
    let r = run (keys [ Key.Enter ]) [ "toggle"; "--option"; "a"; "--option"; "b"; "--affirmative"; "Go" ] Cli.app
    Assert.Equal(2, r.ExitCode)

[<Fact>]
let ``toggle --option reads a whole label per line from stdin`` () =
    let r = run (world |> withStdin [ "later"; "abort" ]) (three @ [ "--answers-from-stdin" ]) Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("Abort\n", r.Stdout)
    Assert.Contains("answer one of Retry, Skip, Abort", r.Stderr)

[<Fact>]
let ``toggle --option takes the highlighted label on an empty line`` () =
    let r = run (world |> withStdin [ "" ]) (three @ [ "--answers-from-stdin"; "--default"; "Skip" ]) Cli.app
    Assert.Equal("Skip\n", r.Stdout)

// ---- what is left on screen -------------------------------------------------------------------------------

let private erased = "\u001b[1A\r\u001b[2K"

[<Fact>]
let ``an answered prompt leaves the question and answer on screen`` () =
    let r = run (keys (typed "bob" @ [ Key.Enter ])) [ "input"; "Name?" ] Cli.app
    Assert.EndsWith("Name? › bob\n", Width.stripAnsi r.Stderr)
    Assert.DoesNotContain(erased, r.Stderr)

[<Fact>]
let ``--clear erases the answered line`` () =
    let r = run (keys (typed "bob" @ [ Key.Enter ])) [ "input"; "Name?"; "--clear" ] Cli.app
    Assert.Equal("bob\n", r.Stdout)
    Assert.EndsWith(erased, r.Stderr)
    Assert.EndsWith("Name? › bob\n", Width.stripAnsi (r.Stderr.Substring(0, r.Stderr.Length - erased.Length)))

[<Fact>]
let ``--clear erases a cancelled prompt too`` () =
    let r = run (keys [ Key.Escape ]) [ "confirm"; "Sure?"; "--clear" ] Cli.app
    Assert.Equal(130, r.ExitCode)
    Assert.EndsWith(erased, r.Stderr)

[<Theory>]
[<InlineData("password")>]
[<InlineData("toggle")>]
let ``--clear works on every simple prompt`` (command: string) =
    let r = run (keys [ Key.Character 'y'; Key.Enter ]) [ command; "Q?"; "--clear" ] Cli.app
    Assert.EndsWith(erased, r.Stderr)

[<Fact>]
let ``--clear erases nothing when the answer came from stdin`` () =
    let r = run (world |> withStdin [ "bob" ]) [ "input"; "Name?"; "--answers-from-stdin"; "--clear" ] Cli.app
    Assert.Equal("bob\n", r.Stdout)
    Assert.DoesNotContain(erased, r.Stderr)

[<Fact>]
let ``--clear erases nothing with nobody to ask`` () =
    let r = run world [ "input"; "Name?"; "--default"; "x"; "--clear" ] Cli.app
    Assert.Equal("x\n", r.Stdout)
    Assert.Equal("", r.Stderr)

// ---- --answers-from-stdin --------------------------------------------------------------------------------

let private piped (lines: string list) = world |> withStdin lines

[<Fact>]
let ``input --answers-from-stdin reads the answer from stdin`` () =
    let r = run (piped [ "bob" ]) [ "input"; "Name?"; "--answers-from-stdin" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("bob\n", r.Stdout)
    Assert.Contains("Name?", r.Stderr)
    Assert.False(hasEscape r.Stderr)

[<Fact>]
let ``an empty answer line takes the default`` () =
    let r = run (piped [ "" ]) [ "input"; "--default"; "alice"; "--answers-from-stdin" ] Cli.app
    Assert.Equal("alice\n", r.Stdout)

[<Fact>]
let ``answers from stdin win over a terminal and over CI`` () =
    let w = world |> withTty |> withKeys (typed "keys" @ [ Key.Enter ]) |> withStdin [ "line" ] |> withEnv [ "CI", "true" ]
    let r = run w [ "input"; "--answers-from-stdin" ] Cli.app
    Assert.Equal("line\n", r.Stdout)

[<Fact>]
let ``a rejected answer line is reported and the next line is read`` () =
    let r = run (piped [ "abc"; "42" ]) [ "input"; "--pattern"; "[0-9]+"; "--answers-from-stdin" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("42\n", r.Stdout)
    Assert.Contains("[0-9]+", r.Stderr)

[<Fact>]
let ``stdin ending before an answer exits 1`` () =
    let r = run (piped []) [ "input"; "--default"; "x"; "--answers-from-stdin" ] Cli.app
    Assert.Equal(1, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.Contains("error:", r.Stderr)

[<Fact>]
let ``password reads its secret from stdin and does not echo it`` () =
    let r = run (piped [ "s3cret" ]) [ "password"; "--answers-from-stdin" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("s3cret\n", r.Stdout)
    Assert.DoesNotContain("s3cret", r.Stderr)

[<Fact>]
let ``password --confirm reads two lines`` () =
    let r = run (piped [ "pw"; "pw" ]) [ "password"; "--confirm"; "--answers-from-stdin" ] Cli.app
    Assert.Equal("pw\n", r.Stdout)

[<Theory>]
[<InlineData("yes", "", 0)>]
[<InlineData("y", "", 0)>]
[<InlineData("YES", "", 0)>]
[<InlineData("no", "", 1)>]
[<InlineData("n", "yes", 1)>]
[<InlineData("", "yes", 0)>]
[<InlineData("", "", 1)>]
let ``confirm reads yes or no from stdin`` (line: string, defaultValue: string, code: int) =
    let args =
        [ "confirm"; "Deploy?"; "--answers-from-stdin" ]
        @ (if defaultValue = "" then [] else [ "--default"; defaultValue ])
    let r = run (piped [ line ]) args Cli.app
    Assert.Equal(code, r.ExitCode)
    Assert.Equal("", r.Stdout)

[<Fact>]
let ``confirm asks again after a line that is neither yes nor no`` () =
    // "maybe" holds a `y`, which a key at a time would take as yes.
    let r = run (piped [ "maybe"; "no" ]) [ "confirm"; "--answers-from-stdin" ] Cli.app
    Assert.Equal(1, r.ExitCode)
    Assert.Contains("yes or no", r.Stderr)

[<Theory>]
[<InlineData("Safe", "Safe")>]
[<InlineData("fast", "Fast")>]
[<InlineData("no", "Safe")>]
[<InlineData("", "Fast")>]
let ``toggle reads a label from stdin`` (line: string, expected: string) =
    let r = run (piped [ line ]) [ "toggle"; "--affirmative"; "Fast"; "--negative"; "Safe"; "--answers-from-stdin" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(expected + "\n", r.Stdout)

[<Fact>]
let ``toggle asks again after a line that is not a label`` () =
    // "help" holds an `l`, which a key at a time would take as a move to the second label.
    let r = run (piped [ "help"; "Yes" ]) [ "toggle"; "--answers-from-stdin" ] Cli.app
    Assert.Equal("Yes\n", r.Stdout)
    Assert.Contains("Yes or No", r.Stderr)

[<Fact>]
let ``--answers-from-stdin and --fail-if-no-tty conflict`` () =
    let r = run (piped [ "x" ]) [ "input"; "--answers-from-stdin"; "--fail-if-no-tty" ] Cli.app
    Assert.Equal(2, r.ExitCode)

// ---- nobody to ask ---------------------------------------------------------------------------------------

/// The ways there can be nobody to ask: no terminal at all, or a terminal with `--non-interactive`,
/// `FLAP_NON_INTERACTIVE` or `CI`.
let private nobody : (string * World * string list) list =
    [ "no-tty", world, []
      "non-interactive", world |> withTty, [ "--non-interactive" ]
      "flap-non-interactive", world |> withTty |> withEnv [ "FLAP_NON_INTERACTIVE", "1" ], []
      "ci", world |> withTty |> withEnv [ "CI", "true" ], [] ]

/// Each prompt with and without a default, and `--fail-if-no-tty`; the expected exit code and stdout.
let private prompts : (string * string list * int * string) list =
    [ "input-default", [ "input"; "Name?"; "--default"; "alice" ], 0, "alice\n"
      "input-no-default", [ "input"; "Name?" ], 3, ""
      "input-fail", [ "input"; "Name?"; "--default"; "alice"; "--fail-if-no-tty" ], 3, ""
      "input-bad-default", [ "input"; "Port?"; "--default"; "x"; "--pattern"; "[0-9]+" ], 3, ""
      "password", [ "password"; "Token?" ], 3, ""
      "password-fail", [ "password"; "Token?"; "--fail-if-no-tty" ], 3, ""
      "confirm-yes", [ "confirm"; "Deploy?"; "--default"; "yes" ], 0, ""
      "confirm-no", [ "confirm"; "Deploy?"; "--default"; "no" ], 1, ""
      "confirm-no-default", [ "confirm"; "Deploy?" ], 3, ""
      "confirm-fail", [ "confirm"; "Deploy?"; "--default"; "yes"; "--fail-if-no-tty" ], 3, ""
      "toggle-default", [ "toggle"; "Mode?"; "--default"; "No" ], 0, "No\n"
      "toggle-no-default", [ "toggle"; "Mode?" ], 3, ""
      "toggle-fail", [ "toggle"; "Mode?"; "--default"; "No"; "--fail-if-no-tty" ], 3, ""
      "toggle-options-default", [ "toggle"; "Env?"; "--option"; "dev"; "--option"; "prod"; "--default"; "prod" ], 0, "prod\n"
      "toggle-options-no-default", [ "toggle"; "Env?"; "--option"; "dev"; "--option"; "prod" ], 3, "" ]

let matrix : obj array seq =
    seq {
        for (w, _, _) in nobody do
            for (p, _, _, _) in prompts do
                yield [| box w; box p |]
    }

let private find (w: string) (p: string) =
    let _, world, extra = nobody |> List.find (fun (n, _, _) -> n = w)
    let _, args, code, out = prompts |> List.find (fun (n, _, _, _) -> n = p)
    world, extra @ args, code, out

[<Theory>]
[<MemberData(nameof matrix)>]
let ``with nobody to ask a prompt takes its default or exits 3`` (w: string, p: string) =
    let world, args, code, out = find w p
    let r = run world args Cli.app
    Assert.Equal(code, r.ExitCode)
    Assert.Equal(out, r.Stdout)
    Assert.False(hasEscape r.Stderr)
    if code = 3 then
        Assert.StartsWith("error: ", r.Stderr)
        Assert.Equal(1, r.Stderr.TrimEnd('\n').Split('\n').Length)
    else
        Assert.Equal("", r.Stderr)

/// What each prompt prints with no terminal, pinned in snapshots/prompts/ (the theory above checks that the other
/// ways of having nobody to ask behave the same).
[<Fact>]
let ``with no terminal, what each prompt prints matches the snapshots`` () =
    let files =
        [ for (p, args, _, _) in prompts do
              yield "prompts/no-tty-" + p + ".cli", Snapshot.transcript "flap" args (run world args Cli.app) ]
    Snapshot.verifyAll plain "prompts" files

[<Fact>]
let ``--fail-if-no-tty still asks at a terminal`` () =
    let r = run (keys (typed "bob" @ [ Key.Enter ])) [ "input"; "--fail-if-no-tty" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("bob\n", r.Stdout)

[<Fact>]
let ``a terminal with no colour advertised draws the prompt without colour`` () =
    let w = keys (typed "bob" @ [ Key.Enter ]) |> withEnv [ "NO_COLOR", "1" ]
    let r = run w [ "input"; "Name?" ] Cli.app
    Assert.Equal("bob\n", r.Stdout)
    // Cursor movement is still drawn; no SGR (colour or bold) sequence is.
    Assert.DoesNotMatch("\u001b\\[[0-9;]*m", r.Stderr)
