module Flap.Tests.HelpModelTests

open Xunit
open Flap
open Flap.Console

// A tree with most of what help can show: texts, examples, headings, hidden items, a global and subcommands.
let private tree =
    let name = Arg.create "name" |> Arg.short 'n' |> Arg.long "name" |> Arg.required |> Arg.help "Who" |> Arg.env "APP_NAME"
    let mode =
        Arg.create "mode"
        |> Arg.long "mode"
        |> Arg.defaultValue "fast"
        |> Arg.possibleValues [ "fast"; "slow" ]
        |> Arg.help "Speed"
        |> Arg.longHelp "Speed.\n\nSlow is thorough."
        |> Arg.helpHeading "Tuning"
    let secret = Arg.create "secret" |> Arg.long "secret" |> Arg.flag |> Arg.hidden
    let quiet = Arg.create "quiet" |> Arg.long "quiet" |> Arg.flag |> Arg.hideShortHelp |> Arg.help "Hush"
    let input = Arg.create "input" |> Arg.positional 1 |> Arg.help "The input"
    let verbose = Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag |> Arg.global' |> Arg.help "Chatty"
    let add =
        Command.create "add"
        |> Command.about "Add a remote"
        |> Command.arg (Arg.create "url" |> Arg.positional 1 |> Arg.required)
    let rm = Command.create "rm" |> Command.about "Remove one" |> Command.helpHeading "Dangerous"
    let old = Command.create "old" |> Command.hidden
    let remote =
        Command.create "remote" |> Command.about "Manage remotes" |> Command.subcommands [ add; rm; old ]
    Command.create "app"
    |> Command.about "Short about"
    |> Command.longAbout "Long about"
    |> Command.beforeHelp "Before"
    |> Command.afterHelp "After"
    |> Command.example "app -n x" "Run it"
    |> Command.version "1.0"
    |> Command.args [ name; mode; secret; quiet; input; verbose ]
    |> Command.subcommand remote

