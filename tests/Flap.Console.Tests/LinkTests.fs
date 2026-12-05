module Flap.Console.Tests.LinkTests

open Xunit
open Flap.Console

let private esc = "\u001b"
let private openL (u: string) = esc + "]8;;" + u + esc + "\\"
let private closeL = esc + "]8;;" + esc + "\\"
let private url = "https://flap.dev/docs"

// xunit's DoesNotContain is culture-sensitive, which ignores control characters: compare ordinally.
let private lacks (needle: string) (s: string) =
    Assert.False(s.Contains(needle, System.StringComparison.Ordinal), "found " + needle)

// ---- URL and text sanitising ------------------------------------------------------------------------

[<Fact>]
let ``tryUrl accepts an ordinary URL unchanged`` () =
    Assert.Equal(Some url, Link.tryUrl url)
    Assert.Equal(Some "mailto:a@b.c", Link.tryUrl "mailto:a@b.c")
    Assert.Equal(Some "https://x/?a=1&b=%20", Link.tryUrl "https://x/?a=1&b=%20")

[<Fact>]
let ``tryUrl percent-encodes spaces and non-ASCII as UTF-8`` () =
    Assert.Equal(Some "https://x/a%20b", Link.tryUrl "https://x/a b")
    Assert.Equal(Some "https://x/%C3%A9", Link.tryUrl "https://x/é")
    Assert.Equal(Some "https://x/%E2%9C%94", Link.tryUrl "https://x/✔")
    Assert.Equal(Some "https://x/%F0%9F%9A%80", Link.tryUrl "https://x/🚀")

[<Theory>]
[<InlineData("")>]
[<InlineData("   ")>]
[<InlineData("https://x/\u001b]0;pwned\u0007")>] // ESC and BEL
[<InlineData("https://x/\u001b\\")>] // ST
[<InlineData("https://x/a\nb")>]
[<InlineData("https://x/a\tb")>]
[<InlineData("https://x/\u007F")>]
[<InlineData("https://x/\u009B31m")>] // 8-bit CSI
[<InlineData("https://x/\u009D")>] // 8-bit OSC
[<InlineData("https://x/\u009C")>] // 8-bit ST
[<InlineData("https://x/\u0000")>]
let ``tryUrl rejects empty URLs and any control character`` (u: string) = Assert.Equal(None, Link.tryUrl u)

[<Fact>]
let ``tryUrl rejects null and URLs over the length limit`` () =
    Assert.Equal(None, Link.tryUrl null)
    Assert.True((Link.tryUrl ("https://x/" + String.replicate 1990 "a")).IsSome)
    Assert.Equal(None, Link.tryUrl ("https://x/" + String.replicate 2000 "a"))
    // the limit applies after encoding
    Assert.Equal(None, Link.tryUrl ("https://x/" + String.replicate 700 "é"))

[<Fact>]
let ``sanitiseText removes every control character`` () =
    Assert.Equal("do[31mcs", Link.sanitiseText "do\u001b[31mcs")
    Assert.Equal("ab", Link.sanitiseText "a\u0007b")
    Assert.Equal("ab", Link.sanitiseText "a\nb")
    Assert.Equal("ab", Link.sanitiseText "a\u009Bb")
    Assert.Equal("ünï ✔", Link.sanitiseText "ünï ✔")
    Assert.Equal("", Link.sanitiseText null)

[<Fact>]
let ``a link built from a hostile URL and text cannot inject escape sequences`` () =
    let l = Link.create "https://x/\u001b]8;;\u0007evil" "click\u001b[2J me\u0007"
    Assert.Equal("", l.Url)
    lacks "\u001b" (Link.render true l)
    lacks "\u0007" (Link.render true l)
    Assert.Equal("click[2J me", Link.render true l)

    // the only escapes in a good link are the two OSC 8 sequences
    let good = Link.render true (Link.create url "docs\u001b")
    Assert.Equal(openL url + "docs" + closeL, good)

// ---- rendering and fallback -------------------------------------------------------------------------

[<Fact>]
let ``render on writes OSC 8 around the text`` () =
    Assert.Equal(openL url + "docs" + closeL, Link.render true (Link.create url "docs"))

[<Fact>]
let ``render off falls back to text and the URL`` () =
    Assert.Equal("docs (" + url + ")", Link.render false (Link.create url "docs"))

[<Fact>]
let ``the fallback is just the URL when text and URL are the same or the text is empty`` () =
    Assert.Equal(url, Link.render false (Link.ofUrl url))
    Assert.Equal(url, Link.render false (Link.create url ""))
    Assert.Equal(openL url + url + closeL, Link.render true (Link.create url ""))

