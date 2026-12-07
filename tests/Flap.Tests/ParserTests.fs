module Flap.Tests.ParserTests

open Xunit
open Flap
open Flap.Testing

let app =
    Command.create "app"
    |> Command.version "1.2.3"
    |> Command.about "Does things"
    |> Command.arg (Arg.create "name" |> Arg.short 'n' |> Arg.long "name" |> Arg.help "Your name")
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.count)
    |> Command.arg (Arg.create "quiet" |> Arg.short 'q' |> Arg.long "quiet" |> Arg.flag)
    |> Command.arg (Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "fast"; "slow" ] |> Arg.defaultValue "fast")
    |> Command.arg (Arg.create "tag" |> Arg.short 't' |> Arg.long "tag" |> Arg.append)
    |> Command.arg (Arg.create "file" |> Arg.positional 1 |> Arg.required)
    |> Command.subcommand (
        Command.create "build"
        |> Command.about "Build it"
        |> Command.arg (Arg.create "release" |> Arg.long "release" |> Arg.flag)
    )

let ok argv =
    match Command.tryParse argv app with
    | Ok m -> m
    | Error e -> failwithf "unexpected error: %s" (ParseError.render e)

let err argv =
    match Command.tryParse argv app with
    | Ok _ -> failwith "expected error"
    | Error e -> e

[<Fact>]
let ``long, short, inline and clusters`` () =
    let m = ok [ "--name=bob"; "-vvq"; "f.txt" ]
    Assert.Equal("bob", Matches.getString "name" m)
    Assert.Equal(2, Matches.count "verbose" m)
    Assert.True(Matches.flag "quiet" m)
    Assert.Equal("f.txt", Matches.getString "file" m)

[<Fact>]
let ``short value attached and separate`` () =
    Assert.Equal(Some "x", ok [ "-nx"; "f" ] |> Matches.tryString "name")
    Assert.Equal(Some "x", ok [ "-n"; "x"; "f" ] |> Matches.tryString "name")

[<Fact>]
let ``defaults and sources`` () =
    let m = ok [ "f" ]
    Assert.Equal("fast", Matches.getString "mode" m)
    Assert.Equal(Some DefaultValue, Matches.valueSource "mode" m)
    Assert.False(Matches.flag "quiet" m)

[<Fact>]
let ``append collects values`` () =
    let m = ok [ "-t"; "a"; "--tag"; "b"; "f" ]
    Assert.Equal<string list>([ "a"; "b" ], Matches.getMany "tag" m)

[<Fact>]
let ``double dash makes positionals`` () =
    Assert.Equal("-weird", ok [ "--"; "-weird" ] |> Matches.getString "file")

[<Fact>]
let ``subcommand parsed`` () =
    let m = ok [ "f"; "build"; "--release" ]
    let sub = Matches.trySubcommand "build" m
    Assert.True(sub.IsSome)
    Assert.True(Matches.flag "release" sub.Value)

[<Fact>]
let ``missing required`` () =
    match err [] with
    | MissingRequired([ "<FILE>" ], _) -> ()
    | e -> failwithf "%A" (ParseError.render e)

[<Fact>]
let ``invalid possible value`` () =
    match err [ "--mode"; "medium"; "f" ] with
    | InvalidValue("--mode", "medium", _, _, _) -> ()
    | e -> failwith (ParseError.render e)

[<Fact>]
let ``unknown arg suggests`` () =
    match err [ "--verbos"; "f" ] with
    | UnknownArgument(_, Some "--verbose", _, _) -> ()
    | e -> failwith (ParseError.render e)

[<Fact>]
let ``too many positionals`` () =
    match err [ "a"; "b" ] with
    | UnknownArgument("b", _, _, _) -> ()
    | e -> failwith (ParseError.render e)

[<Fact>]
let ``missing option value`` () =
    match err [ "f"; "--name" ] with
    | MissingValue("--name", _) -> ()
    | e -> failwith (ParseError.render e)

[<Fact>]
let ``help and version`` () =
    match err [ "--help" ] with
    | DisplayHelpText t ->
        Assert.Contains("Usage: app [OPTIONS] <FILE> [COMMAND]", t)
        Assert.Contains("-n, --name <NAME>", t)
        Assert.Contains("[default: fast]", t)
        Assert.Contains("build", t)
    | _ -> failwith "expected help"
    match err [ "-V" ] with
    | DisplayVersion "app 1.2.3\n" -> ()
    | _ -> failwith "expected version"
    Assert.Equal(0, ParseError.exitCode (DisplayHelp(Help.request Messages.english false "app" app [])))
    Assert.Equal(2, ParseError.exitCode (MissingSubcommand(errorUsageOf "app")))

[<Fact>]
let ``help subcommand`` () =
    match err [ "f"; "help"; "build" ] with
    | DisplayHelpText t -> Assert.Contains("Usage: app build", t)
    | _ -> failwith "expected help"

[<Fact>]
let ``conflicts, requires, groups`` () =
    let c =
        Command.create "c"
        |> Command.arg (Arg.create "a" |> Arg.long "a" |> Arg.flag |> Arg.conflictsWith "b")
        |> Command.arg (Arg.create "b" |> Arg.long "b" |> Arg.flag)
        |> Command.arg (Arg.create "x" |> Arg.long "x" |> Arg.flag |> Arg.requires "a")
        |> Command.arg (Arg.create "j" |> Arg.long "j" |> Arg.flag |> Arg.group "fmt")
        |> Command.arg (Arg.create "y" |> Arg.long "y" |> Arg.flag |> Arg.group "fmt")
    let run argv = Command.tryParse argv c
    Assert.True(match run [ "--a"; "--b" ] with Error(ArgumentConflict _) -> true | _ -> false)
    Assert.True(match run [ "--x" ] with Error(MissingRequiredBy _) -> true | _ -> false)
    Assert.True(match run [ "--x"; "--a" ] with Ok _ -> true | _ -> false)
    Assert.True(match run [ "--j"; "--y" ] with Error(GroupConflict _) -> true | _ -> false)

[<Fact>]
let ``env fallback`` () =
    let c = Command.create "c" |> Command.arg (Arg.create "p" |> Arg.long "p" |> Arg.env "P")
    let m = Command.tryParseWith (fun n -> if n = "P" then Some "7" else None) [] c |> Result.defaultWith (fun _ -> failwith "x")
    Assert.Equal(Ok(Some 7), Matches.tryInt "p" m)
    Assert.Equal(Some EnvVar, Matches.valueSource "p" m)

[<Fact>]
let ``multi values and delimiter`` () =
    let c =
        Command.create "c"
        |> Command.arg (Arg.create "l" |> Arg.long "l" |> Arg.delimiter ',' |> Arg.append)
        |> Command.arg (Arg.create "rest" |> Arg.positional 1 |> Arg.manyValues)
    let m = Command.tryParse [ "--l"; "a,b"; "x"; "y"; "z" ] c |> Result.defaultWith (fun _ -> failwith "x")
    Assert.Equal<string list>([ "a"; "b" ], Matches.getMany "l" m)
    Assert.Equal<string list>([ "x"; "y"; "z" ], Matches.getMany "rest" m)

