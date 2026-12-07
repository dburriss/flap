module Flap.Tests.PluginsRunTests

open System
open System.Threading.Tasks
open Xunit
open Flap
open Flap.Tests.FakePluginEnv

let private opts = PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "/data/plugins"

let private root (o: PluginHostOptions) =
    Command.create "app"
    |> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.flag |> Arg.global')
    |> Command.subcommand (Command.create "build" |> Command.about "Build it" |> Command.handler (fun _ -> 0))
    |> App.ofCommand
    |> Plugins.enable o

type private Run =
    { Code: int
      Out: string
      Err: string
      Interrupts: int ref
      Exited: int list ref }

// Run through the fake environment; `during` is called while a plugin runs, with the interrupt handler subscribed.
let private run (env: PluginEnv) (vars: (string * string) list) (argv: string list) (cmd: App) : Run =
    let out = Text.StringBuilder()
    let err = Text.StringBuilder()
    let subscribed = ref 0
    let exited = ref []
    let io: RunIo =
        { Env = fun k -> vars |> List.tryFind (fun (n, _) -> n = k) |> Option.map snd
          Out = fun s -> out.Append s |> ignore
          Err = fun s -> err.Append s |> ignore
          OutTty = false
          ErrTty = false
          OnInterrupt =
            fun _ ->
                subscribed.Value <- subscribed.Value + 1
                fun () -> subscribed.Value <- subscribed.Value - 1
          Exit = fun c -> exited.Value <- c :: exited.Value }
    { Code = Plugins.runWith env io argv cmd
      Out = out.ToString()
      Err = err.ToString()
      Interrupts = subscribed
      Exited = exited }

let private fake () =
    let f = Fake(Os.Linux, [])
    f.Plugin("/data/plugins/foo/app-foo", Ok(envelope "app" "foo" "Do foo"))
    f

[<Fact>]
let ``an unknown word runs the plugin with the words after it and the contract set`` () =
    let f = fake ()
    f.ExitCode <- 3
    let r = run f.Env [] [ "foo"; "deploy"; "--now"; "x" ] (root opts)
    Assert.Equal(3, r.Code)
    let (path, args, vars) = f.Executed |> Seq.exactlyOne
    Assert.Equal("/data/plugins/foo/app-foo", path)
    Assert.Equal<string list>([ "deploy"; "--now"; "x" ], args)
    Assert.Equal<(string * string) list>(
        [ "FLAP_PLUGIN_API", "1"; "FLAP_PLUGIN_HOST", "app"; "FLAP_PLUGIN_NAME", "foo"; "FLAP_PLUGIN_HOST_BIN", "/usr/bin/app"; "FLAP_PLUGIN_THEME", "default" ],
        vars
    )
    Assert.Empty f.Captured // running needs no describe

[<Fact>]
let ``the host's own args before the plugin name are not forwarded`` () =
    let f = fake ()
    run f.Env [] [ "--verbose"; "foo"; "--verbose" ] (root opts) |> ignore
    let (_, args, _) = f.Executed |> Seq.exactlyOne
    Assert.Equal<string list>([ "--verbose" ], args)

[<Fact>]
let ``a built-in command reads nothing`` () =
    let f = fake ()
    let listed = ref 0
    let env = { f.Env with ListDir = fun d -> listed.Value <- listed.Value + 1; f.Env.ListDir d }
    let r = run env [] [ "build" ] (root opts)
    Assert.Equal(0, r.Code)
    Assert.Equal(0, listed.Value)
    Assert.Empty f.Executed

[<Fact>]
let ``no HostBin means no FLAP_PLUGIN_HOST_BIN`` () =
    let f = fake ()
    f.HostBin <- None
    run f.Env [] [ "foo" ] (root opts) |> ignore
    let (_, _, vars) = f.Executed |> Seq.exactlyOne
    Assert.False(vars |> List.exists (fun (k, _) -> k = "FLAP_PLUGIN_HOST_BIN"))

[<Fact>]
let ``an unknown word without a plugin is the usual error, with plugin names in the tip`` () =
    let f = fake ()
    let r = run f.Env [] [ "fooo" ] (root opts)
    Assert.Equal(2, r.Code)
    Assert.Contains("unrecognized subcommand 'fooo'", r.Err)
    Assert.Contains("foo", r.Err)
    Assert.Empty f.Executed

[<Fact>]
let ``help lists the plugin and asks it to describe itself`` () =
    let f = fake ()
    let r = run f.Env [] [ "--help" ] (root opts)
    Assert.Equal(0, r.Code)
    Assert.Contains("Do foo", r.Out)
    Assert.Equal(1, f.Captured.Count)

