module Flap.Tests.PluginsCompletionTests

open Xunit
open Flap
open Flap.Tests.FakePluginEnv

let private foo = "/data/plugins/foo/app-foo"
let private opts = PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "/data/plugins"

let private root (o: PluginHostOptions) =
    Command.create "app"
    |> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.flag |> Arg.global')
    |> Command.subcommand (Command.create "build" |> Command.handler (fun _ -> 0))
    |> Command.subcommand (Command.create "remote" |> Command.subcommand (Command.create "add" |> Command.handler (fun _ -> 0)))
    |> App.ofCommand
    |> Plugins.enable o

// `app <argv>` as a completion request for `shell`: the exit code and what was printed.
let private complete (env: PluginEnv) (o: PluginHostOptions) (argv: string list) =
    let out = System.Text.StringBuilder()
    let err = System.Text.StringBuilder()
    let io: RunIo =
        { Env = fun k -> if k = "APP_COMPLETE" then Some "bash" else None
          Out = fun s -> out.Append s |> ignore
          Err = fun s -> err.Append s |> ignore
          OutTty = false
          ErrTty = false
          OnInterrupt = fun _ -> ignore
          Exit = ignore }
    let code = Plugins.runWith env io argv (root o)
    code, out.ToString(), err.ToString()

// A fake with described plugin `foo` that answers completions with `answer`.
let private fake (answer: Result<string, string>) =
    let f = Fake(Os.Linux, [])
    f.Plugin(foo, Ok(envelope "app" "foo" "Do foo"))
    f.Completes(foo, answer)
    f

// What a plugin that reads `--flap-contract` sees: the words left, and the contract's lookup.
let private peeled (args: string list) = PluginHost.peel args (fun _ -> None)

let private asked (f: Fake) =
    f.Captured
    |> Seq.mapi (fun i (p, a, t) -> p, a, t, f.CapturedVars.[i])
    |> Seq.filter (fun (_, _, _, v) -> v |> List.exists (fun (k, _) -> k.EndsWith "_COMPLETE"))
    |> List.ofSeq

[<Fact>]
let ``words inside a plugin are completed by the plugin and its answer is returned unchanged`` () =
    let f = fake (Ok "--prod\n--profile\n")
    let code, out, err = complete f.Env opts [ "foo"; "--pro" ]
    Assert.Equal(0, code)
    Assert.Equal("--prod\n--profile\n", out)
    Assert.Equal("", err)
    Assert.Empty f.Executed
    let (program, args, timeout, vars) = asked f |> List.exactlyOne
    Assert.Equal(foo, program)
    // The plugin described itself with `contractFlag`, so the contract is on its command line, not in variables.
    let words, contract = peeled args
    Assert.Equal<string list>([ "--pro" ], words)
    Assert.Equal(System.TimeSpan.FromSeconds 2., timeout)
    Assert.Contains(("FOO_COMPLETE", "bash"), vars)
    Assert.Equal(Some "foo", contract "FLAP_PLUGIN_NAME")
    Assert.Equal(Some "app", contract "FLAP_PLUGIN_HOST")
    Assert.DoesNotContain(vars, fun (k, _) -> k.StartsWith "FLAP_PLUGIN_")

[<Fact>]
let ``a plugin that did not say contractFlag gets the contract in variables`` () =
    let f = Fake(Os.Linux, [])
    f.Plugin(foo, Ok(withoutContractFlag (envelope "app" "foo" "Do foo")))
    f.Completes(foo, Ok "--prod\n")
    complete f.Env opts [ "foo"; "--pro" ] |> ignore
    let (_, args, _, vars) = asked f |> List.exactlyOne
    Assert.Equal<string list>([ "--pro" ], args)
    Assert.Contains(("FLAP_PLUGIN_NAME", "foo"), vars)
    Assert.Contains(("FLAP_PLUGIN_HOST", "app"), vars)