[<Fact>]
let ``global args propagate to subcommands`` () =
    let c =
        Command.create "c"
        |> Command.arg (Arg.create "v" |> Arg.long "v" |> Arg.flag |> Arg.global')
        |> Command.subcommand (Command.create "s")
    let m = Command.tryParse [ "s"; "--v" ] c
    Assert.True(match m with Ok m -> Matches.flag "v" (Matches.trySubcommand "s" m).Value | _ -> false)

[<Fact>]
let ``external subcommands`` () =
    let c = Command.create "c" |> Command.allowExternalSubcommands
    match Command.tryParse [ "foo"; "--bar"; "x" ] c with
    | Ok m ->
        let n, sm = (Matches.subcommand m).Value
        Assert.Equal("foo", n)
        Assert.Equal<string list>([ "--bar"; "x" ], Matches.externalArgs sm)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``definition problems detected`` () =
    let bad =
        Command.create "c"
        |> Command.arg (Arg.create "a" |> Arg.short 'x')
        |> Command.arg (Arg.create "b" |> Arg.short 'x')
    Assert.NotEmpty(Command.check bad)
    Assert.Throws<exn>(fun () -> Command.debugAssert bad |> ignore) |> ignore

[<Fact>]
let ``subcommand required`` () =
    let c = Command.create "c" |> Command.subcommand (Command.create "s") |> Command.subcommandRequired
    Assert.True(match Command.tryParse [] c with Error(MissingSubcommand _) -> true | _ -> false)

[<Fact>]
let ``missing subcommand error has no stray quotes`` () =
    let c = Command.create "c" |> Command.subcommand (Command.create "s") |> Command.subcommandRequired
    match Command.tryParse [] c with
    | Error e ->
        let rendered = ParseError.render e
        Assert.StartsWith("error: a subcommand is required but one was not provided", rendered)
        Assert.DoesNotContain("'a subcommand", rendered)
    | Ok _ -> failwith "expected MissingSubcommand error"

[<Fact>]
let ``completions generate for all shells`` () =
    for sh in [ Bash; Zsh; Fish; PowerShell ] do
        let s = Completions.generate sh (App.ofCommand app)
        Assert.Contains((if sh = Fish then "-l verbose" else "--verbose"), s)
        Assert.Contains("build", s)

[<Fact>]
let ``getWith returns parsed value when present and valid`` () =
    let m = ok [ "--name=42"; "f" ]
    Assert.Equal(Ok 42, Matches.getWith Value.int "name" m)

[<Fact>]
let ``getWith errors when absent`` () =
    let m = ok [ "f" ]
    Assert.Equal(Error "no value for argument 'name'", Matches.getWith Value.int "name" m)

[<Fact>]
let ``getWith errors when value does not parse`` () =
    let m = ok [ "--name=abc"; "f" ]
    Assert.Equal(Error "invalid value 'abc' for 'name': not a valid integer", Matches.getWith Value.int "name" m)

[<Fact>]
let ``getInt getBool getFloat parse present values`` () =
    Assert.Equal(Ok 7, Matches.getInt "name" (ok [ "--name=7"; "f" ]))
    Assert.Equal(Ok true, Matches.getBool "name" (ok [ "--name=yes"; "f" ]))
    Assert.Equal(Ok 1.5, Matches.getFloat "name" (ok [ "--name=1.5"; "f" ]))

[<Fact>]
let ``getInt getBool getFloat error when absent or invalid`` () =
    Assert.Equal(Error "no value for argument 'name'", Matches.getInt "name" (ok [ "f" ]))
    Assert.Equal(Error "invalid value 'x' for 'name': expected true or false", Matches.getBool "name" (ok [ "--name=x"; "f" ]))
    Assert.Equal(Error "invalid value 'x' for 'name': not a valid number", Matches.getFloat "name" (ok [ "--name=x"; "f" ]))

[<Fact>]
let ``tryInt tryBool tryFloat return Error for invalid values`` () =
    let c =
        Command.create "c"
        |> Command.arg (Arg.create "n" |> Arg.long "n")
    let m = Command.tryParse [ "--n"; "abc" ] c |> Result.defaultWith (fun _ -> failwith "x")
    Assert.True(Result.isError (Matches.tryInt "n" m))
    Assert.True(Result.isError (Matches.tryBool "n" m))
    Assert.True(Result.isError (Matches.tryFloat "n" m))

[<Fact>]
let ``tryInt tryBool tryFloat return Ok for valid or absent values`` () =
    let c =
        Command.create "c"
        |> Command.arg (Arg.create "i" |> Arg.long "i")
        |> Command.arg (Arg.create "b" |> Arg.long "b")
        |> Command.arg (Arg.create "f" |> Arg.long "f")
        |> Command.arg (Arg.create "none" |> Arg.long "none")
    let m = Command.tryParse [ "--i"; "5"; "--b"; "true"; "--f"; "1.5" ] c |> Result.defaultWith (fun _ -> failwith "x")
    Assert.Equal(Ok(Some 5), Matches.tryInt "i" m)
    Assert.Equal(Ok(Some true), Matches.tryBool "b" m)
    Assert.Equal(Ok(Some 1.5), Matches.tryFloat "f" m)
    Assert.Equal(Ok None, Matches.tryInt "none" m)
    Assert.Equal(Ok None, Matches.tryBool "none" m)
    Assert.Equal(Ok None, Matches.tryFloat "none" m)

let private envFlagCmd =
    Command.create "c" |> Command.arg (Arg.create "d" |> Arg.long "d" |> Arg.flag |> Arg.env "D")

let private parseEnvFlag (v: string) (args: string list) =
    Command.tryParseWith (fun n -> if n = "D" then Some v else None) args envFlagCmd
    |> Result.defaultWith (fun _ -> failwith "x")

[<Theory>]
[<InlineData("1")>]
[<InlineData("true")>]
[<InlineData("yes")>]
[<InlineData("on")>]
[<InlineData("TRUE")>]
let ``env flag truthy values read as true`` (v: string) =
    let m = parseEnvFlag v []
    Assert.True(Matches.flag "d" m)
    Assert.Equal(Some EnvVar, Matches.valueSource "d" m)

[<Theory>]
[<InlineData("0")>]
[<InlineData("false")>]
[<InlineData("no")>]
[<InlineData("off")>]
let ``env flag falsy values read as false`` (v: string) =
    Assert.False(Matches.flag "d" (parseEnvFlag v []))

[<Fact>]
let ``command-line flag wins over env flag`` () =
    let m = parseEnvFlag "0" [ "--d" ]
    Assert.True(Matches.flag "d" m)
    Assert.Equal(Some CommandLine, Matches.valueSource "d" m)

[<Fact>]
let ``env set-false flag truthy stores false`` () =
    let c =
        Command.create "c"
        |> Command.arg (let a = Arg.create "d" |> Arg.long "d" |> Arg.flag |> Arg.env "D" in { a with Action = SetFalse })
    let m = Command.tryParseWith (fun _ -> Some "1") [] c |> Result.defaultWith (fun _ -> failwith "x")
    Assert.False(Matches.flag "d" m)
    Assert.Equal(Some EnvVar, Matches.valueSource "d" m)

[<Fact>]
let ``env count flag uses numeric value`` () =
    let c = Command.create "c" |> Command.arg (Arg.create "v" |> Arg.long "v" |> Arg.count |> Arg.env "V")
    let m = Command.tryParseWith (fun _ -> Some "3") [] c |> Result.defaultWith (fun _ -> failwith "x")
    Assert.Equal(3, Matches.count "v" m)

let private envOf (k: string) (v: string) = fun n -> if n = k then Some v else None

let private envReason (r: Result<Matches, ParseError>) =
    match r with
    | Error(InvalidValue(_, _, reason, _, _)) -> Some reason
    | _ -> None

[<Fact>]
let ``invalid env value failing validator is an error naming the env var`` () =
    let c = Command.create "c" |> Command.arg (Arg.create "n" |> Arg.long "n" |> Arg.env "MYAPP_N" |> Arg.validate (Value.int >> Result.map ignore))
    let r = Command.tryParseWith (envOf "MYAPP_N" "abc") [] c
    match envReason r with
    | Some reason -> Assert.Contains("MYAPP_N", reason)
    | None -> failwith "expected InvalidValue"

[<Fact>]
let ``invalid env possible value is an error`` () =
    let c = Command.create "c" |> Command.arg (Arg.create "m" |> Arg.long "m" |> Arg.env "MYAPP_M" |> Arg.possibleValues [ "a"; "b" ])
    let r = Command.tryParseWith (envOf "MYAPP_M" "z") [] c
    match envReason r with
    | Some reason -> Assert.Contains("MYAPP_M", reason)
    | None -> failwith "expected InvalidValue"

[<Fact>]
let ``unparseable env boolean for flag is an error`` () =
    let c = Command.create "c" |> Command.arg (Arg.create "f" |> Arg.long "f" |> Arg.flag |> Arg.env "MYAPP_F")
    let r = Command.tryParseWith (envOf "MYAPP_F" "maybe") [] c
    match envReason r with
    | Some reason -> Assert.Contains("MYAPP_F", reason)
    | None -> failwith "expected InvalidValue"

[<Fact>]
let ``non-numeric env for count is an error`` () =
    let c = Command.create "c" |> Command.arg (Arg.create "v" |> Arg.short 'v' |> Arg.count |> Arg.env "MYAPP_V")
    let r = Command.tryParseWith (envOf "MYAPP_V" "lots") [] c
    match envReason r with
    | Some reason -> Assert.Contains("MYAPP_V", reason)
    | None -> failwith "expected InvalidValue"

[<Fact>]
let ``valid env value still ok`` () =
    let c = Command.create "c" |> Command.arg (Arg.create "n" |> Arg.long "n" |> Arg.env "MYAPP_N" |> Arg.validate (Value.int >> Result.map ignore))
    let m = Command.tryParseWith (envOf "MYAPP_N" "5") [] c |> Result.defaultWith (fun _ -> failwith "x")
    Assert.Equal(Ok(Some 5), Matches.tryInt "n" m)

[<Fact>]
let ``command line overrides invalid env without error`` () =
    let c = Command.create "c" |> Command.arg (Arg.create "n" |> Arg.long "n" |> Arg.env "MYAPP_N" |> Arg.validate (Value.int >> Result.map ignore))
    let m = Command.tryParseWith (envOf "MYAPP_N" "abc") [ "--n"; "3" ] c |> Result.defaultWith (fun _ -> failwith "x")
    Assert.Equal(Ok(Some 3), Matches.tryInt "n" m)

let private minPos (req: bool) (lo: int) (hi: int) =
    let a = Arg.create "p" |> Arg.positional 1 |> Arg.numArgs lo hi
    Command.create "c" |> Command.arg (if req then Arg.required a else a)

[<Fact>]
let ``positional numArgs min enforced when too few values`` () =
    match Command.tryParse [ "a" ] (minPos false 2 4) with
    | Error(TooFewValues(_, _)) -> ()
    | r -> failwithf "expected TooFewValues, got %b" r.IsOk

[<Fact>]
let ``positional numArgs min satisfied`` () =
    Assert.True((Command.tryParse [ "a"; "b" ] (minPos false 2 4)).IsOk)

[<Fact>]
let ``optional positional with min and no values is ok`` () =
    Assert.True((Command.tryParse [] (minPos false 2 4)).IsOk)

[<Fact>]
let ``required positional with min and no values is missing required`` () =
    match Command.tryParse [] (minPos true 2 4) with
    | Error(MissingRequired(_, _)) -> ()
    | r -> failwithf "expected MissingRequired, got %b" r.IsOk

[<Fact>]
let ``optional positional numArgs 0 N with no values is ok`` () =
    Assert.True((Command.tryParse [] (minPos false 0 3)).IsOk)

[<Fact>]
let ``positional with default and min 2 given nothing is ok`` () =
    let c =
        Command.create "c"
        |> Command.arg (Arg.create "p" |> Arg.positional 1 |> Arg.numArgs 2 4 |> Arg.defaultValue "x")
    Assert.True((Command.tryParse [] c).IsOk)

// ---- allowHyphenValues / trailingVarArg ----

let private optCmd hyphen =
    let o = Arg.create "opt" |> Arg.long "opt"
    Command.create "c"
    |> Command.arg (if hyphen then Arg.allowHyphenValues o else o)
    |> Command.arg (Arg.create "x" |> Arg.short 'x' |> Arg.flag)

let private parseOk argv c =
    match Command.tryParse argv c with
    | Ok m -> m
    | Error e -> failwithf "unexpected error: %s" (ParseError.render e)

[<Fact>]
let ``allowHyphenValues option takes short-looking value`` () =
    Assert.Equal(Some "-x", Matches.tryString "opt" (parseOk [ "--opt"; "-x" ] (optCmd true)))

[<Fact>]
let ``allowHyphenValues option takes long-looking value`` () =
    Assert.Equal(Some "--not-a-flag", Matches.tryString "opt" (parseOk [ "--opt"; "--not-a-flag" ] (optCmd true)))

[<Fact>]
let ``without allowHyphenValues option still errors`` () =
    match Command.tryParse [ "--opt"; "-x" ] (optCmd false) with
    | Error(MissingValue(_, _)) -> ()
    | _ -> failwith "expected MissingValue"

let private posCmd =
    Command.create "c"
    |> Command.arg (Arg.create "x" |> Arg.short 'x' |> Arg.flag)
    |> Command.arg (Arg.create "p" |> Arg.positional 1 |> Arg.allowHyphenValues)

[<Fact>]
let ``allowHyphenValues positional accepts unknown dash token`` () =
    Assert.Equal(Some "-foo", Matches.tryString "p" (parseOk [ "-foo" ] posCmd))
    Assert.Equal(Some "--bar", Matches.tryString "p" (parseOk [ "--bar" ] posCmd))

[<Fact>]
let ``allowHyphenValues positional still recognises known flags`` () =
    let m = parseOk [ "-x"; "v" ] posCmd
    Assert.True(Matches.flag "x" m)
    Assert.Equal(Some "v", Matches.tryString "p" m)

let private trailCmd =
    Command.create "tool"
    |> Command.version "1.0"
    |> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.flag)
    |> Command.arg (Arg.create "cmd" |> Arg.positional 1 |> Arg.manyValues |> Arg.trailingVarArg)

