module Flap.Tests.ValidationTests

open Xunit
open Flap

let ok r =
    match r with
    | Ok m -> m
    | Error e -> failwithf "unexpected error: %s" (ParseError.render e)

let errOf r =
    match r with
    | Error e -> e
    | Ok _ -> failwith "expected an error"

let hasEsc (s: string) = s.Contains '\u001b'

let from = Arg.create "from" |> Arg.long "from" |> Arg.typed Value.int
let until = Arg.create "until" |> Arg.long "until" |> Arg.typed Value.int

let rangeOk (m: Matches) =
    match Matches.tryGet from m, Matches.tryGet until m with
    | Some f, Some t when f > t -> Error "--from must not be after --until"
    | _ -> Ok()

let app =
    Command.create "app"
    |> Command.argKey from
    |> Command.argKey until
    |> Command.validate rangeOk

// ---- V9: custom errors ----

[<Fact>]
let ``Command.error renders message and usage with exit code 2`` () =
    let e = Command.error app "port 80 is in use"
    Assert.Equal("error: port 80 is in use\n\nUsage: app [OPTIONS]", ParseError.render e)
    Assert.Equal(2, ParseError.exitCode e)

[<Fact>]
let ``withTip adds a tip line before the usage`` () =
    let e = Command.error app "bad range" |> ParseError.withTip "swap the two"
    Assert.Equal("error: bad range\n\n  tip: swap the two\n\nUsage: app [OPTIONS]", ParseError.render e)

[<Fact>]
let ``withTip leaves other errors unchanged`` () =
    let e = MissingSubcommand(errorUsageOf "u")
    Assert.Equal(e, ParseError.withTip "x" e)

[<Fact>]
let ``renderWith colours error and tip prefixes`` () =
    let e = Command.error app "m" |> ParseError.withTip "t"
    let text = ParseError.renderWith true e
    Assert.True(hasEsc text)
    Assert.Contains("m", text)
    Assert.False(hasEsc (ParseError.render e))

[<Fact>]
let ``Command.error usage is coloured when rendered for a stream that colours`` () =
    let draw colour =
        let cmd = app |> Command.colour colour
        Command.renderErrorWith (fun _ -> None) false false cmd (Command.error cmd "m")
    Assert.False(hasEsc (ParseError.render (Command.error app "m")))
    Assert.False(hasEsc (draw ColourChoice.Never))
    Assert.True(hasEsc (draw ColourChoice.Always))

let nested =
    Command.create "app"
    |> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.flag |> Arg.global')
    |> Command.subcommand (
        Command.create "remote"
        |> Command.subcommand (Command.create "add" |> Command.arg (Arg.create "name" |> Arg.long "name" |> Arg.required))
    )

[<Fact>]
let ``Command.errorAt shows the subcommand path, required options and inherited globals`` () =
    let text = Command.errorAt [ "remote"; "add" ] nested "nope" |> ParseError.render
    Assert.Equal("error: nope\n\nUsage: app remote add --name <NAME> [OPTIONS]", text)

[<Fact>]
let ``Command.errorAt with an unknown subcommand is a DefinitionError`` () =
    match Command.errorAt [ "remote"; "zzz" ] nested "x" with
    | DefinitionError m -> Assert.Contains("zzz", m)
    | e -> failwithf "unexpected %A" (ParseError.render e)

// ---- V8: validators ----

[<Fact>]
let ``a passing validator returns the matches`` () =
    let m = Command.tryParse [ "--from"; "1"; "--until"; "5" ] app |> ok
    Assert.Equal(1, Matches.get from m)

[<Fact>]
let ``a failing validator is a Custom error with usage and exit code 2`` () =
    let e = Command.tryParse [ "--from"; "9"; "--until"; "5" ] app |> errOf
    match e with
    | Custom(msg, None, usage) ->
        Assert.Equal("--from must not be after --until", msg)
        Assert.Equal("Usage: app [OPTIONS]", usageText usage)
    | _ -> failwith "expected Custom"
    Assert.Equal(2, ParseError.exitCode e)
    Assert.Equal("error: --from must not be after --until\n\nUsage: app [OPTIONS]", ParseError.render e)

[<Fact>]
let ``validators with absent args can use tryGet`` () =
    Command.tryParse [ "--from"; "9" ] app |> ok |> ignore

