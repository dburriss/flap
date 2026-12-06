module Flap.Tests.ConfigFilesTests

open System
open System.IO
open Xunit
open Flap

let private ok r =
    match r with
    | Ok c -> c
    | Error e -> failwith (ConfigError.render e)

let private err r =
    match r with
    | Ok _ -> failwith "expected an error"
    | Error(e: ConfigError) -> e

let private values key (c: Config) = Config.tryFind key c |> Option.map (fun e -> e.Values)

let private json = """{ "port": 8080, "debug": true, "ratio": 1.10, "name": "x", "nothing": null,
  "server": { "host": "h", "tls": { "on": false } }, "tags": ["a", "b", 3], "empty": [] }"""

let private yaml = """
port: 8080
debug: yes
ratio: 1.10
name: x
nothing: ~
server:
  host: h
  tls:
    on: false
tags:
  - a
  - b
  - 3
when: 2026-12-04
"""

[<Fact>]
let ``JSON sections become dotted keys and scalars keep their text`` () =
    let c = ok (ConfigFiles.parseJson "c.json" json)
    Assert.Equal(Some [ "8080" ], values "port" c)
    Assert.Equal(Some [ "true" ], values "debug" c)
    Assert.Equal(Some [ "1.10" ], values "ratio" c)
    Assert.Equal(Some [ "h" ], values "server.host" c)
    Assert.Equal(Some [ "false" ], values "server.tls.on" c)
    Assert.Equal(Some [ "a"; "b"; "3" ], values "tags" c)
    Assert.Equal(Some [], values "empty" c)
    Assert.Equal(None, values "nothing" c)
    Assert.Equal("c.json", (Config.tryFind "port" c).Value.Origin)

[<Fact>]
let ``YAML gives the same keys`` () =
    let c = ok (ConfigFiles.parseYaml "c.yaml" yaml)
    Assert.Equal(Some [ "8080" ], values "port" c)
    Assert.Equal(Some [ "1.10" ], values "ratio" c)
    Assert.Equal(Some [ "h" ], values "server.host" c)
    Assert.Equal(Some [ "false" ], values "server.tls.on" c)
    Assert.Equal(Some [ "a"; "b"; "3" ], values "tags" c)
    Assert.Equal(None, values "nothing" c)
    Assert.Equal(Some [ "2026-12-04" ], (values "when" c |> Option.map (List.map (fun s -> s.Substring(0, 10)))))

[<Fact>]
let ``keys are normalised so max_retries matches max-retries`` () =
    let c = ok (ConfigFiles.parseYaml "c.yaml" "Max_Retries: 3\n")
    Assert.Equal(Some [ "3" ], values "max-retries" c)

[<Fact>]
let ``an empty YAML file is an empty config`` () =
    Assert.True(Config.isEmpty (ok (ConfigFiles.parseYaml "c.yaml" "")))
    Assert.True(Config.isEmpty (ok (ConfigFiles.parseYaml "c.yaml" "# only a comment\n")))
    Assert.True(Config.isEmpty (ok (ConfigFiles.parseJson "c.json" "{}")))

[<Fact>]
let ``malformed JSON names the file, line and column`` () =
    let e = err (ConfigFiles.parseJson "bad.json" "{\n  \"a\": }")
    Assert.Equal("bad.json", e.Origin)
    Assert.Equal(Some 2, e.Line)
    Assert.Equal(Some 8, e.Column)
    Assert.StartsWith("cannot read config file bad.json (line 2, column 8): ", ConfigError.render e)

[<Fact>]
let ``malformed YAML names the file and a position`` () =
    let e = err (ConfigFiles.parseYaml "bad.yaml" "a: 1\n  b: 2\n")
    Assert.Equal("bad.yaml", e.Origin)
    Assert.True(e.Line.IsSome)
    Assert.DoesNotContain("\n", e.Message)
    Assert.DoesNotContain(" at line ", e.Message)
    Assert.Contains("bad.yaml", ConfigError.render e)
    let e2 = err (ConfigFiles.parseYaml "bad.yaml" "a: [1, 2\n")
    Assert.Equal("bad.yaml", e2.Origin)

