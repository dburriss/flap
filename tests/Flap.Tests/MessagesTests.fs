module Flap.Tests.MessagesTests

open Xunit
open Flap
open Flap.Console
open Flap.Testing
open Flap.Tests.FakePluginEnv
open Microsoft.FSharp.Reflection

// --- a probe record: every field returns a marker that names it and shows its arguments ---

let rec private make (t: System.Type) (key: string) (args: string list) : obj =
    if t = typeof<string> then
        box ("⟦" + key + "|" + String.concat "," (List.rev args) + "⟧")
    elif FSharpType.IsFunction t then
        let _, ret = FSharpType.GetFunctionElements t
        FSharpValue.MakeFunction(t, fun a -> make ret key (sprintf "%A" a :: args))
    elif FSharpType.IsRecord t then
        // a nested record (`Messages.Plugin`): its fields are keyed `Plugin.About`
        FSharpValue.MakeRecord(t, FSharpType.GetRecordFields t |> Array.map (fun g -> make g.PropertyType (key + "." + g.Name) []))
    else
        failwithf "field %s has a type the probe cannot build: %s" key t.Name

let private fields = FSharpType.GetRecordFields typeof<Messages>

/// Every field of `Messages` returns `⟦Field|args⟧`.
let probe : Messages =
    FSharpValue.MakeRecord(typeof<Messages>, fields |> Array.map (fun f -> make f.PropertyType f.Name [])) :?> Messages

let private keys =
    fields
    |> Array.collect (fun f ->
        if FSharpType.IsRecord f.PropertyType then
            FSharpType.GetRecordFields f.PropertyType |> Array.map (fun g -> f.Name + "." + g.Name)
        else
            [| f.Name |])
    |> Array.toList

let private marker (key: string) = "⟦" + key + "|"

let private all (r: CliResult) = r.Stdout + r.Stderr

let private runApp (argv: string list) (app: App) = all (Cli.run Cli.defaults argv app)

// --- the corpus: commands and command lines that between them show every message ---

let private theme = Theme.plain

let private errorText (e: ParseError) = ParseError.renderMessages probe theme e

let private p (c: Command) : App = c |> App.ofCommand |> App.messages probe

let private run (argv: string list) (cmd: Command) = runApp argv (p cmd)

let private parseError (argv: string list) (cmd: Command) : string =
    match Cli.parse Cli.defaults argv (p cmd) with
    | Error e -> errorText e
    | Ok _ -> failwithf "expected an error for %A" argv

// The parser without `Command.check` in front of it.
let private parserError (argv: string list) (cmd: Command) : string =
    match Parser.parseCommand (fun _ -> None) { App.defaultOptions with Messages = Some probe } cmd.Name cmd [] argv with
    | Error e -> errorText e
    | Ok _ -> failwithf "expected an error for %A" argv

let private warningsOf (argv: string list) (env: (string * string) list) (cmd: Command) : string =
    match Cli.parse (Cli.defaults |> Cli.withEnv env) argv (p cmd) with
    | Ok m -> Matches.warnings m |> List.map (Warning.renderMessages probe theme) |> String.concat "\n"
    | Error e -> failwithf "unexpected error: %s" (errorText e)

let private flag id = Arg.create id |> Arg.long id |> Arg.flag

