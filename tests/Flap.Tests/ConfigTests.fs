module Flap.Tests.ConfigTests

open Xunit
open Flap

let private noEnv (_: string) : string option = None
let private envOf (pairs: (string * string) list) (name: string) = pairs |> List.tryFind (fun (k, _) -> k = name) |> Option.map snd

let private file = "/home/d/.config/app/config.yaml"
let private cfg (pairs: (string * string list) list) = Config.ofList file pairs

let private parse (config: Config) argv (cmd: Command) =
    match App.tryParseIn (inputOf noEnv config) argv (App.ofCommand cmd) with
    | Ok m -> m
    | Error e -> failwith (ParseError.render e)

let private failApp (config: Config) argv (cmd: App) =
    match App.tryParseIn (inputOf noEnv config) argv cmd with
    | Ok _ -> failwith "expected an error"
    | Error e -> ParseError.render e

let private fail (config: Config) argv (cmd: Command) = failApp config argv (App.ofCommand cmd)

let private port = Arg.create "port" |> Arg.long "port" |> Arg.env "APP_PORT" |> Arg.defaultValue "1"
let private app = Command.create "app" |> Command.arg port

// --- precedence ---

[<Fact>]
let ``command line beats env beats config beats default`` () =
    let c = cfg [ "port", [ "3" ] ]
    let run env argv =
        match Command.tryParseIn (inputOf env c) argv app with
        | Ok m -> Matches.tryString "port" m, Matches.valueSource "port" m
        | Error e -> failwith (ParseError.render e)
    Assert.Equal((Some "9", Some CommandLine), run (envOf [ "APP_PORT", "2" ]) [ "--port"; "9" ])
    Assert.Equal((Some "2", Some EnvVar), run (envOf [ "APP_PORT", "2" ]) [])
    Assert.Equal((Some "3", Some(Config file)), run noEnv [])
    let m = parse Config.empty [] app
    Assert.Equal((Some "1", Some DefaultValue), (Matches.tryString "port" m, Matches.valueSource "port" m))

[<Fact>]
let ``without config the parse is unchanged`` () =
    let a = Command.tryParseWith noEnv [] app
    let b = Command.tryParseIn (inputOf noEnv Config.empty) [] app
    Assert.Equal(a, b)

[<Fact>]
let ``a config value satisfies a required arg`` () =
    let cmd = Command.create "app" |> Command.arg (Arg.create "name" |> Arg.long "name" |> Arg.required)
    Assert.Equal("x", Matches.getString "name" (parse (cfg [ "name", [ "x" ] ]) [] cmd))
    Assert.Contains("--name", fail Config.empty [] cmd)

[<Fact>]
let ``config counts as given for a conditional default`` () =
    let cmd =
        Command.create "app"
        |> Command.arg (Arg.create "mode" |> Arg.long "mode")
        |> Command.arg (Arg.create "level" |> Arg.long "level" |> Arg.defaultValueIf "mode" "fast" "9" |> Arg.defaultValue "1")
    Assert.Equal("9", Matches.getString "level" (parse (cfg [ "mode", [ "fast" ] ]) [] cmd))

// --- arg kinds ---

let private kinds =
    Command.create "app"
    |> Command.arg (Arg.create "debug" |> Arg.long "debug" |> Arg.action SetTrue)
    |> Command.arg (Arg.create "quiet" |> Arg.long "quiet" |> Arg.action SetFalse)
    |> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.action Count)
    |> Command.arg (Arg.create "tag" |> Arg.long "tag" |> Arg.action Append)
    |> Command.arg (Arg.create "dir" |> Arg.long "dir" |> Arg.numArgs 1 3)
    |> Command.arg (Arg.create "color" |> Arg.long "color" |> Arg.action SetTrue |> Arg.negatable)
    |> Command.arg (Arg.create "n" |> Arg.long "n" |> Arg.parser Value.int)
    |> Command.arg (Arg.create "fmt" |> Arg.long "fmt" |> Arg.possibleValues [ "json"; "yaml" ] |> Arg.ignoreCase)
    |> Command.arg (Arg.create "csv" |> Arg.long "csv" |> Arg.delimiter ',')

[<Fact>]
let ``flags read booleans from config`` () =
    let m = parse (cfg [ "debug", [ "true" ]; "color", [ "false" ] ]) [] kinds
    Assert.True(Matches.flag "debug" m)
    Assert.False(Matches.flag "color" m)
    Assert.Equal(Some(Config file), Matches.valueSource "color" m)

[<Fact>]
let ``a false SetTrue flag stays false and command line overrides it`` () =
    let m = parse (cfg [ "debug", [ "false" ] ]) [ "--debug" ] kinds
    Assert.True(Matches.flag "debug" m)
    Assert.Equal(Some CommandLine, Matches.valueSource "debug" m)

[<Fact>]
let ``SetFalse follows the env rule`` () =
    Assert.Equal(Some "false", Matches.tryString "quiet" (parse (cfg [ "quiet", [ "true" ] ]) [] kinds))
    Assert.False(Matches.contains "quiet" (parse (cfg [ "quiet", [ "false" ] ]) [] kinds))

