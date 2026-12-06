module Flap.Tests.PluginsScriptTests

open Xunit
open Flap
open Flap.Tests.FakePluginEnv

let private ok (r: Result<string, string>) = match r with Ok s -> s | Error e -> failwith e

// ---------------------------------------------------------------- the pure quoting function

[<Fact>]
let ``every argument is in double quotes, inside the outer quotes of /s /c`` () =
    let line = Plugins.scriptCommandLine "C:\\p\\app-foo.cmd" [ "deploy"; "--now" ] |> ok
    Assert.Equal("/d /s /c \"\"C:\\p\\app-foo.cmd\" \"deploy\" \"--now\"\"", line)

[<Fact>]
let ``no arguments is just the script`` () =
    Assert.Equal("/d /s /c \"\"C:\\p\\app-foo.cmd\"\"", Plugins.scriptCommandLine "C:\\p\\app-foo.cmd" [] |> ok)

[<Fact>]
let ``an empty argument is an empty pair of quotes`` () =
    Assert.Equal("/d /s /c \"\"s.cmd\" \"\" \"x\"\"", Plugins.scriptCommandLine "s.cmd" [ ""; "x" ] |> ok)

[<Fact>]
let ``spaces, unicode, dashes, equals signs and backslashes pass`` () =
    let args = [ "a b"; "héllo wörld"; "日本語"; "--opt=va lue"; "C:\\dir\\"; "it's"; "a;b"; "a,b"; "a(b)"; "{x}"; "~"; "$HOME"; "*"; "?" ]
    let line = Plugins.scriptCommandLine "s.cmd" args |> ok
    for a in args do
        Assert.Contains("\"" + a + "\"", line)

[<Theory>]
[<InlineData("a\"b", "'\"'")>]
[<InlineData("50%", "'%'")>]
[<InlineData("hi!", "'!'")>]
[<InlineData("a^b", "'^'")>]
[<InlineData("a&calc", "'&'")>]
[<InlineData("a|b", "'|'")>]
[<InlineData("a<b", "'<'")>]
[<InlineData("a>b", "'>'")>]
[<InlineData("a\rb", "a carriage return")>]
[<InlineData("a\nb", "a newline")>]
let ``an argument with a special character is refused, not escaped`` (arg: string, what: string) =
    match Plugins.scriptCommandLine "s.cmd" [ "fine"; arg ] with
    | Ok line -> failwith ("not refused: " + line)
    | Error message ->
        Assert.Contains("cannot be passed safely to a script plugin", message)
        Assert.Contains(what, message)
        Assert.Contains("argument '" + arg.Replace("\r", "\\r").Replace("\n", "\\n") + "'", message)
        Assert.DoesNotContain("\r", message)
        Assert.DoesNotContain("\n", message)

[<Fact>]
let ``the first refused argument is the one named`` () =
    match Plugins.scriptCommandLine "s.cmd" [ "ok"; "a&b"; "c%d" ] with
    | Error m -> Assert.Contains("'a&b'", m); Assert.DoesNotContain("c%d", m)
    | Ok _ -> failwith "not refused"

[<Fact>]
let ``a script path with a special character is refused too`` () =
    match Plugins.scriptCommandLine "C:\\50%\\s.cmd" [] with
    | Error m -> Assert.Contains("script path", m)
    | Ok _ -> failwith "not refused"

// ---------------------------------------------------------------- running and describing through a fake Windows

let private dir = "C:\\data\\plugins"
let private script = "C:\\data\\plugins\\foo\\app-foo.cmd"
let private exe = "C:\\data\\plugins\\bar\\app-bar.exe"

let private opts = PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory dir

let private root (o: PluginHostOptions) =
    Command.create "app"
    |> Command.subcommand (Command.create "build" |> Command.handler (fun _ -> 0))
    |> App.ofCommand
    |> Plugins.enable o

let private run (env: PluginEnv) (vars: (string * string) list) (argv: string list) (o: PluginHostOptions) =
    let out = System.Text.StringBuilder()
    let err = System.Text.StringBuilder()
    let io: RunIo =
        { Env = fun k -> vars |> List.tryFind (fun (n, _) -> n = k) |> Option.map snd
          Out = fun s -> out.Append s |> ignore
          Err = fun s -> err.Append s |> ignore
          OutTty = false
          ErrTty = false
          OnInterrupt = fun _ -> ignore
          Exit = ignore }
    let code = Plugins.runWith env io argv (root o)
    code, out.ToString(), err.ToString()

let private windows () =
    let f = Fake(Os.Windows, [])
    f.Plugin(script, Ok(envelope "app" "foo" "Do foo"))
    f.Plugin(exe, Ok(envelope "app" "bar" "Do bar"))
    f