let private groupOf heading (g: HelpGroup<'T> list) = g |> List.find (fun x -> x.Heading = heading)
let private ids (g: HelpGroup<HelpArg>) = g.Items |> List.map (fun a -> a.Id)

[<Fact>]
let ``short page: texts, usage and groups`` () =
    let p = Help.page Messages.english false "app" tree []
    Assert.Equal("app", p.Path)
    Assert.False p.Long
    Assert.Equal(Some "Short about", p.About)
    Assert.Equal(Some "Before", p.Before)
    Assert.Equal(Some "After", p.After)
    Assert.Equal("app --name <NAME> [OPTIONS] [<INPUT>] [COMMAND]", p.Usage.Text)
    Assert.Empty p.Examples
    Assert.Equal<string list>([ "Arguments"; "Options"; "Tuning" ], p.Args |> List.map (fun g -> g.Heading))
    Assert.Equal<string list>([ "input" ], ids (groupOf "Arguments" p.Args))

[<Fact>]
let ``options: own args, then globals, then built-ins; hidden items left out`` () =
    let p = Help.page Messages.english true "app" tree []
    // `secret` is hidden; `quiet` is hidden from -h only, so it is in --help.
    Assert.Equal<string list>([ "name"; "quiet"; "verbose"; "help"; "version" ], ids (groupOf "Options" p.Args))
    let s = Help.page Messages.english false "app" tree []
    Assert.Equal<string list>([ "name"; "verbose"; "help"; "version" ], ids (groupOf "Options" s.Args))

[<Fact>]
let ``globals the command inherits are marked`` () =
    let verbose = tree.Args |> List.find (fun a -> a.Id = "verbose")
    let sub = tree.Subcommands.Head
    let p = Help.page Messages.english false "app remote" sub [ verbose ]
    let v = (groupOf "Options" p.Args).Items |> List.find (fun a -> a.Id = "verbose")
    Assert.True v.Inherited
    Assert.False v.Builtin

[<Fact>]
let ``long page: long about, examples, long text paragraphs`` () =
    let p = Help.page Messages.english true "app" tree []
    Assert.True p.Long
    Assert.Equal(Some "Long about", p.About)
    Assert.Equal<(string * string) list>([ "app -n x", "Run it" ], p.Examples)
    let mode = (groupOf "Tuning" p.Args).Items.Head
    Assert.Equal<string list>([ "Speed."; "Slow is thorough." ], mode.Paragraphs)
    let short = (groupOf "Tuning" (Help.page Messages.english false "app" tree []).Args).Items.Head
    Assert.Equal<string list>([ "Speed" ], short.Paragraphs)

[<Fact>]
let ``args carry labels, defaults, env, possible values and the built-ins`` () =
    let p = Help.page Messages.english false "app" tree []
    let opts = groupOf "Options" p.Args
    let name = opts.Items |> List.find (fun a -> a.Id = "name")
    Assert.Equal("-n, --name <NAME>", LabelPart.plain name.Label)
    Assert.Equal(Some "APP_NAME", name.Env)
    Assert.True name.Required
    let mode = (groupOf "Tuning" p.Args).Items.Head
    Assert.Equal(Some "fast", mode.Default)
    Assert.Equal<string list>([ "fast"; "slow" ], mode.PossibleValues |> List.map (fun v -> v.Name))
    let help = opts.Items |> List.find (fun a -> a.Id = "help")
    Assert.True help.Builtin
    Assert.Equal<string list>([ "Print help (see more with '--help')" ], help.Paragraphs)

[<Fact>]
let ``commands: the default group ends with help, headings and hidden commands`` () =
    let p = Help.page Messages.english false "app remote" (tree.Subcommands.Head) []
    Assert.Equal<string list>([ "Commands"; "Dangerous" ], p.Commands |> List.map (fun g -> g.Heading))
    Assert.Equal<string list>([ "add"; "help" ], (groupOf "Commands" p.Commands).Items |> List.map (fun c -> c.Name))
    Assert.True (groupOf "Commands" p.Commands).Items.[1].Builtin
    Assert.Equal<string list>([ "rm" ], (groupOf "Dangerous" p.Commands).Items |> List.map (fun c -> c.Name))
    let all = Help.pageWith Messages.english true false "app remote" (tree.Subcommands.Head) []
    Assert.Contains("old", (groupOf "Commands" all.Commands).Items |> List.map (fun c -> c.Name))

[<Fact>]
let ``IncludeHidden lists hidden args and flags them`` () =
    let p = Help.pageWith Messages.english true true "app" tree []
    let secret = (groupOf "Options" p.Args).Items |> List.find (fun a -> a.Id = "secret")
    Assert.True secret.Hidden

[<Fact>]
let ``a command without subcommands has no Commands groups`` () =
    Assert.Empty (Help.page Messages.english false "x" (Command.create "x") []).Commands

// --- the renderer hook ---

let private markdown : HelpRenderer =
    fun ctx page ->
        let argLine (a: HelpArg) = "- " + LabelPart.plain a.Label + " " + String.concat " " a.Paragraphs
        [ yield "# " + page.Path + (if page.Long then " (long)" else "")
          yield! page.About |> Option.toList
          for g in page.Args do
              yield "## " + g.Heading
              yield! g.Items |> List.map argLine ]
        |> String.concat "\n"

// `help <sub>` is only a subcommand lookup when the root has no unfilled positional.
let private noInput = { tree with Args = tree.Args |> List.filter (fun a -> a.Id <> "input") }
let private custom = noInput |> App.ofCommand |> App.helpRenderer markdown

let private helpOf argv cmd =
    match App.tryParse argv cmd with
    | Error(DisplayHelp _ as e) -> App.renderErrorWith (fun _ -> None) false false cmd e
    | _ -> failwith "expected help"

[<Fact>]
let ``renderer draws -h and --help of the root`` () =
    Assert.StartsWith("# app\nShort about\n## Options\n- -n, --name <NAME> Who", helpOf [ "-h" ] custom)
    Assert.StartsWith("# app (long)\nLong about", helpOf [ "--help" ] custom)

[<Fact>]
let ``renderer is inherited by subcommands: sub --help and help sub`` () =
    Assert.StartsWith("# app remote add (long)", helpOf [ "remote"; "add"; "--help" ] custom)
    Assert.StartsWith("# app remote add (long)", helpOf [ "help"; "remote"; "add" ] custom)
    Assert.StartsWith("# app remote\n", helpOf [ "remote"; "-h" ] custom)
    Assert.StartsWith("# app (long)", helpOf [ "help" ] custom)

[<Fact>]
let ``renderer receives the theme and width`` () =
    let seen = ref None
    let spy : HelpRenderer = fun ctx _ -> seen.Value <- Some ctx; "x"
    let c = tree |> App.ofCommand |> App.helpRenderer spy |> App.helpWidth 70 |> App.theme Theme.winter
    // Parsing only records what was asked for; the renderer is called when the error is drawn, in the theme given
    // (plain here, as for a stream that does not colour).
    match App.tryParse [ "-h" ] c with
    | Error(DisplayHelp _ as e) ->
        Assert.True(seen.Value.IsNone)
        Assert.Equal("x", ParseError.renderUsing c.Look.HelpRenderer { Theme = Theme.plain; Width = c.Look.HelpWidth; Messages = Messages.english } e)
    | _ -> failwith "expected help"
    Assert.Equal(Some 70, seen.Value.Value.Width)
    Assert.Equal("x", Style.render seen.Value.Value.Theme.Header "x")

[<Fact>]
let ``the built-in renderer is the default and can be called by a custom one`` () =
    let viaHook = tree |> App.ofCommand |> App.helpRenderer Help.renderPage
    Assert.Equal(helpOf [ "--help" ] (App.ofCommand tree), helpOf [ "--help" ] viaHook)
    Assert.Equal(helpOf [ "-h" ] (App.ofCommand tree), helpOf [ "-h" ] viaHook)

[<Fact>]
let ``errors still use the built-in usage line`` () =
    match App.tryParse [ "--nope" ] custom with
    | Error e -> Assert.Contains("Usage: app --name <NAME>", ParseError.render e)
    | Ok _ -> failwith "expected an error"
