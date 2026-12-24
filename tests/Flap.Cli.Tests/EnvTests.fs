/// How a handler's terminals are built from the global options, the environment and the ports (`Env`), the exit
/// codes (`ExitCode`), and the script contract that `--no-color` / `NO_COLOR` print no escape sequences.
module Flap.Cli.Tests.EnvTests

open Xunit
open Flap
open Flap.Console
open Flap.Cli
open Flap.Cli.Tests.TestCli

let private portsOf (w: World) = ports w

// ---- colour ----------------------------------------------------------------------------------------------

[<Fact>]
let ``a terminal gets colour at the level the environment advertises`` () =
    let p = portsOf (world |> withTty |> withEnv [ "COLORTERM", "truecolor" ])
    Assert.Equal(TrueColour, Env.colourLevel p noFlags true)

[<Fact>]
let ``a terminal with nothing advertised gets 16 colours`` () =
    Assert.Equal(Colour16, Env.colourLevel (portsOf (world |> withTty)) noFlags true)

[<Fact>]
let ``a stream that is not a terminal gets no colour`` () =
    let p = portsOf (world |> withEnv [ "COLORTERM", "truecolor" ])
    Assert.Equal(NoColour, Env.colourLevel p noFlags false)

[<Fact>]
let ``NO_COLOR turns colour off`` () =
    let p = portsOf (world |> withTty |> withEnv [ "COLORTERM", "truecolor"; "NO_COLOR", "1" ])
    Assert.Equal(NoColour, Env.colourLevel p noFlags true)

[<Fact>]
let ``TERM=dumb turns colour off`` () =
    let p = portsOf (world |> withTty |> withEnv [ "TERM", "dumb" ])
    Assert.Equal(NoColour, Env.colourLevel p noFlags true)

[<Fact>]
let ``--no-color turns colour off`` () =
    let p = portsOf (world |> withTty |> withEnv [ "COLORTERM", "truecolor" ])
    Assert.Equal(NoColour, Env.colourLevel p { noFlags with NoColor = true } true)

[<Fact>]
let ``--no-color wins over FORCE_COLOR`` () =
    let p = portsOf (world |> withEnv [ "FORCE_COLOR", "3" ])
    Assert.Equal(TrueColour, Env.colourLevel p noFlags false)
    Assert.Equal(NoColour, Env.colourLevel p { noFlags with NoColor = true } false)

[<Fact>]
let ``stdout and stderr are coloured by their own terminal`` () =
    let p = portsOf { world with ErrTty = true }
    let screen = Env.screen p noFlags ignore ignore
    Assert.Equal(NoColour, screen.Out.ColourLevel)
    Assert.Equal(Colour16, screen.Err.ColourLevel)

[<Fact>]
let ``a terminal with no colour has the plain theme`` () =
    let p = portsOf (world |> withTty |> withEnv [ "NO_COLOR", "1" ])
    let screen = Env.screen p { noFlags with Theme = Some "winter" } ignore ignore
    Assert.Equal(Theme.plain.Header, screen.Out.Theme.Header)
    Assert.Equal(Theme.plain.Accent, screen.Err.Theme.Accent)
    Assert.False screen.Err.SupportsColour

// ---- theme -----------------------------------------------------------------------------------------------

[<Fact>]
let ``the theme is the default one with nothing chosen`` () =
    Assert.Equal(Theme.defaultTheme.Name, (Env.theme (portsOf world) noFlags).Name)

[<Fact>]
let ``FLAP_THEME chooses the theme`` () =
    let p = portsOf (world |> withEnv [ "FLAP_THEME", "winter" ])
    Assert.Equal("winter", (Env.theme p noFlags).Name)

[<Fact>]
let ``an unknown FLAP_THEME is ignored`` () =
    let p = portsOf (world |> withEnv [ "FLAP_THEME", "no-such-theme" ])
    Assert.Equal(Theme.defaultTheme.Name, (Env.theme p noFlags).Name)

[<Fact>]
let ``--theme wins over FLAP_THEME`` () =
    let p = portsOf (world |> withEnv [ "FLAP_THEME", "winter" ])
    let other = Theme.names |> List.find (fun n -> n <> "winter" && n <> Theme.defaultTheme.Name)
    Assert.Equal(other, (Env.theme p { noFlags with Theme = Some other }).Name)

// ---- glyphs ----------------------------------------------------------------------------------------------

[<Fact>]
let ``glyphs are Unicode by default`` () =
    Assert.Equal(GlyphSet.Unicode, Env.glyphs (portsOf world) noFlags)

