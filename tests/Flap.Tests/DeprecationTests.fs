module Flap.Tests.DeprecationTests

open Xunit
open Flap
open Flap.Tests.HandlerTests

let parseOk argv cmd =
    match Command.tryParse argv cmd with
    | Ok m -> m
    | Error e -> failwith (ParseError.render e)

let texts (m: Matches) = Matches.warnings m |> List.map Warning.render

let outputArg = Arg.create "output" |> Arg.short 'o' |> Arg.long "output" |> Arg.help "Where to write"
let oldArg = Arg.create "out" |> Arg.short 'O' |> Arg.long "out" |> Arg.deprecatedWith "renamed" "--output"
let format =
    Arg.create "format"
    |> Arg.long "format"
    |> Arg.possibleValuesWith
        [ PossibleValue.create "json"
          PossibleValue.create "xml" |> PossibleValue.deprecatedWith "XML is going away" "json" |> PossibleValue.alias "xm" ]
    |> Arg.defaultValue "json"

let app =
    Command.create "app"
    |> Command.args [ outputArg; oldArg; format ]
    |> Command.subcommand (Command.create "list" |> Command.deprecatedAlias "ls" "use the full name" |> Command.handler (fun _ -> 0))
    |> Command.subcommand (Command.create "old" |> Command.deprecatedWith "use list" "list" |> Command.handler (fun _ -> 0))
    |> Command.subcommand (
        Command.create "remote"
        |> Command.subcommand (Command.create "add" |> Command.deprecated "gone" |> Command.arg (Arg.create "n" |> Arg.long "n" |> Arg.deprecated "never worked"))
    )
    |> Command.handler (fun ctx ->
        ctx.Out "ran\n"
        0)

// ---- args ----

[<Fact>]
let ``a deprecated arg warns, with its replacement, and is still accepted`` () =
    let m = parseOk [ "--out"; "x" ] app
    Assert.Equal(Some "x", Matches.tryString "out" m)
    Assert.Equal<string list>([ "warning: argument '--out' is deprecated: renamed; use '--output' instead" ], texts m)

[<Fact>]
let ``the warning names the spelling that was used`` () =
    let m = parseOk [ "-O"; "x" ] app
    Assert.Equal<string list>([ "warning: argument '-O' is deprecated: renamed; use '--output' instead" ], texts m)

[<Fact>]
let ``no warning when the deprecated arg is not used, and each subject warns once`` () =
    Assert.Empty(Matches.warnings (parseOk [ "--output"; "x" ] app))
    Assert.Equal(1, (parseOk [ "--out"; "a"; "--out"; "b" ] app |> Matches.warnings).Length)

[<Fact>]
let ``a deprecated arg without a replacement`` () =
    let cmd = Command.create "app" |> Command.arg (Arg.create "x" |> Arg.long "x" |> Arg.flag |> Arg.deprecated "do not use")
    Assert.Equal<string list>([ "warning: argument '--x' is deprecated: do not use" ], texts (parseOk [ "--x" ] cmd))

[<Fact>]
let ``a deprecated flag and a positional warn`` () =
    let cmd =
        Command.create "app"
        |> Command.arg (Arg.create "file" |> Arg.positional 1 |> Arg.deprecated "use --input")
    Assert.Equal(1, (parseOk [ "a.txt" ] cmd |> Matches.warnings).Length)

[<Fact>]
let ``an environment variable of a deprecated arg warns`` () =
    let cmd = Command.create "app" |> Command.arg (Arg.create "tok" |> Arg.long "tok" |> Arg.env "APP_TOK" |> Arg.deprecated "use APP_TOKEN")
    match Command.tryParseWith (fun k -> if k = "APP_TOK" then Some "v" else None) [] cmd with
    | Ok m ->
        Assert.Equal<string list>([ "warning: argument '--tok' (from environment variable APP_TOK) is deprecated: use APP_TOKEN" ], texts m)
    | Error e -> failwith (ParseError.render e)

// ---- aliases ----

[<Fact>]
let ``a deprecated arg alias warns, the main spelling does not`` () =
    let cmd =
        Command.create "app"
        |> Command.arg (Arg.create "colour" |> Arg.long "colour" |> Arg.deprecatedAlias "color" "use the British spelling")
    Assert.Equal<string list>(
        [ "warning: alias '--color' of '--colour' is deprecated: use the British spelling; use '--colour' instead" ],
        texts (parseOk [ "--color"; "red" ] cmd)
    )
    Assert.Empty(Matches.warnings (parseOk [ "--colour"; "red" ] cmd))

[<Fact>]
let ``a deprecated command alias warns and still runs the command`` () =
    let m = parseOk [ "ls" ] app
    Assert.Equal(Some "list", Matches.subcommand m |> Option.map fst)
    Assert.Equal<string list>([ "warning: alias 'ls' of subcommand 'app list' is deprecated: use the full name; use 'list' instead" ], texts m)
    Assert.Empty(Matches.warnings (parseOk [ "list" ] app))

// ---- possible values ----

[<Fact>]
let ``a deprecated possible value warns when typed, also through an alias`` () =
    let m = parseOk [ "--format"; "xml" ] app
    Assert.Equal(Some "xml", Matches.tryString "format" m)
    Assert.Equal<string list>([ "warning: value 'xml' of '--format' is deprecated: XML is going away; use 'json' instead" ], texts m)
    Assert.Equal(Some "xml", Matches.tryString "format" (parseOk [ "--format"; "xm" ] app))
    Assert.Equal(1, (parseOk [ "--format"; "xm" ] app |> Matches.warnings).Length)

