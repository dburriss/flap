module Flap.Tests.AppTests

open Xunit
open Flap
open Flap.Console
open Microsoft.FSharp.Reflection

// The settings only the root of a program has. They used to be fields of `Command`, accepted on any subcommand and
// silently ignored there. Now they live on `App` (`Options` and `Look`), so a subcommand cannot express them.
let private rootOnly =
    [ "Colour"; "Theme"; "ThemeEnv"; "ThemeFlag"; "HelpWidth"; "HelpRenderer"; "Messages"; "EnvPrefix"; "ConfigUnknown"
      "ResponseFiles"; "Multicall"; "Completion"; "Plugin"; "HostPlugins" ]

let private fieldNames (t: System.Type) : Set<string> =
    FSharpType.GetRecordFields t |> Array.map (fun f -> f.Name) |> Set.ofArray

let private tree =
    Command.create "app"
    |> Command.version "1.0"
    |> Command.arg (Arg.create "name" |> Arg.long "name" |> Arg.help "Who")
    |> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.flag |> Arg.global')
    |> Command.subcommand (
        Command.create "remote"
        |> Command.about "Manage remotes"
        |> Command.subcommand (Command.create "add" |> Command.arg (Arg.create "url" |> Arg.long "url"))
    )

let private text (e: Result<Matches, ParseError>) =
    match e with
    | Error e -> ParseError.render e
    | Ok _ -> failwith "expected help or an error"

// ---- the rule: a subcommand cannot carry a root-only setting ---------------------------------------------

[<Fact>]
let ``a Command has no root-only field, so a subcommand cannot carry one`` () =
    let names = fieldNames typeof<Command>
    for n in rootOnly do
        Assert.DoesNotContain(n, names)

[<Fact>]
let ``every root-only setting is a field of the options or the look of an App`` () =
    let homes = Set.union (fieldNames typeof<AppOptions>) (fieldNames typeof<Flap.Look>)
    for n in rootOnly do
        Assert.Contains(n, homes)
    // and only the root has them: an App is one Command plus one record of each
    Assert.Equal<string list>([ "Command"; "Look"; "Options" ], fieldNames typeof<App> |> Set.toList)

[<Fact>]
let ``options are what the author fixes and the look is how it is drawn`` () =
    Assert.Equal<string list>(
        [ "Completion"; "ConfigUnknown"; "EnvPrefix"; "HostPlugins"; "Messages"; "Multicall"; "Plugin"; "ResponseFiles" ],
        fieldNames typeof<AppOptions> |> Set.toList
    )
    Assert.Equal<string list>([ "Colour"; "HelpRenderer"; "HelpWidth"; "Theme"; "ThemeEnv"; "ThemeFlag" ], fieldNames typeof<Flap.Look> |> Set.toList)

[<Fact>]
let ``ofCommand gives the defaults`` () =
    let app = App.ofCommand tree
    Assert.Equal("app", app.Command.Name)
    Assert.Equal(None, app.Options.EnvPrefix)
    Assert.Equal(UnknownConfigKeys.Ignore, app.Options.ConfigUnknown)
    Assert.False app.Options.Multicall
    Assert.True app.Options.Completion.IsNone
    Assert.True app.Options.ResponseFiles.IsNone
    Assert.True app.Options.Messages.IsNone
    Assert.Equal(ColourChoice.Auto, app.Look.Colour)
    Assert.Equal(None, app.Look.HelpWidth)
    Assert.Equal(Theme.defaultTheme.Name, app.Look.Theme.Name)