// The management subcommand: its help and every outcome of its subcommands, worded with the probe record.
let private pluginTexts () : string list =
    let opts = PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "/data/plugins"
    let app (o: PluginHostOptions) =
        Command.create "app" |> Command.subcommand (Command.create "build" |> Command.handler (fun _ -> 0)) |> p |> Plugins.enable o
    let foo = "/data/plugins/foo/app-foo"
    let fresh () =
        let f = Fake(Os.Linux, [ "HOME", "/home/u" ])
        f.Answer(foo, Ok(envelope "app" "foo" "Do foo"))
        f.File("/src/app-foo", "x")
        f.File("/src/app-mute", "x")
        f.File("/src/app-build", "x")
        f
    let go (f: Fake) (o: PluginHostOptions) (argv: string list) =
        let r = runPlugins f.Env [ "PATH", "/usr/local/bin" ] ("plugin" :: argv) (app o)
        r.Stdout + r.Stderr
    let help = [ []; [ "list" ]; [ "describe" ]; [ "exec" ]; [ "install" ]; [ "upgrade" ]; [ "remove" ] ] |> List.map (fun a -> runApp ("plugin" :: a @ [ "--help" ]) (app opts))
    let onPath = Fake(Os.Linux, [ "HOME", "/home/u" ])
    onPath.Plugin(foo, Ok(envelope "app" "foo" "Do foo"))
    onPath.Vars.["PATH"] <- "/usr/local/bin"
    onPath.Exe "/usr/local/bin/app-foo"
    onPath.Exe "/usr/local/bin/app-bar"
    let windows = Fake(Os.Windows, [])
    windows.Exe "C:\\p\\foo\\app-foo.cmd"
    let noSource = Fake(Os.Linux, [ "HOME", "/home/u" ])
    noSource.Plugin(foo, Ok(envelope "app" "foo" "Do foo"))
    noSource.File("/data/plugins/index.json", """{ "indexVersion": 1, "plugins": [ { "name": "foo", "path": "/data/plugins/foo/app-foo", "source": "", "version": null, "pin": null, "describe": null } ] }""")
    let installed = fresh ()
    let _ = go installed opts [ "install"; "/src/app-foo" ]
    let failing = fresh ()
    failing.FailWrites <- true
    let hooked = opts |> PluginHostOptions.installers [ Installer.localFile |> Installer.withUninstall (fun _ _ -> Error "busy") ]
    let hookedFake = fresh ()
    let _ = go hookedFake hooked [ "install"; "/src/app-foo" ]
    help
    @ [ go onPath (opts |> PluginHostOptions.searchPath) [ "list" ]
        go (Fake(Os.Linux, [])) opts [ "list" ]
        go windows (PluginHostOptions.create "app" |> PluginHostOptions.managedDirectory "C:\\p") [ "list" ]
        go (fresh ()) opts [ "install"; "/src/app-mute" ]
        go installed opts [ "install"; "/src/app-foo" ]
        go (fresh ()) opts [ "install"; "/src/missing" ]
        go (fresh ()) opts [ "install"; "https://example.com/app-foo" ]
        go (fresh ()) opts [ "install"; "/src/app-foo"; "--pin"; "v1" ]
        go (fresh ()) opts [ "install"; "/src/APP" ]
        go (fresh ()) opts [ "install"; "/src/app-build" ]
        go (fresh ()) opts [ "install"; "/src/app-foo"; "--name"; "Not Valid" ]
        go hookedFake hooked [ "remove"; "foo" ]
        go (fresh ()) (opts |> PluginHostOptions.noManagedDirectory) [ "install"; "/src/app-foo" ]
        go failing opts [ "install"; "/src/app-foo" ]
        go installed opts [ "upgrade"; "foo" ]
        go (Fake(Os.Linux, [])) opts [ "upgrade"; "--all" ]
        go installed opts [ "upgrade" ]
        go installed opts [ "upgrade"; "nope" ]
        go onPath (opts |> PluginHostOptions.searchPath) [ "upgrade"; "foo" ]
        go noSource opts [ "upgrade"; "foo" ]
        go installed opts [ "remove"; "foo" ]
        go (fresh ()) opts [ "describe"; "nope" ]
        go (fresh ()) opts [ "exec"; "nope" ] ]
    @ [ (let f = fresh ()
         f.Exe "/data/plugins/mute/app-mute"
         go f opts [ "describe"; "mute" ]) ]