[<Fact>]
let ``a rejected URL renders as its text only`` () =
    Assert.Equal("docs", Link.render true (Link.create "" "docs"))
    Assert.Equal("docs", Link.render false (Link.create "" "docs"))

// ---- Style.link -------------------------------------------------------------------------------------

[<Fact>]
let ``Style link stores the checked URL and rejects bad ones`` () =
    Assert.Equal(Some url, (Style.empty |> Style.link url).Link)
    Assert.Equal(None, (Style.empty |> Style.link "https://x/\u001b").Link)
    Assert.Equal(Some "https://x/a%20b", (Style.empty |> Style.link "https://x/a b").Link)

[<Fact>]
let ``a style with a link renders OSC 8 inside nothing when it has no other style`` () =
    Assert.Equal(openL url + "docs" + closeL, Style.render (Style.empty |> Style.link url) "docs")

[<Fact>]
let ``a styled link puts the link outside the style`` () =
    let s = Style.empty |> Style.bold |> Style.link url
    Assert.Equal(openL url + "\u001b[1mdocs\u001b[0m" + closeL, Style.render s "docs")

[<Fact>]
let ``Style render never writes a link whose URL was set by hand to something unsafe`` () =
    let s = { Style.empty with Link = Some "https://x/\u001b]0;t\u0007" }
    Assert.Equal("docs", Style.render s "docs")

[<Fact>]
let ``renderFor writes the link only when links are supported`` () =
    let s = Style.empty |> Style.fg Red |> Style.link url
    Assert.Equal(openL url + "\u001b[31mdocs\u001b[0m" + closeL, Style.renderFor Colour16 true s "docs")
    Assert.Equal("\u001b[31mdocs (" + url + ")\u001b[0m", Style.renderFor Colour16 false s "docs")

[<Fact>]
let ``renderFor with no colour writes a link without codes or plain text with the URL`` () =
    let s = Style.empty |> Style.bold |> Style.link url
    Assert.Equal(openL url + "docs" + closeL, Style.renderFor NoColour true s "docs")
    Assert.Equal("docs (" + url + ")", Style.renderFor NoColour false s "docs")

[<Fact>]
let ``renderAt and renderIf use the fallback for a link`` () =
    let s = Style.empty |> Style.link url
    Assert.Equal("docs (" + url + ")", Style.renderAt TrueColour s "docs")
    Assert.Equal("docs (" + url + ")", Style.renderIf false s "docs")
    Assert.Equal(openL url + "docs" + closeL, Style.renderIf true s "docs")

[<Fact>]
let ``text equal to the URL is not repeated in the fallback`` () =
    let s = Style.empty |> Style.link url
    Assert.Equal(url, Style.renderFor NoColour false s url)

[<Fact>]
let ``a style without a link renders exactly as before`` () =
    let s = Style.empty |> Style.bold |> Style.fg Green
    Assert.Equal("\u001b[1;32mx\u001b[0m", Style.render s "x")
    Assert.Equal("\u001b[1;32mx\u001b[0m", Style.renderFor Colour16 true s "x")
    Assert.Equal("\u001b[1;32mx\u001b[0m", Style.renderAt Colour16 s "x")
    Assert.Equal("x", Style.renderAt NoColour s "x")

[<Fact>]
let ``an inner link that closes reopens the outer link after it`` () =
    let outer = Style.empty |> Style.link "https://a/"
    let inner = Style.render (Style.empty |> Style.link "https://b/") "in"
    let r = Style.render outer ("x" + inner + "y")
    Assert.Equal(openL "https://a/" + "x" + openL "https://b/" + "in" + closeL + openL "https://a/" + "y" + closeL, r)

[<Fact>]
let ``an inner link at the very end does not leave the outer link open twice`` () =
    let outer = Style.empty |> Style.link "https://a/"
    let inner = Style.render (Style.empty |> Style.link "https://b/") "in"
    Assert.Equal(openL "https://a/" + "x" + inner + closeL, Style.render outer ("x" + inner))

// ---- detection matrix -------------------------------------------------------------------------------

let private envOf (pairs: (string * string) list) (name: string) =
    pairs |> List.tryFind (fun (k, _) -> k = name) |> Option.map snd

let private links (pairs: (string * string) list) (tty: bool) (level: ColourLevel) =
    Capability.supportsLinks (envOf pairs) tty level