[<Fact>]
let ``other values and defaults do not warn`` () =
    Assert.Empty(Matches.warnings (parseOk [ "--format"; "json" ] app))
    let xmlDefault = Command.create "app" |> Command.arg (format |> Arg.defaultValue "xml")
    Assert.Empty(Matches.warnings (parseOk [] xmlDefault))

// ---- subcommands ----

[<Fact>]
let ``a deprecated subcommand warns`` () =
    let m = parseOk [ "old" ] app
    Assert.Equal<string list>([ "warning: subcommand 'app old' is deprecated: use list; use 'list' instead" ], texts m)

[<Fact>]
let ``warnings of nested commands reach the root, in order`` () =
    let m = parseOk [ "--out"; "x"; "remote"; "add"; "--n"; "1" ] app
    Assert.Equal<string list>(
        [ "warning: argument '--out' is deprecated: renamed; use '--output' instead"
          "warning: subcommand 'app remote add' is deprecated: gone"
          "warning: argument '--n' is deprecated: never worked" ],
        texts m
    )

[<Fact>]
let ``apps that use nothing deprecated have no warnings`` () =
    Assert.Empty(Matches.warnings (parseOk [] (Command.create "app" |> Command.arg outputArg)))

// ---- output: stderr only ----

let capture (argv: string list) (cmd: Command) =
    let out, err = System.Text.StringBuilder(), System.Text.StringBuilder()
    let m = Command.parseWith (fun _ -> None) (out.Append >> ignore) (err.Append >> ignore) (fun c -> failwithf "exit %d" c) argv cmd
    m, out.ToString(), err.ToString()

[<Fact>]
let ``parse prints warnings to stderr and never to stdout`` () =
    let _, out, err = capture [ "--out"; "x"; "--format"; "xml" ] app
    Assert.Equal("", out)
    Assert.Equal(
        "warning: argument '--out' is deprecated: renamed; use '--output' instead\nwarning: value 'xml' of '--format' is deprecated: XML is going away; use 'json' instead\n",
        err
    )

[<Fact>]
let ``run prints warnings to stderr, handler output stays on stdout`` () =
    let code, out, err = run [ "--out"; "x" ] app
    Assert.Equal(0, code)
    Assert.Equal("ran\n", out)
    Assert.Equal("warning: argument '--out' is deprecated: renamed; use '--output' instead\n", err)

[<Fact>]
let ``a failed parse prints the error and no warnings`` () =
    let code, out, err = run [ "--out"; "x"; "--format"; "nope" ] app
    Assert.Equal(2, code)
    Assert.Equal("", out)
    Assert.DoesNotContain("warning:", err)
    Assert.Contains("error:", err)

[<Fact>]
let ``the warning label uses the theme's Warning style`` () =
    let theme = Flap.Console.Theme.defaultTheme
    let w = (parseOk [ "--out"; "x" ] app |> Matches.warnings).Head
    let coloured = Warning.renderThemed (Flap.Console.Theme.downgrade Flap.Console.Colour16 theme) w
    Assert.StartsWith("\u001b[", coloured)
    Assert.Contains("warning:", coloured)
    Assert.Equal(Warning.render w, Warning.renderThemed Flap.Console.Theme.plain w)

// ---- help ----

[<Fact>]
let ``help marks deprecated args, values and commands`` () =
    match Command.tryParse [ "--help" ] app with
    | Error(DisplayHelpText text) ->
        let line (needle: string) = text.Split('\n') |> Array.find (fun l -> l.Contains needle)
        Assert.Contains("[deprecated]", line "-O, --out")
        Assert.DoesNotContain("[deprecated]", line "--output")
        Assert.Contains("xml (deprecated)", text)
        Assert.Contains("[deprecated]", line "  old ")
        Assert.DoesNotContain("[deprecated]", line "  list")
    | _ -> failwith "expected help"

[<Fact>]
let ``hidden leaves a deprecated item out of help but it still works`` () =
    let cmd =
        Command.create "app"
        |> Command.arg (oldArg |> Arg.hidden)
        |> Command.subcommand (Command.create "old" |> Command.deprecated "x" |> Command.hidden)
    match Command.tryParse [ "--help" ] cmd with
    | Error(DisplayHelpText text) ->
        Assert.DoesNotContain("--out", text)
        Assert.DoesNotContain("old", text)
    | _ -> failwith "expected help"
    Assert.Equal(1, (parseOk [ "--out"; "x" ] cmd |> Matches.warnings).Length)
    Assert.Equal(1, (parseOk [ "old" ] cmd |> Matches.warnings).Length)

[<Fact>]
let ``the help model carries the deprecation`` () =
    let page = Help.page false "app" app []
    let args = page.Args |> List.collect (fun g -> g.Items)
    Assert.True((args |> List.find (fun a -> a.Arg.Id = "out")).Arg.Deprecated.IsSome)
    let cmds = page.Commands |> List.collect (fun g -> g.Items)
    Assert.True((cmds |> List.find (fun c -> c.Name = "old")).Deprecated.IsSome)