let private corpus () : string list =
    let styleValues =
        [ PossibleValue.create "plain" |> PossibleValue.help "Plain" |> PossibleValue.alias "p"
          PossibleValue.create "fancy" |> PossibleValue.help "Fancy"
          PossibleValue.create "old" |> PossibleValue.deprecated "use plain" ]
    let big =
        Command.create "big"
       
        |> Command.version "1.0"
        |> Command.about "About"
        |> Command.example "big --x" "Do x"
        |> Command.showConfigKeys
        |> Command.arg (Arg.create "name" |> Arg.long "name" |> Arg.required |> Arg.env "BIG_NAME" |> Arg.help "Name")
        |> Command.arg (Arg.create "style" |> Arg.long "style" |> Arg.defaultValue "plain" |> Arg.possibleValuesWith styleValues |> Arg.help "Style")
        |> Command.arg (Arg.create "color" |> Arg.long "color" |> Arg.defaultMissingValue "always" |> Arg.help "Colour")
        |> Command.arg (Arg.create "old" |> Arg.long "old" |> Arg.flag |> Arg.deprecated "no longer needed")
        |> Command.arg (Arg.create "files" |> Arg.positional 1 |> Arg.numArgs 0 5)
        |> Command.defaultSubcommand "serve"
        |> Command.subcommand (Command.create "serve" |> Command.about "Serve" |> Command.arg (Arg.create "port" |> Arg.long "port"))
        |> Command.subcommand (Command.create "gone" |> Command.about "Gone" |> Command.deprecated "use serve")
    let required = Command.create "req" |> Command.arg (Arg.create "name" |> Arg.long "name" |> Arg.required)
    let withPositional = Command.create "pos" |> Command.arg (Arg.create "file" |> Arg.positional 1)
    let withSubs =
        Command.create "tool"
        |> Command.subcommand (Command.create "build")
        |> Command.subcommand (Command.create "bundle")
    let subRequired = Command.create "tool" |> Command.subcommandRequired |> Command.subcommand (Command.create "build")
    let infer = withSubs |> Command.inferSubcommands |> Command.inferLongArgs |> Command.arg (flag "verbose") |> Command.arg (flag "version2")
    let inferLong =
        Command.create "il" |> Command.inferLongArgs |> Command.arg (flag "verbose") |> Command.arg (flag "verify")
    let two = Command.create "two" |> Command.arg (Arg.create "pair" |> Arg.positional 1 |> Arg.numArgs 2 2)
    let one = Command.create "one" |> Command.arg (Arg.create "one" |> Arg.positional 1 |> Arg.numArgs 1 1)
    let eq = Command.create "eq" |> Command.arg (Arg.create "opt" |> Arg.long "opt" |> Arg.requireEquals)
    let rels =
        Command.create "rel"
        |> Command.arg (Arg.create "a" |> Arg.long "a" |> Arg.conflictsWith "b")
        |> Command.arg (flag "b")
        |> Command.arg (Arg.create "c" |> Arg.long "c" |> Arg.requires "d")
        |> Command.arg (Arg.create "d" |> Arg.long "d")
        |> Command.arg (Arg.create "mode" |> Arg.long "mode")
        |> Command.arg (Arg.create "remote" |> Arg.long "remote" |> Arg.requiredIfEq "mode" "remote")
        |> Command.arg (Arg.create "u1" |> Arg.long "u1" |> Arg.requiredUnlessAll [ "x1" ])
        |> Command.arg (Arg.create "u2" |> Arg.long "u2" |> Arg.requiredUnlessAll [ "x1"; "x2" ])
        |> Command.arg (Arg.create "u3" |> Arg.long "u3" |> Arg.requiredUnlessAll [ "x1"; "x2"; "x3" ])
        |> Command.arg (flag "x1") |> Command.arg (flag "x2") |> Command.arg (flag "x3")
        |> Command.arg (Arg.create "solo" |> Arg.long "solo" |> Arg.flag |> Arg.exclusive)
    let groups =
        Command.create "grp"
        |> Command.arg (flag "ga" |> Arg.group "g") |> Command.arg (flag "gb" |> Arg.group "g")
        |> Command.group "g" [] true false
    let hiddenValues =
        Command.create "hv"
        |> Command.arg (Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValuesWith [ PossibleValue.create "secret" |> PossibleValue.hidden ])
    let envFlags =
        Command.create "ef"
        |> Command.arg (flag "on" |> Arg.env "EF_ON")
        |> Command.arg (Arg.create "n" |> Arg.long "n" |> Arg.count |> Arg.env "EF_N")
    let cfgArgs =
        Command.create "cf"
        |> Command.arg (flag "on")
        |> Command.arg (Arg.create "n" |> Arg.long "n" |> Arg.count)
        |> Command.arg (Arg.create "one" |> Arg.long "one")
    let badDefault =
        Command.create "bd"
        |> Command.arg (Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "a"; "b" ] |> Arg.defaultValue "zz")
    let badMissing =
        Command.create "bm"
        |> Command.arg (Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "a"; "b" ] |> Arg.defaultMissingValue "zz")
    let invalidDef = Command.create "inv" |> Command.arg (flag "x") |> Command.arg (flag "x")
    let deprec =
        Command.create "dep"
        |> Command.arg (Arg.create "old" |> Arg.long "old" |> Arg.flag |> Arg.deprecated "gone" |> Arg.env "DEP_OLD")
        |> Command.arg (Arg.create "new" |> Arg.long "new" |> Arg.flag |> Arg.deprecatedAlias "legacy" "renamed")
        |> Command.arg (Arg.create "v" |> Arg.long "v" |> Arg.possibleValuesWith [ PossibleValue.create "x" |> PossibleValue.deprecated "use y"; PossibleValue.create "y" ])
        |> Command.subcommand (Command.create "old-sub" |> Command.deprecated "use new-sub")
        |> Command.subcommand (Command.create "new-sub" |> Command.deprecatedAlias "legacy-sub" "renamed")
    let completion = Command.create "cc" |> p |> App.withCompletionCommand
    let responses = Command.create "rf" |> Command.arg (flag "x") |> p |> App.responseFiles "@"
    let rfError (read: string -> string option) (word: string) =
        match App.expandResponseFiles read [ word ] responses with
        | Error e -> errorText e
        | Ok _ -> failwith "expected a response file error"
    let configErr (mode: UnknownConfigKeys) =
        let c = Command.create "ck" |> Command.arg (Arg.create "port" |> Arg.long "port") |> p |> App.configUnknownKeys mode
        let cfg = Config.ofList "t.yaml" [ "prot", [ "1" ] ]
        c, cfg
    let rejectCmd, rejectCfg = configErr UnknownConfigKeys.Reject
    let warnCmd, warnCfg = configErr UnknownConfigKeys.Warn
    let cfgErrors =
        [ [ "on", [ "maybe" ] ]
          [ "n", [ "x" ] ]
          [ "one", [ "a"; "b" ] ] ]
        |> List.map (fun entries ->
            match Cli.parseWith (Config.ofList "t.yaml" entries) Cli.defaults [] (p cfgArgs) with
            | Error e -> errorText e
            | Ok _ -> failwith "expected a config error")
    let warnLines =
        let out = System.Text.StringBuilder()
        let io = edgeIo (fun _ -> None) false false out out
        App.parseIn io (ParseInput.defaults |> ParseInput.withConfig warnCfg) [] warnCmd |> ignore
        out.ToString()
    [ // help, both forms, and version
      run [ "-h" ] big
      run [ "--help" ] big
      run [ "-V" ] big
      run [ "--help" ] (big |> Command.subcommand (Command.create "x"))
      // errors
      parseError [] required
      parseError [ "--nme" ] required
      parseError [ "-x" ] withPositional
      parseError [ "biuld" ] withSubs
      parseError [ "bu" ] infer
      parseError [ "--ver" ] inferLong
      parseError [ "--name" ] required
      parseError [ "--style"; "fnacy"; "--name"; "n" ] big
      parseError [ "--mode"; "x" ] hiddenValues
      parseError [ "a"; "b" ] one
      parseError [ "--verbose=yes" ] (Command.create "fl" |> Command.arg (flag "verbose"))
      parseError [ "a" ] two
      parseError [ "--opt"; "v" ] eq
      parseError [ "--a"; "1"; "--b"; "--u1"; "1"; "--u2"; "1"; "--u3"; "1" ] rels
      parseError [ "--c"; "1"; "--u1"; "1"; "--u2"; "1"; "--u3"; "1" ] rels
      parseError [ "--mode"; "remote"; "--u1"; "1"; "--u2"; "1"; "--u3"; "1" ] rels
      parseError [ "--solo"; "--b" ] rels
      parseError [] rels
      parseError [ "--x1" ] rels
      parseError [ "--x1"; "--x2" ] rels
      parseError [] subRequired
      parseError [ "--ga"; "--gb" ] groups
      parseError [] groups
      // `Command.check` rejects these definitions first; the parser still words the reason when it is
      // called directly
      parserError [] badDefault
      parserError [ "--mode" ] badMissing
      parseError [ "--bogus" ] invalidDef
      parseError [] (Command.create "x" |> Command.arg (flag "x") |> Command.arg (flag "x"))
      // reasons from the environment and config
      (match Cli.parse (Cli.defaults |> Cli.withEnv [ "EF_ON", "maybe" ]) [] (p envFlags) with
       | Error e -> errorText e
       | Ok _ -> failwith "expected an env error")
      (match Cli.parse (Cli.defaults |> Cli.withEnv [ "EF_N", "x" ]) [] (p envFlags) with
       | Error e -> errorText e
       | Ok _ -> failwith "expected an env error")
      yield! cfgErrors
      (match Cli.parseWith rejectCfg Cli.defaults [] rejectCmd with
       | Error e -> errorText e
       | Ok _ -> failwith "expected an unknown key error")
      warnLines
      // response files
      rfError (fun _ -> None) "@missing"
      rfError (fun _ -> Some "@loop") "@loop"
      (match App.expandResponseFiles (fun n -> Some("@" + n + "x")) [ "@a" ] (responses |> App.responseFilesWithDepth "@" 2) with
       | Error e -> errorText e
       | Ok _ -> failwith "expected a depth error")
      // warnings
      warningsOf [ "--old"; "--legacy"; "--v"; "x"; "old-sub" ] [ "DEP_OLD", "1" ] deprec
      warningsOf [ "legacy-sub" ] [] deprec
      warningsOf [] [ "DEP_OLD", "1" ] deprec
      // the built-in completion subcommand
      runApp [ "completion"; "--help" ] completion
      // the plugin management subcommand
      yield! pluginTexts () ]

