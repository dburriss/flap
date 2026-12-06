module Flap.Tests.ParseAllTests

open Xunit
open Flap

let private app =
    Command.create "app"
    |> Command.arg (Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "fast"; "slow" ])
    |> Command.arg (Arg.create "level" |> Arg.long "level" |> Arg.possibleValues [ "low"; "high" ])
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag)
    |> Command.arg (Arg.create "name" |> Arg.long "name" |> Arg.required)
    |> Command.arg (Arg.create "file" |> Arg.positional 1)

let private errors argv cmd =
    match Command.tryParseAll argv cmd with
    | Error es -> es
    | Ok _ -> failwith "expected errors"

let private kinds (es: ParseError list) =
    es
    |> List.map (function
        | UnknownArgument(a, _, _, _) -> "unknown " + a
        | InvalidValue(a, v, _, _, _) -> "invalid " + a + "=" + v
        | MissingRequired(xs, _) -> "missing " + String.concat "," xs
        | ArgumentConflict(a, o, _) -> "conflict " + a + "/" + o
        | MissingSubcommand _ -> "missing-sub"
        | DisplayHelp _ -> "help"
        | e -> failwithf "unexpected %A" (ParseError.render e))

[<Fact>]
let ``a success is the same as tryParse`` () =
    let argv = [ "--name"; "x"; "--mode"; "fast"; "f" ]
    Assert.Equal(Command.tryParse argv app |> Result.mapError List.singleton, Command.tryParseAll argv app)

[<Fact>]
let ``several mistakes are all reported, in order`` () =
    let es = errors [ "--bogus"; "--mode"; "turbo"; "-z"; "--name"; "n" ] app
    Assert.Equal<string list>([ "unknown --bogus"; "invalid --mode=turbo"; "unknown -z" ], kinds es)

[<Fact>]
let ``a bad option value does not make its value a stray positional`` () =
    let es = errors [ "--mode"; "turbo"; "--name"; "n" ] app
    Assert.Equal<string list>([ "invalid --mode=turbo" ], kinds es)

[<Fact>]
let ``parse mistakes and missing required args come together`` () =
    let es = errors [ "--level"; "mid" ] app
    Assert.Equal<string list>([ "invalid --level=mid"; "missing --name" ], kinds es)

[<Fact>]
let ``all the missing required args are in one error, conflicts are separate`` () =
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "a" |> Arg.long "a" |> Arg.required)
        |> Command.arg (Arg.create "b" |> Arg.long "b" |> Arg.required)
        |> Command.arg (Arg.create "x" |> Arg.long "x" |> Arg.flag |> Arg.conflictsWith "y")
        |> Command.arg (Arg.create "y" |> Arg.long "y" |> Arg.flag)
    Assert.Equal<string list>([ "missing --a,--b"; "conflict --x/--y" ], kinds (errors [ "--x"; "--y" ] c))

[<Fact>]
let ``the first error is the error tryParse reports`` () =
    for argv in [ [ "--bogus"; "--mode"; "turbo" ]; [ "--mode"; "turbo" ]; [] ; [ "--level"; "mid"; "x"; "y" ] ] do
        match Command.tryParse argv app, Command.tryParseAll argv app with
        | Error first, Error(all :: _) -> Assert.Equal(first, all)
        | _ -> failwith "expected errors"

[<Fact>]
let ``errors in a subcommand and its parent are both reported`` () =
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "token" |> Arg.long "token" |> Arg.required)
        |> Command.subcommand (
            Command.create "run"
            |> Command.arg (Arg.create "n" |> Arg.long "n" |> Arg.required)
            |> Command.arg (Arg.create "m" |> Arg.long "mode" |> Arg.possibleValues [ "a" ])
        )
    let es = errors [ "run"; "--mode"; "z"; "--zzz" ] c
    Assert.Equal<string list>([ "invalid --mode=z"; "unknown --zzz"; "missing --n"; "missing --token" ], kinds es)

[<Fact>]
let ``a missing subcommand is listed with the rest`` () =
    let c = Command.create "app" |> Command.subcommandRequired |> Command.subcommand (Command.create "x")
    Assert.Equal<string list>([ "unknown --bad"; "missing-sub" ], kinds (errors [ "--bad" ] c))

[<Fact>]
let ``help still stops at once`` () =
    Assert.Equal<string list>([ "help" ], kinds (errors [ "--bogus"; "--help" ] app))

[<Fact>]
let ``after -- everything is a positional`` () =
    let es = errors [ "--"; "--bogus"; "b" ] (Command.create "app" |> Command.arg (Arg.create "f" |> Arg.positional 1 |> Arg.required))
    // `--bogus` fills the positional, `b` is one too many
    Assert.Equal<string list>([ "unknown b" ], kinds es)

[<Fact>]
let ``clusters report the unknown flag inside them`` () =
    Assert.Equal<string list>([ "unknown -z" ], kinds (errors [ "-vz"; "--name"; "n" ] app))

[<Fact>]
let ``several bad env values are all reported`` () =
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "a" |> Arg.long "a" |> Arg.env "A_" |> Arg.possibleValues [ "ok" ])
        |> Command.arg (Arg.create "b" |> Arg.long "b" |> Arg.env "B_" |> Arg.possibleValues [ "ok" ])
    let env = function "A_" -> Some "no" | "B_" -> Some "nope" | _ -> None
    match Command.tryParseAllIn (ParseInput.defaults |> ParseInput.withEnv env) [] c with
    | Error es -> Assert.Equal(2, es.Length)
    | Ok _ -> failwith "expected errors"

[<Fact>]
let ``a bad definition is the only error`` () =
    let bad = Command.create "app" |> Command.arg (Arg.create "a") 
    match Command.tryParseAll [] bad with
    | Error [ DefinitionError _ ] -> ()
    | _ -> failwith "expected a definition error"

[<Fact>]
let ``tryParse and parse are unchanged: one error`` () =
    match Command.tryParse [ "--bogus"; "--mode"; "turbo" ] app with
    | Error(UnknownArgument("--bogus", _, _, _)) -> ()
    | _ -> failwith "expected the first error"
