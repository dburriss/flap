module Flap.Tests.StopAtPositionalTests

open Xunit
open Flap

let private wrap =
    Command.create "wrap"
    |> Command.arg (Arg.create "quiet" |> Arg.short 'q' |> Arg.long "quiet" |> Arg.flag)
    |> Command.arg (Arg.create "env" |> Arg.short 'e' |> Arg.long "env" |> Arg.action Append)
    |> Command.arg (Arg.create "cmd" |> Arg.positional 1 |> Arg.numArgs 1 100 |> Arg.required)

let private stopping = wrap |> Command.stopAtFirstPositional

let private ok argv cmd = match Command.tryParse argv cmd with Ok m -> m | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``options after the first positional belong to the wrapped program`` () =
    let m = ok [ "--quiet"; "-e"; "A=1"; "git"; "--verbose"; "-x"; "log"; "--help" ] stopping
    Assert.True(Matches.flag "quiet" m)
    Assert.Equal<string list>([ "A=1" ], Matches.getMany "env" m)
    Assert.Equal<string list>([ "git"; "--verbose"; "-x"; "log"; "--help" ], Matches.getMany "cmd" m)

[<Fact>]
let ``off by default the later options are parsed`` () =
    match Command.tryParse [ "git"; "--verbose" ] wrap with
    | Error(UnknownArgument("--verbose", _, _, _)) -> ()
    | _ -> failwith "expected an unknown argument"
    let m = ok [ "git"; "--quiet"; "log" ] wrap
    Assert.True(Matches.flag "quiet" m)
    Assert.Equal<string list>([ "git"; "log" ], Matches.getMany "cmd" m)

[<Fact>]
let ``-- is kept as a value after the first positional, and still ends options before it`` () =
    let m = ok [ "git"; "--"; "x" ] stopping
    Assert.Equal<string list>([ "git"; "--"; "x" ], Matches.getMany "cmd" m)
    let m2 = ok [ "--"; "--quiet"; "x" ] stopping
    Assert.False(Matches.flag "quiet" m2)
    Assert.Equal<string list>([ "--quiet"; "x" ], Matches.getMany "cmd" m2)

[<Fact>]
let ``an option value is not the first positional`` () =
    let m = ok [ "-e"; "A=1"; "-q"; "run"; "-q" ] stopping
    Assert.Equal<string list>([ "A=1" ], Matches.getMany "env" m)
    Assert.Equal<string list>([ "run"; "-q" ], Matches.getMany "cmd" m)

[<Fact>]
let ``clustered short flags and attached values work before the first positional`` () =
    let m = ok [ "-qeA=1"; "prog"; "-qe" ] stopping
    Assert.True(Matches.flag "quiet" m)
    Assert.Equal<string list>([ "A=1" ], Matches.getMany "env" m)
    Assert.Equal<string list>([ "prog"; "-qe" ], Matches.getMany "cmd" m)

[<Fact>]
let ``help and version before the first positional still work`` () =
    match Command.tryParse [ "--help" ] stopping with
    | Error(DisplayHelp _) -> ()
    | _ -> failwith "expected help"
    match Command.tryParse [ "git"; "--help" ] stopping with
    | Ok m -> Assert.Equal<string list>([ "git"; "--help" ], Matches.getMany "cmd" m)
    | Error _ -> failwith "after the first positional --help is a value"

[<Fact>]
let ``a missing positional is still reported`` () =
    match Command.tryParse [ "--quiet" ] stopping with
    | Error(MissingRequired _) -> ()
    | _ -> failwith "expected a missing required error"

[<Fact>]
let ``globals are options too, so they stop at the first positional`` () =
    let c =
        stopping |> Command.arg (Arg.create "level" |> Arg.long "level" |> Arg.global')
    let m = ok [ "--level"; "3"; "git"; "--level"; "4" ] c
    Assert.Equal(Some "3", Matches.tryString "level" m)
    Assert.Equal<string list>([ "git"; "--level"; "4" ], Matches.getMany "cmd" m)

[<Fact>]
let ``a subcommand name still selects the subcommand, which has its own setting`` () =
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "quiet" |> Arg.long "quiet" |> Arg.flag)
        |> Command.subcommand (
            Command.create "run"
            |> Command.arg (Arg.create "force" |> Arg.long "force" |> Arg.flag)
            |> Command.arg (Arg.create "rest" |> Arg.positional 1 |> Arg.numArgs 0 100))
        |> Command.stopAtFirstPositional
    let m = ok [ "--quiet"; "run"; "--force"; "x"; "--force" ] c
    let _, sub = m.Sub.Value
    Assert.True(Matches.flag "quiet" m)
    // the root's setting is not the subcommand's: `--force` stays an option there
    Assert.True(Matches.flag "force" sub)
    Assert.Equal<string list>([ "x" ], Matches.getMany "rest" sub)
    let c2 = c |> Command.subcommand (Command.create "go" |> Command.stopAtFirstPositional |> Command.arg (Arg.create "rest" |> Arg.positional 1 |> Arg.numArgs 0 100))
    let sub2 = (ok [ "go"; "a"; "--force" ] c2).Sub.Value |> snd
    Assert.Equal<string list>([ "a"; "--force" ], Matches.getMany "rest" sub2)

[<Fact>]
let ``works with trailingVarArg and a fixed first positional`` () =
    let c =
        Command.create "xargs"
        |> Command.arg (Arg.create "quiet" |> Arg.long "quiet" |> Arg.flag)
        |> Command.arg (Arg.create "program" |> Arg.positional 1 |> Arg.required)
        |> Command.arg (Arg.create "args" |> Arg.positional 2 |> Arg.numArgs 0 100)
        |> Command.stopAtFirstPositional
    let m = ok [ "--quiet"; "ls"; "-la"; "--quiet" ] c
    Assert.Equal(Some "ls", Matches.tryString "program" m)
    Assert.Equal<string list>([ "-la"; "--quiet" ], Matches.getMany "args" m)
    Assert.True(Matches.flag "quiet" m)

[<Fact>]
let ``too many positionals is still an error`` () =
    let c =
        Command.create "one" |> Command.arg (Arg.create "a" |> Arg.positional 1) |> Command.stopAtFirstPositional
    match Command.tryParse [ "x"; "--y" ] c with
    | Error(UnknownArgument("--y", _, _, _)) -> ()
    | _ -> failwith "expected the extra word to be rejected"

[<Fact>]
let ``check rejects it with nothing to stop at`` () =
    let c = Command.create "app" |> Command.arg (Arg.create "q" |> Arg.long "q" |> Arg.flag) |> Command.stopAtFirstPositional
    Assert.Contains(Command.check c, fun p -> p.Contains "stopAtFirstPositional")
    Assert.Empty(Command.check stopping)

[<Fact>]
let ``completion stops offering flags after the first positional`` () =
    let values argv = Complete.candidates argv (App.ofCommand stopping) |> List.map (fun c -> c.Value)
    Assert.Contains("--quiet", values [ "-" ])
    Assert.DoesNotContain("--quiet", values [ "git"; "-" ])
    Assert.Contains("--quiet", Complete.candidates [ "git"; "-" ] (App.ofCommand wrap) |> List.map (fun c -> c.Value))

[<Fact>]
let ``tryParseAll reports as usual`` () =
    match Command.tryParseAll [ "git"; "--zzz" ] stopping with
    | Ok m -> Assert.Equal<string list>([ "git"; "--zzz" ], Matches.getMany "cmd" m)
    | Error _ -> failwith "expected success"
