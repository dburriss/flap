/// The list prompts: `choose` (`--multi`) and `filter`. The items are arguments, or else the lines on stdin; the
/// keys come from the terminal, not stdin. The answer goes to stdout, one item per line; the list is drawn on
/// stderr. With nobody to ask `--default` is taken, or the run exits 3.
module Flap.Cli.Tests.ChooseTests

open System.IO
open Xunit
open Flap.Console
open Flap.Testing
open Flap.Cli
open Flap.Cli.Tests.TestCli

let private snapshots = Path.Combine(__SOURCE_DIRECTORY__, "snapshots")
let private plain = Snapshot.options snapshots

/// A person at a terminal, pressing these keys.
let private keys (ks: Key list) = world |> withTty |> withKeys ks

/// A person at a terminal with these lines piped into stdin.
let private piped (lines: string list) (ks: Key list) = world |> withTty |> withKeys ks |> withStdin lines

let private typed (text: string) = TerminalInput.typeText text

// ---- choose ----------------------------------------------------------------------------------------------

[<Fact>]
let ``choose prints the item under the cursor, the first to begin with`` () =
    let r = run (keys [ Key.Enter ]) [ "choose"; "a"; "b"; "c" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("a\n", r.Stdout)
    Assert.Contains("b", r.Stderr)

[<Fact>]
let ``choose follows the arrow keys`` () =
    let r = run (keys [ Key.Down; Key.Down; Key.Up; Key.Enter ]) [ "choose"; "a"; "b"; "c" ] Cli.app
    Assert.Equal("b\n", r.Stdout)

[<Fact>]
let ``choose reads its items from stdin when there are no arguments`` () =
    let r = run (piped [ "a"; "b"; "c" ] [ Key.Down; Key.Enter ]) [ "choose" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("b\n", r.Stdout)

[<Fact>]
let ``arguments win over stdin`` () =
    let r = run (piped [ "x"; "y" ] [ Key.Enter ]) [ "choose"; "a"; "b" ] Cli.app
    Assert.Equal("a\n", r.Stdout)

[<Fact>]
let ``blank lines on stdin are not items`` () =
    let r = run (piped [ "a"; ""; "b" ] [ Key.Down; Key.Enter ]) [ "choose" ] Cli.app
    Assert.Equal("b\n", r.Stdout)

[<Fact>]
let ``choose --header is the question`` () =
    let r = run (keys [ Key.Enter ]) [ "choose"; "--header"; "Branch?"; "a"; "b" ] Cli.app
    Assert.Contains("Branch?", r.Stderr)

[<Fact>]
let ``choose --clear erases the answered line`` () =
    let r = run (keys [ Key.Enter ]) [ "choose"; "a"; "b"; "--clear" ] Cli.app
    Assert.Equal("a\n", r.Stdout)
    Assert.EndsWith("\u001b[1A\r\u001b[2K", r.Stderr)

[<Fact>]
let ``choose --default starts the cursor on that item`` () =
    let r = run (keys [ Key.Enter ]) [ "choose"; "--default"; "c"; "a"; "b"; "c" ] Cli.app
    Assert.Equal("c\n", r.Stdout)

[<Fact>]
let ``choose --height limits the rows drawn`` () =
    let r = run (keys [ Key.Enter ]) [ "choose"; "--height"; "2"; "item-1"; "item-2"; "item-3"; "item-4" ] Cli.app
    Assert.Contains("item-2", r.Stderr)
    Assert.DoesNotContain("item-3", r.Stderr)

[<Fact>]
let ``--height 0 is a usage error`` () =
    let r = run (keys [ Key.Enter ]) [ "choose"; "--height"; "0"; "a" ] Cli.app
    Assert.Equal(2, r.ExitCode)

[<Fact>]
let ``choose does not filter: typing does nothing`` () =
    let r = run (keys (typed "b" @ [ Key.Enter ])) [ "choose"; "a"; "b" ] Cli.app
    Assert.Equal("a\n", r.Stdout)

[<Fact>]
let ``choose Escape and Ctrl+C exit 130 with nothing on stdout`` () =
    for k in [ Key.Escape; Key.Ctrl 'c' ] do
        let r = run (keys [ k ]) [ "choose"; "a"; "b" ] Cli.app
        Assert.Equal(130, r.ExitCode)
        Assert.Equal("", r.Stdout)
        Assert.DoesNotContain("error:", r.Stderr)

[<Fact>]
let ``stdout carries only the result even on a coloured terminal`` () =
    let w = keys [ Key.Down; Key.Enter ] |> withEnv [ "COLORTERM", "truecolor" ]
    let r = run w [ "choose"; "a"; "b" ] Cli.app
    Assert.Equal("b\n", r.Stdout)
    Assert.True(hasEscape r.Stderr)

// ---- no items, tty with no items -------------------------------------------------------------------------

[<Fact>]
let ``no items on stdin is exit 1 with an error line`` () =
    let r = run (piped [] [ Key.Enter ]) [ "choose" ] Cli.app
    Assert.Equal(1, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.StartsWith("error: ", r.Stderr)

[<Fact>]
let ``a terminal on stdin and no items is a usage error, not a hang`` () =
    let r = run (keys [ Key.Enter ]) [ "choose" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.Contains("no items", r.Stderr)

// ---- choose --multi --------------------------------------------------------------------------------------

[<Fact>]
let ``choose --multi prints each chosen item on its own line, in list order`` () =
    let ks = [ Key.Down; Key.Down; Key.Character ' '; Key.Up; Key.Up; Key.Character ' '; Key.Enter ]
    let r = run (keys ks) [ "choose"; "--multi"; "a"; "b"; "c" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("a\nc\n", r.Stdout)

[<Fact>]
let ``choose --multi with nothing chosen takes the item under the cursor`` () =
    let r = run (keys [ Key.Down; Key.Enter ]) [ "choose"; "--multi"; "a"; "b" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("b\n", r.Stdout)

[<Fact>]
let ``choose --multi with items chosen takes only those, not the item under the cursor`` () =
    let r = run (keys [ Key.Character ' '; Key.Down; Key.Enter ]) [ "choose"; "--multi"; "a"; "b" ] Cli.app
    Assert.Equal("a\n", r.Stdout)

[<Fact>]
let ``filter --multi with nothing chosen takes the item under the cursor, and nothing when no item matches`` () =
    let r = run (keys (typed "bb" @ [ Key.Enter ])) [ "filter"; "--multi"; "ab"; "bb" ] Cli.app
    Assert.Equal("bb\n", r.Stdout)
    let r = run (keys (typed "zz" @ [ Key.Enter; Key.Ctrl 'u'; Key.Enter ])) [ "filter"; "--multi"; "ab"; "bb" ] Cli.app
    Assert.Equal("ab\n", r.Stdout)

[<Fact>]
let ``choose --multi reads its items from stdin`` () =
    let r = run (piped [ "a"; "b" ] [ Key.Down; Key.Character ' '; Key.Enter ]) [ "choose"; "--multi" ] Cli.app
    Assert.Equal("b\n", r.Stdout)

[<Fact>]
let ``choose --multi --default items start selected`` () =
    let r = run (keys [ Key.Enter ]) [ "choose"; "--multi"; "--default"; "c"; "--default"; "a"; "a"; "b"; "c" ] Cli.app
    Assert.Equal("a\nc\n", r.Stdout)

[<Fact>]
let ``choose --multi --limit stops selecting at the limit`` () =
    let ks = [ Key.Character ' '; Key.Down; Key.Character ' '; Key.Down; Key.Character ' '; Key.Enter ]
    let r = run (keys ks) [ "choose"; "--multi"; "--limit"; "2"; "a"; "b"; "c" ] Cli.app
    Assert.Equal("a\nb\n", r.Stdout)

[<Fact>]
let ``--limit lets an item be unselected to make room`` () =
    let ks = [ Key.Character ' '; Key.Character ' '; Key.Down; Key.Character ' '; Key.Enter ]
    let r = run (keys ks) [ "choose"; "--multi"; "--limit"; "1"; "a"; "b" ] Cli.app
    Assert.Equal("b\n", r.Stdout)

[<Fact>]
let ``--limit without --multi is a usage error`` () =
    let r = run (keys [ Key.Enter ]) [ "choose"; "--limit"; "2"; "a"; "b" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Contains("--multi", r.Stderr)

[<Fact>]
let ``--limit 0 is a usage error`` () =
    let r = run (keys [ Key.Enter ]) [ "choose"; "--multi"; "--limit"; "0"; "a" ] Cli.app
    Assert.Equal(2, r.ExitCode)

[<Fact>]
let ``more --default items than --limit is a usage error`` () =
    let r = run (keys [ Key.Enter ]) [ "choose"; "--multi"; "--limit"; "1"; "--default"; "a"; "--default"; "b"; "a"; "b" ] Cli.app
    Assert.Equal(2, r.ExitCode)

// ---- filter ----------------------------------------------------------------------------------------------

[<Fact>]
let ``filter narrows the list as you type`` () =
    let r = run (keys (typed "gre" @ [ Key.Enter ])) [ "filter"; "red"; "green"; "blue" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("green\n", r.Stdout)

[<Fact>]
let ``filter Backspace widens it again`` () =
    let r = run (keys (typed "bx" @ [ Key.Backspace; Key.Enter ])) [ "filter"; "red"; "blue" ] Cli.app
    Assert.Equal("blue\n", r.Stdout)

[<Fact>]
let ``filter Enter with no match chooses nothing and keeps asking`` () =
    let r = run (keys (typed "zz" @ [ Key.Enter; Key.Ctrl 'u' ] @ typed "re" @ [ Key.Enter ])) [ "filter"; "red"; "blue" ] Cli.app
    Assert.Equal("red\n", r.Stdout)

[<Fact>]
let ``filter reads its items from stdin`` () =
    let r = run (piped [ "apple"; "banana" ] (typed "ban" @ [ Key.Enter ])) [ "filter" ] Cli.app
    Assert.Equal("banana\n", r.Stdout)

[<Fact>]
let ``filter --multi keeps the selection across filters`` () =
    let ks = typed "a" @ [ Key.Character ' ' ] @ [ Key.Ctrl 'u' ] @ typed "c" @ [ Key.Character ' '; Key.Enter ]
    let r = run (keys ks) [ "filter"; "--multi"; "ab"; "bb"; "cc" ] Cli.app
    Assert.Equal("ab\ncc\n", r.Stdout)

[<Fact>]
let ``an item with line breaks is shown on one line and printed as it is`` () =
    let r = run (keys [ Key.Enter ]) [ "choose"; "first\nsecond"; "b" ] Cli.app
    Assert.Equal("first\nsecond\n", r.Stdout)
    Assert.Contains("first ⏎ second", Width.stripAnsi r.Stderr)

[<Fact>]
let ``with ASCII glyphs a line break is shown as a bar`` () =
    let r = run (keys [ Key.Enter ]) [ "choose"; "--ascii"; "first\nsecond" ] Cli.app
    Assert.Contains("first | second", Width.stripAnsi r.Stderr)

[<Fact>]
let ``a long item is cut short, or wrapped with --wrap`` () =
    let item = "alpha beta gamma delta epsilon zeta eta theta iota kappa"
    let narrow = keys [ Key.Enter ] |> fun w -> { w with Width = 30 }
    let cut = run narrow [ "choose"; item ] Cli.app
    Assert.Contains("…", Width.stripAnsi cut.Stderr)
    let wrapped = run narrow [ "choose"; "--wrap"; item ] Cli.app
    // the list wraps; the answered line is cut, as it is one line
    let drawn = Width.stripAnsi wrapped.Stderr
    let list = drawn.Substring(0, drawn.LastIndexOf "✔")
    Assert.DoesNotContain("…", list)
    Assert.Contains("\n  kappa", list)
    Assert.Equal(item + "\n", wrapped.Stdout)

[<Fact>]
let ``filter --fuzzy matches as fzf does`` () =
    let r = run (keys (typed "flog !fix" @ [ Key.Enter ])) [ "filter"; "--fuzzy"; "feature/login"; "fix/logging"; "main" ] Cli.app
    Assert.Equal("feature/login\n", r.Stdout)

[<Fact>]
let ``filter without --fuzzy matches a plain substring`` () =
    let r = run (keys (typed "flog" @ [ Key.Enter; Key.Escape ])) [ "filter"; "feature/login"; "fix/logging" ] Cli.app
    Assert.Equal(130, r.ExitCode)
    Assert.Contains("no matches", Width.stripAnsi r.Stderr)

[<Fact>]
let ``filter --fuzzy --multi takes the best match under the cursor`` () =
    let r = run (keys (typed "^ma" @ [ Key.Enter ])) [ "filter"; "--fuzzy"; "--multi"; "lima"; "main" ] Cli.app
    Assert.Equal("main\n", r.Stdout)

[<Fact>]
let ``choose has no --fuzzy`` () =
    let r = run (keys [ Key.Enter ]) [ "choose"; "--fuzzy"; "a" ] Cli.app
    Assert.Equal(2, r.ExitCode)

// ---- nobody to ask ---------------------------------------------------------------------------------------

let private nobody : (string * World * string list) list =
    [ "no-tty", world |> withStdin [], []
      "non-interactive", world |> withTty, [ "--non-interactive" ]
      "flap-non-interactive", world |> withTty |> withEnv [ "FLAP_NON_INTERACTIVE", "1" ], []
      "ci", world |> withTty |> withEnv [ "CI", "true" ], [] ]

let private cases : (string * string list * int * string) list =
    [ "choose-default", [ "choose"; "--default"; "b"; "a"; "b"; "c" ], 0, "b\n"
      "choose-no-default", [ "choose"; "a"; "b"; "c" ], 3, ""
      "choose-fail", [ "choose"; "--default"; "b"; "--fail-if-no-tty"; "a"; "b" ], 3, ""
      "choose-bad-default", [ "choose"; "--default"; "z"; "a"; "b" ], 2, ""
      "choose-multi-default", [ "choose"; "--multi"; "--default"; "c"; "--default"; "a"; "a"; "b"; "c" ], 0, "a\nc\n"
      "choose-multi-no-default", [ "choose"; "--multi"; "a"; "b" ], 3, ""
      "choose-multi-bad-default", [ "choose"; "--multi"; "--default"; "a"; "--default"; "z"; "a"; "b" ], 2, ""
      "filter-default", [ "filter"; "--default"; "a"; "a"; "b" ], 0, "a\n"
      "filter-no-default", [ "filter"; "a"; "b" ], 3, ""
      "filter-multi-default", [ "filter"; "--multi"; "--default"; "b"; "a"; "b" ], 0, "b\n" ]

let matrix : obj array seq =
    seq {
        for (w, _, _) in nobody do
            for (c, _, _, _) in cases do
                yield [| box w; box c |]
    }

[<Theory>]
[<MemberData(nameof matrix)>]
let ``with nobody to ask a list prompt takes its default or exits 3`` (w: string, c: string) =
    let _, world, extra = nobody |> List.find (fun (n, _, _) -> n = w)
    let _, args, code, out = cases |> List.find (fun (n, _, _, _) -> n = c)
    let r = run world (extra @ args) Cli.app
    Assert.Equal(code, r.ExitCode)
    Assert.Equal(out, r.Stdout)
    Assert.False(hasEscape r.Stderr)
    if code <> 0 then
        Assert.StartsWith("error: ", r.Stderr)
        Assert.Equal(1, r.Stderr.TrimEnd('\n').Split('\n').Length)
    else
        Assert.Equal("", r.Stderr)

[<Fact>]
let ``with no terminal, what each list prompt prints matches the snapshots`` () =
    let files =
        [ for (c, args, _, _) in cases do
              yield "choose/no-tty-" + c + ".cli", Snapshot.transcript "flap" args (run world args Cli.app) ]
    Snapshot.verifyAll plain "choose" files

[<Fact>]
let ``items on stdin with nobody to ask`` () =
    let w = world |> withStdin [ "a"; "b" ]
    let r = run w [ "choose"; "--default"; "b" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("b\n", r.Stdout)
    let r = run w [ "choose" ] Cli.app
    Assert.Equal(3, r.ExitCode)

[<Fact>]
let ``no items with nobody to ask is exit 1`` () =
    let r = run (world |> withStdin []) [ "choose"; "--default"; "a" ] Cli.app
    Assert.Equal(1, r.ExitCode)

[<Fact>]
let ``--fail-if-no-tty still asks at a terminal`` () =
    let r = run (keys [ Key.Down; Key.Enter ]) [ "choose"; "--fail-if-no-tty"; "a"; "b" ] Cli.app
    Assert.Equal("b\n", r.Stdout)

[<Fact>]
let ``--answers-from-stdin is not an option of the list prompts`` () =
    // stdin is the item list, so it cannot also carry answers.
    let r = run (piped [ "a" ] []) [ "choose"; "--answers-from-stdin" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    let r = run (piped [ "a" ] []) [ "filter"; "--answers-from-stdin" ] Cli.app
    Assert.Equal(2, r.ExitCode)

[<Fact>]
let ``choose on a short terminal shows the rows that fit and PageDown moves by them`` () =
    let w = { world with Height = 8 } |> withTty |> withKeys [ Key.PageDown; Key.Enter ]
    let r = run w ([ "choose"; "--height"; "30" ] @ [ for i in 1..40 -> $"item{i}" ]) Cli.app
    Assert.Equal("item7\n", r.Stdout)