[<Fact>]
let ``trailingVarArg takes everything after first value`` () =
    let m = parseOk [ "--verbose"; "run"; "--flag"; "-x" ] trailCmd
    Assert.True(Matches.flag "verbose" m)
    Assert.Equal<string list>([ "run"; "--flag"; "-x" ], Matches.getMany "cmd" m)
    let m2 = parseOk [ "run"; "--verbose" ] trailCmd
    Assert.False(Matches.flag "verbose" m2)
    Assert.Equal<string list>([ "run"; "--verbose" ], Matches.getMany "cmd" m2)

[<Fact>]
let ``trailingVarArg swallows help and version`` () =
    let m = parseOk [ "run"; "--help"; "-h"; "--version"; "help" ] trailCmd
    Assert.Equal<string list>([ "run"; "--help"; "-h"; "--version"; "help" ], Matches.getMany "cmd" m)

[<Fact>]
let ``trailingVarArg help before first value still shows help`` () =
    match Command.tryParse [ "--help" ] trailCmd with
    | Error(DisplayHelp _) -> ()
    | _ -> failwith "expected help"

[<Fact>]
let ``trailingVarArg double dash before first value is separator`` () =
    let m = parseOk [ "--"; "--verbose"; "a" ] trailCmd
    Assert.False(Matches.flag "verbose" m)
    Assert.Equal<string list>([ "--verbose"; "a" ], Matches.getMany "cmd" m)

