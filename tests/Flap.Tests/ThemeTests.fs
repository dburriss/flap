module Flap.Tests.ThemeTests

open System.Text.RegularExpressions
open Xunit
open Flap
open Flap.Console

let private esc = "\u001b["
let private reset = "\u001b[0m"

// Ordinal comparisons, so escape codes are really matched.
let private assertContains (sub: string, actual: string) =
    Assert.True(actual.Contains(sub, System.StringComparison.Ordinal), sprintf "expected to contain %A in %A" sub actual)

let private assertNotContains (sub: string, actual: string) =
    Assert.False(actual.Contains(sub, System.StringComparison.Ordinal), sprintf "expected not to contain %A in %A" sub actual)

let private app =
    Command.create "app"
    |> Command.version "1.2.3"
    |> Command.about "Does things"
    |> Command.arg (Arg.create "name" |> Arg.short 'n' |> Arg.long "name" |> Arg.help "Your name")
    |> Command.arg (Arg.create "file" |> Arg.positional 1 |> Arg.required |> Arg.help "Input")
    |> Command.subcommand (
        Command.create "build"
        |> Command.about "Build it"
        |> Command.arg (Arg.create "out" |> Arg.long "out" |> Arg.help "Output")
    )

let private envOf (pairs: (string * string) list) (name: string) : string option =
    pairs |> List.tryFind (fun (k, _) -> k = name) |> Option.map snd

let private strip (s: string) = Regex.Replace(s, "\u001b\\[[0-9;]*m", "")

// The colour level is forced with FORCE_COLOR, so these do not depend on a terminal.
let private trueColour = envOf [ "FORCE_COLOR", "3" ]
let private colour256 = envOf [ "FORCE_COLOR", "2" ]
let private colour16 = envOf [ "FORCE_COLOR", "1" ]

let private helpWith (env: string -> string option) (cmd: Command) (argv: string list) : string =
    match Command.tryParseWithTty true true env argv cmd with
    | Error(DisplayHelp _ as e) -> Command.renderErrorWith env true true cmd e
    | _ -> failwith "expected help"

/// What `parseWithTty` writes to stderr for an error (its `exit` callback throws once the text is written).
let private errorText (env: string -> string option) (cmd: Command) (argv: string list) : string =
    let err = ResizeArray<string>()

    try
        Command.parseWithTty true true env ignore err.Add (fun c -> failwithf "exit %d" c) argv cmd |> ignore
    with Failure _ ->
        ()

    String.concat "" err

// Winter's colours as 24-bit foreground codes: header ECEFF4, literal 88C0D0, placeholder 8FB4DA,
// failure E08A93, tip A3D3C2.
let private header = "1;4;38;2;236;239;244m"
let private literal = "38;2;136;192;208m"
let private placeholder = "38;2;143;180;218m"
let private failure = "1;38;2;224;138;147m"
let private tip = "38;2;163;211;194m"

// ---- help -------------------------------------------------------------------------------------------

[<Fact>]
let ``the default theme gives the help output has always had`` () =
    let always = app |> Command.colour ColourChoice.Always
    let h = helpWith (envOf []) always [ "--help" ]
    Assert.Equal(h, helpWith (envOf []) (always |> Command.theme Theme.defaultTheme) [ "--help" ])
    assertContains(esc + "1;4mUsage:" + reset, h)
    assertContains(esc + "32m--name" + reset, h)
    assertContains(esc + "36m<FILE>" + reset, h)

[<Fact>]
let ``a theme colours the headings, names and placeholders of help`` () =
    let h = helpWith trueColour (app |> Command.theme Theme.winter) [ "--help" ]
    assertContains(esc + header + "Usage:" + reset, h)
    assertContains(esc + header + "Options:" + reset, h)
    assertContains(esc + literal + "--name" + reset, h)
    assertContains(esc + placeholder + "<NAME>" + reset, h)
    assertContains(esc + literal + "build" + reset, h)
    assertNotContains(esc + "32m", h)

