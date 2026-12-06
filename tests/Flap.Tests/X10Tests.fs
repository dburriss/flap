module Flap.Tests.X10Tests

open Xunit
open Flap

let private sub =
    Command.create "sub"
    |> Command.alias "s"
    |> Command.arg (Arg.create "x" |> Arg.long "x")
    |> Command.arg (Arg.create "rest" |> Arg.positional 1 |> Arg.numArgs 0 5)

let private plain =
    Command.create "app"
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag)
    |> Command.arg (Arg.create "files" |> Arg.short 'f' |> Arg.long "files" |> Arg.append |> Arg.numArgs 1 10)
    |> Command.arg (Arg.create "level" |> Arg.long "level" |> Arg.env "APP_LEVEL" |> Arg.defaultValue "1")
    |> Command.arg (Arg.create "g" |> Arg.long "g" |> Arg.flag |> Arg.global')
    |> Command.subcommand sub

let private parse cmd argv =
    match Command.tryParse argv cmd with
    | Ok m -> m
    | Error e -> failwith (ParseError.render e)

// ---- disableHelpSubcommand ----

[<Fact>]
let ``the help subcommand works by default`` () =
    match Command.tryParse [ "help"; "sub" ] plain with
    | Error(DisplayHelpText text) -> Assert.Contains("Usage: app sub", text)
    | _ -> failwith "expected help"

[<Fact>]
let ``disabled: help is not a subcommand and is not listed`` () =
    let c = plain |> Command.disableHelpSubcommand
    Assert.True(match Command.tryParse [ "help" ] c with Error(UnknownSubcommand("help", _, _)) | Error(UnknownArgument _) -> true | _ -> false)
    match Command.tryParse [ "--help" ] c with
    | Error(DisplayHelpText text) ->
        Assert.DoesNotContain("Print this message or the help", text)
        Assert.Contains("sub", text)
    | _ -> failwith "expected help"
    match Command.tryParse [ "--help" ] plain with
    | Error(DisplayHelpText text) -> Assert.Contains("Print this message or the help", text)
    | _ -> failwith "expected help"

[<Fact>]
let ``disabled: -h and a subcommand's own help still work`` () =
    let c = plain |> Command.disableHelpSubcommand
    Assert.True(match Command.tryParse [ "-h" ] c with Error(DisplayHelp _) -> true | _ -> false)
    Assert.True(match Command.tryParse [ "sub"; "--help" ] c with Error(DisplayHelp _) -> true | _ -> false)

[<Fact>]
let ``disabled: a subcommand called help is just a subcommand`` () =
    let c = plain |> Command.subcommand (Command.create "help" |> Command.arg (Arg.create "z" |> Arg.long "z")) |> Command.disableHelpSubcommand
    let m = parse c [ "help"; "--z"; "1" ]
    Assert.Equal(Some "1", Matches.trySubcommand "help" m |> Option.bind (Matches.tryString "z"))

[<Fact>]
let ``disabled: help after double dash and in a positional is a value`` () =
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "w" |> Arg.positional 1)
        |> Command.subcommand sub
        |> Command.disableHelpSubcommand
    let m = parse c [ "--"; "help" ]
    Assert.Equal(Some "help", Matches.tryString "w" m)

[<Fact>]
let ``disabled: the setting is this command's own`` () =
    let nested = Command.create "app" |> Command.subcommand (Command.create "g" |> Command.subcommand sub |> Command.disableHelpSubcommand)
    Assert.True(match Command.tryParse [ "g"; "help" ] nested with Error(DisplayHelp _) -> false | _ -> true)
    Assert.True(match Command.tryParse [ "help"; "g" ] nested with Error(DisplayHelp _) -> true | _ -> false)

// ---- argsConflictWithSubcommands ----

let private conflicting =
    plain |> Command.argsConflictWithSubcommands

[<Fact>]
let ``a parent arg with a subcommand conflicts`` () =
    match Command.tryParse [ "--verbose"; "sub" ] conflicting with
    | Error(ArgumentConflict(a, "sub", _)) -> Assert.Contains("--verbose", a)
    | other -> failwithf "unexpected %A" (other |> Result.map (fun _ -> ()))

[<Fact>]
let ``an option with a value, a short flag and a cluster conflict`` () =
    for argv in [ [ "-v"; "sub" ]; [ "--level"; "3"; "sub" ]; [ "--level=3"; "s" ] ] do
        Assert.True(match Command.tryParse argv conflicting with Error(ArgumentConflict _) -> true | _ -> false)

[<Fact>]
let ``alone, either side works`` () =
    let m = parse conflicting [ "--verbose"; "-f"; "a" ]
    Assert.True(Matches.flag "verbose" m)
    let s = parse conflicting [ "s"; "--x"; "1" ]
    Assert.True((Matches.trySubcommand "sub" s).IsSome)

[<Fact>]
let ``globals, env and default values do not conflict`` () =
    Assert.True((parse conflicting [ "--g"; "sub" ] |> Matches.trySubcommand "sub").IsSome)
    let m = Command.tryParseWith (function "APP_LEVEL" -> Some "9" | _ -> None) [ "sub" ] conflicting |> Result.defaultWith (fun _ -> failwith "x")
    Assert.True((Matches.trySubcommand "sub" m).IsSome)