[<Fact>]
let ``trailingVarArg double dash after first value is kept`` () =
    let m = parseOk [ "run"; "--"; "x" ] trailCmd
    Assert.Equal<string list>([ "run"; "--"; "x" ], Matches.getMany "cmd" m)

[<Fact>]
let ``trailingVarArg with allowHyphenValues takes a known flag as its first value`` () =
    let c =
        Command.create "tool"
        |> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.flag)
        |> Command.arg (Arg.create "cmd" |> Arg.positional 1 |> Arg.manyValues |> Arg.trailingVarArg |> Arg.allowHyphenValues)
    let m = parseOk [ "--verbose"; "x" ] c
    Assert.False(Matches.flag "verbose" m)
    Assert.Equal<string list>([ "--verbose"; "x" ], Matches.getMany "cmd" m)
    // without allowHyphenValues the same token is still parsed as the known flag
    let m2 = parseOk [ "--verbose"; "x" ] trailCmd
    Assert.True(Matches.flag "verbose" m2)
    Assert.Equal<string list>([ "x" ], Matches.getMany "cmd" m2)

[<Fact>]
let ``trailingVarArg rejected on non-last positional`` () =
    let c =
        Command.create "c"
        |> Command.arg (Arg.create "a" |> Arg.positional 1 |> Arg.trailingVarArg)
        |> Command.arg (Arg.create "b" |> Arg.positional 2)
    Assert.NotEmpty(Command.check c)

[<Fact>]
let ``trailingVarArg rejected on single-value positional`` () =
    let a = { (Arg.create "a" |> Arg.positional 1) with TrailingVarArg = true }
    Assert.NotEmpty(Command.check (Command.create "c" |> Command.arg a))

// ---- help customization ----

let private helpText argv cmd =
    match App.tryParse argv cmd with
    | Error(DisplayHelp _ as e) -> renderHelpFor cmd e
    | _ -> failwith "expected help"

let private baseHelpCmd =
    Command.create "h"
    |> Command.about "short about"
    |> Command.arg (Arg.create "plain" |> Arg.long "plain" |> Arg.help "Plain opt")
    |> Command.arg (Arg.create "net" |> Arg.long "net" |> Arg.help "Net opt")

[<Fact>]
let ``longAbout shown only for --help`` () =
    let c = baseHelpCmd |> Command.longAbout "much longer about"
    let l = helpText [ "--help" ] (App.ofCommand c)
    let s = helpText [ "-h" ] (App.ofCommand c)
    Assert.Contains("much longer about", l)
    Assert.DoesNotContain("short about", l)
    Assert.Contains("short about", s)
    Assert.DoesNotContain("much longer about", s)

[<Fact>]
let ``longAbout falls back to about`` () =
    Assert.Contains("short about", helpText [ "--help" ] (App.ofCommand baseHelpCmd))

[<Fact>]
let ``beforeHelp above and afterHelp below`` () =
    let c = baseHelpCmd |> Command.beforeHelp "BEFORE" |> Command.afterHelp "AFTER"
    let t = helpText [ "-h" ] (App.ofCommand c)
    Assert.StartsWith("BEFORE\n", t)
    Assert.True(t.IndexOf "BEFORE" < t.IndexOf "Usage:")
    Assert.EndsWith("\n\nAFTER\n", t)
    Assert.True(t.IndexOf "Options:" < t.IndexOf "AFTER")

[<Fact>]
let ``helpHeading creates custom section`` () =
    let c =
        baseHelpCmd
        |> Command.arg (Arg.create "host" |> Arg.long "host" |> Arg.help "Host" |> Arg.helpHeading "Network")
        |> Command.arg (Arg.create "port" |> Arg.long "port" |> Arg.helpHeading "Network")
        |> Command.arg (Arg.create "secret" |> Arg.long "secret" |> Arg.helpHeading "Network" |> Arg.hidden)
    let t = helpText [ "-h" ] (App.ofCommand c)
    let net = t.IndexOf "Network:"
    let opts = t.IndexOf "Options:"
    Assert.True(net >= 0 && opts >= 0)
    let netSection, optSection =
        if net < opts then t.Substring(net, opts - net), t.Substring opts
        else t.Substring net, t.Substring(opts, net - opts)
    Assert.Contains("--host", netSection)
    Assert.Contains("--port", netSection)
    Assert.DoesNotContain("--plain", netSection)
    Assert.Contains("--plain", optSection)
    Assert.DoesNotContain("--host", optSection)
    Assert.DoesNotContain("--port", optSection)
    Assert.DoesNotContain("--secret", t)

[<Fact>]
let ``unchanged help without new fields`` () =
    let plain = helpText [ "--help" ] (App.ofCommand baseHelpCmd)
    let withNone = helpText [ "--help" ] (baseHelpCmd |> fun c -> { c with LongAbout = None; BeforeHelp = None; AfterHelp = None } |> App.ofCommand)
    Assert.Equal(plain, withNone)
    Assert.Equal(
        "short about\n\nUsage: h [OPTIONS]\n\nOptions:\n      --plain <PLAIN>  Plain opt\n      --net <NET>      Net opt\n  -h, --help           Print help (see a summary with '-h')\n",
        plain)

// ---- Command.helpHeading (subcommand grouping) -----------------------------------------------

/// Lines of the help section that starts with `heading` (heading line included), up to the next blank line.
let private sectionLines (heading: string) (t: string) : string list =
    t.Split('\n')
    |> Array.skipWhile (fun l -> l <> heading)
    |> Array.takeWhile (fun l -> l <> "")
    |> List.ofArray