[<Fact>]
let ``a themed help is the same text as the plain one without the escape codes`` () =
    let plain = helpWith (envOf []) (app |> Command.colour ColourChoice.Never) [ "--help" ]
    Assert.Equal(plain, strip (helpWith trueColour (app |> Command.theme Theme.coffee) [ "--help" ]))

[<Fact>]
let ``subcommands show their help in the root's theme`` () =
    let h = helpWith trueColour (app |> Command.theme Theme.winter) [ "build"; "--help" ]
    assertContains(esc + header + "Usage:" + reset, h)
    assertContains(esc + literal + "--out" + reset, h)

[<Fact>]
let ``a theme set on a subcommand is ignored, as colour and width are`` () =
    let sub = Command.create "build" |> Command.theme Theme.coffee |> Command.arg (Arg.create "out" |> Arg.long "out")
    let cmd = Command.create "app" |> Command.theme Theme.winter |> Command.subcommand sub
    assertContains(esc + literal + "--out" + reset, helpWith trueColour cmd [ "build"; "--help" ])

[<Fact>]
let ``no colour is no theme`` () =
    let h = helpWith trueColour (app |> Command.theme Theme.winter |> Command.colour ColourChoice.Never) [ "--help" ]
    assertNotContains(esc, h)

[<Fact>]
let ``without a terminal a theme gives plain help`` () =
    match Command.tryParse [ "--help" ] (app |> Command.theme Theme.winter) with
    | Error(DisplayHelpText t) -> assertNotContains(esc, t)
    | _ -> failwith "expected help"

[<Fact>]
let ``at 256 colours a theme is converted to palette colours`` () =
    let h = helpWith colour256 (app |> Command.theme Theme.winter) [ "--help" ]
    assertNotContains("38;2;", h)
    assertContains("38;5;", h)

[<Fact>]
let ``at 16 colours a theme uses its basic variant`` () =
    let h = helpWith colour16 (app |> Command.theme Theme.winter) [ "--help" ]
    assertNotContains("38;2;", h)
    assertNotContains("38;5;", h)
    // winter is dark, so bright colours: bold underline bright white heading, bright blue name, bright magenta placeholder
    assertContains(esc + "1;4;97mUsage:" + reset, h)
    assertContains(esc + "94m--name" + reset, h)
    assertContains(esc + "95m<NAME>" + reset, h)

[<Fact>]
let ``always colours with a theme at the level the environment advertises`` () =
    let always = app |> Command.theme Theme.winter |> Command.colour ColourChoice.Always
    assertContains("38;2;", helpWith (envOf [ "FORCE_COLOR", "3" ]) always [ "--help" ])
    // NO_COLOR is overridden by Always, at 16 colours
    let h = helpWith (envOf [ "NO_COLOR", "1" ]) always [ "--help" ]
    assertNotContains("38;2;", h)
    assertContains(esc + "94m--name" + reset, h)

[<Fact>]
let ``Help.renderThemed with the plain theme equals Help.render`` () =
    Assert.Equal(Help.render "app" app [] false, Help.renderThemed Theme.plain "app" app [] false)
    Assert.Equal(Help.usage "app" app, Help.usageThemed Theme.plain "app" app)

// ---- errors -----------------------------------------------------------------------------------------

[<Fact>]
let ``errors show error: and the usage in the theme`` () =
    let e = errorText trueColour (app |> Command.theme Theme.winter) [ "--nam"; "x"; "f" ]
    assertContains(esc + failure + "error:" + reset, e)
    assertContains(esc + tip + "tip:" + reset, e)
    assertContains(esc + header + "Usage:" + reset, e)

[<Fact>]
let ``the default theme leaves errors as they were`` () =
    let e = errorText (envOf [ "FORCE_COLOR", "1" ]) app [ "--nam"; "x"; "f" ]
    assertContains(esc + "1;31merror:" + reset, e)
    assertContains(esc + "32mtip:" + reset, e)

