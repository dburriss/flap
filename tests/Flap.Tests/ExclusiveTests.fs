module Flap.Tests.ExclusiveTests

open Xunit
open Flap

let ok r =
    match r with
    | Ok m -> m
    | Error e -> failwithf "unexpected error: %s" (ParseError.render e)

let parse argv cmd = Command.tryParse argv cmd

let parseEnv (env: (string * string) list) argv cmd =
    Command.tryParseWith (fun k -> List.tryFind (fun (n, _) -> n = k) env |> Option.map snd) argv cmd

let list' = Arg.create "list" |> Arg.long "list" |> Arg.flag |> Arg.exclusive
let input = Arg.create "input" |> Arg.positional 1 |> Arg.required
let name = Arg.create "name" |> Arg.long "name" |> Arg.short 'n'
let verbose = Arg.create "verbose" |> Arg.long "verbose" |> Arg.flag |> Arg.global'

let app = Command.create "app" |> Command.args [ list'; input; name ]

[<Fact>]
let ``exclusive: used alone it is fine and required args are not enforced`` () =
    let m = parse [ "--list" ] app |> ok
    Assert.True(Matches.flag "list" m)

[<Fact>]
let ``exclusive: used with another option is an error`` () =
    match parse [ "--list"; "--name"; "x" ] app with
    | Error(ExclusiveConflict(a, _) as e) ->
        Assert.Equal("--list", a)
        Assert.Equal(2, ParseError.exitCode e)
        Assert.Equal(
            "error: the argument '--list' cannot be used with one or more of the other specified arguments\n\nUsage: app [OPTIONS] <INPUT>",
            ParseError.render e
        )
    | _ -> failwith "expected ExclusiveConflict"

[<Fact>]
let ``exclusive: the order does not matter`` () =
    match parse [ "--name"; "x"; "--list" ] app with
    | Error(ExclusiveConflict _) -> ()
    | _ -> failwith "expected ExclusiveConflict"

[<Fact>]
let ``exclusive: used with a positional is an error`` () =
    match parse [ "file"; "--list" ] app with
    | Error(ExclusiveConflict _) -> ()
    | _ -> failwith "expected ExclusiveConflict"

[<Fact>]
let ``exclusive: used with a subcommand is an error`` () =
    let cmd = app |> Command.subcommand (Command.create "sub")
    match parse [ "--list"; "sub" ] cmd with
    | Error(ExclusiveConflict _) -> ()
    | _ -> failwith "expected ExclusiveConflict"

[<Fact>]
let ``exclusive: not used, the other args work and required is enforced`` () =
    parse [ "file"; "--name"; "x" ] app |> ok |> ignore
    match parse [] app with
    | Error(MissingRequired _) -> ()
    | _ -> failwith "expected MissingRequired"

[<Fact>]
let ``exclusive: an environment value of another arg does not conflict`` () =
    let cmd = Command.create "app" |> Command.args [ list'; name |> Arg.env "APP_NAME" ]
    let m = parseEnv [ "APP_NAME", "x" ] [ "--list" ] cmd |> ok
    Assert.True(Matches.flag "list" m)
    Assert.Equal(Some "x", Matches.tryString "name" m)

[<Fact>]
let ``exclusive: a default of another arg does not conflict and is still applied`` () =
    let cmd = Command.create "app" |> Command.args [ list'; name |> Arg.defaultValue "d" ]
    let m = parse [ "--list" ] cmd |> ok
    Assert.Equal(Some "d", Matches.tryString "name" m)

[<Fact>]
let ``exclusive: its own environment variable does not make it exclusive`` () =
    let cmd = Command.create "app" |> Command.args [ list' |> Arg.env "APP_LIST"; name ]
    parseEnv [ "APP_LIST", "true" ] [ "--name"; "x" ] cmd |> ok |> ignore

[<Fact>]
let ``exclusive: a global arg declared here is exempt`` () =
    let cmd = Command.create "app" |> Command.args [ list'; verbose ]
    parse [ "--verbose"; "--list" ] cmd |> ok |> ignore

[<Fact>]
let ``exclusive: an inherited global is exempt in a subcommand`` () =
    let cmd =
        Command.create "app"
        |> Command.arg verbose
        |> Command.subcommand (Command.create "sub" |> Command.arg list')
    parse [ "sub"; "--verbose"; "--list" ] cmd |> ok |> ignore

[<Fact>]
let ``exclusive: in a subcommand it conflicts with that subcommand's args`` () =
    let cmd = Command.create "app" |> Command.subcommand (Command.create "sub" |> Command.args [ list'; name ])
    match parse [ "sub"; "--list"; "-n"; "x" ] cmd with
    | Error(ExclusiveConflict(_, usage)) -> Assert.Equal("Usage: app sub [OPTIONS]", usageText usage)
    | _ -> failwith "expected ExclusiveConflict"

[<Fact>]
let ``exclusive: two exclusive args conflict with each other`` () =
    let other = Arg.create "other" |> Arg.long "other" |> Arg.flag |> Arg.exclusive
    let cmd = Command.create "app" |> Command.args [ list'; other ]
    match parse [ "--list"; "--other" ] cmd with
    | Error(ExclusiveConflict _) -> ()
    | _ -> failwith "expected ExclusiveConflict"

[<Fact>]
let ``exclusive: an exclusive option with a value`` () =
    let tpl = Arg.create "tpl" |> Arg.long "tpl" |> Arg.exclusive
    let cmd = Command.create "app" |> Command.args [ tpl; input ]
    Assert.Equal(Some "a", parse [ "--tpl"; "a" ] cmd |> ok |> Matches.tryString "tpl")

[<Fact>]
let ``exclusive: skips subcommandRequired and required groups`` () =
    let cmd =
        Command.create "app"
        |> Command.arg list'
        |> Command.arg (Arg.create "a" |> Arg.long "a" |> Arg.group "g")
        |> Command.group "g" [ "a" ] true false
        |> Command.subcommand (Command.create "sub")
        |> Command.subcommandRequired
    parse [ "--list" ] cmd |> ok |> ignore

[<Fact>]
let ``exclusive: validators still run`` () =
    let cmd = app |> Command.validate (fun _ -> Error "checked")
    match parse [ "--list" ] cmd with
    | Error(Custom("checked", _, _)) -> ()
    | _ -> failwith "expected Custom"

[<Fact>]
let ``exclusive: no extra help output`` () =
    match parse [ "--help" ] app with
    | Error(DisplayHelpText t) ->
        Assert.DoesNotContain("exclusive", t)
        Assert.Contains("Usage: app [OPTIONS] <INPUT>", t)
    | _ -> failwith "expected help"

// ---- Command.check ----

let has (frag: string) (ps: string list) = ps |> List.exists (fun p -> p.Contains frag)

[<Fact>]
let ``check: exclusive and required`` () =
    let cmd = Command.create "app" |> Command.arg (list' |> Arg.required)
    Assert.True(has "exclusive and required" (Command.check cmd))
    match parse [] cmd with
    | Error(DefinitionError _) -> ()
    | _ -> failwith "expected DefinitionError"

[<Fact>]
let ``check: exclusive and conditionally required`` () =
    let cmd = Command.create "app" |> Command.args [ name; list' |> Arg.requiredIfEq "name" "x" ]
    Assert.True(has "exclusive and conditionally required" (Command.check cmd))

[<Fact>]
let ``check: exclusive that requires another arg, or is required by one`` () =
    let a = Command.create "app" |> Command.args [ name; list' |> Arg.requires "name" ]
    Assert.True(has "exclusive but requires another arg" (Command.check a))
    let b = Command.create "app" |> Command.args [ list'; name |> Arg.requires "list" ]
    Assert.True(has "requires 'list', which is exclusive" (Command.check b))

[<Fact>]
let ``check: exclusive and global`` () =
    let cmd = Command.create "app" |> Command.arg (list' |> Arg.global')
    Assert.True(has "exclusive and global" (Command.check cmd))

[<Fact>]
let ``check: a plain exclusive arg is valid`` () =
    Assert.Empty(Command.check app)