let private sub name about = Command.create name |> Command.about about

let private groupedCmd =
    Command.create "tool"
    |> Command.subcommand (sub "list" "List items" |> Command.helpHeading "Explore")
    |> Command.subcommand (sub "show" "Show one" |> Command.helpHeading "Explore")
    |> Command.subcommand (sub "new" "Scaffold" |> Command.helpHeading "Generate")
    |> Command.subcommand (sub "completions" "Shell completions")

[<Fact>]
let ``subcommand helpHeading groups subcommands under their heading`` () =
    let t = helpText [ "-h" ] (App.ofCommand groupedCmd)
    let explore = sectionLines "Explore:" t |> String.concat "\n"
    let generate = sectionLines "Generate:" t |> String.concat "\n"
    Assert.Contains("list", explore)
    Assert.Contains("show", explore)
    Assert.DoesNotContain("new", explore)
    Assert.Contains("new", generate)
    Assert.DoesNotContain("list", generate)

[<Fact>]
let ``ungrouped subcommands and help stay under Commands`` () =
    let t = helpText [ "-h" ] (App.ofCommand groupedCmd)
    let commands = sectionLines "Commands:" t |> String.concat "\n"
    Assert.Contains("completions", commands)
    Assert.Contains("help", commands)
    Assert.DoesNotContain("list", commands)
    Assert.DoesNotContain("new", commands)

[<Fact>]
let ``subcommand headings follow Commands in first-seen order`` () =
    let t = helpText [ "-h" ] (App.ofCommand groupedCmd)
    Assert.True(t.IndexOf "Commands:" < t.IndexOf "Explore:")
    Assert.True(t.IndexOf "Explore:" < t.IndexOf "Generate:")

[<Fact>]
let ``hidden headed subcommand is omitted and empty heading does not print`` () =
    let c =
        groupedCmd
        |> Command.subcommand (sub "secret" "Hidden" |> Command.helpHeading "Internal" |> Command.hidden)
        |> Command.subcommand (sub "debug" "Debug" |> Command.helpHeading "Explore" |> Command.hidden)
    let t = helpText [ "-h" ] (App.ofCommand c)
    Assert.DoesNotContain("Internal:", t)
    Assert.DoesNotContain("secret", t)
    Assert.DoesNotContain("debug", t)
    Assert.Contains("list", sectionLines "Explore:" t |> String.concat "\n")

[<Fact>]
let ``all subcommands headed leaves only help under Commands`` () =
    let c = Command.create "tool" |> Command.subcommand (sub "list" "List" |> Command.helpHeading "Explore")
    let t = helpText [ "-h" ] (App.ofCommand c)
    Assert.Equal<string list>([ "Commands:"; "  help  Print this message or the help of the given subcommand(s)" ], sectionLines "Commands:" t)

[<Fact>]
let ``helpHeading groups nested subcommands independently`` () =
    let child =
        Command.create "new"
        |> Command.about "Scaffold"
        |> Command.helpHeading "Generate"
        |> Command.subcommand (sub "project" "A project" |> Command.helpHeading "Explore")
        |> Command.subcommand (sub "module" "A module" |> Command.helpHeading "Scaffolds")
    let root = Command.create "tool" |> Command.subcommand child
    let rootHelp = helpText [ "-h" ] (App.ofCommand root)
    Assert.Contains("new", sectionLines "Generate:" rootHelp |> String.concat "\n")
    Assert.DoesNotContain("project", rootHelp)
    for argv in [ [ "new"; "-h" ]; [ "help"; "new" ] ] do
        let t = helpText argv (App.ofCommand root)
        Assert.Contains("project", sectionLines "Explore:" t |> String.concat "\n")
        Assert.Contains("module", sectionLines "Scaffolds:" t |> String.concat "\n")
        Assert.DoesNotContain("Generate:", t)

[<Fact>]
let ``helpHeading does not affect parsing`` () =
    match Command.tryParse [ "list" ] groupedCmd with
    | Ok m -> Assert.True((Matches.trySubcommand "list" m).IsSome)
    | Error _ -> failwith "expected successful parse"

// ---- subcommandNegatesRequired ---------------------------------------------------------------

let private withSubcommand (negate: bool) =
    Command.create "convert"
    |> Command.arg (Arg.create "input" |> Arg.positional 1 |> Arg.required)
    |> Command.arg (Arg.create "format" |> Arg.long "format" |> Arg.required)
    |> Command.arg (Arg.create "a" |> Arg.long "a" |> Arg.group "pick")
    |> Command.group "pick" [ "a" ] true false
    |> Command.subcommand (
        Command.create "completions"
        |> Command.arg (Arg.create "shell" |> Arg.positional 1 |> Arg.required)
    )
    |> (if negate then Command.subcommandNegatesRequired else id)

[<Fact>]
let ``without the setting a required parent arg blocks the subcommand`` () =
    match Command.tryParse [ "completions"; "bash" ] (withSubcommand false) with
    | Error(MissingRequired _) -> ()
    | other -> failwithf "expected MissingRequired, got %A" (other |> Result.map ignore)

[<Fact>]
let ``with the setting a subcommand does not need the parent's required args or groups`` () =
    match Command.tryParse [ "completions"; "bash" ] (withSubcommand true) with
    | Ok m ->
        let sm = Matches.trySubcommand "completions" m
        Assert.True(sm.IsSome)
        Assert.Equal("bash", Matches.getString "shell" sm.Value)
    | Error e -> failwithf "unexpected error: %s" (ParseError.render e)

[<Fact>]
let ``with the setting the parent still requires its args when no subcommand is given`` () =
    match Command.tryParse [] (withSubcommand true) with
    | Error(MissingRequired _) -> ()
    | _ -> failwith "expected MissingRequired"

[<Fact>]
let ``with the setting the subcommand's own required args are still enforced`` () =
    match Command.tryParse [ "completions" ] (withSubcommand true) with
    | Error(MissingRequired(args, _)) -> Assert.Equal<string list>([ "<SHELL>" ], args)
    | _ -> failwith "expected the subcommand's <SHELL> to be required"

// --- defaults are validated ---

let private withDefault (a: Arg) = Command.create "c" |> Command.arg a

[<Fact>]
let ``Command.check rejects a default outside possibleValues`` () =
    let c = withDefault (Arg.create "fmt" |> Arg.long "fmt" |> Arg.possibleValues [ "json"; "text" ] |> Arg.defaultValue "yaml")
    let problems = Command.check c
    Assert.Single problems |> ignore
    Assert.Contains("default 'yaml'", problems.Head)

[<Fact>]
let ``Command.check rejects a default the validator refuses`` () =
    let c =
        withDefault (
            Arg.create "n"
            |> Arg.long "n"
            |> Arg.validate (fun v -> if v = "0" then Error "must be positive" else Ok())
            |> Arg.defaultValue "0"
        )
    Assert.Contains("must be positive", String.concat ";" (Command.check c))

[<Fact>]
let ``Command.check accepts a valid default`` () =
    let c = withDefault (Arg.create "fmt" |> Arg.long "fmt" |> Arg.possibleValues [ "json" ] |> Arg.defaultValue "json")
    Assert.Empty(Command.check c)

