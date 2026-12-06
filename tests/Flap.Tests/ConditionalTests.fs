module Flap.Tests.ConditionalTests

open Xunit
open Flap

let ok r =
    match r with
    | Ok m -> m
    | Error e -> failwithf "unexpected error: %s" (ParseError.render e)

let errText r =
    match r with
    | Error e -> ParseError.render e
    | Ok _ -> failwith "expected an error"

let parseEnv (env: (string * string) list) argv cmd =
    Command.tryParseWith (fun k -> List.tryFind (fun (n, _) -> n = k) env |> Option.map snd) argv cmd

let parse argv cmd = Command.tryParse argv cmd

let mode =
    Arg.create "mode"
    |> Arg.long "mode"
    |> Arg.possibleValue (PossibleValue.create "remote" |> PossibleValue.alias "r")
    |> Arg.possibleValue (PossibleValue.create "local")
    |> Arg.env "APP_MODE"

let opt id = Arg.create id |> Arg.long id
let flag id = Arg.create id |> Arg.long id |> Arg.flag
let app (xs: Arg list) = Command.create "app" |> Command.args xs

// ---- requiredIfEq ----

let hostIfRemote = opt "host" |> Arg.requiredIfEq "mode" "remote"

[<Fact>]
let ``requiredIfEq: unmet is an error that says why`` () =
    let e = parse [ "--mode"; "remote" ] (app [ mode; hostIfRemote ]) |> errText
    Assert.Equal("error: the argument '--host' is required when '--mode' is 'remote'\n\nUsage: app [OPTIONS]", e)

[<Fact>]
let ``requiredIfEq: error has exit code 2 and the MissingRequiredIf case`` () =
    match parse [ "--mode"; "remote" ] (app [ mode; hostIfRemote ]) with
    | Error(MissingRequiredIf(a, r, _) as e) ->
        Assert.Equal("--host", a)
        Assert.Equal("required when '--mode' is 'remote'", r)
        Assert.Equal(2, ParseError.exitCode e)
    | _ -> failwith "expected MissingRequiredIf"

[<Fact>]
let ``requiredIfEq: met when the arg is given`` () =
    parse [ "--mode"; "remote"; "--host"; "h" ] (app [ mode; hostIfRemote ]) |> ok |> ignore

[<Fact>]
let ``requiredIfEq: not triggered by another value or by absence`` () =
    let cmd = app [ mode; hostIfRemote ]
    parse [ "--mode"; "local" ] cmd |> ok |> ignore
    parse [] cmd |> ok |> ignore

[<Fact>]
let ``requiredIfEq: an alias and the declared name both trigger it`` () =
    let cmd = app [ mode; hostIfRemote ]
    Assert.Contains("is required when", parse [ "--mode"; "r" ] cmd |> errText)

[<Fact>]
let ``requiredIfEq: ignoreCase value matches`` () =
    let cmd = app [ mode |> Arg.ignoreCase; opt "host" |> Arg.requiredIfEq "mode" "REMOTE" ]
    // the condition value is resolved through the possible values, so any case works
    Assert.Contains("is required when", parse [ "--mode"; "Remote" ] cmd |> errText)

[<Fact>]
let ``requiredIfEq: a value from the environment triggers it`` () =
    let cmd = app [ mode; hostIfRemote ]
    Assert.Contains("is required when", parseEnv [ "APP_MODE", "remote" ] [] cmd |> errText)

[<Fact>]
let ``requiredIfEq: a default of the other arg does not trigger it`` () =
    let cmd = app [ mode |> Arg.defaultValue "remote"; hostIfRemote ]
    parse [] cmd |> ok |> ignore

[<Fact>]
let ``requiredIfEq: the requirement can be met from its own environment variable`` () =
    let cmd = app [ mode; opt "host" |> Arg.env "APP_HOST" |> Arg.requiredIfEq "mode" "remote" ]
    parseEnv [ "APP_HOST", "h" ] [ "--mode"; "remote" ] cmd |> ok |> ignore