[<Fact>]
let ``a count reads a number`` () =
    Assert.Equal(Some "3", Matches.tryString "verbose" (parse (cfg [ "verbose", [ "3" ] ]) [] kinds))
    let withShort = kinds |> Command.arg (Arg.create "loud" |> Arg.short 'l' |> Arg.action Count)
    Assert.Equal(Some "1", Matches.tryString "loud" (parse (cfg [ "loud", [ "3" ] ]) [ "-l" ] withShort))

[<Fact>]
let ``append and multi-value args take lists`` () =
    let m = parse (cfg [ "tag", [ "a"; "b" ]; "dir", [ "x"; "y" ] ]) [] kinds
    Assert.Equal<string list>([ "a"; "b" ], Matches.getMany "tag" m)
    Assert.Equal<string list>([ "x"; "y" ], Matches.getMany "dir" m)

[<Fact>]
let ``the command line replaces a config list instead of merging it`` () =
    let m = parse (cfg [ "tag", [ "a"; "b" ] ]) [ "--tag"; "z" ] kinds
    Assert.Equal<string list>([ "z" ], Matches.getMany "tag" m)

[<Fact>]
let ``a scalar is a one element list and a delimiter splits`` () =
    Assert.Equal<string list>([ "a" ], Matches.getMany "tag" (parse (cfg [ "tag", [ "a" ] ]) [] kinds))
    Assert.Equal<string list>([ "p"; "q" ], Matches.getMany "csv" (parse (cfg [ "csv", [ "p,q" ] ]) [] kinds))

[<Fact>]
let ``a list for a single value arg is an error naming the origin and key`` () =
    let msg = fail (cfg [ "n", [ "1"; "2" ] ]) [] kinds
    Assert.Contains("expected a single value", msg)
    Assert.Contains("from config " + file + " (key 'n')", msg)

[<Fact>]
let ``typed parsers check config values`` () =
    let msg = fail (cfg [ "n", [ "abc" ] ]) [] kinds
    Assert.Contains("invalid value 'abc' for '--n", msg)
    Assert.Contains("from config " + file + " (key 'n')", msg)

[<Fact>]
let ``possible values are checked and canonicalised with a suggestion`` () =
    Assert.Equal("json", Matches.getString "fmt" (parse (cfg [ "fmt", [ "JSON" ] ]) [] kinds))
    let msg = fail (cfg [ "fmt", [ "jsno" ] ]) [] kinds
    Assert.Contains("a similar value exists: 'json'", msg)

[<Fact>]
let ``bad boolean and count values name the key`` () =
    Assert.Contains("expected true or false", fail (cfg [ "debug", [ "maybe" ] ]) [] kinds)
    Assert.Contains("expected a number", fail (cfg [ "verbose", [ "x" ] ]) [] kinds)
    Assert.Contains("expected a single value", fail (cfg [ "debug", [ "true"; "false" ] ]) [] kinds)

// --- key mapping ---

let private tree =
    Command.create "app"
    |> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.action Count |> Arg.global')
    |> Command.arg (Arg.create "port" |> Arg.long "port" |> Arg.configKey "server.port")
    |> Command.subcommand (
        Command.create "remote"
        |> Command.subcommand (
            Command.create "add"
            |> Command.arg (Arg.create "url" |> Arg.long "url")
            |> Command.arg (Arg.create "name" |> Arg.positional 1 |> Arg.configKey "name")
            |> Command.arg (Arg.create "secret" |> Arg.long "secret" |> Arg.noConfig)
        )
    )

[<Fact>]
let ``a subcommand arg reads from its section`` () =
    let m = parse (cfg [ "remote.add.url", [ "u" ]; "url", [ "wrong" ] ]) [ "remote"; "add" ] tree
    let _, sub = m.Sub.Value
    let _, add = sub.Sub.Value
    Assert.Equal(Some "u", Matches.tryString "url" add)

[<Fact>]
let ``configKey is relative to the section and keys ignore case and underscore`` () =
    Assert.Equal(Some "80", Matches.tryString "port" (parse (cfg [ "Server.PORT", [ "80" ] ]) [] tree))
    let c = cfg [ "REMOTE_ADD_url", [ "x" ] ] // not a key: `_` is `-`, not `.`
    Assert.Equal(None, Matches.tryString "url" (parse c [] tree))

[<Fact>]
let ``a global is read from the nearest section up to the root`` () =
    let pick c =
        let m = parse c [ "remote"; "add" ] tree
        let _, sub = m.Sub.Value
        let _, add = sub.Sub.Value
        Matches.tryString "verbose" add
    Assert.Equal(Some "1", pick (cfg [ "verbose", [ "1" ] ]))
    Assert.Equal(Some "2", pick (cfg [ "verbose", [ "1" ]; "remote.verbose", [ "2" ] ]))
    Assert.Equal(Some "3", pick (cfg [ "verbose", [ "1" ]; "remote.add.verbose", [ "3" ] ]))

