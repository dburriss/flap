module Flap.Tests.HandlerTests

open Xunit
open Flap

/// A run with captured output: (exit code, stdout, stderr).
let runIo (env: (string * string) list) (argv: string list) (cmd: Command) =
    let out = System.Text.StringBuilder()
    let err = System.Text.StringBuilder()
    let io: RunIo =
        { Env = fun k -> List.tryFind (fun (n, _) -> n = k) env |> Option.map snd
          Out = fun s -> out.Append s |> ignore
          Err = fun s -> err.Append s |> ignore
          OutTty = false
          ErrTty = false
          OnInterrupt = fun _ -> ignore
          Exit = ignore }
    let code = Command.runWith io argv cmd
    code, out.ToString(), err.ToString()

let run argv cmd = runIo [] argv cmd

let verbose = Arg.create "verbose" |> Arg.long "verbose" |> Arg.short 'v' |> Arg.flag |> Arg.global'
let port = Arg.create "port" |> Arg.long "port" |> Arg.defaultValue "80" |> Arg.typed Value.int

let add =
    Command.create "add"
    |> Command.arg (Arg.create "name" |> Arg.positional 1 |> Arg.required)
    |> Command.handler (fun ctx ->
        ctx.Out("add " + Context.getString "name" ctx + (if Context.flag "verbose" ctx then " (verbose)" else "") + "\n")
        0)

let remote =
    Command.create "remote"
    |> Command.alias "r"
    |> Command.subcommand add

let serve =
    Command.create "serve"
    |> Command.argKey port
    |> Command.handler (fun ctx ->
        ctx.Out("port " + string (Context.get port ctx) + "\n")
        7)

let app =
    Command.create "app"
    |> Command.arg verbose
    |> Command.subcommand remote
    |> Command.subcommand serve

[<Fact>]
let ``run: dispatches to a nested subcommand and returns its exit code`` () =
    let code, out, err = run [ "remote"; "add"; "x" ] app
    Assert.Equal(0, code)
    Assert.Equal("add x\n", out)
    Assert.Equal("", err)

[<Fact>]
let ``run: the exit code of the handler is returned`` () =
    let code, out, _ = run [ "serve"; "--port"; "8080" ] app
    Assert.Equal(7, code)
    Assert.Equal("port 8080\n", out)

[<Fact>]
let ``run: aliases dispatch to the same handler`` () =
    let code, out, _ = run [ "r"; "add"; "y" ] app
    Assert.Equal(0, code)
    Assert.Equal("add y\n", out)

[<Fact>]
let ``run: a global arg of the root is visible to a nested handler`` () =
    let _, out, _ = run [ "--verbose"; "remote"; "add"; "x" ] app
    Assert.Equal("add x (verbose)\n", out)

[<Fact>]
let ``run: the root handler runs when no subcommand is given`` () =
    let root = Command.create "app" |> Command.subcommand serve |> Command.handler (fun ctx -> ctx.Out "root\n"; 3)
    let code, out, _ = run [] root
    Assert.Equal(3, code)
    Assert.Equal("root\n", out)

[<Fact>]
let ``tryRun: picks the handler and path without running it`` () =
    match Command.tryRun [ "remote"; "add"; "x" ] app with
    | Ok inv ->
        Assert.Equal<string list>([ "remote"; "add" ], inv.Context.Path)
        Assert.True inv.Handler.IsSome
        Assert.Equal("x", Context.getString "name" inv.Context)
        Assert.True inv.Context.External.IsNone
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``tryRun: parse errors come back as errors`` () =
    match Command.tryRun [ "nope" ] app with
    | Error(UnknownSubcommand _) -> ()
    | _ -> failwith "expected UnknownSubcommand"

[<Fact>]
let ``run: a parse error prints to stderr and exits 2, no handler runs`` () =
    let code, out, err = run [ "remote"; "add" ] app
    Assert.Equal(2, code)
    Assert.Equal("", out)
    Assert.StartsWith("error: the following required arguments were not provided", err)

[<Fact>]
let ``run: help and version go to stdout with exit 0`` () =
    let root = app |> Command.version "1.2.3"
    let code, out, err = run [ "--version" ] root
    Assert.Equal(0, code)
    Assert.Equal("app 1.2.3\n", out)
    Assert.Equal("", err)
    let code, out, _ = run [ "serve"; "--help" ] root
    Assert.Equal(0, code)
    Assert.Contains("Usage: app serve", out)

[<Fact>]
let ``run: a group without a handler prints its help and exits 0`` () =
    let code, out, err = run [ "remote" ] app
    Assert.Equal(0, code)
    Assert.Contains("Usage: app remote", out)
    Assert.Contains("add", out)
    Assert.Equal("", err)