[<Theory>]
[<InlineData("TERM_PROGRAM", "iTerm.app", true)>]
[<InlineData("TERM_PROGRAM", "WezTerm", true)>]
[<InlineData("TERM_PROGRAM", "vscode", true)>]
[<InlineData("TERM_PROGRAM", "ghostty", true)>]
[<InlineData("TERM_PROGRAM", "Apple_Terminal", false)>]
[<InlineData("TERM_PROGRAM", "tmux", false)>]
[<InlineData("TERM_PROGRAM", "Hyper", false)>]
[<InlineData("WT_SESSION", "abc-123", true)>]
[<InlineData("KITTY_WINDOW_ID", "1", true)>]
[<InlineData("KONSOLE_VERSION", "230800", true)>]
[<InlineData("TERM", "xterm-kitty", true)>]
[<InlineData("TERM", "xterm-ghostty", true)>]
[<InlineData("TERM", "alacritty", true)>]
[<InlineData("TERM", "foot", true)>]
[<InlineData("TERM", "foot-extra", true)>]
[<InlineData("TERM", "xterm-256color", false)>]
[<InlineData("TERM", "screen-256color", false)>]
[<InlineData("TERM", "tmux-256color", false)>]
[<InlineData("TERM", "linux", false)>]
[<InlineData("TERM", "dumb", false)>]
let ``known terminals on a terminal with colour`` (name: string, value: string, expected: bool) =
    Assert.Equal(expected, links [ name, value ] true Colour256)

[<Theory>]
[<InlineData("5000", false)>]
[<InlineData("5001", true)>]
[<InlineData("6800", true)>]
[<InlineData("4803", false)>]
[<InlineData("", false)>]
[<InlineData("abc", false)>]
let ``VTE_VERSION needs 5001`` (v: string, expected: bool) =
    Assert.Equal(expected, links [ "VTE_VERSION", v ] true Colour256)

[<Theory>]
[<InlineData("3.4.19", true)>]
[<InlineData("3.1.0", true)>]
[<InlineData("3.0.15", false)>]
[<InlineData("2.9.20", false)>]
[<InlineData("4.0", true)>]
[<InlineData("3", true)>]
[<InlineData("beta", true)>]
let ``iTerm2 has links from 3.1`` (v: string, expected: bool) =
    Assert.Equal(expected, links [ "TERM_PROGRAM", "iTerm.app"; "TERM_PROGRAM_VERSION", v ] true TrueColour)

[<Fact>]
let ``an unknown iTerm2 version is assumed to support links`` () =
    Assert.True(links [ "TERM_PROGRAM", "iTerm.app" ] true TrueColour)

[<Theory>]
[<InlineData("ZELLIJ", "0")>]
[<InlineData("ZELLIJ", "")>]
[<InlineData("TMUX", "/tmp/tmux-501/default,1234,0")>]
[<InlineData("STY", "1234.pts-0.host")>]
let ``a terminal multiplexer turns links off even when the outer terminal is known`` (name: string, value: string) =
    // the multiplexer leaves TERM_PROGRAM of the outer terminal in place
    for outer in [ "TERM_PROGRAM", "ghostty"; "TERM_PROGRAM", "WezTerm"; "TERM_PROGRAM", "vscode"; "WT_SESSION", "x"; "KITTY_WINDOW_ID", "1"; "TERM", "xterm-kitty" ] do
        Assert.False(links [ outer; name, value ] true TrueColour)
        Assert.True(links [ outer ] true TrueColour)

[<Fact>]
let ``FORCE_HYPERLINK overrides a multiplexer both ways`` () =
    Assert.True(links [ "ZELLIJ", "0"; "TERM_PROGRAM", "ghostty"; "FORCE_HYPERLINK", "1" ] true TrueColour)
    Assert.True(links [ "TMUX", "x"; "FORCE_HYPERLINK", "true" ] true TrueColour)
    Assert.False(links [ "ZELLIJ", "0"; "TERM_PROGRAM", "ghostty"; "FORCE_HYPERLINK", "0" ] true TrueColour)

[<Fact>]
let ``a multiplexer variable does not change links outside it`` () =
    Assert.True(links [ "TERM_PROGRAM", "ghostty" ] true TrueColour)
    Assert.False(links [ "ZELLIJ", "0" ] true TrueColour)

[<Fact>]
let ``links are off for a pipe and with colour off even in a known terminal`` () =
    let known = [ "TERM_PROGRAM", "WezTerm" ]
    Assert.True(links known true TrueColour)
    Assert.False(links known false TrueColour)
    Assert.False(links known true NoColour)
    Assert.False(links [ "TERM_PROGRAM", "WezTerm"; "TERM", "dumb" ] true TrueColour)