[<Fact>]
let ``positionals need an explicit key and noConfig is respected`` () =
    let c = cfg [ "remote.add.name", [ "origin" ]; "remote.add.secret", [ "s" ]; "remote.add.url", [ "u" ] ]
    let m = parse c [ "remote"; "add" ] tree
    let _, sub = m.Sub.Value
    let _, add = sub.Sub.Value
    Assert.Equal(Some "origin", Matches.tryString "name" add)
    Assert.False(Matches.contains "secret" add)

[<Fact>]
let ``help and version are never read from config`` () =
    let c = cfg [ "help", [ "true" ]; "version", [ "true" ] ]
    Assert.True((Command.tryParseIn (inputOf noEnv c) [] tree).IsOk)

// --- unknown keys ---

let private withKeys = cfg [ "server.prot", [ "1" ]; "verbose", [ "1" ] ]

[<Fact>]
let ``unknownKeys lists keys matching no arg`` () =
    Assert.Equal<(string * string) list>([ "server.prot", file ], Config.unknownKeys tree withKeys)

[<Fact>]
let ``unknown keys are ignored by default`` () =
    Assert.True((Command.tryParseIn (inputOf noEnv withKeys) [] tree).IsOk)

[<Fact>]
let ``Reject mode errors with the key, origin and a tip`` () =
    let cmd = tree |> App.ofCommand |> App.configUnknownKeys UnknownConfigKeys.Reject
    let msg = failApp withKeys [] cmd
    Assert.Contains("unknown key 'server.prot' in config " + file, msg)
    Assert.Contains("a similar key exists: 'server.port'", msg)
    Assert.Equal(2, (match App.tryParseIn (inputOf noEnv withKeys) [] cmd with Error e -> ParseError.exitCode e | Ok _ -> 0))

[<Fact>]
let ``Reject mode does not hide help and accepts a clean config`` () =
    let cmd = tree |> App.ofCommand |> App.configUnknownKeys UnknownConfigKeys.Reject
    match App.tryParseIn (inputOf noEnv withKeys) [ "--help" ] cmd with
    | Error(DisplayHelp _) -> ()
    | _ -> failwith "expected help"
    Assert.True((App.tryParseIn (inputOf noEnv (cfg [ "verbose", [ "1" ]; "remote.add.url", [ "u" ] ])) [] cmd).IsOk)

[<Fact>]
let ``Warn mode parses and prints a warning at the edge`` () =
    let cmd = tree |> App.ofCommand |> App.configUnknownKeys UnknownConfigKeys.Warn
    let r = parseEdge noEnv false false (ParseInput.defaults |> ParseInput.withConfig withKeys) [] cmd
    Assert.Equal(Some "1", Matches.tryString "verbose" (match r.Result with Ok m -> m | Error c -> failwith (string c)))
    Assert.Equal("warning: unknown key 'server.prot' in config " + file + "\n", r.Err)
    // the pure parse does not print
    Assert.True((App.tryParseIn (inputOf noEnv withKeys) [] cmd).IsOk)

// --- layering ---

[<Fact>]
let ``layer lets later sources win per key and replaces lists`` () =
    let a = Config.ofList "system" [ "port", [ "1" ]; "tag", [ "a"; "b" ]; "n", [ "7" ] ]
    let b = Config.ofList "project" [ "port", [ "2" ]; "tag", [ "c" ] ]
    let c = Config.layer [ a; b ]
    Assert.Equal(Some { Values = [ "2" ]; Origin = "project" }, Config.tryFind "port" c)
    Assert.Equal(Some { Values = [ "c" ]; Origin = "project" }, Config.tryFind "tag" c)
    Assert.Equal(Some { Values = [ "7" ]; Origin = "system" }, Config.tryFind "n" c)

[<Fact>]
let ``the source of each value is the layer it came from`` () =
    let layered = Config.layer [ Config.ofList "system" [ "n", [ "7" ] ]; Config.ofList "project" [ "port", [ "2" ] ] ]
    let m = parse layered [] (Command.create "app" |> Command.arg port |> Command.arg (Arg.create "n" |> Arg.long "n"))
    Assert.Equal(Some(Config "project"), Matches.valueSource "port" m)
    Assert.Equal(Some(Config "system"), Matches.valueSource "n" m)

// --- definition checks ---

[<Fact>]
let ``check reports two args with the same config key`` () =
    let cmd =
        Command.create "app"
        |> Command.arg (Arg.create "a" |> Arg.long "x")
        |> Command.arg (Arg.create "b" |> Arg.long "y" |> Arg.configKey "X")
    Assert.Contains(Command.check cmd, fun e -> e.Contains "same config key 'x'")

[<Fact>]
let ``check reports an empty config key`` () =
    let cmd = Command.create "app" |> Command.arg (Arg.create "a" |> Arg.long "x" |> Arg.configKey " ")
    Assert.Contains(Command.check cmd, fun e -> e.Contains "empty config key")