[<Fact>]
let ``a plugin that has gone is 127`` () =
    let f = fake ()
    // listed by scan (the first check), then gone at run time
    let calls = ref 0
    let env = { f.Env with IsExecutable = fun p -> calls.Value <- calls.Value + 1; calls.Value = 1 && f.Env.IsExecutable p }
    let r = run env [] [ "foo" ] (root opts)
    Assert.Equal(127, r.Code)
    Assert.Contains("is gone", r.Err)
    Assert.Empty f.Executed

[<Fact>]
let ``a plugin that cannot be started is 126`` () =
    let f = fake ()
    let env = { f.Env with Exec = fun _ _ _ -> failwith "bad interpreter" }
    let r = run env [] [ "foo" ] (root opts)
    Assert.Equal(126, r.Code)
    Assert.Contains("cannot run plugin 'foo'", r.Err)
    Assert.Contains("bad interpreter", r.Err)

[<Fact>]
let ``the end user can turn plugins off`` () =
    let f = fake ()
    f.Vars.["APP_NO_PLUGINS"] <- "1"
    let o = opts |> PluginHostOptions.disableEnv "APP_NO_PLUGINS"
    let r = run f.Env [] [ "foo" ] (root o)
    Assert.Equal(2, r.Code)
    Assert.Empty f.Executed

[<Fact>]
let ``multi-word runs the longest matching plugin`` () =
    let f = Fake(Os.Linux, [])
    f.Exe "/opt/app/app-remote"
    f.Exe "/opt/app/app-remote-sync"
    let o = PluginHostOptions.create "app" |> PluginHostOptions.noManagedDirectory |> PluginHostOptions.directory "/opt/app" |> PluginHostOptions.multiWord
    run f.Env [] [ "remote"; "sync"; "--all" ] (root o) |> ignore
    run f.Env [] [ "remote"; "other" ] (root o) |> ignore
    let runs = f.Executed |> Seq.toList
    let (p1, a1, v1) = runs.[0]
    Assert.Equal("/opt/app/app-remote-sync", p1)
    Assert.Equal<string list>([ "--all" ], a1)
    Assert.Contains(("FLAP_PLUGIN_NAME", "remote sync"), v1)
    let (p2, a2, _) = runs.[1]
    Assert.Equal("/opt/app/app-remote", p2)
    Assert.Equal<string list>([ "other" ], a2)

[<Fact>]
let ``the host's colour override and named theme reach the plugin`` () =
    let f = fake ()
    let cmd = root opts |> App.colour ColourChoice.Never |> App.theme Flap.Console.Theme.winter
    run f.Env [] [ "foo" ] cmd |> ignore
    let (_, _, vars) = f.Executed |> Seq.exactlyOne
    Assert.Contains(("NO_COLOR", "1"), vars)
    Assert.Contains(("FLAP_PLUGIN_THEME", Flap.Console.Theme.winter.Name), vars)

[<Fact>]
let ``colour Always forces and clears NO_COLOR, a custom theme is not passed`` () =
    let f = fake ()
    let custom = { Flap.Console.Theme.winter with Name = "mine" }
    let cmd = root opts |> App.colour ColourChoice.Always |> App.theme custom
    run f.Env [ "NO_COLOR", "1" ] [ "foo" ] cmd |> ignore
    let (_, _, vars) = f.Executed |> Seq.exactlyOne
    Assert.Contains(("CLICOLOR_FORCE", "1"), vars)
    Assert.Contains(("NO_COLOR", ""), vars)
    Assert.False(vars |> List.exists (fun (k, _) -> k = "FLAP_PLUGIN_THEME"))

[<Fact>]
let ``automatic colour sets nothing`` () =
    let f = fake ()
    run f.Env [] [ "foo" ] (root opts |> App.theme Flap.Console.Theme.plain) |> ignore
    let (_, _, vars) = f.Executed |> Seq.exactlyOne
    Assert.False(vars |> List.exists (fun (k, _) -> k = "NO_COLOR" || k = "CLICOLOR_FORCE"))

[<Fact>]
let ``the host ignores Ctrl+C while a synchronous plugin runs`` () =
    let f = fake ()
    let seen = ref -1
    let subscribed = ref 0
    let env =
        { f.Env with
            Exec = fun _ _ _ -> seen.Value <- subscribed.Value; 0 }
    let io: RunIo =
        { Env = fun _ -> None
          Out = ignore
          Err = ignore
          OutTty = false
          ErrTty = false
          OnInterrupt = fun _ -> subscribed.Value <- subscribed.Value + 1; fun () -> subscribed.Value <- subscribed.Value - 1
          Exit = ignore }
    Plugins.runWith env io [ "foo" ] (root opts) |> ignore
    Assert.Equal(1, seen.Value) // subscribed during the run
    Assert.Equal(0, subscribed.Value) // and released after it