[<Fact>]
let ``the top level must be a mapping`` () =
    Assert.Contains("top level", (err (ConfigFiles.parseJson "c.json" "[1, 2]")).Message)
    Assert.Contains("top level", (err (ConfigFiles.parseYaml "c.yaml" "- a\n- b\n")).Message)
    Assert.Contains("top level", (err (ConfigFiles.parseJson "c.json" "3")).Message)

[<Fact>]
let ``a list of mappings is an error naming the key`` () =
    let e = err (ConfigFiles.parseJson "c.json" """{ "remotes": [ { "url": "x" } ] }""")
    Assert.Contains("key 'remotes'", e.Message)
    let e2 = err (ConfigFiles.parseYaml "c.yaml" "a:\n  b:\n    - [1, 2]\n")
    Assert.Contains("key 'a.b'", e2.Message)

[<Fact>]
let ``parse picks the format by extension`` () =
    Assert.Equal(Some [ "1" ], values "a" (ok (ConfigFiles.parse "x.JSON" """{"a":1}""")))
    Assert.Equal(Some [ "1" ], values "a" (ok (ConfigFiles.parse "x.yml" "a: 1")))
    Assert.Contains("unsupported config file type '.toml'", (err (ConfigFiles.parse "x.toml" "a = 1")).Message)

// --- files and search ---

let private withDir (f: string -> unit) =
    let dir = Path.Combine(Path.GetTempPath(), "flap-config-" + Guid.NewGuid().ToString "N")
    Directory.CreateDirectory dir |> ignore
    try f dir finally Directory.Delete(dir, true)

[<Fact>]
let ``loadFile reads a file and reports a missing one`` () =
    withDir (fun dir ->
        let path = Path.Combine(dir, "c.yaml")
        File.WriteAllText(path, "port: 80\n")
        Assert.Equal(Some [ "80" ], values "port" (ok (ConfigFiles.loadFile path)))
        Assert.Equal(path, (Config.tryFind "port" (ok (ConfigFiles.loadFile path))).Value.Origin)
        let e = err (ConfigFiles.loadFile (Path.Combine(dir, "nope.yaml")))
        Assert.Equal("file not found", e.Message))

[<Fact>]
let ``load layers the files, the explicit one wins and a missing discovered file is skipped`` () =
    withDir (fun dir ->
        let p (name: string) (text: string) = let f = Path.Combine(dir, name) in File.WriteAllText(f, text); f
        let sys = p "sys.yaml" "port: 1\nname: sys\n"
        let usr = p "usr.json" """{ "port": 2, "tag": ["u"] }"""
        let exp = p "exp.yaml" "tag: [e1, e2]\n"
        let search =
            ConfigSearch.empty
            |> ConfigSearch.layer [ Path.Combine(dir, "none.yaml"); sys ]
            |> ConfigSearch.layer [ Path.Combine(dir, "missing.yaml") ]
            |> ConfigSearch.layer [ usr ]
        let c, problems = ConfigSearch.load (Some exp) search
        Assert.Empty problems
        Assert.Equal(Some [ "2" ], values "port" c)
        Assert.Equal(Some [ "sys" ], values "name" c)
        Assert.Equal(Some [ "e1"; "e2" ], values "tag" c)
        Assert.Equal(exp, (Config.tryFind "tag" c).Value.Origin)
        Assert.Equal(sys, (Config.tryFind "name" c).Value.Origin))

[<Fact>]
let ``load reports a missing explicit file and a malformed one`` () =
    withDir (fun dir ->
        let bad = Path.Combine(dir, "bad.json")
        File.WriteAllText(bad, "{")
        let _, p1 = ConfigSearch.load (Some(Path.Combine(dir, "gone.yaml"))) ConfigSearch.empty
        Assert.Equal(1, p1.Length)
        Assert.Contains("file not found", ConfigError.render p1.Head)
        let _, p2 = ConfigSearch.load None (ConfigSearch.empty |> ConfigSearch.layer [ bad ])
        Assert.Equal(bad, p2.Head.Origin))

