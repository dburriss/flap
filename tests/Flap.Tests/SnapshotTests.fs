module Flap.Tests.SnapshotTests

open System
open System.IO
open Xunit
open Flap
open Flap.Console
open Flap.Testing
open Flap.Tests.DocsFixture

// A scratch folder per test, removed afterwards.
let private withDir (f: string -> unit) =
    let dir = Path.Combine(Path.GetTempPath(), "flap-snap-" + Guid.NewGuid().ToString("N"))
    Directory.CreateDirectory dir |> ignore
    try
        f dir
    finally
        Directory.Delete(dir, true)

let private compare' dir = Snapshot.options dir |> Snapshot.withUpdate false
let private update dir = Snapshot.options dir |> Snapshot.withUpdate true

[<Fact>]
let ``a missing snapshot fails and says how to create it`` () =
    withDir (fun dir ->
        match Snapshot.check (compare' dir) "a.txt" "hello" with
        | Error m ->
            Assert.Contains("does not exist", m)
            Assert.Contains("FLAP_UPDATE_SNAPSHOTS=1", m)
            Assert.Contains("+ hello", m)
        | Ok() -> failwith "expected a failure")

[<Fact>]
let ``update writes the file and a later compare passes`` () =
    withDir (fun dir ->
        Assert.Equal(Ok(), Snapshot.check (update dir) "sub/a.txt" "hello")
        Assert.Equal("hello\n", File.ReadAllText(Path.Combine(dir, "sub", "a.txt")))
        Assert.Equal(Ok(), Snapshot.check (compare' dir) "sub/a.txt" "hello"))

[<Fact>]
let ``a difference shows a readable diff`` () =
    withDir (fun dir ->
        Snapshot.verify (update dir) "a.txt" "one\ntwo\nthree\n"
        match Snapshot.check (compare' dir) "a.txt" "one\n2\nthree\n" with
        | Error m ->
            Assert.Contains("- two", m)
            Assert.Contains("+ 2", m)
            Assert.Contains("  one", m)
            Assert.Contains("@@ line 1 @@", m)
        | Ok() -> failwith "expected a failure")

[<Fact>]
let ``verify raises SnapshotMismatch with the diff`` () =
    withDir (fun dir ->
        Snapshot.verify (update dir) "a.txt" "x"
        let ex = Assert.Throws<SnapshotMismatch>(fun () -> Snapshot.verify (compare' dir) "a.txt" "y")
        Assert.Contains("- x", ex.Message)
        Assert.Contains("+ y", ex.Message))

[<Fact>]
let ``the diff keeps three lines of context and starts blocks at the right line`` () =
    let a = [ for i in 1..20 -> "line" + string i ] |> String.concat "\n"
    let b = a.Replace("line10", "changed")
    let d = Snapshot.diff a b
    Assert.Contains("@@ line 7 @@", d)
    Assert.Contains("  line7", d)
    Assert.DoesNotContain("line6", d)
    Assert.DoesNotContain("line14", d)
    Assert.Contains("- line10", d)
    Assert.Contains("+ changed", d)

[<Fact>]
let ``the diff handles added and removed lines`` () =
    let d = Snapshot.diff "a\nb\n" "a\nb\nc\nd\n"
    Assert.Contains("+ c", d)
    Assert.Contains("+ d", d)
    let d2 = Snapshot.diff "a\nb\nc\n" "a\n"
    Assert.Contains("- b", d2)
    Assert.Contains("- c", d2)

[<Fact>]
let ``line endings and the trailing newline are normalised`` () =
    withDir (fun dir ->
        Snapshot.verify (update dir) "a.txt" "one\r\ntwo"
        Assert.Equal("one\ntwo\n", File.ReadAllText(Path.Combine(dir, "a.txt")))
        // a file checked out with CRLF still matches
        File.WriteAllText(Path.Combine(dir, "a.txt"), "one\r\ntwo\r\n")
        Snapshot.verify (compare' dir) "a.txt" "one\ntwo")

[<Fact>]
let ``colour is stripped by default and shown as markers when escaped`` () =
    let red = Style.render (Style.fg Red Style.empty) "bad"
    Assert.Equal("bad\n", Snapshot.render (Snapshot.options "x") red)
    let escaped = Snapshot.render (Snapshot.options "x" |> Snapshot.withColour Escaped) red
    Assert.Contains("\\e[31m", escaped)
    Assert.False(escaped.Contains "\u001b")

[<Fact>]
let ``update mode is read from the value of FLAP_UPDATE_SNAPSHOTS`` () =
    Assert.False(Snapshot.updateOf null)
    Assert.False(Snapshot.updateOf "")
    Assert.False(Snapshot.updateOf "0")
    Assert.False(Snapshot.updateOf "false")
    Assert.True(Snapshot.updateOf "1")
    Assert.True(Snapshot.updateOf "true")

[<Fact>]
let ``help snapshots cover every visible command and both flags`` () =
    let files = Snapshot.helpFiles Cli.defaults (App.ofCommand app) |> List.map fst
    Assert.Equal<string list>(
        [ "help/greet.short.txt"; "help/greet.long.txt"; "help/greet-send.short.txt"; "help/greet-send.long.txt" ],
        files)

[<Fact>]
let ``help for the tree matches the files on disk`` () =
    Snapshot.help (Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots")) ) Cli.defaults (App.ofCommand app)

[<Fact>]
let ``completion scripts for the tree match the files on disk`` () =
    Snapshot.completions (Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots"))) (App.ofCommand app)

[<Fact>]
let ``error snapshots are re-runnable transcripts`` () =
    let cases = [ "bad-flag", [ "--bogus" ]; "no-name", []; "send-no-to", [ "send" ] ]
    Snapshot.errors (Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots"))) Cli.defaults (App.ofCommand app) cases

[<Fact>]
let ``a transcript has the command line, exit code and streams`` () =
    let r = Cli.run Cli.defaults [ "--bogus" ] (App.ofCommand app)
    let t = Snapshot.transcript "greet" [ "--bogus"; "a b"; "it's" ] r
    Assert.StartsWith("$ greet --bogus 'a b' 'it'\\''s'\n? 2\n--- stderr\nerror:", t)
    Assert.DoesNotContain("--- stdout", t)

[<Fact>]
let ``completions and docs are generated for every shell and format`` () =
    Assert.Equal(6, (Snapshot.completionFiles (App.ofCommand app)).Length)
    let names = Snapshot.docFiles (ManOptions.create "2026-12-04") (App.ofCommand app) |> List.map fst
    Assert.Contains("docs/man/greet.1", names)
    Assert.Contains("docs/greet.md", names)
    Assert.Contains("docs/greet.json", names)

[<Fact>]
let ``checkAll reports stale files and update deletes them`` () =
    withDir (fun dir ->
        Snapshot.verifyAll (update dir) "gen" [ "gen/a.txt", "a"; "gen/b.txt", "b" ]
        // b is no longer generated
        match Snapshot.checkAll (compare' dir) "gen" [ "gen/a.txt", "a" ] with
        | Error m -> Assert.Contains("gen/b.txt' is stale", m)
        | Ok() -> failwith "expected a stale failure"
        Snapshot.verifyAll (update dir) "gen" [ "gen/a.txt", "a" ]
        Assert.False(File.Exists(Path.Combine(dir, "gen", "b.txt")))
        Snapshot.verifyAll (compare' dir) "gen" [ "gen/a.txt", "a" ])

[<Fact>]
let ``checkAll reports every problem`` () =
    withDir (fun dir ->
        match Snapshot.checkAll (compare' dir) "gen" [ "gen/a.txt", "a"; "gen/b.txt", "b" ] with
        | Error m ->
            Assert.Contains("gen/a.txt", m)
            Assert.Contains("gen/b.txt", m)
        | Ok() -> failwith "expected failures")

[<Fact>]
let ``a changed help text fails the help snapshot with the diff`` () =
    withDir (fun dir ->
        Snapshot.help (update dir) Cli.defaults (App.ofCommand app)
        let changed = app |> Command.about "Something else"
        let ex = Assert.Throws<SnapshotMismatch>(fun () -> Snapshot.help (compare' dir) Cli.defaults (App.ofCommand changed))
        Assert.Contains("+ Something else", ex.Message)
        Assert.Contains("- Greets people", ex.Message))