// --- broader Command.check ---

let private problemsOf (c: Command) = String.concat ";" (Command.check c)

[<Fact>]
let ``Command.check rejects duplicate subcommand names and aliases`` () =
    let c =
        Command.create "app"
        |> Command.subcommand (Command.create "build" |> Command.alias "b")
        |> Command.subcommand (Command.create "bench" |> Command.alias "b")
        |> Command.subcommand (Command.create "build")
    let p = problemsOf c
    Assert.Contains("duplicate subcommand name or alias 'b'", p)
    Assert.Contains("duplicate subcommand name or alias 'build'", p)

[<Fact>]
let ``Command.check rejects a required arg with a default`` () =
    let c = withDefault (Arg.create "fmt" |> Arg.long "fmt" |> Arg.required |> Arg.defaultValue "json")
    Assert.Contains("'fmt' is required and has a default value", problemsOf c)

[<Fact>]
let ``Command.check rejects user args that hide the built-in help and version flags`` () =
    let c =
        Command.create "app"
        |> Command.version "1.0"
        |> Command.arg (Arg.create "host" |> Arg.short 'h' |> Arg.long "host")
        |> Command.arg (Arg.create "verbose" |> Arg.short 'V' |> Arg.flag)
    let p = problemsOf c
    Assert.Contains("'host' uses '-h', which hides the built-in help flag", p)
    Assert.Contains("'verbose' uses '-V', which hides the built-in version flag", p)

[<Fact>]
let ``Command.check allows -h and -V once the built-ins are disabled or absent`` () =
    let c =
        Command.create "app"
        |> Command.disableHelpFlag
        |> Command.arg (Arg.create "host" |> Arg.short 'h' |> Arg.long "host")
        |> Command.arg (Arg.create "verbose" |> Arg.short 'V' |> Arg.flag) // no version text, so no built-in -V
    Assert.Empty(Command.check c)

[<Fact>]
let ``Command.check rejects a positional after an unbounded one`` () =
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "files" |> Arg.positional 1 |> Arg.manyValues)
        |> Command.arg (Arg.create "dest" |> Arg.positional 2)
    Assert.Contains("positional 'dest' comes after 'files'", problemsOf c)

[<Fact>]
let ``Command.check accepts an unbounded last positional`` () =
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "dest" |> Arg.positional 1)
        |> Command.arg (Arg.create "files" |> Arg.positional 2 |> Arg.manyValues)
    Assert.Empty(Command.check c)

[<Fact>]
let ``Command.check rejects a subcommand arg that reuses a global's flag`` () =
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag |> Arg.global')
        |> Command.subcommand (
            Command.create "deploy"
            |> Command.subcommand (Command.create "now" |> Command.arg (Arg.create "version-tag" |> Arg.short 'v'))
        )
    Assert.Contains("now: arg 'version-tag' uses '-v', which is already used by global arg 'verbose'", problemsOf c)

[<Fact>]
let ``Command.check allows a subcommand to redefine a global by id`` () =
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.flag |> Arg.global')
        |> Command.subcommand (Command.create "deploy" |> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.count))
    Assert.Empty(Command.check c)

[<Fact>]
let ``the parser rejects an invalid default and says it is the default`` () =
    let c = withDefault (Arg.create "fmt" |> Arg.long "fmt" |> Arg.possibleValues [ "json"; "text" ] |> Arg.defaultValue "yaml")
    match Parser.parseCommand (fun _ -> None) App.defaultOptions "c" c [] [] with
    | Error(InvalidValue(_, "yaml", reason, _, _)) -> Assert.StartsWith("default value:", reason)
    | _ -> failwith "expected InvalidValue for the default"

[<Fact>]
let ``an invalid default is not reported when the user supplies a value`` () =
    let c = withDefault (Arg.create "fmt" |> Arg.long "fmt" |> Arg.possibleValues [ "json"; "text" ] |> Arg.defaultValue "yaml")
    match Parser.parseCommand (fun _ -> None) App.defaultOptions "c" c [] [ "--fmt"; "json" ] with
    | Ok m -> Assert.Equal("json", Matches.getString "fmt" m)
    | Error e -> failwithf "unexpected error: %s" (ParseError.render e)

// --- nested `help` ---

let private nested =
    Command.create "app"
    |> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.flag |> Arg.global')
    |> Command.subcommand (
        Command.create "remote"
        |> Command.about "Manage remotes"
        |> Command.subcommand (
            Command.create "add"
            |> Command.about "Add a remote"
            |> Command.alias "a"
            |> Command.arg (Arg.create "url" |> Arg.positional 1 |> Arg.required)
        )
    )

let private nestedHelp argv =
    match Command.tryParse argv nested with
    | Error(DisplayHelpText t) -> t
    | _ -> failwith "expected DisplayHelp"

[<Fact>]
let ``help resolves a nested subcommand path`` () =
    let t = nestedHelp [ "help"; "remote"; "add" ]
    Assert.Contains("Add a remote", t)
    Assert.Contains("app remote add", t)
    Assert.Contains("--verbose", t)

[<Fact>]
let ``help resolves a nested subcommand by alias`` () =
    Assert.Contains("Add a remote", nestedHelp [ "help"; "remote"; "a" ])

[<Fact>]
let ``help reports an unknown nested subcommand against its parent`` () =
    match Command.tryParse [ "help"; "remote"; "nope" ] nested with
    | Error(UnknownSubcommand("nope", _, usage)) -> Assert.Contains("app remote", usageText usage)
    | _ -> failwith "expected UnknownSubcommand"

// --- aliases in help ---

let private aliased =
    Command.create "app"
    |> Command.arg (Arg.create "colour" |> Arg.short 'c' |> Arg.long "colour" |> Arg.alias "color" |> Arg.alias "tint")
    |> Command.arg (Arg.create "out" |> Arg.long "output" |> Arg.alias "out")

let private aliasedHelp () =
    match Command.tryParse [ "--help" ] aliased with
    | Error(DisplayHelpText t) -> t
    | _ -> failwith "expected DisplayHelp"

[<Fact>]
let ``help lists long aliases after the primary long name`` () =
    Assert.Contains("-c, --colour, --color, --tint <COLOUR>", aliasedHelp ())

[<Fact>]
let ``help lists aliases of an option without a short name`` () =
    Assert.Contains("    --output, --out <OUT>", aliasedHelp ())

[<Fact>]
let ``help keeps the description column aligned when aliases lengthen a label`` () =
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "colour" |> Arg.short 'c' |> Arg.long "colour" |> Arg.alias "color" |> Arg.help "Colour mode")
        |> Command.arg (Arg.create "x" |> Arg.long "x" |> Arg.flag |> Arg.help "Short one")
    match Command.tryParse [ "--help" ] c with
    | Error(DisplayHelpText t) ->
        let col (needle: string) = t.Split '\n' |> Array.find (fun l -> l.Contains needle) |> fun l -> l.IndexOf needle
        Assert.Equal(col "Colour mode", col "Short one")
    | _ -> failwith "expected DisplayHelp"

