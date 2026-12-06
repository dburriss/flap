module Flap.Tests.CasesTests

open System.IO
open Xunit
open Flap
open Flap.Testing
open Flap.Tests.DocsFixture

[<Fact>]
let ``tokenize splits like a shell`` () =
    Assert.Equal<string list>([ "a"; "b c"; "d'e"; "f\"g"; ""; "x" ], Cases.tokenize "a 'b c' d\\'e \"f\\\"g\" '' x")
    Assert.Equal<string list>([ "it's" ], Cases.tokenize "'it'\\''s'")

[<Fact>]
let ``the program name is dropped`` () =
    Assert.Equal(Some [ "--name"; "Ada" ], Cases.tryArgs "greet" "$ greet --name Ada\n? 0\n")
    Assert.Equal(None, Cases.tryArgs "greet" "greet --name Ada\n")

let private dir () =
    let d = Path.Combine(Path.GetTempPath(), "flap-cases-" + System.Guid.NewGuid().ToString("N"))
    Directory.CreateDirectory(Path.Combine(d, "cases")) |> ignore
    d

[<Fact>]
let ``a case file with only the command line is filled in by update`` () =
    let d = dir ()
    try
        let file = Path.Combine(d, "cases", "bad.cli")
        File.WriteAllText(file, "$ greet --bogus\n")
        let upd = Snapshot.options d |> Snapshot.withUpdate true
        Cases.verify upd Cli.defaults (App.ofCommand app) "cases"
        let written = File.ReadAllText file
        Assert.StartsWith("$ greet --bogus\n? 2\n--- stderr\nerror: unexpected argument '--bogus' found", written)
        // now it is a passing case, and a changed command makes it fail
        let cmp = Snapshot.options d |> Snapshot.withUpdate false
        Cases.verify cmp Cli.defaults (App.ofCommand app) "cases"
        let ex =
            Assert.Throws<SnapshotMismatch>(fun () ->
                Cases.verify cmp Cli.defaults (App.ofCommand app |> App.map (Flap.Command.arg (Flap.Arg.create "zzz" |> Flap.Arg.long "zzz" |> Flap.Arg.required))) "cases")
        Assert.Contains("bad.cli", ex.Message)
    finally
        Directory.Delete(d, true)

[<Fact>]
let ``no case files and bad case files are reported`` () =
    let d = dir ()
    try
        let cmp = Snapshot.options d |> Snapshot.withUpdate false
        Assert.True(Result.isError (Cases.check cmp Cli.defaults (App.ofCommand app) "cases"))
        File.WriteAllText(Path.Combine(d, "cases", "x.cli"), "greet --x\n")
        match Cases.check cmp Cli.defaults (App.ofCommand app) "cases" with
        | Error m -> Assert.Contains("must start with '$ '", m)
        | Ok() -> failwith "expected a failure"
    finally
        Directory.Delete(d, true)

[<Fact>]
let ``hand-written cases of the greet tree pass`` () =
    Cases.verify (Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots"))) Cli.defaults (App.ofCommand app) "cases"
