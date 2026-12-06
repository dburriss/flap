module Flap.Tests.ParseInputTests

open Xunit
open Flap
open Flap.Tests.FakePluginEnv

let private app =
    Command.create "app"
    |> Command.arg (Arg.create "n" |> Arg.short 'n' |> Arg.long "n" |> Arg.env "APP_N")
    |> Command.arg (Arg.create "rest" |> Arg.positional 1 |> Arg.numArgs 0 10)
    |> App.ofCommand
    |> App.responseFiles "@"

let private files (xs: (string * string) list) : string -> string option =
    let d = dict xs
    fun p -> match d.TryGetValue p with | true, v -> Some v | _ -> None

let private ok (r: Result<Matches, ParseError>) =
    match r with
    | Ok m -> m
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``defaults have nothing in them and the setters change one field each`` () =
    let d = ParseInput.defaults
    Assert.Equal(None, d.Env "APP_N")
    Assert.True(d.ReadFile.IsNone)
    Assert.Empty d.ConfigProblems
    let i =
        d
        |> ParseInput.withEnv (fun _ -> Some "e")
        |> ParseInput.withConfig (Config.ofList "f" [ "n", [ "c" ] ])
        |> ParseInput.withResponseFiles (files [])
        |> ParseInput.withConfigProblems [ "bad" ]
    Assert.Equal(Some "e", i.Env "x")
    Assert.Equal(Some [ "c" ], Config.tryFind "n" i.Config |> Option.map (fun e -> e.Values))
    Assert.True(i.ReadFile.IsSome)
    Assert.Equal<string list>([ "bad" ], i.ConfigProblems)

[<Fact>]
let ``tryParse and tryParseWith are tryParseIn with defaults and an environment`` () =
    let env = function "APP_N" -> Some "7" | _ -> None
    Assert.True((App.tryParseWith env [] app = App.tryParseIn (ParseInput.defaults |> ParseInput.withEnv env) [] app))
    Assert.True((App.tryParse [ "a" ] app = App.tryParseIn ParseInput.defaults [ "a" ] app))

[<Fact>]
let ``one input carries env, config and response files together`` () =
    let input =
        ParseInput.defaults
        |> ParseInput.withEnv (function "APP_N" -> Some "fromenv" | _ -> None)
        |> ParseInput.withResponseFiles (files [ "a", "x\ny" ])
    let m = App.tryParseIn input [ "@a" ] app |> ok
    Assert.Equal(Some "fromenv", Matches.tryString "n" m)
    Assert.Equal<string list>([ "x"; "y" ], Matches.getMany "rest" m)

[<Fact>]
let ``config problems are an error that names the problem, but never hide help or version`` () =
    let input = ParseInput.defaults |> ParseInput.withConfigProblems [ "cannot read config 'x.json'" ]
    match App.tryParseIn input [] app with
    | Error(Custom(msg, _, _) as e) ->
        Assert.Equal("cannot read config 'x.json'", msg)
        Assert.Equal(2, ParseError.exitCode e)
    | _ -> failwith "expected the config problem"
    match App.tryParseIn input [ "--help" ] app with
    | Error(DisplayHelp _) -> ()
    | _ -> failwith "expected help"

[<Fact>]
let ``the collect-all and partial parses honour the input too`` () =
    let input = ParseInput.defaults |> ParseInput.withResponseFiles (files [ "a", "--bogus" ])
    match App.tryParseAllIn input [ "@a" ] app with
    | Error [ UnknownArgument("--bogus", _, _, _) ] -> ()
    | other -> failwithf "unexpected %A" (other |> Result.map ignore)
    let m, errs = App.tryParsePartialIn (input |> ParseInput.withEnv (fun _ -> Some "v")) [ "@a" ] app
    Assert.Equal(1, errs.Length)
    Assert.Equal(Some "v", Matches.tryString "n" m)
    match App.tryParseAllIn (ParseInput.defaults |> ParseInput.withResponseFiles (files [])) [ "@missing" ] app with
    | Error [ ResponseFileError("missing", _, _) ] -> ()
    | _ -> failwith "expected a response file error"

[<Fact>]
let ``tryRunIn picks the handler with the same input`` () =
    let cmd = app |> App.map (Command.handler (fun _ -> 0))
    let input = ParseInput.defaults |> ParseInput.withResponseFiles (files [ "a", "-n\nq" ])
    match App.tryRunIn input [ "@a" ] cmd with
    | Ok inv -> Assert.Equal(Some "q", Matches.tryString "n" inv.Context.Leaf)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``parseIn uses the environment of the RunIo, not the input's`` () =
    let input = ParseInput.defaults |> ParseInput.withEnv (fun _ -> Some "fromInput")
    let r = parseEdge (function "APP_N" -> Some "fromIo" | _ -> None) false false input [] app
    match r.Result with
    | Ok m -> Assert.Equal(Some "fromIo", Matches.tryString "n" m)
    | Error c -> failwithf "exit %d" c

[<Fact>]
let ``parseIn ends with 0 for help and 2 for an error, drawing each for its stream`` () =
    let help = parseEdge (fun _ -> None) false false ParseInput.defaults [ "--help" ] app
    Assert.Equal(Error 0, help.Result)
    Assert.Contains("Usage: app", help.Out)
    Assert.Equal("", help.Err)
    let bad = parseEdge (fun _ -> None) false false ParseInput.defaults [ "-z" ] app
    Assert.Equal(Error 2, bad.Result)
    Assert.Equal("", bad.Out)
    Assert.StartsWith("error:", bad.Err)

[<Fact>]
let ``Plugins.runIn expands response files before choosing the plugin`` () =
    let f = Fake(Os.Linux, [])
    f.Plugin("/data/plugins/foo/app-foo", Ok(envelope "app" "foo" "Do foo"))
    let cmd =
        Command.create "app"
        |> App.ofCommand
        |> Plugins.enable (PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "/data/plugins")
        |> App.responseFiles "@"
    let io: RunIo =
        { Env = (fun _ -> None); Out = ignore; Err = ignore; OutTty = false; ErrTty = false
          OnInterrupt = (fun _ -> (fun () -> ())); Exit = ignore }
    let input = ParseInput.defaults |> ParseInput.withResponseFiles (files [ "w", "foo\n--now" ])
    Assert.Equal(0, Plugins.runIn f.Env io input [ "@w" ] cmd)
    let (path, args, _) = f.Executed |> Seq.exactlyOne
    Assert.Equal("/data/plugins/foo/app-foo", path)
    Assert.Equal<string list>([ "--now" ], args)