[<Fact>]
let ``requiredIfEq: repeated calls are alternatives`` () =
    let host = opt "host" |> Arg.requiredIfEq "mode" "remote" |> Arg.requiredIfEq "tier" "prod"
    let cmd = app [ mode; opt "tier"; host ]
    Assert.Contains("'--tier' is 'prod'", parse [ "--tier"; "prod" ] cmd |> errText)
    Assert.Contains("'--mode' is 'remote'", parse [ "--mode"; "remote" ] cmd |> errText)
    parse [ "--tier"; "dev" ] cmd |> ok |> ignore

[<Fact>]
let ``requiredIfEqAny is one requiredIfEq per pair`` () =
    let host = opt "host" |> Arg.requiredIfEqAny [ "mode", "remote"; "tier", "prod" ]
    let cmd = app [ mode; opt "tier"; host ]
    Assert.Contains("is required when", parse [ "--tier"; "prod" ] cmd |> errText)
    Assert.Contains("is required when", parse [ "--mode"; "remote" ] cmd |> errText)

[<Fact>]
let ``requiredIfEqAll needs every pair to match`` () =
    let host = opt "host" |> Arg.requiredIfEqAll [ "mode", "remote"; "tier", "prod" ]
    let cmd = app [ mode; opt "tier"; host ]
    parse [ "--mode"; "remote" ] cmd |> ok |> ignore
    parse [ "--tier"; "prod" ] cmd |> ok |> ignore
    Assert.Contains(
        "required when '--mode' is 'remote' and '--tier' is 'prod'",
        parse [ "--mode"; "remote"; "--tier"; "prod" ] cmd |> errText
    )

[<Fact>]
let ``requiredIfEq: a flag can be the condition, including a negated one`` () =
    let color = flag "color" |> Arg.negatable
    let cmd = app [ color; opt "theme" |> Arg.requiredIfEq "color" "true" ]
    Assert.Contains("'--color' is 'true'", parse [ "--color" ] cmd |> errText)
    parse [ "--no-color" ] cmd |> ok |> ignore
    let off = app [ color; opt "reason" |> Arg.requiredIfEq "color" "false" ]
    Assert.Contains("'--color' is 'false'", parse [ "--no-color" ] off |> errText)

[<Fact>]
let ``requiredIfEq: a positional can be required`` () =
    let cmd = app [ mode; Arg.create "input" |> Arg.positional 1 |> Arg.requiredIfEq "mode" "remote" ]
    Assert.Contains("the argument '<INPUT>' is required when", parse [ "--mode"; "remote" ] cmd |> errText)

[<Fact>]
let ``requiredIfEq: stays under [OPTIONS] in the usage line`` () =
    let cmd = app [ mode; hostIfRemote ]
    match parse [ "--help" ] cmd with
    | Error(DisplayHelpText t) -> Assert.Contains("Usage: app [OPTIONS]", t)
    | _ -> failwith "expected help"

[<Fact>]
let ``requiredIfEq: subcommandNegatesRequired skips it`` () =
    let cmd = app [ mode; hostIfRemote ] |> Command.subcommandNegatesRequired |> Command.subcommand (Command.create "x")
    parse [ "--mode"; "remote"; "x" ] cmd |> ok |> ignore

// ---- requiredUnlessAll ----

let tokenUnlessBoth = opt "token" |> Arg.requiredUnlessAll [ "user"; "password" ]

[<Fact>]
let ``requiredUnlessAll: missing when only some are present`` () =
    let cmd = app [ opt "user"; opt "password"; tokenUnlessBoth ]
    let e = parse [ "--user"; "u" ] cmd |> errText
    Assert.Equal(
        "error: the argument '--token' is required unless both '--user' and '--password' are given\n\nUsage: app [OPTIONS]",
        e
    )
    Assert.Contains("is required unless", parse [] cmd |> errText)

