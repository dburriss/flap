module Flap.Console.Tests.CapabilityTests

open Xunit
open Flap.Console

[<Theory>]
// isTty, NO_COLOR, TERM, expected
[<InlineData(true, null, "xterm-256color", true)>]
[<InlineData(true, null, null, true)>]
[<InlineData(false, null, "xterm-256color", false)>]
[<InlineData(false, null, null, false)>]
[<InlineData(true, "1", "xterm-256color", false)>]
[<InlineData(true, "anything", null, false)>]
[<InlineData(true, "", "xterm-256color", true)>]
[<InlineData(false, "1", null, false)>]
[<InlineData(true, null, "dumb", false)>]
[<InlineData(true, "1", "dumb", false)>]
[<InlineData(false, null, "dumb", false)>]
let ``supportsColour matrix`` (isTty: bool, noColor: string, term: string, expected: bool) =
    let opt (s: string) = if isNull s then None else Some s
    Assert.Equal(expected, Capability.supportsColour isTty (opt noColor) (opt term))

[<Fact>]
let ``plain output when colour is disabled`` () =
    let enabled = Capability.supportsColour false None (Some "xterm")
    Assert.Equal("done", Style.renderIf enabled (Style.empty |> Style.fg Green) "done")

[<Theory>]
// isTty, TERM, expected
[<InlineData(true, "xterm-256color", true)>]
[<InlineData(true, null, true)>]
[<InlineData(false, "xterm-256color", false)>]
[<InlineData(false, null, false)>]
[<InlineData(true, "dumb", false)>]
[<InlineData(false, "dumb", false)>]
let ``supportsAnimation matrix`` (isTty: bool, term: string, expected: bool) =
    let opt (s: string) = if isNull s then None else Some s
    Assert.Equal(expected, Capability.supportsAnimation isTty (opt term))

let private lvl (vars: (string * string) list) (tty: bool) =
    Capability.colourLevel (fun k -> vars |> List.tryFind (fun (n, _) -> n = k) |> Option.map snd) tty

[<Fact>]
let ``level is none when not a tty or dumb`` () =
    Assert.Equal(NoColour, lvl [ "COLORTERM", "truecolor" ] false)
    Assert.Equal(NoColour, lvl [ "TERM", "dumb" ] true)

[<Fact>]
let ``level on a tty with nothing advertised is 16 colours`` () =
    Assert.Equal(Colour16, lvl [] true)
    Assert.Equal(Colour16, lvl [ "TERM", "xterm" ] true)

[<Fact>]
let ``level from COLORTERM TERM and WT_SESSION`` () =
    Assert.Equal(TrueColour, lvl [ "COLORTERM", "truecolor" ] true)
    Assert.Equal(TrueColour, lvl [ "COLORTERM", "24bit"; "TERM", "xterm" ] true)
    Assert.Equal(TrueColour, lvl [ "WT_SESSION", "abc" ] true)
    Assert.Equal(TrueColour, lvl [ "TERM", "xterm-direct" ] true)
    Assert.Equal(Colour256, lvl [ "TERM", "xterm-256color" ] true)
    Assert.Equal(Colour256, lvl [ "TERM_PROGRAM", "Apple_Terminal" ] true)
    Assert.Equal(TrueColour, lvl [ "TERM", "xterm-256color"; "COLORTERM", "truecolor" ] true)

[<Fact>]
let ``NO_COLOR wins over force`` () =
    Assert.Equal(NoColour, lvl [ "NO_COLOR", "1"; "FORCE_COLOR", "3" ] true)
    Assert.Equal(NoColour, lvl [ "NO_COLOR", "1"; "CLICOLOR_FORCE", "1" ] true)
    Assert.Equal(Colour16, lvl [ "NO_COLOR", "" ] true)

[<Fact>]
let ``FORCE_COLOR forces colour even when piped or dumb`` () =
    Assert.Equal(Colour16, lvl [ "FORCE_COLOR", "1" ] false)
    Assert.Equal(Colour256, lvl [ "FORCE_COLOR", "2" ] false)
    Assert.Equal(TrueColour, lvl [ "FORCE_COLOR", "3"; "TERM", "dumb" ] false)
    Assert.Equal(Colour16, lvl [ "FORCE_COLOR", "true" ] false)
    Assert.Equal(Colour16, lvl [ "FORCE_COLOR", "" ] false)
    Assert.Equal(TrueColour, lvl [ "FORCE_COLOR", "true"; "COLORTERM", "truecolor" ] false)

[<Fact>]
let ``FORCE_COLOR zero or false disables colour`` () =
    Assert.Equal(NoColour, lvl [ "FORCE_COLOR", "0" ] true)
    Assert.Equal(NoColour, lvl [ "FORCE_COLOR", "false"; "CLICOLOR_FORCE", "1" ] true)

[<Fact>]
let ``CLICOLOR_FORCE forces colour unless empty or zero`` () =
    Assert.Equal(Colour16, lvl [ "CLICOLOR_FORCE", "1" ] false)
    Assert.Equal(NoColour, lvl [ "CLICOLOR_FORCE", "0" ] false)
    Assert.Equal(NoColour, lvl [ "CLICOLOR_FORCE", "" ] false)

[<Fact>]
let ``CLICOLOR zero disables colour on a tty but force still wins`` () =
    Assert.Equal(NoColour, lvl [ "CLICOLOR", "0" ] true)
    Assert.Equal(Colour16, lvl [ "CLICOLOR", "1" ] true)
    Assert.Equal(Colour16, lvl [ "CLICOLOR", "0"; "CLICOLOR_FORCE", "1" ] true)
