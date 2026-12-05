module Flap.Tests.SuggestionTests

open Xunit
open Flap

let private app =
    Command.create "app"
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag)
    |> Command.arg (Arg.create "quiet" |> Arg.short 'q' |> Arg.long "quiet" |> Arg.flag)
    |> Command.arg (Arg.create "out" |> Arg.short 'o' |> Arg.long "output")
    |> Command.arg (Arg.create "file" |> Arg.positional 1)

let private noPositional = Command.create "app" |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag)

let private err argv cmd =
    match Command.tryParse argv cmd with
    | Error(UnknownArgument(a, s, t, _)) -> a, s, t
    | Error e -> failwith (ParseError.render e)
    | Ok _ -> failwith "expected an error"

[<Fact>]
let ``an unknown short flag with room for a positional gets the pass-as-value tip`` () =
    let a, s, t = err [ "-x" ] app
    Assert.Equal("-x", a)
    Assert.Equal(None, s)
    Assert.Equal(Some "to pass '-x' as a value, use '-- -x'", t)

[<Fact>]
let ``the tip is rendered after the message`` () =
    let text = match Command.tryParse [ "-x" ] app with Error e -> ParseError.render e | _ -> failwith "x"
    Assert.Contains("error: unexpected argument '-x' found\n\n  tip: to pass '-x' as a value, use '-- -x'\n\nUsage:", text)

[<Fact>]
let ``no tip when no positional can take the value`` () =
    let _, _, t = err [ "-x" ] noPositional
    Assert.Equal(None, t)
    // the positional is already taken
    let _, _, t2 = err [ "file"; "-x" ] app
    Assert.Equal(None, t2)

[<Fact>]
let ``a single dash long name suggests the long flag`` () =
    // `-verbose` reads as `-v` then `-e`: the unknown one is `-e`, the suggestion is the whole long name
    let a, s, _ = err [ "-verbose" ] noPositional
    Assert.Equal("-e", a)
    Assert.Equal(Some "--verbose", s)
    let text = match Command.tryParse [ "-verbose" ] app with Error e -> ParseError.render e | _ -> failwith "x"
    Assert.Contains("tip: a similar argument exists: '--verbose'\n  tip: to pass '-e' as a value, use '-- -e'", text)

[<Fact>]
let ``a lone unknown short flag has no similar suggestion`` () =
    let _, s, _ = err [ "-z" ] noPositional
    Assert.Equal(None, s)

[<Fact>]
let ``an unknown flag inside a cluster is reported alone`` () =
    let a, _, _ = err [ "-vzq" ] app
    Assert.Equal("-z", a)

[<Fact>]
let ``unknown long arguments keep their message, with no tip`` () =
    let a, s, t = err [ "--verbos" ] app
    Assert.Equal("--verbos", a)
    Assert.Equal(Some "--verbose", s)
    Assert.Equal(None, t)

[<Fact>]
let ``after -- the value is a positional, so the advice works`` () =
    match Command.tryParse [ "--"; "-x" ] app with
    | Ok m -> Assert.Equal(Some "-x", Matches.tryString "file" m)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``a negative number is not a flag`` () =
    match Command.tryParse [ "-5" ] app with
    | Ok m -> Assert.Equal(Some "-5", Matches.tryString "file" m)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``in a subcommand the tip uses that subcommand's positionals`` () =
    let c = Command.create "app" |> Command.subcommand (Command.create "run" |> Command.arg (Arg.create "cmd" |> Arg.positional 1)) |> Command.subcommand (Command.create "stop")
    let _, _, t = err [ "run"; "-x" ] c
    Assert.True t.IsSome
    let _, _, t2 = err [ "stop"; "-x" ] c
    Assert.Equal(None, t2)