[<Fact>]
let ``requiredUnlessAll: met by all the others or by itself`` () =
    let cmd = app [ opt "user"; opt "password"; tokenUnlessBoth ]
    parse [ "--user"; "u"; "--password"; "p" ] cmd |> ok |> ignore
    parse [ "--token"; "t" ] cmd |> ok |> ignore

[<Fact>]
let ``requiredUnlessAll: environment values count as present`` () =
    let cmd = app [ opt "user" |> Arg.env "U"; opt "password" |> Arg.env "P"; tokenUnlessBoth ]
    parseEnv [ "U", "u"; "P", "p" ] [] cmd |> ok |> ignore
    parseEnv [ "U", "u" ] [] cmd |> errText |> ignore

[<Fact>]
let ``requiredUnlessAll: a default of the others does not count`` () =
    let cmd = app [ opt "user" |> Arg.defaultValue "u"; opt "password" |> Arg.defaultValue "p"; tokenUnlessBoth ]
    Assert.Contains("is required unless", parse [] cmd |> errText)

[<Fact>]
let ``requiredUnlessAll: three names and a group id`` () =
    let host = opt "host" |> Arg.requiredUnlessAll [ "a"; "b"; "creds" ]
    let cmd = app [ opt "a"; opt "b"; opt "u" |> Arg.group "creds"; opt "p" |> Arg.group "creds"; host ]
    Assert.Contains("unless 'a', 'b' and 'creds' are all given", parse [] cmd |> errText |> fun t -> t.Replace("--", ""))
    parse [ "--a"; "1"; "--b"; "2"; "--u"; "x" ] (cmd |> Command.group "creds" [ "u"; "p" ] false true) |> ok |> ignore

[<Fact>]
let ``requiredUnlessAll: one name`` () =
    let cmd = app [ opt "user"; opt "token" |> Arg.requiredUnlessAll [ "user" ] ]
    Assert.Contains("required unless '--user' is given", parse [] cmd |> errText)

// ---- requiresIf ----

let modeRequiresHost = mode |> Arg.requiresIf "remote" "host"

[<Fact>]
let ``requiresIf: unmet when the value is given without the other arg`` () =
    let e = parse [ "--mode"; "remote" ] (app [ modeRequiresHost; opt "host" ]) |> errText
    Assert.Equal("error: the argument '--host' is required when '--mode' is 'remote'\n\nUsage: app [OPTIONS]", e)

[<Fact>]
let ``requiresIf: met, another value, or absent`` () =
    let cmd = app [ modeRequiresHost; opt "host" ]
    parse [ "--mode"; "remote"; "--host"; "h" ] cmd |> ok |> ignore
    parse [ "--mode"; "local" ] cmd |> ok |> ignore
    parse [] cmd |> ok |> ignore

[<Fact>]
let ``requiresIf: the value can come from the environment, the alias works`` () =
    let cmd = app [ modeRequiresHost; opt "host" ]
    Assert.Contains("is required when", parseEnv [ "APP_MODE", "r" ] [] cmd |> errText)

[<Fact>]
let ``requiresIf: a default value of this arg does not trigger it`` () =
    let cmd = app [ modeRequiresHost |> Arg.defaultValue "remote"; opt "host" ]
    parse [] cmd |> ok |> ignore

[<Fact>]
let ``requiresIf: the target can be a group`` () =
    let cmd =
        app [ mode |> Arg.requiresIf "remote" "where"; opt "host" |> Arg.group "where"; opt "socket" |> Arg.group "where" ]
        |> Command.group "where" [ "host"; "socket" ] false false
    parse [ "--mode"; "remote"; "--socket"; "s" ] cmd |> ok |> ignore
    Assert.Contains("the argument 'where' is required when", parse [ "--mode"; "remote" ] cmd |> errText)

