module Flap.Tests.ColourTests

open System.Text.RegularExpressions
open Xunit
open Flap

let private esc = "\u001b["
let private reset = "\u001b[0m"

// xUnit's string assertions compare with the current culture, which ignores control characters
// like ESC; use ordinal comparisons so escape codes are really matched.
let private assertContains (sub: string, actual: string) =
    Assert.True(actual.Contains(sub, System.StringComparison.Ordinal), sprintf "expected to contain %A in %A" sub actual)

let private assertNotContains (sub: string, actual: string) =
    Assert.False(actual.Contains(sub, System.StringComparison.Ordinal), sprintf "expected not to contain %A in %A" sub actual)

let private assertStartsWith (prefix: string, actual: string) =
    Assert.True(actual.StartsWith(prefix, System.StringComparison.Ordinal), sprintf "expected %A to start with %A" actual prefix)

let private app =
    Command.create "app"
    |> Command.version "1.2.3"
    |> Command.about "Does things"
    |> Command.arg (Arg.create "name" |> Arg.short 'n' |> Arg.long "name" |> Arg.help "Your name")
    |> Command.arg (Arg.create "quiet" |> Arg.long "quiet" |> Arg.flag)
    |> Command.arg (Arg.create "file" |> Arg.positional 1 |> Arg.required |> Arg.help "Input")
    |> Command.subcommand (Command.create "build" |> Command.alias "b" |> Command.about "Build it")

let private noEnv (_: string) : string option = None

let private envOf (pairs: (string * string) list) (name: string) : string option =
    pairs |> List.tryFind (fun (k, _) -> k = name) |> Option.map snd

let private strip (s: string) = Regex.Replace(s, "\u001b\\[[0-9;]*m", "")

let private helpWith (outTty: bool) (env: string -> string option) (cmd: Command) (argv: string list) =
    match Command.tryParseWithTty outTty false env argv cmd with
    | Error(DisplayHelp _ as e) -> Command.renderErrorWith env outTty false cmd e
    | other -> failwithf "expected help, got %s" (match other with Ok _ -> "Ok" | Error e -> ParseError.render e)

let private helpOf (cmd: Command) = helpWith false noEnv cmd [ "--help" ]

let private errorWith (outTty: bool) (errTty: bool) (cmd: Command) (argv: string list) =
    match Command.tryParseWithTty outTty errTty noEnv argv cmd with
    | Error e -> ParseError.renderWith (errTty && cmd.Colour <> ColourChoice.Never) e
    | Ok _ -> failwith "expected an error"

// --- colour off is exactly the existing output -------------------------------------------------

[<Fact>]
let ``auto without a tty is plain and has no escape codes`` () =
    assertNotContains(esc, helpOf app)
    Assert.Equal(helpOf app, helpWith false noEnv (app |> Command.colour ColourChoice.Never) [ "--help" ])

[<Fact>]
let ``tryParse stays plain under auto`` () =
    match Command.tryParse [ "--help" ] app with
    | Error(DisplayHelpText t) -> assertNotContains(esc, t)
    | _ -> failwith "expected help"

// --- colour on ---------------------------------------------------------------------------------

[<Fact>]
let ``always colours headings, names and placeholders`` () =
    let t = helpOf (app |> Command.colour ColourChoice.Always)
    assertContains(esc + "1;4mUsage:" + reset, t)
    assertContains(esc + "1;4mOptions:" + reset, t)
    assertContains(esc + "1;4mArguments:" + reset, t)
    assertContains(esc + "1;4mCommands:" + reset, t)
    assertContains(esc + "32m-n" + reset + ", " + esc + "32m--name" + reset + " " + esc + "36m<NAME>" + reset, t)
    assertContains(esc + "36m<FILE>" + reset, t)
    assertContains(esc + "32mbuild" + reset + ", " + esc + "32mb" + reset, t)

[<Fact>]
let ``colour does not change column alignment`` () =
    let coloured = helpOf (app |> Command.colour ColourChoice.Always)
    Assert.Equal(helpOf app, strip coloured)

[<Fact>]
let ``colour does not change subcommand help or help subcommand`` () =
    let always = app |> Command.colour ColourChoice.Always
    for argv in [ [ "build"; "--help" ]; [ "x"; "help"; "build" ]; [ "x"; "help" ] ] do
        let coloured = helpWith false noEnv always argv
        assertContains(esc, coloured)
        Assert.Equal(helpWith false noEnv app argv, strip coloured)

// --- resolution --------------------------------------------------------------------------------

