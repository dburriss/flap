module Flap.Tests.OccurrenceTests

open Xunit
open Flap

let private app =
    Command.create "app"
    |> Command.arg (Arg.create "x" |> Arg.short 'x' |> Arg.long "x" |> Arg.append |> Arg.numArgs 1 2)
    |> Command.arg (Arg.create "tag" |> Arg.long "tag" |> Arg.append |> Arg.delimiter ',')
    |> Command.arg (Arg.create "v" |> Arg.short 'v' |> Arg.flag)
    |> Command.arg (Arg.create "mode" |> Arg.long "mode")
    |> Command.arg (Arg.create "file" |> Arg.positional 1 |> Arg.numArgs 0 10)

let private parse argv cmd =
    match Command.tryParse argv cmd with
    | Ok m -> m
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``values are grouped per appearance`` () =
    let m = parse [ "-x"; "a"; "b"; "-x"; "c" ] app
    Assert.Equal<string list list>([ [ "a"; "b" ]; [ "c" ] ], Matches.occurrences "x" m)
    Assert.Equal<string list>([ "a"; "b"; "c" ], Matches.getMany "x" m)

[<Fact>]
let ``indices are argv positions`` () =
    let m = parse [ "-x"; "a"; "b"; "-x"; "c" ] app
    Assert.Equal<int list>([ 1; 2; 4 ], Matches.indicesOf "x" m)
    Assert.Equal<int list>([ 0; 3 ], Matches.occurrenceList "x" m |> List.map (fun o -> o.Position))

[<Fact>]
let ``attached values and clusters point at their word`` () =
    let m = parse [ "-vxa"; "--x=b"; "--x"; "c" ] app
    Assert.Equal<string list list>([ [ "a" ]; [ "b" ]; [ "c" ] ], Matches.occurrences "x" m)
    Assert.Equal<int list>([ 0; 1; 3 ], Matches.indicesOf "x" m)

[<Fact>]
let ``delimited values share the word index`` () =
    let m = parse [ "--tag"; "a,b"; "--tag"; "c" ] app
    Assert.Equal<string list list>([ [ "a"; "b" ]; [ "c" ] ], Matches.occurrences "tag" m)
    Assert.Equal<int list>([ 1; 1; 3 ], Matches.indicesOf "tag" m)

[<Fact>]
let ``a positional run is one occurrence`` () =
    let m = parse [ "-v"; "f1"; "f2" ] app
    Assert.Equal<string list list>([ [ "f1"; "f2" ] ], Matches.occurrences "file" m)
    Assert.Equal<int list>([ 1; 2 ], Matches.indicesOf "file" m)

[<Fact>]
let ``words after double dash have indices too`` () =
    let m = parse [ "--"; "-x"; "b" ] app
    Assert.Equal<int list>([ 1; 2 ], Matches.indicesOf "file" m)
    Assert.Empty(Matches.occurrences "x" m)

[<Fact>]
let ``not typed means no occurrences`` () =
    let cmd = app |> Command.arg (Arg.create "e" |> Arg.long "e" |> Arg.env "E_VAR" |> Arg.defaultValue "d")
    let m = Command.tryParseWith (function "E_VAR" -> Some "fromenv" | _ -> None) [] cmd |> Result.defaultWith (fun _ -> failwith "x")
    Assert.Equal<string list>([ "fromenv" ], Matches.getMany "e" m)
    Assert.Empty(Matches.occurrences "e" m)
    Assert.Empty(Matches.indicesOf "e" m)
    Assert.Empty(Matches.occurrences "x" (parse [] app))

[<Fact>]
let ``a repeated plain option keeps what was typed`` () =
    let m = parse [ "--mode"; "a"; "--mode"; "b" ] app
    Assert.Equal<string list>([ "b" ], Matches.getMany "mode" m)
    Assert.Equal<string list list>([ [ "a" ]; [ "b" ] ], Matches.occurrences "mode" m)

[<Fact>]
let ``subcommand indices count from the start of the whole list`` () =
    let cmd =
        app
        |> Command.arg (Arg.create "g" |> Arg.long "g" |> Arg.append |> Arg.global')
        |> Command.subcommand (Command.create "run" |> Command.arg (Arg.create "y" |> Arg.long "y" |> Arg.append))
    let m = parse [ "--g"; "1"; "run"; "--y"; "a"; "--g"; "2" ] cmd
    Assert.Equal<int list>([ 1 ], Matches.indicesOf "g" m)
    let sub = (Matches.trySubcommand "run" m).Value
    Assert.Equal<int list>([ 4 ], Matches.indicesOf "y" sub)
    Assert.Equal<string list list>([ [ "a" ] ], Matches.occurrences "y" sub)

[<Fact>]
let ``a global argument typed after the subcommand is recorded on the subcommand`` () =
    let cmd =
        Command.create "app"
        |> Command.arg (Arg.create "g" |> Arg.long "g" |> Arg.append |> Arg.global')
        |> Command.subcommand (Command.create "run")
    let m = parse [ "run"; "--g"; "2" ] cmd
    let sub = (Matches.trySubcommand "run" m).Value
    Assert.Equal<int list>([ 2 ], Matches.indicesOf "g" sub)

[<Fact>]
let ``indices hold with the default subcommand and a forced positional`` () =
    let cmd =
        Command.create "app"
        |> Command.arg (Arg.create "q" |> Arg.long "q" |> Arg.flag)
        |> Command.subcommand (Command.create "run" |> Command.arg (Arg.create "n" |> Arg.long "n" |> Arg.append))
        |> Command.defaultSubcommand "run"
    let m = parse [ "--n"; "a"; "--n"; "b" ] cmd
    let sub = (Matches.trySubcommand "run" m).Value
    Assert.Equal<int list>([ 1; 3 ], Matches.indicesOf "n" sub)

[<Fact>]
let ``an option without a value is an empty appearance`` () =
    let cmd = Command.create "c" |> Command.arg (Arg.create "x" |> Arg.long "x" |> Arg.append |> Arg.numArgs 0 1)
    let m = parse [ "--x"; "--x"; "a" ] cmd
    Assert.Equal<string list list>([ []; [ "a" ] ], Matches.occurrences "x" m)

[<Fact>]
let ``occurrences work after response file expansion`` () =
    let cmd = app |> App.ofCommand |> App.responseFiles "@"
    let read p = if p = "f" then Some "-x\na" else None
    let argv = App.expandResponseFiles read [ "-v"; "@f"; "-x"; "b" ] cmd |> Result.defaultWith (fun _ -> failwith "x")
    let m = parse argv cmd.Command
    Assert.Equal<int list>([ 2; 4 ], Matches.indicesOf "x" m)

[<Fact>]
let ``tryParsePartial keeps the occurrences of what parsed`` () =
    let m, errs = Command.tryParsePartial [ "-x"; "a"; "--bogus"; "-x"; "b" ] app
    Assert.NotEmpty errs
    Assert.Equal<string list list>([ [ "a" ]; [ "b" ] ], Matches.occurrences "x" m)
    Assert.Equal<int list>([ 1; 4 ], Matches.indicesOf "x" m)