[<Fact>]
let ``every message key is used by a built-in message`` () =
    let text = String.concat "\n" (corpus ())
    let unused = keys |> List.filter (fun k -> not (text.Contains(marker k)))
    Assert.True(unused.IsEmpty, "message keys no built-in text uses: " + String.concat ", " unused)

// English wording of Flap's own text. With the probe record none of it may appear: when it does, a built-in
// message is not going through the `Messages` record.
let private englishPhrases =
    [ "Usage"; "Options"; "Arguments"; "Commands"; "Examples"; "Possible values"; "error:"; "tip:"; "warning:"
      "[default"; "[env"; "[possible"; "[config"; "(default)"; "deprecated"; "Print help"; "Print version"; "Print this message"
      "unexpected"; "unrecognized"; "ambiguous"; "required"; "invalid value"; "similar"; "more values"; "equal sign"
      "cannot be used"; "to also be provided"; "is given"; "are given"; "from environment"; "from config"; "expected"
      "response file"; "includes itself"; "nested"; "cannot be read"; "not an accepted"; "Installing"; "Generate the"
      "The shell to generate"; "how to install"; "unknown key"; "to pass '"; "a subcommand is"
      "Manage plugins"; "No plugins found"; "Installed plugin"; "is already installed"; "built-in command, so"
      "found but not enabled"; "describe itself"; "no plugin named"; "cannot remove"; "not a valid plugin name" ]