[<Fact>]
let ``requiresIfs takes several pairs`` () =
    let m = mode |> Arg.requiresIfs [ "remote", "host"; "local", "dir" ]
    let cmd = app [ m; opt "host"; opt "dir" ]
    Assert.Contains("'--dir'", parse [ "--mode"; "local" ] cmd |> errText)
    Assert.Contains("'--host'", parse [ "--mode"; "remote" ] cmd |> errText)

// ---- defaultValueIf ----

let portByMode = opt "port" |> Arg.defaultValue "80" |> Arg.defaultValueIf "mode" "remote" "443"

[<Fact>]
let ``defaultValueIf: applies when the condition matches`` () =
    let m = parse [ "--mode"; "remote" ] (app [ mode; portByMode ]) |> ok
    Assert.Equal("443", Matches.getString "port" m)
    Assert.Equal(Some DefaultValue, Matches.valueSource "port" m)

[<Fact>]
let ``defaultValueIf: falls back to defaultValue, or nothing`` () =
    let m = parse [ "--mode"; "local" ] (app [ mode; portByMode ]) |> ok
    Assert.Equal("80", Matches.getString "port" m)
    let bare = app [ mode; opt "port" |> Arg.defaultValueIf "mode" "remote" "443" ]
    Assert.False(parse [ "--mode"; "local" ] bare |> ok |> Matches.contains "port")

[<Fact>]
let ``defaultValueIf: an explicit value wins`` () =
    let m = parse [ "--mode"; "remote"; "--port"; "9" ] (app [ mode; portByMode ]) |> ok
    Assert.Equal("9", Matches.getString "port" m)

[<Fact>]
let ``defaultValueIf: its own environment variable wins`` () =
    let cmd = app [ mode; portByMode |> Arg.env "APP_PORT" ]
    let m = parseEnv [ "APP_PORT", "7" ] [ "--mode"; "remote" ] cmd |> ok
    Assert.Equal("7", Matches.getString "port" m)
    Assert.Equal(Some EnvVar, Matches.valueSource "port" m)

[<Fact>]
let ``defaultValueIf: the condition can come from the environment`` () =
    let m = parseEnv [ "APP_MODE", "remote" ] [] (app [ mode; portByMode ]) |> ok
    Assert.Equal("443", Matches.getString "port" m)

[<Fact>]
let ``defaultValueIf: a default of the condition arg does not count`` () =
    let m = parse [] (app [ mode |> Arg.defaultValue "remote"; portByMode ]) |> ok
    Assert.Equal("80", Matches.getString "port" m)

[<Fact>]
let ``defaultValueIf: the first matching rule wins`` () =
    let port =
        opt "port" |> Arg.defaultValueIfs [ "mode", Some "remote", "443"; "mode", Some "remote", "444"; "tier", None, "1" ]
    let cmd = app [ mode; opt "tier"; port ]
    Assert.Equal("443", parse [ "--mode"; "remote" ] cmd |> ok |> Matches.getString "port")
    Assert.Equal("1", parse [ "--tier"; "x" ] cmd |> ok |> Matches.getString "port")

[<Fact>]
let ``defaultValueIfPresent applies when the other arg is present`` () =
    let cmd = app [ flag "secure"; opt "port" |> Arg.defaultValue "80" |> Arg.defaultValueIfPresent "secure" "443" ]
    Assert.Equal("443", parse [ "--secure" ] cmd |> ok |> Matches.getString "port")
    Assert.Equal("80", parse [] cmd |> ok |> Matches.getString "port")

[<Fact>]
let ``defaultValueIf: a conditional default does not make the other arg present`` () =
    let cmd = app [ mode; portByMode; opt "x" |> Arg.requiredIfEq "port" "443" ]
    parse [ "--mode"; "remote" ] cmd |> ok |> ignore

// ---- Command.check ----

let problems cmd = Command.check cmd
let has (frag: string) (ps: string list) = ps |> List.exists (fun p -> p.Contains frag)