[<Fact>]
let ``--ascii draws with ASCII`` () =
    Assert.Equal(GlyphSet.Ascii, Env.glyphs (portsOf world) { noFlags with Ascii = true })

[<Fact>]
let ``a non-UTF-8 locale draws with ASCII`` () =
    let p = portsOf (world |> withEnv [ "LANG", "en_US.ISO-8859-1" ])
    Assert.Equal(GlyphSet.Ascii, Env.glyphs p noFlags)

[<Fact>]
let ``both terminals use the chosen glyphs`` () =
    let screen = Env.screen (portsOf world) { noFlags with Ascii = true } ignore ignore
    Assert.Equal(GlyphSet.Ascii, screen.Out.Glyphs)
    Assert.Equal(GlyphSet.Ascii, screen.Err.Glyphs)

// ---- width -----------------------------------------------------------------------------------------------

[<Fact>]
let ``the width is the terminal's by default`` () =
    Assert.Equal(123, Env.width (portsOf { world with Width = 123 }) noFlags)

[<Fact>]
let ``--width sets the width of both terminals`` () =
    let screen = Env.screen (portsOf { world with Width = 123 }) { noFlags with Width = Some 40 } ignore ignore
    Assert.Equal(40, screen.Out.Width())
    Assert.Equal(40, screen.Err.Width())

// ---- non-interactive -------------------------------------------------------------------------------------

[<Fact>]
let ``a person at a terminal is interactive`` () =
    Assert.False(Env.nonInteractive (portsOf (world |> withTty)) noFlags)

[<Fact>]
let ``--non-interactive is non-interactive`` () =
    Assert.True(Env.nonInteractive (portsOf (world |> withTty)) { noFlags with NonInteractive = true })

[<Fact>]
let ``CI is non-interactive`` () =
    Assert.True(Env.nonInteractive (portsOf (world |> withTty |> withEnv [ "CI", "true" ])) noFlags)

[<Fact>]
let ``CI=false is interactive`` () =
    Assert.False(Env.nonInteractive (portsOf (world |> withTty |> withEnv [ "CI", "false" ])) noFlags)

[<Fact>]
let ``no terminal to read keys from is non-interactive`` () =
    Assert.True(Env.nonInteractive (portsOf { (world |> withTty) with KeysTty = false }) noFlags)

[<Fact>]
let ``no terminal to draw the prompt on is non-interactive`` () =
    Assert.True(Env.nonInteractive (portsOf { (world |> withTty) with ErrTty = false }) noFlags)

[<Fact>]
let ``piped data on stdin alone does not make it non-interactive`` () =
    // keys come from the terminal, not stdin, so `ls | flap choose` still asks
    Assert.False(Env.nonInteractive (portsOf (world |> withTty |> withStdin [ "a" ])) noFlags)

[<Fact>]
let ``--non-interactive makes prompts take their default even at a terminal`` () =
    let p = portsOf (world |> withTty |> withKeys [ Key.Enter ])
    let screen = Env.screen p { noFlags with NonInteractive = true } ignore ignore
    let answer = Ask.text screen.Prompt (Ask.Text.config "Name?" |> Ask.Text.withDefault "dflt")
    Assert.Equal(Ok "dflt", answer)

[<Fact>]
let ``prompts draw on stderr`` () =
    let err = System.Text.StringBuilder()
    let p = portsOf (world |> withTty |> withKeys (TerminalInput.typeText "bo" @ [ Key.Enter ]))
    let screen = Env.screen p noFlags ignore (fun s -> err.Append s |> ignore)
    Assert.Equal(Ok "bo", Ask.text screen.Prompt (Ask.Text.config "Name?"))
    Assert.Contains("Name?", err.ToString())

// ---- stdin -----------------------------------------------------------------------------------------------

[<Fact>]
let ``readLines reads stdin to the end`` () =
    Assert.Equal<string list>([ "a"; "b" ], Ports.readLines (portsOf (world |> withStdin [ "a"; "b" ])))

// ---- through a handler -----------------------------------------------------------------------------------

// A test-only command: prints what its screen is, and draws a themed line and a symbol on each stream.
let private probe (ports: Ports) : Command =
    Command.create "probe"
    |> Command.handlerResult (fun ctx ->
        let s = Env.ofContext ports ctx
        let describe (t: Terminal) = levelName t.ColourLevel + " " + glyphName t.Glyphs + " " + string (t.Width())
        ctx.Out(
            "out " + describe s.Out + "\nerr " + describe s.Err + "\nnon-interactive "
            + (if s.NonInteractive then "yes" else "no") + "\ntheme " + s.Out.Theme.Name + "\n"
        )
        Terminal.println s.Out s.Out.Theme.Header "header"
        s.Out.Write(Terminal.symbol s.Out Symbol.Success + "\n")
        Terminal.println s.Err s.Err.Theme.Accent "status"
        s.Err.Write(Terminal.symbol s.Err Symbol.Failure + "\n")
        Ok ExitCode.ok)