[<Fact>]
let ``the plugin gets the words after its name, the empty word being completed included`` () =
    let f = fake (Ok "deploy\n")
    complete f.Env opts [ "foo"; "deploy"; "--now"; "" ] |> ignore
    let (_, args, _, _) = asked f |> List.exactlyOne
    Assert.Equal<string list>([ "deploy"; "--now"; "" ], fst (peeled args))

[<Fact>]
let ``the plugin is asked when it is the word right before the cursor`` () =
    let f = fake (Ok "deploy\n")
    let _, out, _ = complete f.Env opts [ "foo"; "" ]
    Assert.Equal("deploy\n", out)

[<Fact>]
let ``a global option of the host before the plugin name is skipped`` () =
    let f = fake (Ok "--prod\n")
    let _, out, _ = complete f.Env opts [ "--verbose"; "foo"; "--pro" ]
    Assert.Equal("--prod\n", out)
    let (_, args, _, _) = asked f |> List.exactlyOne
    Assert.Equal<string list>([ "--pro" ], fst (peeled args))

[<Fact>]
let ``the variable is named after the root command the plugin described`` () =
    let f = Fake(Os.Linux, [])
    f.Plugin(foo, Ok(envelope "app" "deploy-tool" "Do foo"))
    f.Completes(foo, Ok "x\n")
    complete f.Env opts [ "foo"; "" ] |> ignore
    let (_, _, _, vars) = asked f |> List.exactlyOne
    Assert.Contains(("DEPLOY_TOOL_COMPLETE", "bash"), vars)

[<Fact>]
let ``the shell the request names is passed on`` () =
    let f = fake (Ok "x\tabout\n")
    let io: RunIo =
        { Env = fun k -> if k = "APP_COMPLETE" then Some "zsh" else None
          Out = ignore
          Err = ignore
          OutTty = false
          ErrTty = false
          OnInterrupt = fun _ -> ignore
          Exit = ignore }
    Plugins.runWith f.Env io [ "foo"; "" ] (root opts) |> ignore
    let (_, _, _, vars) = asked f |> List.exactlyOne
    Assert.Contains(("FOO_COMPLETE", "zsh"), vars)

// ---------------------------------------------------------------- falling back to the static description

[<Fact>]
let ``a plugin that exits non-zero is completed from its description`` () =
    let f = fake (Error "exited with code 2")
    let code, out, err = complete f.Env opts [ "foo"; "" ]
    Assert.Equal(0, code)
    Assert.Contains("deploy", out)
    Assert.Equal("", err)

[<Fact>]
let ``a plugin that prints nothing is completed from its description`` () =
    let f = fake (Ok "  \n")
    let _, out, _ = complete f.Env opts [ "foo"; "" ]
    Assert.Contains("deploy", out)

[<Fact>]
let ``a plugin that times out falls back and nothing is printed to stderr`` () =
    let f = fake (Error "no answer within 2000 ms")
    let code, out, err = complete f.Env opts [ "foo"; "d" ]
    Assert.Equal(0, code)
    Assert.Equal("deploy\n", out)
    Assert.Equal("", err)

[<Fact>]
let ``a plugin that did not describe itself is never asked, it would just run`` () =
    let f = Fake(Os.Linux, [])
    f.Plugin(foo, Error "not json")
    f.Completes(foo, Ok "surprise\n")
    let code, out, _ = complete f.Env opts [ "foo"; "" ]
    Assert.Equal(0, code)
    Assert.DoesNotContain("surprise", out)
    Assert.Empty(asked f)
    Assert.Empty f.Executed

// ---------------------------------------------------------------- when the plugin is not asked

[<Fact>]
let ``completing the plugin name itself is static`` () =
    let f = fake (Ok "surprise\n")
    let _, out, _ = complete f.Env opts [ "fo" ]
    Assert.Contains("foo", out)
    Assert.Empty(asked f)

[<Fact>]
let ``a built-in command is completed statically without scanning`` () =
    let f = fake (Ok "surprise\n")
    let _, out, _ = complete f.Env opts [ "remote"; "" ]
    Assert.Contains("add", out)
    Assert.Empty(asked f)
    Assert.Empty f.Captured