[<Fact>]
let ``nothing is known about an empty environment`` () = Assert.False(links [] true TrueColour)

[<Theory>]
[<InlineData("1")>]
[<InlineData("true")>]
[<InlineData("yes")>]
[<InlineData("2")>]
let ``FORCE_HYPERLINK turns links on even for a pipe or without colour`` (v: string) =
    Assert.True(links [ "FORCE_HYPERLINK", v ] false NoColour)
    Assert.True(links [ "FORCE_HYPERLINK", v; "TERM", "dumb" ] true NoColour)

[<Theory>]
[<InlineData("0")>]
[<InlineData("false")>]
[<InlineData("FALSE")>]
let ``FORCE_HYPERLINK 0 turns links off even in a known terminal`` (v: string) =
    Assert.False(links [ "FORCE_HYPERLINK", v; "TERM_PROGRAM", "WezTerm" ] true TrueColour)

[<Fact>]
let ``an empty FORCE_HYPERLINK is ignored`` () =
    Assert.True(links [ "FORCE_HYPERLINK", ""; "TERM_PROGRAM", "WezTerm" ] true TrueColour)
    Assert.False(links [ "FORCE_HYPERLINK", "" ] true TrueColour)

[<Fact>]
let ``colour from NO_COLOR turns links off through the colour level`` () =
    let env = envOf [ "NO_COLOR", "1"; "TERM_PROGRAM", "WezTerm" ]
    let level = Capability.colourLevel env true
    Assert.False(Capability.supportsLinks env true level)

// ---- Theme ------------------------------------------------------------------------------------------

[<Fact>]
let ``every named theme underlines links`` () =
    for t in Theme.all do
        Assert.True((Theme.styleOf ThemeElement.Link t).Underline, t.Name)

[<Fact>]
let ``the plain theme and NoColour leave links unstyled`` () =
    Assert.Equal(Style.empty, Theme.plain.Link)
    Assert.Equal(Style.empty, (Theme.downgrade NoColour Theme.winter).Link)

// ---- Width ------------------------------------------------------------------------------------------

[<Fact>]
let ``display and stripAnsi ignore OSC 8 with either terminator`` () =
    let st = openL url + "docs" + closeL
    let bel = esc + "]8;;" + url + "\u0007docs" + esc + "]8;;\u0007"
    Assert.Equal(4, Width.display st)
    Assert.Equal(4, Width.display bel)
    Assert.Equal("docs", Width.stripAnsi st)
    Assert.Equal("docs", Width.stripAnsi bel)

[<Fact>]
let ``display ignores a link with params and a styled link`` () =
    let s = esc + "]8;id=x;" + url + esc + "\\" + "\u001b[1mbold\u001b[0m" + closeL
    Assert.Equal(4, Width.display s)
    Assert.Equal("bold", Width.stripAnsi s)

[<Fact>]
let ``wide characters in link text are measured`` () =
    Assert.Equal(4, Width.display (openL url + "日本" + closeL))

[<Fact>]
let ``an OSC sequence that never ends hides the rest of the text`` () =
    Assert.Equal("a", Width.stripAnsi ("a" + esc + "]8;;" + url))

[<Fact>]
let ``truncate keeps the link closed`` () =
    let r = Width.truncate 5 (openL url + "documentation" + closeL)
    Assert.Equal(5, Width.display r)
    Assert.Equal(openL url + "docu…" + closeL, r)

[<Fact>]
let ``pad counts only the link text`` () =
    Assert.Equal(openL url + "ab" + closeL + "   ", Width.pad Left 5 (openL url + "ab" + closeL))

[<Fact>]
let ``wrapping linked text keeps every line linked`` () =
    let lines = Width.wrap 12 (openL url + "read the docs now" + closeL)
    Assert.Equal<string list>([ openL url + "read the" + closeL; openL url + "docs now" + closeL ], lines)

    for l in lines do
        Assert.True(Width.display l <= 12)

[<Fact>]
let ``wrapping text that is only partly linked links only that part`` () =
    let s = "see " + openL url + "the docs" + closeL + " for more"
    let lines = Width.wrap 10 s
    Assert.Equal<string list>([ "see " + openL url + "the" + closeL; openL url + "docs" + closeL + " for"; "more" ], lines)

[<Fact>]
let ``a hanging indent is never part of a link`` () =
    let lines = Width.wrapIndented "> " "  " 10 (openL url + "one two three" + closeL)
    Assert.Equal<string list>([ "> " + openL url + "one two" + closeL; "  " + openL url + "three" + closeL ], lines)

