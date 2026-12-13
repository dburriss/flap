module Flap.Tests.PluginAnyHostTests

open Xunit
open Flap
open Flap.Console
open Flap.Testing
open Flap.Tests.FakePluginEnv

// ---- The flag, read by the plugin: `PluginHost.peel` ----

let private pair (k: string) (v: string) = [ "--flap-contract"; k + "=" + v ]
let private none (_: string) : string option = None

[<Fact>]
let ``peel takes the leading run of contract pairs and answers FLAP_PLUGIN_ names from it`` () =
    let words, env = PluginHost.peel (pair "api" "1" @ pair "host" "app" @ pair "name" "foo" @ pair "host-bin" "/b/app" @ pair "theme" "winter" @ [ "deploy"; "prod" ]) none
    Assert.Equal<string list>([ "deploy"; "prod" ], words)
    Assert.Equal(Some "1", env "FLAP_PLUGIN_API")
    Assert.Equal(Some "app", env "FLAP_PLUGIN_HOST")
    Assert.Equal(Some "foo", env "FLAP_PLUGIN_NAME")
    Assert.Equal(Some "/b/app", env "FLAP_PLUGIN_HOST_BIN")
    Assert.Equal(Some "winter", env "FLAP_PLUGIN_THEME")

[<Fact>]
let ``peel splits at the first equals sign, so a value needs no encoding`` () =
    let _, env = PluginHost.peel (pair "host-bin" "/a=b/app") none
    Assert.Equal(Some "/a=b/app", env "FLAP_PLUGIN_HOST_BIN")

[<Fact>]
let ``peel ignores unknown keys and the last of a repeated key wins`` () =
    let words, env = PluginHost.peel (pair "color" "red" @ pair "host" "one" @ pair "host" "two" @ [ "x" ]) none
    Assert.Equal<string list>([ "x" ], words)
    Assert.Equal(Some "two", env "FLAP_PLUGIN_HOST")
    Assert.Equal(None, env "FLAP_PLUGIN_COLOR")

[<Fact>]
let ``peel leaves the flag alone after another word and without a key`` () =
    let late = [ "deploy" ] @ pair "host" "app"
    let words, env = PluginHost.peel late none
    Assert.Equal<string list>(late, words)
    Assert.Equal(None, env "FLAP_PLUGIN_HOST")
    let bare = [ "--flap-contract"; "host"; "x" ]
    Assert.Equal<string list>(bare, fst (PluginHost.peel bare none))

[<Fact>]
let ``with the flag, the process's own FLAP_PLUGIN_ variables are not seen; other names pass through`` () =
    let real (k: string) = match k with "FLAP_PLUGIN_HOST" -> Some "inherited" | "FLAP_PLUGIN_THEME" -> Some "inherited" | "HOME" -> Some "/h" | _ -> None
    let _, env = PluginHost.peel (pair "host" "app") real
    Assert.Equal(Some "app", env "FLAP_PLUGIN_HOST")
    Assert.Equal(None, env "FLAP_PLUGIN_THEME")
    Assert.Equal(Some "/h", env "HOME")

[<Fact>]
let ``without the flag, the environment is as it was, and no variable can claim the flag was given`` () =
    let real (k: string) = match k with "FLAP_PLUGIN_HOST" -> Some "app" | "FLAP_PLUGIN_VIA_FLAG" -> Some "1" | _ -> None
    let words, env = PluginHost.peel [ "deploy" ] real
    Assert.Equal<string list>([ "deploy" ], words)
    Assert.Equal(Some "app", env "FLAP_PLUGIN_HOST")
    Assert.Equal(None, env "FLAP_PLUGIN_VIA_FLAG")

[<Fact>]
let ``contractArgs writes the FLAP_PLUGIN_ variables as flags and skips the rest`` () =
    let args = PluginHost.contractArgs [ "FLAP_PLUGIN_HOST", "app"; "NO_COLOR", "1"; "FLAP_PLUGIN_HOST_BIN", "/b/app" ]
    Assert.Equal<string list>(pair "host" "app" @ pair "host-bin" "/b/app", args)