let private runProbe (w: World) (argv: string list) = run w argv (withCommand probe)

[<Fact>]
let ``a handler gets its screen from the global options and the ports`` () =
    let r = runProbe (world |> withTty |> withEnv [ "COLORTERM", "truecolor" ]) [ "--ascii"; "--width"; "50"; "--theme"; "winter"; "probe" ]
    Assert.Equal(0, r.ExitCode)
    Assert.StartsWith("out true ascii 50\nerr true ascii 50\nnon-interactive no\ntheme winter\n", r.Stdout)

[<Fact>]
let ``global options are accepted after the command name too`` () =
    let r = runProbe (world |> withTty) [ "probe"; "--no-color"; "--non-interactive" ]
    Assert.StartsWith("out none unicode 80\nerr none unicode 80\nnon-interactive yes\n", r.Stdout)

[<Fact>]
let ``FLAP_NON_INTERACTIVE makes a handler non-interactive`` () =
    let r = runProbe (world |> withTty |> withEnv [ "FLAP_NON_INTERACTIVE", "1" ]) [ "probe" ]
    Assert.Contains("non-interactive yes", r.Stdout)

[<Fact>]
let ``a coloured terminal does get escape sequences`` () =
    let r = runProbe (world |> withTty |> withEnv [ "COLORTERM", "truecolor" ]) [ "probe" ]
    Assert.True(hasEscape r.Stdout)
    Assert.True(hasEscape r.Stderr)

[<Fact>]
let ``--no-color prints no escape sequences on either stream`` () =
    let r = runProbe (world |> withTty |> withEnv [ "COLORTERM", "truecolor" ]) [ "--no-color"; "--theme"; "winter"; "probe" ]
    Assert.Equal(0, r.ExitCode)
    Assert.False(hasEscape r.Stdout)
    Assert.False(hasEscape r.Stderr)

[<Fact>]
let ``NO_COLOR prints no escape sequences on either stream`` () =
    let r = runProbe (world |> withTty |> withEnv [ "COLORTERM", "truecolor"; "NO_COLOR", "1" ]) [ "--theme"; "winter"; "probe" ]
    Assert.Equal(0, r.ExitCode)
    Assert.False(hasEscape r.Stdout)
    Assert.False(hasEscape r.Stderr)

[<Fact>]
let ``output that is not a terminal prints no escape sequences`` () =
    let r = runProbe (world |> withEnv [ "COLORTERM", "truecolor" ]) [ "probe" ]
    Assert.False(hasEscape r.Stdout)
    Assert.False(hasEscape r.Stderr)

// ---- exit codes ------------------------------------------------------------------------------------------

[<Fact>]
let ``the exit codes are the documented ones`` () =
    Assert.Equal<int list>([ 0; 1; 2; 3; 130 ], [ ExitCode.ok; ExitCode.failure; ExitCode.usage; ExitCode.noTerminal; ExitCode.cancelled ])

[<Fact>]
let ``prompt errors map to exit codes`` () =
    Assert.Equal(130, ExitCode.ofPromptError PromptError.Cancelled)
    Assert.Equal(3, ExitCode.ofPromptError(PromptError.NotInteractive "Name?: not interactive"))
    Assert.Equal(1, ExitCode.ofPromptError PromptError.EndOfInput)
    Assert.Equal(1, ExitCode.ofPromptError(PromptError.EditorFailed "vi exited with code 1"))

let private failing (error: PromptError) (_: Ports) : Command =
    Command.create "fail" |> Command.handlerResult (fun _ -> Error(ExitCode.promptFailure error))

[<Fact>]
let ``a prompt with nobody to ask and no default exits 3 with a one-line error`` () =
    let r = run world [ "fail" ] (withCommand (failing (PromptError.NotInteractive "Name?: not interactive and there is no default")))
    Assert.Equal(3, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.Equal("error: Name?: not interactive and there is no default\n", r.Stderr)

[<Fact>]
let ``a cancelled prompt exits 130`` () =
    let r = run world [ "fail" ] (withCommand (failing PromptError.Cancelled))
    Assert.Equal(130, r.ExitCode)

[<Fact>]
let ``a usage error exits 2`` () =
    let r = run world [ "--width"; "0"; "probe" ] (withCommand probe)
    Assert.Equal(ExitCode.usage, r.ExitCode)
    Assert.Equal("", r.Stdout)