[<Fact>]
let ``each setter sets its own field and leaves the tree alone`` () =
    let app = App.ofCommand tree
    Assert.Equal(ColourChoice.Always, (app |> App.colour ColourChoice.Always).Look.Colour)
    Assert.Equal("winter", (app |> App.theme Theme.winter).Look.Theme.Name)
    Assert.Equal(Some "APP_THEME", (app |> App.themeFromEnv "APP_THEME").Look.ThemeEnv)
    Assert.Equal(Some "theme", (app |> App.themeFlag "theme").Look.ThemeFlag)
    Assert.Equal(Some 60, (app |> App.helpWidth 60).Look.HelpWidth)
    Assert.True((app |> App.helpRenderer Help.renderPage).Look.HelpRenderer.IsSome)
    Assert.Equal(Some "APP", (app |> App.envPrefix "APP").Options.EnvPrefix)
    Assert.Equal(UnknownConfigKeys.Reject, (app |> App.configUnknownKeys UnknownConfigKeys.Reject).Options.ConfigUnknown)
    Assert.Equal(Some "@", (app |> App.responseFiles "@").Options.ResponseFiles |> Option.map (fun o -> o.Prefix))
    Assert.Equal(Some 3, (app |> App.responseFilesWithDepth "@" 3).Options.ResponseFiles |> Option.map (fun o -> o.MaxDepth))
    Assert.True((app |> App.multicall).Options.Multicall)
    Assert.True((app |> App.messages Messages.dutch).Options.Messages.IsSome)
    Assert.Equal(Messages.english.HelpShort, (App.messagesOf app).HelpShort)
    Assert.Equal(Messages.dutch.HelpShort, (App.messagesOf (app |> App.messages Messages.dutch)).HelpShort)
    // the tree is what it was (the env prefix only fills in variable names)
    Assert.Equal<string list>(
        [ "remote" ],
        (app |> App.colour ColourChoice.Never |> App.theme Theme.winter |> App.helpWidth 30 |> App.messages Messages.dutch).Command.Subcommands
        |> List.map (fun s -> s.Name)
    )

// ---- parsing never reads the look ------------------------------------------------------------------------

[<Fact>]
let ``the result of a parse does not depend on the look`` () =
    let plain = App.ofCommand tree
    let dressed = plain |> App.theme Theme.winter |> App.colour ColourChoice.Always |> App.helpWidth 20 |> App.helpRenderer (fun _ _ -> "x")
    for argv in [ [ "--help" ]; [ "-V" ]; [ "--bogus" ]; [ "remote"; "--nope" ]; [ "remote"; "add"; "--url"; "u" ]; [] ] do
        Assert.True((App.tryParse argv plain = App.tryParse argv dressed), sprintf "differs for %A" argv)
        Assert.True((Command.tryParse argv tree = App.tryParse argv plain), sprintf "Command.tryParse differs for %A" argv)

[<Fact>]
let ``the width is applied when an error is drawn, not when it is built`` () =
    let narrow = App.ofCommand tree |> App.helpWidth 30
    let wide = App.ofCommand tree |> App.helpWidth 200
    // the same error value ...
    let e = match App.tryParse [ "--help" ] narrow with Error e -> e | Ok _ -> failwith "expected help"
    Assert.Equal(e, (match App.tryParse [ "--help" ] wide with Error e -> e | Ok _ -> failwith "expected help"))
    // ... drawn at two widths (the about text of `remote` wraps in the narrow one)
    let long = Command.create "app" |> Command.about (String.replicate 12 "word ") |> App.ofCommand
    let draw w = App.renderErrorWith (fun _ -> None) false false (long |> App.helpWidth w) (match App.tryParse [ "--help" ] long with Error e -> e | Ok _ -> failwith "x")
    Assert.NotEqual<string>(draw 20, draw 200)

[<Fact>]
let ``withLook changes one run and withOptions the program`` () =
    let app = App.ofCommand tree
    let run = app |> App.withLook (fun l -> { l with HelpWidth = Some 25 })
    Assert.Equal(None, app.Look.HelpWidth)
    Assert.Equal(Some 25, run.Look.HelpWidth)
    let opts = app |> App.withOptions (fun o -> { o with Multicall = true })
    Assert.False app.Options.Multicall
    Assert.True opts.Options.Multicall

// ---- the environment prefix is filled in once, on the tree -----------------------------------------------

