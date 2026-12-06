module Flap.Tests.ParsePartialTests

open Xunit
open Flap

let private sub = Command.create "sub" |> Command.arg (Arg.create "x" |> Arg.long "x" |> Arg.possibleValues [ "a"; "b" ])

let private app =
    Command.create "app"
    |> Command.arg (Arg.create "n" |> Arg.long "n")
    |> Command.arg (Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "fast"; "slow" ])
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag)
    |> Command.arg (Arg.create "name" |> Arg.long "name" |> Arg.required)
    |> Command.arg (Arg.create "file" |> Arg.positional 1)
    |> Command.subcommand sub

[<Fact>]
let ``a success equals tryParse with no errors`` () =
    let argv = [ "--name"; "x"; "--mode"; "fast"; "f" ]
    let m, errs = Command.tryParsePartial argv app
    Assert.Empty errs
    Assert.Equal(Command.tryParse argv app, Ok m)

[<Fact>]
let ``unknown words are reported and the rest is kept`` () =
    let m, errs = Command.tryParsePartial [ "--name"; "x"; "--bogus"; "--mode"; "fast"; "-v" ] app
    Assert.Equal(1, errs.Length)
    Assert.True(match errs.Head with UnknownArgument _ -> true | _ -> false)
    Assert.Equal(Some "x", Matches.tryString "name" m)
    Assert.Equal(Some "fast", Matches.tryString "mode" m)
    Assert.True(Matches.flag "verbose" m)

[<Fact>]
let ``an invalid value is left out, other values stay`` () =
    let m, errs = Command.tryParsePartial [ "--name"; "x"; "--mode"; "turbo" ] app
    Assert.Equal(1, errs.Length)
    Assert.False(Matches.contains "mode" m)
    Assert.Equal(Some "x", Matches.tryString "name" m)

[<Fact>]
let ``a missing required arg is an error with empty values`` () =
    let m, errs = Command.tryParsePartial [ "--mode"; "fast" ] app
    Assert.True(errs |> List.exists (function MissingRequired _ -> true | _ -> false))
    Assert.Equal(Some "fast", Matches.tryString "mode" m)

[<Fact>]
let ``words after -- are positionals, not errors`` () =
    let m, errs = Command.tryParsePartial [ "--name"; "x"; "--"; "--bogus" ] app
    Assert.Empty errs
    Assert.Equal(Some "--bogus", Matches.tryString "file" m)

[<Fact>]
let ``a subcommand error keeps the parent's matches and the subcommand's`` () =
    let m, errs = Command.tryParsePartial [ "--name"; "x"; "sub"; "--x"; "zzz"; "--bogus" ] app
    Assert.Equal(2, errs.Length)
    Assert.Equal(Some "x", Matches.tryString "name" m)
    Assert.True((Matches.subcommand m).IsSome)

[<Fact>]
let ``a failing cluster is skipped as one word, a good one still applies`` () =
    let m, errs = Command.tryParsePartial [ "--name"; "x"; "-vz" ] app
    Assert.Equal(1, errs.Length)
    Assert.False(Matches.flag "verbose" m)
    Assert.Equal(Some "x", Matches.tryString "name" m)
    let ok, none = Command.tryParsePartial [ "--name"; "x"; "-v" ] app
    Assert.Empty none
    Assert.True(Matches.flag "verbose" ok)

[<Fact>]
let ``help is the only error with empty matches`` () =
    let m, errs = Command.tryParsePartial [ "--bogus"; "--help" ] app
    Assert.Equal(1, errs.Length)
    Assert.True(match errs.Head with DisplayHelp _ -> true | _ -> false)
    Assert.False(Matches.contains "name" m)

[<Fact>]
let ``a bad definition is a single DefinitionError`` () =
    let bad = app |> Command.arg (Arg.create "n2" |> Arg.long "n")
    let _, errs = Command.tryParsePartial [] bad
    Assert.True(match errs with [ DefinitionError _ ] -> true | _ -> false)

[<Fact>]
let ``the errors equal tryParseAll's`` () =
    let argv = [ "--bogus"; "--mode"; "turbo"; "-z" ]
    let _, errs = Command.tryParsePartial argv app
    Assert.Equal(Command.tryParseAll argv app, Error errs)

[<Fact>]
let ``env values apply through the input`` () =
    let c = Command.create "c" |> Command.arg (Arg.create "k" |> Arg.long "k" |> Arg.env "K")
    let m, errs = Command.tryParsePartialIn (ParseInput.defaults |> ParseInput.withEnv (function "K" -> Some "v" | _ -> None)) [] c
    Assert.Empty errs
    Assert.Equal(Some "v", Matches.tryString "k" m)