[<Fact>]
let ``errors are plain with no colour`` () =
    let e = errorText trueColour (app |> Command.theme Theme.winter |> Command.colour ColourChoice.Never) [ "--nam"; "x"; "f" ]
    assertNotContains(esc, e)
    assertContains("error: unexpected argument", e)

[<Fact>]
let ``ParseError.renderThemed with the default theme equals renderWith true`` () =
    let e = UnknownArgument("--x", Some "--y", None, errorUsageOf "app")
    Assert.Equal(ParseError.renderWith true e, ParseError.renderThemed Theme.defaultTheme e)
    Assert.Equal(ParseError.render e, ParseError.renderThemed Theme.plain e)

[<Fact>]
let ``Command.error usage is drawn in the theme it is rendered with, not the command's colour choice`` () =
    let themed = app |> Command.theme Theme.winter |> Command.colour ColourChoice.Always
    let e = Command.error themed "bad"
    // The error holds no colour: the same value draws plain or themed.
    assertNotContains(esc, ParseError.render e)
    // 16 colours: winter's basic variant
    assertContains(esc + "1;4;97mUsage:" + reset, ParseError.renderThemed (Theme.downgrade Colour16 Theme.winter) e)

// ---- the end user's choice --------------------------------------------------------------------------

[<Fact>]
let ``themeFromEnv takes the theme named in the environment, ignoring case`` () =
    let cmd = app |> Command.themeFromEnv "APP_THEME"
    let env = envOf [ "FORCE_COLOR", "3"; "APP_THEME", "WINTER" ]
    assertContains(esc + literal + "--name" + reset, helpWith env cmd [ "--help" ])

[<Fact>]
let ``the environment's theme wins over the one set with Command.theme`` () =
    let cmd = app |> Command.theme Theme.coffee |> Command.themeFromEnv "APP_THEME"
    let env = envOf [ "FORCE_COLOR", "3"; "APP_THEME", "winter" ]
    assertContains(esc + literal + "--name" + reset, helpWith env cmd [ "--help" ])

[<Fact>]
let ``a name that is not a theme is ignored`` () =
    let cmd = app |> Command.theme Theme.winter |> Command.themeFromEnv "APP_THEME"
    let env = envOf [ "FORCE_COLOR", "3"; "APP_THEME", "nonsense" ]
    assertContains(esc + literal + "--name" + reset, helpWith env cmd [ "--help" ])

[<Fact>]
let ``themeFromEnv without the variable set uses the command's theme`` () =
    let cmd = app |> Command.theme Theme.winter |> Command.themeFromEnv "APP_THEME"
    assertContains(esc + literal + "--name" + reset, helpWith trueColour cmd [ "--help" ])

// ---- a custom theme ---------------------------------------------------------------------------------

[<Fact>]
let ``a custom theme built from scratch colours help`` () =
    let mine =
        Theme.create "mine" Background.Dark
        |> Theme.withStyle ThemeElement.Literal (Style.empty |> Style.fg (Rgb(1uy, 2uy, 3uy)))

    let h = helpWith trueColour (app |> Command.theme mine) [ "--help" ]
    assertContains(esc + "38;2;1;2;3m--name" + reset, h)
    // elements it leaves empty are plain
    assertContains("Usage:", h)
    assertNotContains(esc + "1;4m", h)

[<Fact>]
let ``a named theme with an override colours help with the override`` () =
    let mine = { Theme.winter with Literal = Style.empty |> Style.fg (Rgb(9uy, 8uy, 7uy)) }
    let h = helpWith trueColour (app |> Command.theme mine) [ "--help" ]
    assertContains(esc + "38;2;9;8;7m--name" + reset, h)
    assertContains(esc + header + "Usage:" + reset, h)