[<Fact>]
let ``no built-in message bypasses the record`` () =
    // the markers name their key (`⟦HeadingUsage|`): drop the names, keep what is around them
    let text = System.Text.RegularExpressions.Regex.Replace(String.concat "\n" (corpus ()), "⟦[A-Za-z.]+\\|", "⟦")
    let leaked = englishPhrases |> List.filter (fun w -> text.Contains(w, System.StringComparison.Ordinal))
    Assert.True(leaked.IsEmpty, "English text that did not come from the record: " + String.concat " | " leaked)

[<Fact>]
let ``the probe has a field for every key`` () =
    Assert.True(keys.Length > 70)
    Assert.Equal(keys.Length, (List.distinct keys).Length)

// --- English is the default ---

[<Fact>]
let ``the English record is the default`` () =
    let cmd =
        Command.create "app" |> Command.version "1"
        |> Command.arg (Arg.create "name" |> Arg.long "name" |> Arg.required |> Arg.env "APP_NAME")
    let explicit = cmd |> App.ofCommand |> App.messages Messages.english
    for argv in [ [ "-h" ]; [ "--help" ]; [ "--bogus" ]; []; [ "--name" ] ] do
        Assert.Equal(runApp argv (App.ofCommand cmd), runApp argv explicit)

// --- a custom record applied everywhere ---

let private shouty =
    { Messages.english with
        HeadingUsage = "USAGE"
        HeadingOptions = "OPTS"
        LabelError = "ERR:"
        LabelTip = "TIP:"
        ErrUnexpectedArgument = fun a -> "no such argument " + a
        TipSimilarArgument = fun s -> "try " + s
        HelpShort = "short help" }