[<Fact>]
let ``runTaskWith waits on ExecTask and the second Ctrl+C does not leave`` () =
    let f = fake ()
    let exited = ref []
    let handlers = ref []
    let io: RunIo =
        { Env = fun _ -> None
          Out = ignore
          Err = ignore
          OutTty = false
          ErrTty = false
          OnInterrupt = fun h -> handlers.Value <- h :: handlers.Value; ignore
          Exit = fun c -> exited.Value <- c :: exited.Value }
    let env =
        { f.Env with
            ExecTask =
                Some(fun _ _ _ ->
                    task {
                        // two presses while the plugin runs
                        for h in handlers.Value do
                            h ()
                            h ()
                        return 7
                    }) }
    let code = (Plugins.runTaskWith env io [ "foo" ] (root opts)).GetAwaiter().GetResult()
    Assert.Equal(7, code)
    Assert.Empty exited.Value
    Assert.Empty f.Executed // Exec was not used

[<Fact>]
let ``runTaskWith falls back to Exec without ExecTask`` () =
    let f = fake ()
    f.ExitCode <- 4
    let io: RunIo =
        { Env = fun _ -> None
          Out = ignore
          Err = ignore
          OutTty = false
          ErrTty = false
          OnInterrupt = fun _ -> ignore
          Exit = ignore }
    let code = (Plugins.runTaskWith f.Env io [ "foo" ] (root opts)).GetAwaiter().GetResult()
    Assert.Equal(4, code)
    Assert.Equal(1, f.Executed.Count)

[<Fact>]
let ``a command without Plugins.enable runs as Command.runWith`` () =
    let f = fake ()
    let r = run f.Env [] [ "foo" ] (Command.create "app" |> Command.subcommand (Command.create "build" |> Command.handler (fun _ -> 0)) |> App.ofCommand)
    Assert.Equal(2, r.Code)
    Assert.Empty f.Executed

[<Fact>]
let ``passEnv sets variables for every plugin, read from the environment`` () =
    let f = fake ()
    let o =
        opts
        |> PluginHostOptions.passEnv (fun env -> [ "APP_REGION", env "REGION" |> Option.defaultValue "none" ])
    run f.Env [ "REGION", "eu" ] [ "foo" ] (root o) |> ignore
    let (_, _, vars) = f.Executed |> Seq.exactlyOne
    Assert.Contains(("APP_REGION", "eu"), vars)

[<Fact>]
let ``passEnvTo sets variables for the named plugin only`` () =
    let f = fake ()
    f.Plugin("/data/plugins/bar/app-bar", Ok(envelope "app" "bar" "Do bar"))
    let o = opts |> PluginHostOptions.passEnvTo "foo" (fun _ -> [ "ONLY_FOO", "1" ])
    run f.Env [] [ "foo" ] (root o) |> ignore
    run f.Env [] [ "bar" ] (root o) |> ignore
    let runs = f.Executed |> Seq.toList
    let (_, _, fooVars) = runs.[0]
    let (_, _, barVars) = runs.[1]
    Assert.Contains(("ONLY_FOO", "1"), fooVars)
    Assert.DoesNotContain(("ONLY_FOO", "1"), barVars)

[<Fact>]
let ``passEnv rules cannot set FLAP_PLUGIN variables and later rules win`` () =
    let f = fake ()
    let o =
        opts
        |> PluginHostOptions.passEnv (fun _ -> [ "FLAP_PLUGIN_NAME", "evil"; "X", "1" ])
        |> PluginHostOptions.passEnvTo "foo" (fun _ -> [ "X", "2" ])
    run f.Env [] [ "foo" ] (root o) |> ignore
    let (_, _, vars) = f.Executed |> Seq.exactlyOne
    Assert.Contains(("FLAP_PLUGIN_NAME", "foo"), vars)
    Assert.DoesNotContain(("FLAP_PLUGIN_NAME", "evil"), vars)
    // the last value for a key is the one the process sees (`psi.Environment.[k] <- v` in order)
    Assert.Equal("2", vars |> List.filter (fun (k, _) -> k = "X") |> List.last |> snd)

[<Fact>]
let ``passEnv rules run only when a plugin is launched`` () =
    let f = fake ()
    let calls = ref 0
    let o = opts |> PluginHostOptions.passEnv (fun _ -> calls.Value <- calls.Value + 1; [])
    run f.Env [] [ "--help" ] (root o) |> ignore
    run f.Env [] [ "build" ] (root o) |> ignore
    Assert.Equal(0, calls.Value)
    run f.Env [] [ "foo" ] (root o) |> ignore
    Assert.Equal(1, calls.Value)