[<Fact>]
let ``a script plugin runs through cmd.exe with a quoted command line`` () =
    let f = windows ()
    f.ExitCode <- 5
    let code, _, _ = run f.Env [] [ "foo"; "deploy"; "a b"; "" ] (opts |> PluginHostOptions.windowsScripts)
    Assert.Equal(5, code)
    let (program, args, vars) = f.Executed |> Seq.exactlyOne
    Assert.Equal("cmd.exe", program)
    Assert.Equal<string list>([ "/d /s /c \"\"" + script + "\" \"deploy\" \"a b\" \"\"\"" ], args)
    Assert.Contains(("FLAP_PLUGIN_NAME", "foo"), vars)

[<Fact>]
let ``cmd.exe is found through COMSPEC`` () =
    let f = Fake(Os.Windows, [ "COMSPEC", "C:\\Windows\\System32\\cmd.exe" ])
    f.Plugin(script, Ok(envelope "app" "foo" "Do foo"))
    run f.Env [] [ "foo" ] (opts |> PluginHostOptions.windowsScripts) |> ignore
    let (program, _, _) = f.Executed |> Seq.exactlyOne
    Assert.Equal("C:\\Windows\\System32\\cmd.exe", program)

[<Theory>]
[<InlineData("a&calc")>]
[<InlineData("%PATH%")>]
[<InlineData("x\"y")>]
let ``a script plugin is not started with an unsafe argument`` (arg: string) =
    let f = windows ()
    let code, _, err = run f.Env [] [ "foo"; "ok"; arg ] (opts |> PluginHostOptions.windowsScripts)
    Assert.Equal(126, code)
    Assert.StartsWith("error:", err)
    Assert.Contains("argument '" + arg + "'", err)
    Assert.Contains("cannot be passed safely to a script plugin", err)
    Assert.Empty f.Executed

[<Fact>]
let ``an exe plugin is started directly with separate arguments, whatever they hold`` () =
    let f = windows ()
    let code, _, _ = run f.Env [] [ "bar"; "a&calc"; "%PATH%"; "q\"uote" ] (opts |> PluginHostOptions.windowsScripts)
    Assert.Equal(0, code)
    let (program, args, _) = f.Executed |> Seq.exactlyOne
    Assert.Equal(exe, program)
    Assert.Equal<string list>([ "a&calc"; "%PATH%"; "q\"uote" ], args)

[<Fact>]
let ``a script plugin is described through cmd.exe, so it is listed`` () =
    let f = windows ()
    let plugins = Plugins.discoverWith f.Env (opts |> PluginHostOptions.windowsScripts)
    let foo = plugins |> List.find (fun p -> p.Name = "foo")
    Assert.True foo.Script
    Assert.Equal("Do foo", foo.Description.Value.Command.About.Value)
    let (program, args, _) = f.Captured |> Seq.find (fun (p, _, _) -> p = "cmd.exe")
    Assert.Equal("cmd.exe", program)
    Assert.Equal<string list>([ "/d /s /c \"\"" + script + "\" \"--flap-describe\"\"" ], args)

[<Fact>]
let ``without windowsScripts a script is not a plugin and is not run`` () =
    let f = windows ()
    let code, _, err = run f.Env [] [ "foo" ] opts
    Assert.Equal(2, code)
    Assert.Contains("foo", err)
    Assert.Empty f.Executed

// ---------------------------------------------------------------- found but not enabled

[<Fact>]
let ``notEnabled lists the script files scan skipped`` () =
    let f = windows ()
    Assert.Equal<string list>([ script ], Plugins.notEnabled f.Env opts)
    Assert.Equal<string list>([ exe ], Plugins.scan f.Env opts |> List.map (fun p -> p.Path))

[<Fact>]
let ``notEnabled is empty when scripts are on`` () =
    let f = windows ()
    Assert.Empty(Plugins.notEnabled f.Env (opts |> PluginHostOptions.windowsScripts))

[<Fact>]
let ``notEnabled is empty off Windows and when plugins are turned off`` () =
    let l = Fake(Os.Linux, [])
    l.Exe "/data/plugins/foo/app-foo.cmd"
    Assert.Empty(Plugins.notEnabled l.Env (opts |> PluginHostOptions.managedDirectory "/data/plugins"))
    let f = Fake(Os.Windows, [ "APP_NO_PLUGINS", "1" ])
    f.Exe script
    Assert.Empty(Plugins.notEnabled f.Env (opts |> PluginHostOptions.disableEnv "APP_NO_PLUGINS"))

[<Fact>]
let ``notEnabled finds scripts in named folders and on the PATH`` () =
    let f = Fake(Os.Windows, [ "PATH", "C:\\bin;C:\\tools" ])
    f.Exe "C:\\named\\app-a.bat"
    f.Exe "C:\\tools\\app-b.cmd"
    f.Exe "C:\\tools\\app-c.exe"
    let o = opts |> PluginHostOptions.directory "C:\\named" |> PluginHostOptions.searchPath
    Assert.Equal<string list>([ "C:\\named\\app-a.bat"; "C:\\tools\\app-b.cmd" ], Plugins.notEnabled f.Env o)