[<Fact>]
let ``envPrefix names the variables of the tree, and map keeps doing it`` () =
    let app = App.ofCommand tree |> App.envPrefix "APP"
    let envOf (pairs: (string * string) list) (n: string) = pairs |> List.tryFind (fun (k, _) -> k = n) |> Option.map snd
    let m = App.tryParseWith (envOf [ "APP_NAME", "ada"; "APP_REMOTE_ADD_URL", "u" ]) [ "remote"; "add" ] app |> Result.defaultWith (fun _ -> failwith "parse")
    Assert.Equal(Some "ada", Matches.tryString "name" m)
    // the tree you get back carries the names, so help and docs show them without any other step
    let added = (app.Command.Subcommands.Head.Subcommands.Head.Args |> List.find (fun a -> a.Id = "url")).Env
    Assert.Equal(Some "APP_REMOTE_ADD_URL", added)
    // a command added later through `map` gets its names too
    let more = app |> App.map (Command.subcommand (Command.create "extra" |> Command.arg (Arg.create "level" |> Arg.long "level")))
    let extra = more.Command.Subcommands |> List.find (fun s -> s.Name = "extra")
    Assert.Equal(Some "APP_EXTRA_LEVEL", (extra.Args |> List.find (fun a -> a.Id = "level")).Env)

// ---- check: one rule per setting -------------------------------------------------------------------------

let private hasProblem (needle: string) (errs: string list) = errs |> List.exists (fun e -> e.Contains needle)

[<Fact>]
let ``check reports a bad response file prefix and depth`` () =
    Assert.True(App.check (App.ofCommand tree |> App.responseFiles "") |> hasProblem "response file prefix")
    Assert.True(App.check (App.ofCommand tree |> App.responseFiles "-") |> hasProblem "response file prefix")
    Assert.True(App.check (App.ofCommand tree |> App.responseFiles "a b") |> hasProblem "response file prefix")
    Assert.True(App.check (App.ofCommand tree |> App.responseFilesWithDepth "@" 0) |> hasProblem "depth")
    Assert.Empty(App.check (App.ofCommand tree |> App.responseFiles "@"))

[<Fact>]
let ``check reports multicall without subcommands`` () =
    Assert.True(App.check (Command.create "x" |> App.ofCommand |> App.multicall) |> hasProblem "multicall")
    Assert.Empty(App.check (App.ofCommand tree |> App.multicall))

[<Fact>]
let ``check reports an arg that clashes with the describe flag of a plugin`` () =
    let clash = Command.create "foo" |> Command.arg (Arg.create "d" |> Arg.long "flap-describe" |> Arg.flag) |> App.ofCommand |> App.plugin "app"
    Assert.True(App.check clash |> hasProblem "flap-describe")
    Assert.Empty(App.check (Command.create "foo" |> App.ofCommand |> App.plugin "app"))

[<Fact>]
let ``check reports two args that read one generated variable, and the completion variable`` () =
    let twice =
        Command.create "app"
        |> Command.arg (Arg.create "a" |> Arg.long "port")
        |> Command.arg (Arg.create "b" |> Arg.long "x" |> Arg.env "APP_PORT")
        |> App.ofCommand
        |> App.envPrefix "APP"
    Assert.True(App.check twice |> hasProblem "APP_PORT")
    let completion = Command.create "app" |> Command.arg (Arg.create "c" |> Arg.long "complete") |> App.ofCommand |> App.envPrefix "APP"
    Assert.True(App.check completion |> hasProblem "completion variable")

[<Fact>]
let ``Command.check checks the tree and App.check also the settings`` () =
    Assert.Empty(Command.check tree)
    let dup = Command.create "app" |> Command.arg (Arg.create "x" |> Arg.long "x") |> Command.arg (Arg.create "x" |> Arg.long "y")
    Assert.NotEmpty(Command.check dup)
    Assert.Equal<string list>(Command.check dup, App.check (App.ofCommand dup))
    Assert.Throws<exn>(fun () -> App.debugAssert (App.ofCommand dup |> App.multicall) |> ignore) |> ignore