[<Fact>]
let ``run: a leaf without a handler is a definition error`` () =
    let bare = Command.create "app" |> Command.subcommand (Command.create "x")
    let code, out, err = run [ "x" ] bare
    Assert.Equal(2, code)
    Assert.Equal("", out)
    Assert.Equal("error: invalid command definition: no handler for 'app x'\n", err)

[<Fact>]
let ``run: subcommandRequired still reports a missing subcommand`` () =
    let code, _, err = run [] (app |> Command.subcommandRequired)
    Assert.Equal(2, code)
    Assert.Contains("a subcommand is required", err)

[<Fact>]
let ``run: argRequiredElseHelp shows help without running the handler`` () =
    let root = Command.create "app" |> Command.argRequiredElseHelp |> Command.handler (fun _ -> failwith "must not run")
    let code, out, _ = run [] root
    Assert.Equal(0, code)
    Assert.Contains("Usage: app", out)

[<Fact>]
let ``run: a handler error prints error and tip without usage and exits with its code`` () =
    let root =
        Command.create "app"
        |> Command.handlerResult (fun _ -> Error(HandlerError.fail "disk full" |> HandlerError.withTip "free some space" |> HandlerError.withCode 74))
    let code, out, err = run [] root
    Assert.Equal(74, code)
    Assert.Equal("", out)
    Assert.Equal("error: disk full\n\n  tip: free some space\n", err)

[<Fact>]
let ``run: a handler error defaults to exit code 1`` () =
    let root = Command.create "app" |> Command.handlerResult (fun _ -> Error(HandlerError.fail "boom"))
    let code, _, err = run [] root
    Assert.Equal(1, code)
    Assert.Equal("error: boom\n", err)

[<Fact>]
let ``run: an exception in a handler becomes an error with exit code 1`` () =
    let root = Command.create "app" |> Command.handler (fun _ -> failwith "kaput")
    let code, _, err = run [] root
    Assert.Equal(1, code)
    Assert.Equal("error: kaput\n", err)

let external' =
    Command.create "app"
    |> Command.allowExternalSubcommands
    |> Command.subcommand serve
    |> Command.handler (fun ctx ->
        match ctx.External with
        | Some(name, tokens) ->
            ctx.Out(name + ":" + String.concat "," tokens + "\n")
            0
        | None ->
            ctx.Out "no external\n"
            0)

[<Fact>]
let ``run: an external subcommand reaches the handler with its name and tokens`` () =
    let code, out, _ = run [ "deploy"; "--fast"; "now" ] external'
    Assert.Equal(0, code)
    Assert.Equal("deploy:--fast,now\n", out)

[<Fact>]
let ``run: a declared subcommand wins over the external one`` () =
    let _, out, _ = run [ "serve" ] external'
    Assert.Equal("port 80\n", out)

[<Fact>]
let ``run: an external subcommand without a handler is an error`` () =
    let root = Command.create "app" |> Command.allowExternalSubcommands
    let code, _, err = run [ "deploy" ] root
    Assert.Equal(2, code)
    Assert.Contains("no handler for external subcommand 'deploy'", err)

[<Fact>]
let ``run: the completion protocol is answered before dispatch`` () =
    let called = ref false
    let root = Command.create "app" |> Command.subcommand serve |> Command.handler (fun _ -> called.Value <- true; 0)
    let code, out, _ = runIo [ "APP_COMPLETE", "bash" ] [ "" ] root
    Assert.Equal(0, code)
    Assert.Contains("serve", out)
    Assert.False called.Value

[<Fact>]
let ``handlers are ignored by tryParse`` () =
    match Command.tryParse [ "serve" ] app with
    | Ok m -> Assert.Equal(Some "serve", Matches.subcommand m |> Option.map fst)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``Context: values search from the leaf outwards`` () =
    match Command.tryRun [ "-v"; "remote"; "add"; "z" ] app with
    | Ok inv ->
        Assert.True(Context.flag "verbose" inv.Context)
        Assert.Equal(Some "z", Context.tryString "name" inv.Context)
        Assert.Equal(None, Context.tryString "missing" inv.Context)
        Assert.False(Context.contains "missing" inv.Context)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``Context.Theme is the run's theme at stdout's colour level`` () =
    let seen = ref Flap.Console.Theme.plain
    let app = Command.create "t" |> Command.handler (fun ctx -> seen.Value <- ctx.Theme; 0) |> App.ofCommand
    let go o = Flap.Testing.Cli.run o [] app |> ignore; seen.Value
    let coloured =
        Flap.Testing.Cli.defaults
        |> Flap.Testing.Cli.withColour Flap.Console.TrueColour
        |> Flap.Testing.Cli.withTheme Flap.Console.Theme.winter
    Assert.Equal(Flap.Console.Theme.winter, go coloured)
    Assert.Equal(Flap.Console.Style.empty, (go Flap.Testing.Cli.defaults).Header)