[<Fact>]
let ``tryReadAny reads a contract that came on the command line, and only that`` () =
    let _, env = PluginHost.peel (pair "api" "1" @ pair "host" "tool" @ pair "name" "foo") none
    Assert.Equal(Some { Host = "tool"; Name = "foo"; HostBin = None; Api = 1 }, PluginHost.tryReadAny "foo" env)
    Assert.Equal(None, PluginHost.tryReadAny "bar" env)
    let inherited (k: string) = match k with "FLAP_PLUGIN_API" -> Some "1" | "FLAP_PLUGIN_HOST" -> Some "tool" | "FLAP_PLUGIN_NAME" -> Some "foo" | _ -> None
    Assert.Equal(None, PluginHost.tryReadAny "foo" inherited)

// ---- A plugin of any host ----

let private deploy =
    Command.create "deploy"
    |> Command.about "Deploy now"
    |> Command.arg (Arg.create "target" |> Arg.positional 1 |> Arg.required |> Arg.help "Where to")

let private anyFoo =
    Command.create "foo"
    |> Command.about "Deploy things"
    |> Command.version "0.3.1"
    |> Command.arg (Arg.create "region" |> Arg.long "region" |> Arg.required |> Arg.help "Region")
    |> Command.subcommand deploy
    |> Command.subcommandRequired
    |> App.ofCommand
    |> App.pluginAnyHost

let private under (host: string) = pair "api" "1" @ pair "host" host @ pair "name" "foo"

[<Fact>]
let ``the same plugin says app foo under one host and tool foo under another`` () =
    for host in [ "app"; "tool" ] do
        let r = Cli.run Cli.defaults (under host @ [ "--region"; "eu" ]) anyFoo
        Assert.Equal(2, r.ExitCode)
        Assert.Contains("Usage: " + host + " foo ", r.Stderr)
        let h = Cli.run Cli.defaults (under host @ [ "--help" ]) anyFoo
        Assert.Contains("Usage: " + host + " foo ", h.Stdout)
        Assert.DoesNotContain("flap-contract", h.Stdout)
        let v = Cli.run Cli.defaults (under host @ [ "--version" ]) anyFoo
        Assert.Contains(host + " foo 0.3.1", v.Stdout)

[<Fact>]
let ``without the flag it is a standalone program, whatever the environment says`` () =
    let inherited = [ "FLAP_PLUGIN_HOST", "app"; "FLAP_PLUGIN_NAME", "foo"; "FLAP_PLUGIN_API", "1" ]
    for env in [ []; inherited; ("FLAP_PLUGIN_VIA_FLAG", "1") :: inherited ] do
        let r = Cli.run (Cli.defaults |> Cli.withEnv env) [ "--help" ] anyFoo
        Assert.Contains("Usage: foo ", r.Stdout)
        Assert.DoesNotContain("app foo", r.Stdout)

[<Fact>]
let ``the flag wins over inherited variables, and a flag for another plugin does not apply`` () =
    let inherited = Cli.defaults |> Cli.withEnv [ "FLAP_PLUGIN_HOST", "other"; "FLAP_PLUGIN_NAME", "foo"; "FLAP_PLUGIN_API", "1" ]
    let r = Cli.run inherited (under "app" @ [ "--help" ]) anyFoo
    Assert.Contains("Usage: app foo ", r.Stdout)
    let elsewhere = Cli.run Cli.defaults (pair "api" "1" @ pair "host" "app" @ pair "name" "bar" @ [ "--help" ]) anyFoo
    Assert.Contains("Usage: foo ", elsewhere.Stdout)
    Assert.DoesNotContain("app foo", elsewhere.Stdout)

[<Fact>]
let ``a plugin with a declared host also accepts the contract on the command line`` () =
    let declared = anyFoo |> App.pluginWith (PluginOptions.forHost "app")
    let r = Cli.run Cli.defaults (under "app" @ [ "--help" ]) declared
    Assert.Contains("Usage: app foo ", r.Stdout)
    let other = Cli.run Cli.defaults (under "tool" @ [ "--help" ]) declared
    Assert.Contains("Usage: foo ", other.Stdout)

[<Fact>]
let ``the host's theme comes from the flag`` () =
    let coloured = Cli.withColour Colour16 Cli.defaults
    let winter = Theme.tryFind "winter" |> Option.get
    let viaFlag = (Cli.run coloured (under "app" @ pair "theme" "winter" @ [ "--help" ]) anyFoo).Stdout
    let own = (Cli.run coloured (under "app" @ [ "--help" ]) anyFoo).Stdout
    let direct = (Cli.run coloured (under "app" @ [ "--help" ]) (anyFoo |> App.theme winter)).Stdout
    Assert.NotEqual<string>(own, viaFlag)
    Assert.Equal<string>(direct, viaFlag)