let private custom =
    Command.create "app"
    |> Command.arg (Arg.create "name" |> Arg.long "name")
    |> Command.subcommand (Command.create "send" |> Command.arg (Arg.create "to" |> Arg.long "to"))
    |> App.ofCommand
    |> App.messages shouty

[<Fact>]
let ``a custom record is applied to help, errors and tips`` () =
    let help = runApp [ "-h" ] custom
    Assert.Contains("USAGE: app", help)
    Assert.Contains("OPTS:", help)
    Assert.Contains("short help", help)
    Assert.DoesNotContain("Usage:", help)
    let err = runApp [ "--nam" ] custom
    Assert.Contains("ERR: no such argument --nam", err)
    Assert.Contains("TIP: try --name", err)
    Assert.Contains("USAGE: app", err)

[<Fact>]
let ``subcommands inherit the record`` () =
    let help = runApp [ "send"; "-h" ] custom
    Assert.Contains("USAGE: app send", help)
    Assert.Contains("OPTS:", help)
    let err = runApp [ "send"; "--bogus" ] custom
    Assert.Contains("ERR: no such argument --bogus", err)
    Assert.Contains("USAGE: app send", err)
    // `help send` too
    Assert.Contains("USAGE: app send", runApp [ "help"; "send" ] custom)

[<Fact>]
let ``the colon is part of the template so a language can space it`` () =
    let french = { Messages.english with HeadingUsage = "Utilisation"; HeadingOptions = "Options"; HeadingColon = " :" }
    let help = runApp [ "-h" ] (custom |> App.messages french)
    Assert.Contains("Utilisation : app", help)
    Assert.Contains("Options :", help)

[<Fact>]
let ``plurals and word order are the template's business`` () =
    let m =
        { Messages.english with
            ErrRequired = fun n -> if n = 1 then "one is missing:" else string n + " are missing:"
            ErrAmbiguousSubcommand = fun a cs -> String.concat "/" cs + " could be meant by " + a }
    let two = Command.create "t" |> Command.arg (Arg.create "a" |> Arg.long "a" |> Arg.required) |> Command.arg (Arg.create "b" |> Arg.long "b" |> Arg.required) |> App.ofCommand |> App.messages m
    Assert.Contains("2 are missing:", runApp [] two)
    let one = Command.create "t" |> Command.arg (Arg.create "a" |> Arg.long "a" |> Arg.required) |> App.ofCommand |> App.messages m
    Assert.Contains("one is missing:", runApp [] one)
    let subs = Command.create "t" |> Command.inferSubcommands |> Command.subcommand (Command.create "build") |> Command.subcommand (Command.create "bundle") |> App.ofCommand |> App.messages m
    Assert.Contains("build/bundle could be meant by bu", runApp [ "bu" ] subs)

[<Fact>]
let ``the usage line wraps after a label of any width`` () =
    let long = { Messages.english with HeadingUsage = "Gebrauchsanweisung" }
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "alpha" |> Arg.long "alpha" |> Arg.required)
        |> Command.arg (Arg.create "beta" |> Arg.long "beta" |> Arg.required)
        |> Command.arg (Arg.create "gamma" |> Arg.long "gamma" |> Arg.required)
        |> App.ofCommand
        |> App.messages long
        |> App.helpWidth 40
    let lines = (runApp [ "-h" ] c).Split('\n') |> Array.filter (fun l -> l.StartsWith "Gebrauchsanweisung:" || l.StartsWith "                   ")
    Assert.True(lines.Length >= 2)
    Assert.StartsWith(String.replicate 19 " ", lines.[1])

[<Fact>]
let ``the completion command is worded with the messages set before it`` () =
    let m = { Messages.english with CompletionAbout = "ABOUT-COMPLETION" }
    let c = Command.create "app" |> App.ofCommand |> App.messages m |> App.withCompletionCommand
    Assert.Contains("ABOUT-COMPLETION", runApp [ "-h" ] c)

[<Fact>]
let ``messagesOf is the record set, or English`` () =
    Assert.Equal("error:", (App.messagesOf (App.ofCommand (Command.create "a"))).LabelError)
    Assert.Equal("ERR:", (App.messagesOf custom).LabelError)
    match App.tryParse [ "--bogus" ] custom with
    | Error e -> Assert.StartsWith("ERR: no such argument --bogus", ParseError.renderMessages (App.messagesOf custom) Theme.plain e)
    | Ok _ -> failwith "expected an error"