let private lookApp () =
    let seen = ref (Unchecked.defaultof<Flap.Console.Look>)
    let theme = Arg.create "theme" |> Arg.long "theme" |> Arg.valueName "NAME" |> Arg.global'
    let app =
        Command.create "t"
        |> Command.arg theme
        |> Command.handler (fun ctx -> seen.Value <- ctx.Look; 0)
        |> App.ofCommand
    app, seen

[<Fact>]
let ``Context.Look has the colour level, the theme and the glyphs of the run`` () =
    let app, seen = lookApp ()
    let coloured =
        Flap.Testing.Cli.defaults
        |> Flap.Testing.Cli.withColour Flap.Console.Colour256
        |> Flap.Testing.Cli.withTheme Flap.Console.Theme.winter
    Flap.Testing.Cli.run coloured [] app |> ignore
    Assert.Equal(Flap.Console.Colour256, seen.Value.Level)
    Assert.Equal(Flap.Console.Theme.downgrade Flap.Console.Colour256 Flap.Console.Theme.winter, seen.Value.Theme)
    Assert.Equal(Flap.Console.GlyphSet.Unicode, seen.Value.Glyphs)
    Flap.Testing.Cli.run Flap.Testing.Cli.defaults [] app |> ignore
    Assert.Equal(Flap.Console.NoColour, seen.Value.Level)
    Assert.Equal(Flap.Console.Style.empty, seen.Value.Theme.Header)

[<Fact>]
let ``Context.Look has ASCII glyphs when the terminal cannot show Unicode`` () =
    let app, seen = lookApp ()
    Flap.Testing.Cli.run (Flap.Testing.Cli.defaults |> Flap.Testing.Cli.withEnv [ "TERM", "dumb" ]) [] app |> ignore
    Assert.Equal(Flap.Console.GlyphSet.Ascii, seen.Value.Glyphs)

[<Fact>]
let ``App.themeFlag makes the theme flag win over the app's theme, for the handler too`` () =
    let app, seen = lookApp ()
    let app = app |> App.theme Flap.Console.Theme.defaultTheme |> App.themeFlag "theme"
    let coloured = Flap.Testing.Cli.defaults |> Flap.Testing.Cli.withColour Flap.Console.TrueColour
    let theme (argv: string list) =
        Flap.Testing.Cli.run coloured argv app |> ignore
        seen.Value.Theme.Name
    Assert.Equal("winter", theme [ "--theme"; "winter" ])
    Assert.Equal("winter", theme [ "--theme=Winter" ])
    Assert.Equal("cyberpunk", theme [ "--theme"; "winter"; "--theme"; "cyberpunk" ])
    // a name that is not a theme, and anything after `--`, is ignored by the scan
    Assert.Equal(Flap.Console.Theme.defaultTheme.Name, theme [ "--theme"; "nope" ])
    Assert.Equal(Flap.Console.Theme.defaultTheme.Name, theme [ "--"; "--theme"; "winter" ])

[<Fact>]
let ``App.themeFlag colours help in the theme the command line names`` () =
    let app, _ = lookApp ()
    let coloured = Flap.Testing.Cli.defaults |> Flap.Testing.Cli.withColour Flap.Console.TrueColour
    let help (app: App) argv = (Flap.Testing.Cli.run coloured argv app).Stdout
    let plain = help (app |> App.theme Flap.Console.Theme.defaultTheme) [ "--help" ]
    let flagged = help (app |> App.theme Flap.Console.Theme.defaultTheme |> App.themeFlag "theme") [ "--theme"; "winter"; "--help" ]
    let winter = help (app |> App.theme Flap.Console.Theme.winter) [ "--help" ]
    Assert.NotEqual<string>(plain, flagged)
    Assert.Equal<string>(winter, flagged)

[<Fact>]
let ``App.themeFlag beats the theme environment variable`` () =
    let app, seen = lookApp ()
    let app = app |> App.themeFromEnv "T_THEME" |> App.themeFlag "theme"
    let opts =
        Flap.Testing.Cli.defaults
        |> Flap.Testing.Cli.withColour Flap.Console.TrueColour
        |> Flap.Testing.Cli.withEnv [ "T_THEME", "winter" ]
    Flap.Testing.Cli.run opts [] app |> ignore
    Assert.Equal("winter", seen.Value.Theme.Name)
    Flap.Testing.Cli.run opts [ "--theme"; "cyberpunk" ] app |> ignore
    Assert.Equal("cyberpunk", seen.Value.Theme.Name)

[<Fact>]
let ``App.check rejects a theme flag that is not an option of the root`` () =
    let app, _ = lookApp ()
    Assert.Empty(App.check (app |> App.themeFlag "theme"))
    Assert.Contains("theme flag 'colours'", String.concat "\n" (App.check (app |> App.themeFlag "colours")))