[<Fact>]
let ``a handler reads the contract with Context.pluginHost`` () =
    let seen = ref None
    let cmd =
        Command.create "foo"
        |> Command.handler (fun ctx -> seen.Value <- Some(Context.pluginHost ctx); 0)
        |> App.ofCommand
        |> App.pluginAnyHost
    let r = Cli.run Cli.defaults (under "tool" @ pair "host-bin" "/b/tool") cmd
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(Some(Some { Host = "tool"; Name = "foo"; HostBin = Some "/b/tool"; Api = 1 }), seen.Value)
    let alone = Cli.run Cli.defaults [] cmd
    Assert.Equal(0, alone.ExitCode)
    Assert.Equal(Some None, seen.Value)

[<Fact>]
let ``the describe output says any host and that it reads the flag`` () =
    match App.tryParse [ "--flap-describe" ] anyFoo with
    | Error(DisplayOutput json) ->
        Assert.Contains("\"host\": \"*\"", json)
        Assert.Contains("\"contractFlag\": true", json)
        let info = Plugin.ofEnvelope json |> Result.defaultWith failwith
        Assert.Equal("*", info.Host)
        Assert.True info.ContractFlag
    | _ -> failwith "expected DisplayOutput"

[<Fact>]
let ``an envelope without contractFlag reads as a plugin that does not take the flag`` () =
    let old = withoutContractFlag (envelope "app" "foo" "Do foo")
    Assert.False((Plugin.ofEnvelope old |> Result.defaultWith failwith).ContractFlag)

[<Fact>]
let ``check rejects anyHost together with a declared host`` () =
    let both = anyFoo |> App.pluginWith (PluginOptions.forHost "app" >> PluginOptions.anyHost)
    Assert.NotEmpty(App.check both)
    Assert.Contains("use one or the other", String.concat "; " (App.check both))
    Assert.Empty(App.check anyFoo)

// ---- The host side ----

let private opts = PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "/data/plugins"
let private foo = "/data/plugins/foo/app-foo"

let private root =
    Command.create "app"
    |> Command.subcommand (Command.create "build" |> Command.handler (fun _ -> 0))
    |> App.ofCommand
    |> Plugins.enable opts

// A fake with plugin `foo` described as `answer`, and the describe cache primed as a help listing does (the
// cache needs a home folder).
let private described (answer: string) =
    let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
    f.Plugin(foo, Ok answer)
    Plugins.discoverWith f.Env opts |> ignore
    f.Captured.Clear()
    f

[<Fact>]
let ``a host accepts a plugin that says it is for any host`` () =
    let answer = match App.tryParse [ "--flap-describe" ] (anyFoo |> App.map (fun c -> { c with Name = "foo" })) with Error(DisplayOutput t) -> t | _ -> failwith "no envelope"
    let f = Fake(Os.Linux, [])
    f.Plugin(foo, Ok answer)
    let info = Plugins.discoverWith f.Env opts |> List.exactlyOne
    Assert.Equal("*", info.Description.Value.Host)

[<Fact>]
let ``a host starts a plugin that took the flag with the contract on the command line and no FLAP_PLUGIN_ variables`` () =
    let f = described (envelope "app" "foo" "Do foo")
    let r = runPlugins f.Env [] [ "foo"; "deploy"; "prod" ] root
    Assert.Equal(0, r.ExitCode)
    let (path, args, vars) = f.Executed |> Seq.exactlyOne
    Assert.Equal(foo, path)
    Assert.Equal<string list>(pair "api" "1" @ pair "host" "app" @ pair "name" "foo" @ pair "host-bin" "/usr/bin/app" @ pair "theme" "default" @ [ "deploy"; "prod" ], args)
    Assert.DoesNotContain(vars, fun (k, _) -> k.StartsWith "FLAP_PLUGIN_")
    Assert.Empty f.Captured // running asked nothing

[<Fact>]
let ``a plugin that took the flag reads it back as app foo`` () =
    let f = described (envelope "app" "foo" "Do foo")
    runPlugins f.Env [] [ "foo"; "deploy"; "prod" ] root |> ignore
    let (_, args, _) = f.Executed |> Seq.exactlyOne
    let words, env = PluginHost.peel args none
    Assert.Equal<string list>([ "deploy"; "prod" ], words)
    Assert.Equal(Some { Host = "app"; Name = "foo"; HostBin = Some "/usr/bin/app"; Api = 1 }, PluginHost.tryRead "app" "foo" env)