[<Fact>]
let ``the default search is system, user, then project`` () =
    let env n = match n with "HOME" -> Some "/home/d" | "XDG_CONFIG_HOME" -> None | _ -> None
    let s = ConfigSearch.defaultWith env Os.Linux "myapp"
    Assert.Equal(3, s.Layers.Length)
    Assert.Equal<string list>([ "/etc/myapp/config.yaml"; "/etc/myapp/config.yml"; "/etc/myapp/config.json" ], s.Layers.[0])
    Assert.Equal("/home/d/.config/myapp/config.yaml", s.Layers.[1].Head)
    Assert.Equal<string list>([ ".myapp.yaml"; ".myapp.yml"; ".myapp.json" ], s.Layers.[2])
    Assert.Equal(Some "config", s.ExplicitArg)

// --- the edge with config loaded by the caller ---

let private cmd =
    Command.create "app"
    |> Command.arg Arg.configFile
    |> Command.arg (Arg.create "port" |> Arg.long "port" |> Arg.parser Value.int)
    |> App.ofCommand
    |> App.envPrefix "APP"

let private run argv env load =
    let config, problems = load (App.explicitConfigPath env (Some "config") argv cmd)
    let input = ParseInput.defaults |> ParseInput.withConfig config |> ParseInput.withConfigProblems (problems |> List.map ConfigError.render)
    let r = parseEdge env false false input argv cmd
    let m = match r.Result with Ok m -> m | Error _ -> Matches.empty "app"
    let code = match r.Result with Error c -> Some c | Ok _ -> None
    m, r.Out, r.Err, code

let private noEnv (_: string) : string option = None

[<Fact>]
let ``the explicit path comes from --config and from the env variable`` () =
    let seen = Collections.Generic.List<string option>()
    let load p = seen.Add p; Config.ofList "f" [ "port", [ "7" ] ], []
    let m, _, _, code = run [ "--config"; "a.yaml" ] noEnv load
    Assert.Equal(Some "7", Matches.tryString "port" m)
    Assert.Equal(None, code)
    run [] (fun n -> if n = "APP_CONFIG" then Some "env.yaml" else None) load |> ignore
    run [] noEnv load |> ignore
    Assert.Equal<string option list>([ Some "a.yaml"; Some "env.yaml"; None ], List.ofSeq seen)

[<Fact>]
let ``a file that cannot be read is an error naming it and exit 2`` () =
    let problem = { Origin = "./.app.yaml"; Message = "mapping values are not allowed here"; Line = Some 4; Column = Some 3 }
    let _, outs, errs, code = run [] noEnv (fun _ -> Config.empty, [ problem ])
    Assert.Equal(Some 2, code)
    Assert.Equal("", outs)
    Assert.Contains("error: cannot read config file ./.app.yaml (line 4, column 3): mapping values are not allowed here", errs)

[<Fact>]
let ``a broken config file does not stop help`` () =
    let problem = { Origin = "x.yaml"; Message = "bad"; Line = None; Column = None }
    let _, outs, _, code = run [ "--help" ] noEnv (fun _ -> Config.empty, [ problem ])
    Assert.Equal(Some 0, code)
    Assert.Contains("--config <FILE>", outs)
    Assert.Contains("[env: APP_CONFIG]", outs)

[<Fact>]
let ``a bad config value reports the file and key`` () =
    let _, _, errs, code = run [] noEnv (fun _ -> Config.ofList "/etc/app/config.yaml" [ "port", [ "abc" ] ], [])
    Assert.Equal(Some 2, code)
    Assert.Contains("from config /etc/app/config.yaml (key 'port')", errs)

[<Fact>]
let ``configFile is a valid global arg that is not read from config`` () =
    Assert.Empty(App.check cmd)
    let m, _, _, _ = run [] noEnv (fun _ -> Config.ofList "f" [ "config", [ "other.yaml" ] ], [])
    Assert.False(Matches.contains "config" m)
