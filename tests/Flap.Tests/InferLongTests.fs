module Flap.Tests.InferLongTests

open Xunit
open Flap

let private baseApp =
    Command.create "app"
    |> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.flag)
    |> Command.arg (Arg.create "ver" |> Arg.long "version-tag")
    |> Command.arg (Arg.create "out" |> Arg.long "out")
    |> Command.arg (Arg.create "output" |> Arg.long "output")
    |> Command.arg (Arg.create "colour" |> Arg.long "colour" |> Arg.alias "color" |> Arg.hiddenAlias "colorize" |> Arg.negatable |> Arg.flag)
    |> Command.arg (Arg.create "file" |> Arg.positional 1)

let private app = baseApp |> Command.inferLongArgs

let private ok argv cmd = match Command.tryParse argv cmd with Ok m -> m | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``a unique prefix is the option`` () =
    Assert.True(Matches.flag "verbose" (ok [ "--verb" ] app))
    Assert.Equal(Some "x", Matches.tryString "ver" (ok [ "--version-t"; "x" ] app))

[<Fact>]
let ``a prefix works with = and a value`` () =
    Assert.Equal(Some "x", Matches.tryString "ver" (ok [ "--version-t=x" ] app))

[<Fact>]
let ``the whole name wins over a longer one`` () =
    let m = ok [ "--out"; "a" ] app
    Assert.Equal(Some "a", Matches.tryString "out" m)
    Assert.Equal(None, Matches.tryString "output" m)
    Assert.Equal(Some "b", Matches.tryString "output" (ok [ "--outp"; "b" ] app))

[<Fact>]
let ``an ambiguous prefix is an error listing the candidates`` () =
    match Command.tryParse [ "--ver" ] app with
    | Error(AmbiguousArgument("--ver", cs, _) as e) ->
        Assert.Equal<string list>([ "--verbose"; "--version-tag" ], cs)
        Assert.Contains("error: the argument '--ver' is ambiguous; it could be '--verbose', '--version-tag'", ParseError.render e)
        Assert.Equal(2, ParseError.exitCode e)
    | r -> failwithf "unexpected %A" (match r with Ok _ -> "ok" | Error e -> ParseError.render e)

[<Fact>]
let ``aliases of one option are not ambiguous with each other`` () =
    // --col matches colour, color and colorize: all the one option
    Assert.Equal(Some "true", Matches.tryString "colour" (ok [ "--col" ] app))
    // a hidden alias or a hidden arg needs its whole name: it is not offered to abbreviation
    match Command.tryParse [ "--colori" ] app with
    | Error(UnknownArgument("--colori", _, _, _)) -> ()
    | _ -> failwith "hidden aliases are not abbreviated"
    Assert.Equal(Some "true", Matches.tryString "colour" (ok [ "--colorize" ] app))
    let c = Command.create "app" |> Command.arg (Arg.create "secret" |> Arg.long "secret-key" |> Arg.hidden) |> Command.inferLongArgs
    match Command.tryParse [ "--sec"; "x" ] c with
    | Error(UnknownArgument _) -> ()
    | _ -> failwith "hidden args are not abbreviated"
    Assert.Equal(Some "x", Matches.tryString "secret" (ok [ "--secret-key"; "x" ] c))

[<Fact>]
let ``negated forms are inferred too`` () =
    Assert.Equal(Some "false", Matches.tryString "colour" (ok [ "--no-col" ] app))
    // `--no` could be the negation of any alias of the one negatable flag
    Assert.Equal(Some "false", Matches.tryString "colour" (ok [ "--no" ] app))

[<Fact>]
let ``builtin flags can be shortened`` () =
    match Command.tryParse [ "--hel" ] app with
    | Error(DisplayHelp _) -> ()
    | _ -> failwith "expected help"
    let withVersion = app |> Command.version "1.0"
    match Command.tryParse [ "--vers" ] withVersion with
    | Error(AmbiguousArgument("--vers", cs, _)) -> Assert.Equal<string list>([ "--version-tag"; "--version" ], cs)
    | _ -> failwith "--vers matches --version-tag and --version"
    match Command.tryParse [ "--versio" ] (Command.create "app" |> Command.version "1.0" |> Command.inferLongArgs) with
    | Error(DisplayVersion _) -> ()
    | _ -> failwith "expected version"

[<Fact>]
let ``off by default: a prefix is unknown`` () =
    match Command.tryParse [ "--verb" ] baseApp with
    | Error(UnknownArgument("--verb", _, _, _)) -> ()
    | _ -> failwith "expected UnknownArgument"

[<Fact>]
let ``a prefix that matches nothing is still unknown`` () =
    match Command.tryParse [ "--zzz" ] app with
    | Error(UnknownArgument("--zzz", _, _, _)) -> ()
    | _ -> failwith "expected UnknownArgument"

[<Fact>]
let ``a bare -- and a short flag are not touched`` () =
    let m = ok [ "--"; "--verb" ] app
    Assert.Equal(Some "--verb", Matches.tryString "file" m)
    match Command.tryParse [ "-v" ] app with
    | Error(UnknownArgument("-v", _, _, _)) -> ()
    | _ -> failwith "short flags are not inferred"

[<Fact>]
let ``it does not reach into subcommands or inherit`` () =
    let c =
        app
        |> Command.subcommand (Command.create "run" |> Command.arg (Arg.create "force" |> Arg.long "force" |> Arg.flag))
    match Command.tryParse [ "run"; "--for" ] c with
    | Error(UnknownArgument("--for", _, _, _)) -> ()
    | _ -> failwith "run did not opt in"
    let c2 = c |> Command.subcommand (Command.create "go" |> Command.inferLongArgs |> Command.arg (Arg.create "force" |> Arg.long "force" |> Arg.flag))
    Assert.True(Matches.flag "force" (ok [ "go"; "--for" ] c2 |> Matches.subcommand |> Option.get |> snd))

[<Fact>]
let ``a global defined by the parent can be abbreviated in the subcommand that opted in`` () =
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "level" |> Arg.long "level" |> Arg.global')
        |> Command.subcommand (Command.create "go" |> Command.inferLongArgs)
    let m = ok [ "go"; "--lev"; "3" ] c
    Assert.Equal(Some "3", Matches.tryString "level" (m |> Matches.subcommand |> Option.get |> snd))

[<Fact>]
let ``a deprecated alias still warns when reached by a prefix`` () =
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "colour" |> Arg.long "colour" |> Arg.deprecatedAlias "legacy-colour" "use colour")
        |> Command.inferLongArgs
    let m = ok [ "--leg"; "x" ] c
    Assert.Equal(Some "x", Matches.tryString "colour" m)
    Assert.Equal(1, (Matches.warnings m).Length)

[<Fact>]
let ``an abbreviation is accepted in a cluster neighbour position, as a long option`` () =
    Assert.True(Matches.flag "verbose" (ok [ "--verb"; "file" ] app))
    Assert.Equal(Some "file", Matches.tryString "file" (ok [ "--verb"; "file" ] app))

[<Fact>]
let ``tryParseAll reports an ambiguity and goes on`` () =
    match Command.tryParseAll [ "--ver"; "--zzz" ] app with
    | Error [ AmbiguousArgument _; UnknownArgument _ ] -> ()
    | _ -> failwith "expected two errors"