[<Fact>]
let ``plugins turned off by the end user are not asked`` () =
    let f = fake (Ok "surprise\n")
    f.Vars.["APP_NO_PLUGINS"] <- "1"
    let o = opts |> PluginHostOptions.disableEnv "APP_NO_PLUGINS"
    let _, out, _ = complete f.Env o [ "foo"; "" ]
    Assert.DoesNotContain("surprise", out)
    Assert.Empty(asked f)

[<Fact>]
let ``without a completion request nothing changes`` () =
    let f = fake (Ok "surprise\n")
    let io: RunIo =
        { Env = fun _ -> None
          Out = ignore
          Err = ignore
          OutTty = false
          ErrTty = false
          OnInterrupt = fun _ -> ignore
          Exit = ignore }
    Plugins.runWith f.Env io [ "foo"; "--pro" ] (root opts) |> ignore
    Assert.Empty(asked f)
    Assert.Equal(1, f.Executed.Count)

// ---------------------------------------------------------------- multi-word plugins and plugins under a built-in command

let private multi = opts |> PluginHostOptions.multiWord

[<Fact>]
let ``a multi-word plugin under a built-in command is completed by the plugin`` () =
    let f = Fake(Os.Linux, [])
    let path = "/data/plugins/remote-sync/app-remote-sync"
    f.Plugin(path, Ok(envelope "app" "sync" "Sync it"))
    f.Completes(path, Ok "--force\n")
    let _, out, _ = complete f.Env multi [ "remote"; "sync"; "--f" ]
    Assert.Equal("--force\n", out)
    let (program, args, _, vars) = asked f |> List.exactlyOne
    Assert.Equal(path, program)
    Assert.Equal<string list>([ "--f" ], fst (peeled args))
    Assert.Contains(("SYNC_COMPLETE", "bash"), vars)

[<Fact>]
let ``the longest multi-word plugin that matches is asked`` () =
    let f = Fake(Os.Linux, [])
    let short = "/data/plugins/box/app-box"
    let long = "/data/plugins/box-open/app-box-open"
    f.Plugin(short, Ok(envelope "app" "box" "Box"))
    f.Plugin(long, Ok(envelope "app" "open" "Open"))
    f.Completes(short, Ok "short\n")
    f.Completes(long, Ok "long\n")
    let _, out, _ = complete f.Env multi [ "box"; "open"; "" ]
    Assert.Equal("long\n", out)

[<Fact>]
let ``a plugin command word that is still being typed is completed statically`` () =
    let f = Fake(Os.Linux, [])
    let path = "/data/plugins/remote-sync/app-remote-sync"
    f.Plugin(path, Ok(envelope "app" "sync" "Sync it"))
    f.Completes(path, Ok "surprise\n")
    let _, out, _ = complete f.Env multi [ "remote"; "sy" ]
    Assert.Contains("sync", out)
    Assert.DoesNotContain("surprise", out)

// ---------------------------------------------------------------- script plugins

[<Fact>]
let ``a script plugin is asked through cmd.exe, and an unsafe word falls back`` () =
    let script = "C:\\data\\plugins\\foo\\app-foo.cmd"
    let f = Fake(Os.Windows, [])
    f.Plugin(script, Ok(envelope "app" "foo" "Do foo"))
    f.Completes(script, Ok "--prod\n")
    let o = PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "C:\\data\\plugins" |> PluginHostOptions.windowsScripts
    let _, out, _ = complete f.Env o [ "foo"; "--pro" ]
    Assert.Equal("--prod\n", out)
    let (program, args, _, _) = asked f |> List.exactlyOne
    Assert.Equal("cmd.exe", program)
    Assert.Equal<string list>([ "/d /s /c \"\"" + script + "\" \"--pro\"\"" ], args)
    let g = Fake(Os.Windows, [])
    g.Plugin(script, Ok(envelope "app" "foo" "Do foo"))
    g.Completes(script, Ok "surprise\n")
    let _, out2, err2 = complete g.Env o [ "foo"; "--a&b" ]
    Assert.DoesNotContain("surprise", out2)
    Assert.Equal("", err2)
    Assert.Empty(asked g)