[<Fact>]
let ``several validators run in order and the first failure wins`` () =
    let cmd =
        Command.create "app"
        |> Command.validate (fun _ -> Error "first")
        |> Command.validate (fun _ -> Error "second")
    match Command.tryParse [] cmd with
    | Error(Custom(m, _, _)) -> Assert.Equal("first", m)
    | _ -> failwith "expected Custom"

[<Fact>]
let ``a later validator runs when the earlier ones pass`` () =
    let cmd =
        Command.create "app"
        |> Command.validate (fun _ -> Ok())
        |> Command.validate (fun _ -> Error "second")
    match Command.tryParse [] cmd with
    | Error(Custom(m, _, _)) -> Assert.Equal("second", m)
    | _ -> failwith "expected Custom"

let withSub =
    Command.create "app"
    |> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.flag |> Arg.global')
    |> Command.validate (fun m ->
        match Matches.subcommand m with
        | Some("deploy", _) when Matches.flag "verbose" m -> Error "root: no verbose deploys"
        | _ -> Ok())
    |> Command.subcommand (
        Command.create "deploy"
        |> Command.arg (Arg.create "env" |> Arg.long "env")
        |> Command.arg (Arg.create "dry" |> Arg.long "dry" |> Arg.flag)
        |> Command.validate (fun m ->
            if Matches.flag "dry" m && Matches.contains "env" m then Error "deploy: --dry takes no --env" else Ok())
    )

[<Fact>]
let ``a root validator sees the matched subcommand`` () =
    let e = Command.tryParse [ "--verbose"; "deploy" ] withSub |> errOf
    Assert.Equal("error: root: no verbose deploys\n\nUsage: app [OPTIONS] [COMMAND]", ParseError.render e)

[<Fact>]
let ``a subcommand validator uses its own matches and usage`` () =
    let e = Command.tryParse [ "deploy"; "--dry"; "--env"; "x" ] withSub |> errOf
    Assert.Equal("error: deploy: --dry takes no --env\n\nUsage: app deploy [OPTIONS]", ParseError.render e)

[<Fact>]
let ``validators run outermost first`` () =
    let e = Command.tryParse [ "--verbose"; "deploy"; "--dry"; "--env"; "x" ] withSub |> errOf
    match e with
    | Custom(m, _, _) -> Assert.Equal("root: no verbose deploys", m)
    | _ -> failwith "expected Custom"

[<Fact>]
let ``a validator of an unused subcommand does not run`` () =
    let cmd =
        Command.create "app"
        |> Command.subcommand (Command.create "a" |> Command.validate (fun _ -> Error "a"))
        |> Command.subcommand (Command.create "b")
    Command.tryParse [ "b" ] cmd |> ok |> ignore

[<Fact>]
let ``built-in errors win over validators`` () =
    let cmd = app |> Command.arg (Arg.create "must" |> Arg.long "must" |> Arg.required)
    match Command.tryParse [ "--from"; "9"; "--until"; "5" ] cmd with
    | Error(MissingRequired _) -> ()
    | _ -> failwith "expected MissingRequired"

[<Fact>]
let ``validators do not run for help`` () =
    let cmd = Command.create "app" |> Command.validate (fun _ -> Error "no")
    match Command.tryParse [ "--help" ] cmd with
    | Error(DisplayHelp _) -> ()
    | _ -> failwith "expected help"

[<Fact>]
let ``validators are skipped for external subcommands`` () =
    let cmd = Command.create "app" |> Command.allowExternalSubcommands
    Command.tryParse [ "ext"; "x" ] cmd |> ok |> ignore

[<Fact>]
let ``parseWith prints a validator error to stderr and exits 2`` () =
    let mutable errText = ""
    let mutable code = -1
    Command.parseWith
        (fun _ -> None)
        ignore
        (fun s -> errText <- s)
        (fun c ->
            code <- c
            Matches.empty "app")
        [ "--from"; "9"; "--until"; "5" ]
        app
    |> ignore
    Assert.Equal(2, code)
    Assert.StartsWith("error: --from must not be after --until", errText)

[<Fact>]
let ``validators work from env values`` () =
    let env k = if k = "UNTIL" then Some "1" else None
    let cmd = Command.create "app" |> Command.argKey from |> Command.argKey (until |> fun k -> { k with Arg = k.Arg |> Arg.env "UNTIL" }) |> Command.validate rangeOk
    match Command.tryParseWith env [ "--from"; "5" ] cmd with
    | Error(Custom _) -> ()
    | _ -> failwith "expected Custom"
