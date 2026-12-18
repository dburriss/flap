/// Behaviour parity: the same command tree written in F# (`samples/Flap.Handlers`) and in C#
/// (`samples/Flap.CSharp.Handlers`, built on `Flap.CSharp`) gives the same exit code, stdout and stderr
/// for the same command line, and the same help for every command.
module Flap.CSharp.Tests.BehaviourParity

open System.IO
open System.Text.RegularExpressions
open Xunit
open Flap
open Flap.Testing

let private snapshots = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots", "handlers"))

let private fsharpApp : App = App.ofCommand Handlers.Program.root
let private csharpApp : App = App.ofCommand (HandlersCs.Sample.Root())

/// The middleware logs how long the command took: that line varies from run to run.
let private stable (s: string) = Regex.Replace(s, @"took \d+ ms", "took N ms")

let private summary (r: CliResult) = r.ExitCode, r.Stdout, stable r.Stderr

[<Fact>]
let ``the F# help is pinned`` () = Snapshot.help snapshots Cli.defaults fsharpApp

[<Fact>]
let ``the help of every command is the same in C#`` () =
    let fs = Snapshot.helpFiles Cli.defaults fsharpApp
    let cs = Snapshot.helpFiles Cli.defaults csharpApp
    Assert.Equal<(string * string) list>(fs, cs)

let private argvs : string list list =
    [ []
      [ "--help" ]
      [ "-h" ]
      [ "--version" ]
      [ "-V" ]
      [ "hello" ]
      [ "hello"; "--name"; "Ada" ]
      [ "hello"; "-n"; "Ada" ]
      [ "hello"; "--who"; "Ada" ]
      [ "--name"; "Ada" ]
      [ "hello"; "--help" ]
      [ "wait"; "--help" ]
      [ "wait"; "--seconds"; "soon" ]
      [ "report" ]
      [ "report"; "--width"; "24" ]
      [ "report"; "--help" ]
      [ "fail" ]
      [ "-v"; "hello" ]
      [ "-v"; "fail" ]
      [ "hello"; "--bogus" ]
      [ "nope" ] ]

let cases : TheoryData<string> =
    let d = TheoryData<string>()
    for argv in argvs do
        d.Add(String.concat " " argv)
    d

[<Theory>]
[<MemberData(nameof cases)>]
let ``the same command line gives the same result in C#`` (line: string) =
    let argv = if line = "" then [] else List.ofArray (line.Split ' ')
    let fs = Cli.run Cli.defaults argv fsharpApp
    let cs = Cli.run Cli.defaults argv csharpApp
    Assert.Equal(summary fs, summary cs)