[<Fact>]
let ``a definition error is reported by parse before anything is parsed`` () =
    match App.tryParse [] (Command.create "x" |> App.ofCommand |> App.multicall) with
    | Error(DefinitionError d) -> Assert.Contains("multicall", d)
    | other -> failwithf "unexpected %A" (match other with Ok _ -> "ok" | Error e -> ParseError.render e)

// ---- forProgram: the applet keeps the root's options and look --------------------------------------------

[<Fact>]
let ``forProgram carries the options and the look of the root to the applet`` () =
    let root =
        Command.create "app"
        |> Command.version "2.0"
        |> Command.subcommand (Command.create "ls" |> Command.arg (Arg.create "all" |> Arg.long "all" |> Arg.flag))
        |> App.ofCommand
        |> App.theme Theme.winter
        |> App.helpWidth 44
        |> App.messages Messages.dutch
        |> App.responseFiles "@"
        |> App.configUnknownKeys UnknownConfigKeys.Reject
        |> App.envPrefix "APP"
        |> App.multicall
    let ls = App.forProgram "/usr/bin/ls" root
    Assert.Equal("ls", ls.Command.Name)
    Assert.Equal("winter", ls.Look.Theme.Name)
    Assert.Equal(Some 44, ls.Look.HelpWidth)
    Assert.Equal(Messages.dutch.HelpShort, (App.messagesOf ls).HelpShort)
    Assert.Equal(Some "@", ls.Options.ResponseFiles |> Option.map (fun o -> o.Prefix))
    Assert.Equal(UnknownConfigKeys.Reject, ls.Options.ConfigUnknown)
    // the applet is a program of its own: no multicall, completion, plugin or prefix left to apply again
    Assert.False ls.Options.Multicall
    Assert.True(ls.Options.Completion.IsNone && ls.Options.Plugin.IsNone && ls.Options.HostPlugins.IsNone && ls.Options.EnvPrefix.IsNone)
    // the version is the root's, the variable names keep the root's prefix
    Assert.Equal(Some "2.0", ls.Command.VersionText)
    Assert.Equal(Some "APP_LS_ALL", (ls.Command.Args |> List.find (fun a -> a.Id = "all")).Env)
    // not called by a subcommand's name: the root itself
    Assert.Equal("app", (App.forProgram "other" root).Command.Name)

// ---- what a subcommand does inherit ----------------------------------------------------------------------

let private sortable =
    Command.create "app"
    |> Command.arg (Arg.create "b" |> Arg.long "bravo" |> Arg.flag |> Arg.help "B")
    |> Command.arg (Arg.create "a" |> Arg.long "alpha" |> Arg.flag |> Arg.help "A")
    |> Command.subcommand (
        Command.create "sub"
        |> Command.sortHelp
        |> Command.arg (Arg.create "d" |> Arg.long "delta" |> Arg.flag |> Arg.help "D")
        |> Command.arg (Arg.create "c" |> Arg.long "charlie" |> Arg.flag |> Arg.help "C")
        |> Command.subcommand (
            Command.create "leaf"
            |> Command.arg (Arg.create "f" |> Arg.long "foxtrot" |> Arg.flag |> Arg.help "F")
            |> Command.arg (Arg.create "e" |> Arg.long "echo" |> Arg.flag |> Arg.help "E")
        )
    )

let private order (argv: string list) (first: string) (second: string) =
    let t = text (Command.tryParse argv sortable)
    t.IndexOf first < t.IndexOf second

[<Fact>]
let ``sortHelp on a subcommand applies to it and its subcommands, not to its parent`` () =
    // the setting was documented as "root command only" but never was: it is inherited downwards
    Assert.True(order [ "sub"; "--help" ] "--charlie" "--delta")
    Assert.True(order [ "sub"; "leaf"; "--help" ] "--echo" "--foxtrot")
    Assert.True(order [ "--help" ] "--bravo" "--alpha")