[<Fact>]
let ``check: unknown ids in the new relationships`` () =
    let cmd =
        app
            [ opt "a" |> Arg.requiredIfEq "nope" "x"
              opt "b" |> Arg.requiredUnlessAll [ "nope2" ]
              opt "c" |> Arg.requiresIf "x" "nope3"
              opt "d" |> Arg.defaultValueIf "nope4" "x" "y" ]
    let ps = problems cmd
    Assert.True(has "unknown arg 'nope' in requiredIfEq" ps)
    Assert.True(has "unknown arg 'nope2' in requiredUnlessAll" ps)
    Assert.True(has "unknown arg 'nope3' in requiresIf" ps)
    Assert.True(has "unknown arg 'nope4' in defaultValueIf" ps)

[<Fact>]
let ``check: a group where a value is compared`` () =
    let cmd =
        app [ opt "a" |> Arg.group "g" |> Arg.requiredIfEq "g" "x" ]
    Assert.True(has "uses group 'g' in requiredIfEq" (problems cmd))

[<Fact>]
let ``check: an arg that references itself`` () =
    Assert.True(has "uses itself in requiredIfEq" (problems (app [ opt "a" |> Arg.requiredIfEq "a" "x" ])))
    Assert.True(has "uses itself in defaultValueIf" (problems (app [ opt "a" |> Arg.defaultValueIf "a" "x" "y" ])))

[<Fact>]
let ``check: a condition value not in the possible values`` () =
    let ps = problems (app [ mode; opt "host" |> Arg.requiredIfEq "mode" "bogus" ])
    Assert.True(has "requiredIfEq value 'bogus' for arg 'mode', which is not one of: remote, local" ps)
    Assert.True(has "requiresIf value 'bogus'" (problems (app [ mode |> Arg.requiresIf "bogus" "host"; opt "host" ])))
    Assert.True(has "defaultValueIf value 'bogus'" (problems (app [ mode; opt "p" |> Arg.defaultValueIf "mode" "bogus" "1" ])))

[<Fact>]
let ``check: an alias is an accepted condition value`` () =
    Assert.Empty(problems (app [ mode; opt "host" |> Arg.requiredIfEq "mode" "r" ]))

[<Fact>]
let ``check: a defaultValueIf default that fails the parser, validator or possible values`` () =
    let byParser = opt "p" |> Arg.parser Value.int |> Arg.defaultValueIf "mode" "remote" "abc"
    Assert.True(has "defaultValueIf default 'abc' for arg 'p' is invalid" (problems (app [ mode; byParser ])))
    let byValidate = opt "p" |> Arg.validate (fun v -> if v = "1" then Ok() else Error "must be 1") |> Arg.defaultValueIf "mode" "remote" "2"
    Assert.True(has "must be 1" (problems (app [ mode; byValidate ])))
    let byValues = opt "p" |> Arg.possibleValues [ "a"; "b" ] |> Arg.defaultValueIf "mode" "remote" "z"
    Assert.True(has "expected one of: a, b" (problems (app [ mode; byValues ])))
    Assert.Empty(problems (app [ mode; opt "p" |> Arg.parser Value.int |> Arg.defaultValueIf "mode" "remote" "1" ]))

[<Fact>]
let ``check: required args cannot also have conditional defaults or plain defaults`` () =
    Assert.True(has "required and has a defaultValueIf" (problems (app [ mode; opt "p" |> Arg.required |> Arg.defaultValueIf "mode" "remote" "1" ])))
    Assert.True(has "conditionally required and has a default" (problems (app [ mode; opt "p" |> Arg.requiredIfEq "mode" "remote" |> Arg.defaultValue "1" ])))
    Assert.True(has "conditionally required and has a default" (problems (app [ opt "u"; opt "p" |> Arg.requiredUnlessAll [ "u" ] |> Arg.defaultValue "1" ])))

[<Fact>]
let ``check: a definition error stops a parse with DefinitionError`` () =
    match parse [] (app [ opt "a" |> Arg.requiredIfEq "nope" "x" ]) with
    | Error(DefinitionError _) -> ()
    | _ -> failwith "expected DefinitionError"