[<Fact>]
let ``a styled and linked word wrap closes the link before the reset and reopens after the indent`` () =
    let s = "\u001b[1m" + openL url + "aaa bbb" + closeL + "\u001b[0m"
    let lines = Width.wrap 4 s
    Assert.Equal<string list>(
        [ "\u001b[1m" + openL url + "aaa" + closeL + "\u001b[0m"
          "\u001b[1m" + openL url + "bbb" + closeL + "\u001b[0m" ],
        lines
    )

[<Fact>]
let ``a long linked word broken by columns stays linked on each piece`` () =
    let lines = Width.wrap 3 (openL url + "abcdefg" + closeL)
    Assert.Equal<string list>(
        [ openL url + "abc" + closeL; openL url + "def" + closeL; openL url + "g" + closeL ],
        lines
    )

[<Fact>]
let ``a link closed at the end of a line is not reopened when it ended there`` () =
    let lines = Width.wrap 5 (openL url + "ab" + closeL + " cd")
    Assert.Equal<string list>([ openL url + "ab" + closeL + " cd" ], lines)

[<Fact>]
let ``wrapping text without links is unchanged`` () =
    Assert.Equal<string list>([ "aaa"; "bbb" ], Width.wrap 4 "aaa bbb")
    Assert.Equal<string list>([ "\u001b[1maaa\u001b[0m"; "\u001b[1mbbb\u001b[0m" ], Width.wrap 4 "\u001b[1maaa bbb\u001b[0m")

// ---- Terminal ---------------------------------------------------------------------------------------

let private termWith (links: bool) (level: ColourLevel) =
    let sb = System.Text.StringBuilder()
    let t = { TestTerminal.make (fun s -> sb.Append s |> ignore) 80 true level with Links = links }
    t, sb

[<Fact>]
let ``Terminal link writes OSC 8 in the theme's link style when links are supported`` () =
    let t, _ = termWith true Colour16
    Assert.Equal(openL url + "\u001b[4;36mdocs\u001b[0m" + closeL, Terminal.link t url "docs")

[<Fact>]
let ``Terminal link falls back to text and URL when links are not supported`` () =
    let t, _ = termWith false Colour16
    Assert.Equal("\u001b[4;36mdocs (" + url + ")\u001b[0m", Terminal.link t url "docs")

[<Fact>]
let ``Terminal link at NoColour is plain text, or a bare link when forced`` () =
    let off, _ = termWith false NoColour
    Assert.Equal("docs (" + url + ")", Terminal.link off url "docs")
    let on, _ = termWith true NoColour
    Assert.Equal(openL url + "docs" + closeL, Terminal.link on url "docs")

[<Fact>]
let ``Terminal link uses the terminal's theme`` () =
    let t, _ = termWith true TrueColour
    let t = Terminal.withTheme Theme.winter t
    Assert.Contains("\u001b[4;38;2;143;188;187m", Terminal.link t url "docs")

[<Fact>]
let ``Terminal link rejects a hostile URL and strips the text`` () =
    let t, _ = termWith true Colour16
    let r = Terminal.link t "https://x/\u001b]0;t\u0007" "a\u001b[2Jb"
    lacks "]0;" r
    lacks "\u0007" r
    Assert.Equal("\u001b[4;36ma[2Jb\u001b[0m", r)

[<Fact>]
let ``Terminal printLink writes the link and a newline`` () =
    let t, sb = termWith true NoColour
    Terminal.printLink t url "docs"
    Assert.Equal(openL url + "docs" + closeL + "\n", sb.ToString())

[<Fact>]
let ``Terminal print writes a styled link when links are on and the fallback when off`` () =
    let s = Style.empty |> Style.link url
    let on, sbOn = termWith true Colour16
    Terminal.print on s "docs"
    Assert.Equal(openL url + "docs" + closeL, sbOn.ToString())
    let off, sbOff = termWith false Colour16
    Terminal.println off s "docs"
    Assert.Equal("docs (" + url + ")\n", sbOff.ToString())

[<Fact>]
let ``Terminal withLinks overrides detection both ways`` () =
    let t, _ = termWith false Colour16
    Assert.True((Terminal.withLinks true t).Links)
    Assert.False((Terminal.withLinks false (Terminal.withLinks true t)).Links)

[<Fact>]
let ``Terminal print without a link is unchanged`` () =
    let t, sb = termWith true Colour16
    Terminal.print t (Style.empty |> Style.bold) "x"
    Assert.Equal("\u001b[1mx\u001b[0m", sb.ToString())