[<Fact>]
let ``a plugin that did not say contractFlag gets the variables and its own arguments`` () =
    let f = described (withoutContractFlag (envelope "app" "foo" "Do foo"))
    runPlugins f.Env [] [ "foo"; "deploy"; "prod" ] root |> ignore
    let (_, args, vars) = f.Executed |> Seq.exactlyOne
    Assert.Equal<string list>([ "deploy"; "prod" ], args)
    Assert.Contains(("FLAP_PLUGIN_NAME", "foo"), vars)
    Assert.Contains(("FLAP_PLUGIN_HOST", "app"), vars)

[<Fact>]
let ``a plugin that is not described yet gets the variables, and running does not describe it`` () =
    let f = Fake(Os.Linux, [])
    f.Plugin(foo, Ok(envelope "app" "foo" "Do foo"))
    runPlugins f.Env [] [ "foo"; "deploy"; "prod" ] root |> ignore
    let (_, args, vars) = f.Executed |> Seq.exactlyOne
    Assert.Equal<string list>([ "deploy"; "prod" ], args)
    Assert.Contains(("FLAP_PLUGIN_NAME", "foo"), vars)
    Assert.Empty f.Captured

[<Fact>]
let ``a script plugin stays on variables even when it says contractFlag`` () =
    let f = Fake(Os.Windows, [ "PATH", "C:\\bin"; "LOCALAPPDATA", "C:\\data" ])
    f.Plugin("C:\\bin\\app-bar.cmd", Ok(envelope "app" "bar" "Do bar"))
    let o = PluginHostOptions.create "app" |> PluginHostOptions.noManagedDirectory |> PluginHostOptions.searchPath |> PluginHostOptions.windowsScripts
    let app = Command.create "app" |> App.ofCommand |> Plugins.enable o
    let script = Plugins.discoverWith f.Env o |> List.exactlyOne
    Assert.True script.Script
    Assert.True script.Description.Value.ContractFlag
    runPlugins f.Env [] [ "bar"; "x" ] app |> ignore
    let (_, line, vars) = f.Executed |> Seq.exactlyOne
    Assert.DoesNotContain("flap-contract", String.concat " " line)
    Assert.Contains(("FLAP_PLUGIN_NAME", "bar"), vars)

[<Fact>]
let ``colour variables stay in the environment for a plugin that took the flag`` () =
    let f = described (envelope "app" "foo" "Do foo")
    let app = root |> App.colour ColourChoice.Never
    runPlugins f.Env [] [ "foo" ] app |> ignore
    let (_, args, vars) = f.Executed |> Seq.exactlyOne
    Assert.Contains(("NO_COLOR", "1"), vars)
    Assert.DoesNotContain("NO_COLOR", String.concat " " args)

[<Fact>]
let ``a child of a plugin that took the flag inherits nothing`` () =
    // What the plugin's own process environment holds is what the host set: no FLAP_PLUGIN_* names.
    let f = described (envelope "app" "foo" "Do foo")
    runPlugins f.Env [ "FLAP_PLUGIN_HOST", "outer"; "FLAP_PLUGIN_NAME", "x" ] [ "foo" ] root |> ignore
    let (_, _, vars) = f.Executed |> Seq.exactlyOne
    Assert.Empty(vars |> List.filter (fun (k, _) -> k.StartsWith "FLAP_PLUGIN_"))

[<Fact>]
let ``the plugin is asked for completions with the contract on the command line`` () =
    let f = described (envelope "app" "foo" "Do foo")
    f.Completes(foo, Ok "--prod\n")
    let io: RunIo =
        { Env = fun k -> if k = "APP_COMPLETE" then Some "bash" else None
          Out = ignore
          Err = ignore
          OutTty = false
          ErrTty = false
          OnInterrupt = fun _ -> ignore
          Exit = ignore }
    Plugins.runWith f.Env io [ "foo"; "--pro" ] root |> ignore
    let (_, args, _) = f.Captured |> Seq.filter (fun (_, a, _) -> a |> List.contains "--pro") |> Seq.exactlyOne
    let words, env = PluginHost.peel args none
    Assert.Equal<string list>([ "--pro" ], words)
    Assert.Equal(Some "app", env "FLAP_PLUGIN_HOST")
    Assert.DoesNotContain(f.CapturedVars |> Seq.last, fun (k, _) -> k.StartsWith "FLAP_PLUGIN_")