[<Theory>]
// choice, outTty, NO_COLOR, TERM, coloured?
[<InlineData("Auto", true, null, "xterm", true)>]
[<InlineData("Auto", true, null, null, true)>]
[<InlineData("Auto", false, null, "xterm", false)>]
[<InlineData("Auto", true, "1", "xterm", false)>]
[<InlineData("Auto", true, null, "dumb", false)>]
[<InlineData("Always", false, null, null, true)>]
[<InlineData("Always", true, "1", "dumb", true)>]
[<InlineData("Never", true, null, "xterm", false)>]
let ``colour resolution`` (choice: string, outTty: bool, noColor: string, term: string, expected: bool) =
    let choice =
        match choice with
        | "Always" -> ColourChoice.Always
        | "Never" -> ColourChoice.Never
        | _ -> ColourChoice.Auto
    let env =
        envOf
            [ if not (isNull noColor) then "NO_COLOR", noColor
              if not (isNull term) then "TERM", term ]
    let t = helpWith outTty env (app |> Command.colour choice) [ "--help" ]
    Assert.Equal(expected, t.Contains esc)

[<Theory>]
// outTty, env var, value, coloured?
[<InlineData(false, "FORCE_COLOR", "1", true)>]
[<InlineData(false, "CLICOLOR_FORCE", "1", true)>]
[<InlineData(true, "FORCE_COLOR", "0", false)>]
[<InlineData(true, "CLICOLOR", "0", false)>]
[<InlineData(false, "CLICOLOR", "1", false)>]
let ``auto colour honours FORCE_COLOR and CLICOLOR`` (outTty: bool, name: string, value: string, expected: bool) =
    let t = helpWith outTty (envOf [ name, value ]) app [ "--help" ]
    Assert.Equal(expected, t.Contains esc)

[<Fact>]
let ``NO_COLOR beats FORCE_COLOR for auto colour`` () =
    let t = helpWith true (envOf [ "NO_COLOR", "1"; "FORCE_COLOR", "1" ]) app [ "--help" ]
    assertNotContains(esc, t)

// --- errors ------------------------------------------------------------------------------------

[<Fact>]
let ``error prefix and embedded usage are coloured on stderr tty`` () =
    let t = errorWith false true app [ "--bogus" ]
    assertStartsWith(esc + "1;31merror:" + reset + " unexpected argument", t)
    assertContains(esc + "1;4mUsage:" + reset, t)

[<Fact>]
let ``stderr colour is independent of stdout`` () =
    // stdout is a tty but stderr is redirected: errors stay plain, help is coloured.
    assertNotContains(esc, errorWith true false app [ "--bogus" ])
    assertContains(esc, helpWith true noEnv app [ "--help" ])

[<Fact>]
let ``tip is coloured`` () =
    let t = errorWith false true app [ "--nmae" ]
    assertContains(esc + "32mtip:" + reset, t)

[<Fact>]
let ``error text without colour is unchanged`` () =
    let t = errorWith false false app [ "--bogus" ]
    Assert.Equal(strip (errorWith false true app [ "--bogus" ]), t)
    assertStartsWith("error: unexpected argument '--bogus' found", t)

exception private ExitWith of int

[<Fact>]
let ``parseWithTty colours help on stdout and errors on stderr separately`` () =
    let run (outTty: bool) (errTty: bool) (argv: string list) =
        let mutable out = ""
        let mutable err = ""
        try
            Command.parseWithTty outTty errTty noEnv (fun s -> out <- s) (fun s -> err <- s) (fun c -> raise (ExitWith c)) argv app
            |> ignore
        with ExitWith _ -> ()
        out, err

    let out, _ = run true false [ "--help" ]
    assertContains(esc, out)
    let _, err = run false true [ "--bogus" ]
    assertStartsWith(esc + "1;31merror:", err)
    let out2, err2 = run false false [ "--bogus" ]
    Assert.Equal("", out2)
    assertNotContains(esc, err2)

[<Fact>]
let ``parseWith keeps working and is plain under auto`` () =
    let mutable out = ""
    try
        Command.parseWith noEnv (fun s -> out <- s) ignore (fun c -> raise (ExitWith c)) [ "--help" ] app |> ignore
    with ExitWith _ -> ()
    assertNotContains(esc, out)
    assertContains("Usage: app", out)

// --- parsing is data: colour and terminal only matter when an error is drawn ---------------------

[<Fact>]
let ``the result of a parse does not depend on colour or terminal`` () =
    let always = app |> Command.colour ColourChoice.Always
    for argv in [ [ "--help" ]; [ "-V" ]; [ "--bogus" ]; [ "build"; "--nope" ]; [] ] do
        let plain = Command.tryParse argv always
        Assert.True((plain = Command.tryParseWithTty true true (envOf [ "FORCE_COLOR", "3" ]) argv always))
        Assert.True((plain = Command.tryParseWithTty false false noEnv argv (app |> Command.colour ColourChoice.Never)))

[<Fact>]
let ``an error is plain data and draws plain or coloured later`` () =
    let always = app |> Command.colour ColourChoice.Always
    match Command.tryParse [ "--bogus" ] always with
    | Error e ->
        assertNotContains(esc, ParseError.render e)
        assertContains(esc + "1;4;97mUsage:" + reset, ParseError.renderThemed (Flap.Console.Theme.downgrade Flap.Console.Colour16 Flap.Console.Theme.winter) e)
        assertContains(esc, Command.renderErrorWith noEnv false true always e)
    | Ok _ -> failwith "expected an error"