// --- typed values checked at parse time (Arg.parser) ---

let private portCmd (a: Arg -> Arg) =
    Command.create "c" |> Command.arg (Arg.create "port" |> Arg.long "port" |> a)

[<Fact>]
let ``Arg.parser turns an unparseable value into InvalidValue with exit code 2`` () =
    match Command.tryParse [ "--port"; "abc" ] (portCmd (Arg.parser Value.int)) with
    | Error(InvalidValue(_, "abc", "not a valid integer", _, _) as e) -> Assert.Equal(2, ParseError.exitCode e)
    | _ -> failwith "expected InvalidValue"

[<Fact>]
let ``Arg.parser accepts a parseable value and keeps the raw string`` () =
    match Command.tryParse [ "--port"; "8080" ] (portCmd (Arg.parser Value.int)) with
    | Ok m -> Assert.Equal("8080", Matches.getString "port" m)
    | Error e -> failwithf "unexpected error: %s" (ParseError.render e)

[<Fact>]
let ``Arg.parser checks env values`` () =
    let c = portCmd (Arg.parser Value.int >> Arg.env "MYAPP_PORT")
    match envReason (Command.tryParseWith (envOf "MYAPP_PORT" "abc") [] c) with
    | Some reason -> Assert.Contains("MYAPP_PORT", reason)
    | None -> failwith "expected InvalidValue"

[<Fact>]
let ``Arg.parser checks defaults at parse time and in Command.check`` () =
    let c = portCmd (Arg.parser Value.int >> Arg.defaultValue "abc")
    Assert.Contains("not a valid integer", String.concat ";" (Command.check c))
    match Parser.parseCommand (fun _ -> None) App.defaultOptions "c" c [] [] with
    | Error(InvalidValue(_, "abc", reason, _, _)) -> Assert.StartsWith("default value:", reason)
    | _ -> failwith "expected InvalidValue for the default"

[<Fact>]
let ``Arg.parser checks each delimited piece`` () =
    let c = portCmd (Arg.parser Value.int >> Arg.delimiter ',')
    match Command.tryParse [ "--port"; "1,x,3" ] c with
    | Error(InvalidValue(_, "x", _, _, _)) -> ()
    | _ -> failwith "expected InvalidValue for 'x'"

[<Fact>]
let ``Arg.parser runs before Arg.validate and both apply`` () =
    let positive v = if v = "0" then Error "must be positive" else Ok()
    let c = portCmd (Arg.parser Value.int >> Arg.validate positive)
    match Command.tryParse [ "--port"; "abc" ] c with
    | Error(InvalidValue(_, _, "not a valid integer", _, _)) -> ()
    | _ -> failwith "expected the parser error"
    match Command.tryParse [ "--port"; "0" ] c with
    | Error(InvalidValue(_, _, "must be positive", _, _)) -> ()
    | _ -> failwith "expected the validator error"

// --- typed handles (Arg.typed / Matches.get) ---

type private Level =
    | Debug
    | Info

let private port = Arg.create "port" |> Arg.long "port" |> Arg.env "MYAPP_PORT" |> Arg.defaultValue "8080" |> Arg.typed Value.int
let private level = Arg.create "level" |> Arg.long "level" |> Arg.typed (Value.oneOf [ "debug", Debug; "info", Info ])
let private ids = Arg.create "id" |> Arg.long "id" |> Arg.append |> Arg.typed Value.int
let private verbose = Arg.create "v" |> Arg.long "v" |> Arg.global' |> Arg.typed Value.bool

let private typedApp =
    Command.create "app"
    |> Command.argKey port
    |> Command.argKey level
    |> Command.argKey ids
    |> Command.argKey verbose
    |> Command.subcommand (Command.create "run")

let private parseTyped env argv =
    match Command.tryParseWith env argv typedApp with
    | Ok m -> m
    | Error e -> failwithf "unexpected error: %s" (ParseError.render e)

[<Fact>]
let ``Matches.get reads a typed value from each source`` () =
    Assert.Equal(9000, Matches.get port (parseTyped (fun _ -> None) [ "--port"; "9000" ]))
    Assert.Equal(7000, Matches.get port (parseTyped (envOf "MYAPP_PORT" "7000") []))
    Assert.Equal(8080, Matches.get port (parseTyped (fun _ -> None) []))

[<Fact>]
let ``Matches.tryGet is None when absent and maps oneOf to a union`` () =
    Assert.Equal(None, Matches.tryGet level (parseTyped (fun _ -> None) []))
    Assert.Equal(Some Info, Matches.tryGet level (parseTyped (fun _ -> None) [ "--level"; "info" ]))

[<Fact>]
let ``Matches.getAll reads every appended value`` () =
    Assert.Equal<int list>([ 1; 2 ], Matches.getAll ids (parseTyped (fun _ -> None) [ "--id"; "1"; "--id"; "2" ]))
    Assert.Empty(Matches.getAll ids (parseTyped (fun _ -> None) []))

[<Fact>]
let ``a typed key rejects a bad value at parse time`` () =
    match Command.tryParse [ "--level"; "trace" ] typedApp with
    | Error(InvalidValue(_, "trace", _, _, _)) -> ()
    | _ -> failwith "expected InvalidValue"

[<Fact>]
let ``a global typed key is read from the subcommand's matches`` () =
    let m = parseTyped (fun _ -> None) [ "run"; "--v"; "yes" ]
    match Matches.trySubcommand "run" m with
    | Some sm -> Assert.Equal(Some true, Matches.tryGet verbose sm)
    | None -> failwith "expected the run subcommand"

// --- a global with a default, typed before the subcommand ---

let private output = Arg.create "output" |> Arg.long "output" |> Arg.env "APP_OUTPUT" |> Arg.defaultValue "table" |> Arg.global'

let private outputApp =
    Command.create "app"
    |> Command.arg output
    |> Command.subcommand (
        Command.create "values"
        |> Command.handler (fun ctx ->
            ctx.Out("output=" + Context.getString "output" ctx + "\n")
            0)
        |> Command.subcommand (Command.create "list")
    )

let private outputOf (env: string -> string option) (config: Config) (argv: string list) : string * ValueSource option =
    match App.tryParseIn (inputOf env config) argv (App.ofCommand outputApp) with
    | Ok m ->
        let rec leaf (m: Matches) = match m.Sub with Some(_, sm) -> leaf sm | None -> m
        let sm = leaf m
        Matches.getString "output" sm, Matches.valueSource "output" sm
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``a global typed before the subcommand is the subcommand's value, not its default`` () =
    Assert.Equal(("json", Some CommandLine), outputOf (fun _ -> None) Config.empty [ "--output"; "json"; "values" ])
    Assert.Equal(("json", Some CommandLine), outputOf (fun _ -> None) Config.empty [ "values"; "--output"; "json" ])
    Assert.Equal(("table", Some DefaultValue), outputOf (fun _ -> None) Config.empty [ "values" ])

[<Fact>]
let ``a global typed before the subcommand reaches the subcommands below it`` () =
    Assert.Equal(("json", Some CommandLine), outputOf (fun _ -> None) Config.empty [ "--output"; "json"; "values"; "list" ])
    Assert.Equal(("yaml", Some CommandLine), outputOf (fun _ -> None) Config.empty [ "--output"; "json"; "values"; "--output"; "yaml"; "list" ])