[<Fact>]
let ``the subcommand's own args are not the parent's`` () =
    Assert.True((parse conflicting [ "sub"; "--x"; "1"; "a" ] |> Matches.trySubcommand "sub").IsSome)

[<Fact>]
let ``a positional of the parent conflicts`` () =
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "file" |> Arg.positional 1)
        |> Command.subcommand (Command.create "go")
        |> Command.argsConflictWithSubcommands
    Assert.True(match Command.tryParse [ "go" ] c with Ok _ -> true | _ -> false)
    Assert.True(match Command.tryParse [ "f.txt"; "go" ] c with Error(ArgumentConflict(a, "go", _)) -> a.Contains "FILE" | _ -> false)
    // after `--` the word is a value, not a subcommand, so nothing conflicts
    Assert.True(match Command.tryParse [ "--"; "go" ] c with Ok m -> Matches.tryString "file" m = Some "go" | _ -> false)

[<Fact>]
let ``off by default`` () =
    Assert.True((parse plain [ "--verbose"; "sub" ] |> Matches.trySubcommand "sub").IsSome)

[<Fact>]
let ``tryParseAll and tryParsePartial report the conflict`` () =
    Assert.True(match Command.tryParseAll [ "--verbose"; "sub" ] conflicting with Error [ ArgumentConflict _ ] -> true | _ -> false)
    let _, errs = Command.tryParsePartial [ "--verbose"; "sub" ] conflicting
    Assert.True(match errs with [ ArgumentConflict _ ] -> true | _ -> false)

[<Fact>]
let ``check rejects settings that cannot work`` () =
    Assert.NotEmpty(Command.check (Command.create "x" |> Command.arg (Arg.create "a" |> Arg.long "a") |> Command.argsConflictWithSubcommands))
    Assert.NotEmpty(Command.check (Command.create "x" |> Command.subcommand sub |> Command.argsConflictWithSubcommands))
    Assert.NotEmpty(Command.check (plain |> Command.defaultSubcommand "sub" |> Command.argsConflictWithSubcommands))
    let req = plain |> Command.arg (Arg.create "r" |> Arg.long "r" |> Arg.required)
    Assert.NotEmpty(Command.check (req |> Command.argsConflictWithSubcommands))
    Assert.Empty(Command.check (req |> Command.subcommandNegatesRequired |> Command.argsConflictWithSubcommands))
    Assert.Empty(Command.check conflicting)

// ---- subcommandPrecedenceOverArg ----

let private precedence = plain |> Command.subcommandPrecedenceOverArg

[<Fact>]
let ``by default a subcommand name is swallowed as a value`` () =
    let m = parse plain [ "--files"; "a"; "sub" ]
    Assert.Equal<string list>([ "a"; "sub" ], Matches.getMany "files" m)
    Assert.True((Matches.trySubcommand "sub" m).IsNone)

[<Fact>]
let ``with the setting the subcommand ends the values`` () =
    let m = parse precedence [ "--files"; "a"; "b"; "sub"; "--x"; "1" ]
    Assert.Equal<string list>([ "a"; "b" ], Matches.getMany "files" m)
    Assert.Equal(Some "1", Matches.trySubcommand "sub" m |> Option.bind (Matches.tryString "x"))

[<Fact>]
let ``an alias ends the values too`` () =
    let m = parse precedence [ "-f"; "a"; "s" ]
    Assert.Equal<string list>([ "a" ], Matches.getMany "files" m)
    Assert.True((Matches.trySubcommand "sub" m).IsSome)

[<Fact>]
let ``the first value is always a value`` () =
    let m = parse precedence [ "--files"; "sub" ]
    Assert.Equal<string list>([ "sub" ], Matches.getMany "files" m)
    Assert.True((Matches.trySubcommand "sub" m).IsNone)

[<Fact>]
let ``an attached value counts as the first`` () =
    let m = parse precedence [ "--files=a"; "sub" ]
    Assert.Equal<string list>([ "a" ], Matches.getMany "files" m)
    Assert.True((Matches.trySubcommand "sub" m).IsSome)
    let c = parse precedence [ "-fa"; "sub" ]
    Assert.Equal<string list>([ "a" ], Matches.getMany "files" c)
    Assert.True((Matches.trySubcommand "sub" c).IsSome)

[<Fact>]
let ``a word that is not a subcommand is still a value`` () =
    let m = parse precedence [ "--files"; "a"; "b"; "c" ]
    Assert.Equal<string list>([ "a"; "b"; "c" ], Matches.getMany "files" m)

[<Fact>]
let ``after double dash nothing changes`` () =
    let c = precedence |> Command.arg (Arg.create "w" |> Arg.positional 1 |> Arg.numArgs 0 5)
    let m = parse c [ "--"; "sub" ]
    Assert.Equal<string list>([ "sub" ], Matches.getMany "w" m)

[<Fact>]
let ``occurrences keep the values before the subcommand`` () =
    let m = parse precedence [ "-f"; "a"; "b"; "sub" ]
    Assert.Equal<string list list>([ [ "a"; "b" ] ], Matches.occurrences "files" m)

[<Fact>]
let ``check rejects it without subcommands`` () =
    Assert.NotEmpty(Command.check (Command.create "x" |> Command.arg (Arg.create "f" |> Arg.long "f") |> Command.subcommandPrecedenceOverArg))
    Assert.Empty(Command.check precedence)