[<Fact>]
let ``a global typed again in the subcommand wins over the one typed before it`` () =
    Assert.Equal(("yaml", Some CommandLine), outputOf (fun _ -> None) Config.empty [ "--output"; "json"; "values"; "--output"; "yaml" ])

[<Fact>]
let ``a global typed before the subcommand beats the environment and config there`` () =
    let config = Config.ofList "app.yaml" [ "values.output", [ "csv" ] ]
    Assert.Equal(("json", Some CommandLine), outputOf (envOf "APP_OUTPUT" "tsv") config [ "--output"; "json"; "values" ])
    Assert.Equal(("tsv", Some EnvVar), outputOf (envOf "APP_OUTPUT" "tsv") config [ "values" ])
    Assert.Equal(("csv", Some(Config "app.yaml")), outputOf (fun _ -> None) config [ "values" ])

[<Fact>]
let ``a handler's Context sees a global typed before the subcommand`` () =
    let r = Cli.run Cli.defaults [ "--output"; "json"; "values" ] (App.ofCommand outputApp)
    Assert.Equal("output=json\n", r.Stdout)

[<Fact>]
let ``a subcommand's validator sees a global typed before the subcommand`` () =
    let app =
        Command.create "app"
        |> Command.arg output
        |> Command.subcommand (
            Command.create "values"
            |> Command.validate (fun m -> if Matches.getString "output" m = "json" then Error "no json here" else Ok())
        )
    match Command.tryParse [ "--output"; "json"; "values" ] app with
    | Error(Custom(msg, _, _)) -> Assert.Equal("no json here", msg)
    | _ -> failwith "expected the validator to fail"

[<Fact>]
let ``a subcommand that redefines a global does not take the value typed above`` () =
    let app =
        Command.create "app"
        |> Command.arg output
        |> Command.subcommand (Command.create "own" |> Command.arg (Arg.create "output" |> Arg.long "output" |> Arg.defaultValue "mine"))
    match Command.tryParse [ "--output"; "json"; "own" ] app with
    | Ok m ->
        Assert.Equal(Some "json", Matches.tryString "output" m)
        Assert.Equal(Some "mine", Matches.trySubcommand "own" m |> Option.bind (Matches.tryString "output"))
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``Matches.get throws when a required value is absent`` () =
    Assert.Throws<exn>(fun () -> Matches.get level (parseTyped (fun _ -> None) []) |> ignore) |> ignore

[<Fact>]
let ``a delimited default is split like a command-line value`` () =
    let nums = Arg.create "n" |> Arg.long "n" |> Arg.delimiter ',' |> Arg.defaultValue "1,2" |> Arg.typed Value.int
    match Command.tryParse [] (Command.create "c" |> Command.argKey nums) with
    | Ok m ->
        Assert.Equal<int list>([ 1; 2 ], Matches.getAll nums m)
        Assert.Equal<string list>([ "1"; "2" ], Matches.getMany "n" m)
    | Error e -> failwithf "unexpected error: %s" (ParseError.render e)

// --- help wrapped to a width (Command.helpWidth) ---

let private longText =
    "Deploys the current build to the chosen environment, waiting for health checks to pass before it reports success."

let private wrapApp (width: int) =
    Command.create "app"
    |> Command.about longText
    |> Command.arg (Arg.create "env" |> Arg.short 'e' |> Arg.long "env" |> Arg.help longText)
    |> Command.arg (Arg.create "fmt" |> Arg.long "fmt" |> Arg.possibleValues [ "json"; "text"; "table"; "yaml" ] |> Arg.help "Output format")
    |> Command.subcommand (Command.create "deploy" |> Command.about longText |> Command.arg (Arg.create "target" |> Arg.long "target" |> Arg.help longText))
    |> App.ofCommand
    |> App.helpWidth width

let private linesOf (t: string) = t.TrimEnd('\n').Split('\n') |> List.ofArray

[<Fact>]
let ``help is not wrapped without a width`` () =
    let t = helpText [ "--help" ] (Command.create "app" |> Command.about longText |> App.ofCommand)
    Assert.Contains(longText, t)

[<Fact>]
let ``help wraps every line to the width`` () =
    let t = helpText [ "--help" ] (wrapApp 50)
    Assert.All(linesOf t, fun l -> Assert.True(Flap.Console.Width.display l <= 50, "too wide: '" + l + "'"))
    Assert.DoesNotContain(longText, t)

[<Fact>]
let ``wrapped descriptions hang under their column`` () =
    let lines = linesOf (helpText [ "--help" ] (wrapApp 60))
    let first = lines |> List.findIndex (fun l -> l.StartsWith "  -e, --env <ENV>")
    let col = lines.[first].IndexOf "Deploys"
    Assert.True(col > 0)
    // the continuation line is indented to the same column
    Assert.Equal(String.replicate col " ", lines.[first + 1].Substring(0, col))
    Assert.NotEqual(' ', lines.[first + 1].[col])

[<Fact>]
let ``descriptions move below the label when the column would be too narrow`` () =
    let lines = linesOf (helpText [ "--help" ] (wrapApp 30))
    let i = lines |> List.findIndex (fun l -> l.TrimEnd() = "  -e, --env <ENV>")
    Assert.StartsWith("          Deploys", lines.[i + 1])
    Assert.All(lines, fun l -> Assert.True(Flap.Console.Width.display l <= 30, "too wide: '" + l + "'"))

[<Fact>]
let ``the usage line wraps with continuation aligned after Usage`` () =
    let c =
        Command.create "a-rather-long-program-name"
        |> Command.arg (Arg.create "source" |> Arg.positional 1 |> Arg.required)
        |> Command.arg (Arg.create "destination" |> Arg.positional 2 |> Arg.required)
        |> App.ofCommand
        |> App.helpWidth 40
    let lines = linesOf (Help.usageWithGlobalsIn { Theme = Flap.Console.Theme.plain; Width = c.Look.HelpWidth; Messages = Messages.english } "a-rather-long-program-name" c.Command [])
    Assert.True(lines.Length > 1)
    Assert.StartsWith("Usage: ", lines.Head)
    Assert.All(lines.Tail, fun l -> Assert.StartsWith("       ", l))

[<Fact>]
let ``subcommands use the root's help width`` () =
    for argv in [ [ "deploy"; "--help" ]; [ "help"; "deploy" ] ] do
        let t = helpText argv (wrapApp 50)
        Assert.Contains("--target", t)
        Assert.All(linesOf t, fun l -> Assert.True(Flap.Console.Width.display l <= 50, "too wide: '" + l + "'"))

[<Fact>]
let ``coloured help wraps on visible width`` () =
    let c = wrapApp 50 |> App.colour ColourChoice.Always
    let t = helpText [ "--help" ] c
    Assert.Contains("\u001b[", t)
    Assert.All(linesOf t, fun l -> Assert.True(Flap.Console.Width.display l <= 50, "too wide: '" + Flap.Console.Width.stripAnsi l + "'"))
