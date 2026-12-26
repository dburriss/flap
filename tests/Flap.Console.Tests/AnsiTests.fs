module Flap.Console.Tests.AnsiTests

open Xunit
open Flap.Console

let private esc = "\u001b"
let private sgr (codes: string) = esc + "[" + codes + "m"
let private opts = Ansi.defaultOptions
let private html (text: string) = Ansi.toHtml opts text
let private pre = "<pre class=\"flap-ansi\" style=\"background:#000000;color:#e5e5e5;font-family:ui-monospace,SFMono-Regular,Menlo,Consolas,monospace;padding:1em;overflow:auto;line-height:1.35\">"
let private body (s: string) = pre + s + "</pre>"
let private link (url: string) (text: string) = esc + "]8;;" + url + esc + "\\" + text + esc + "]8;;" + esc + "\\"

[<Fact>]
let ``plain text becomes a pre with the text escaped`` () =
    Assert.Equal(body "hello", html "hello")
    Assert.Equal(body "", html "")
    Assert.Equal(body "a &lt;b&gt; &amp; &quot;c&quot; &#39;d&#39;\nnext", html "a <b> & \"c\" 'd'\nnext")

[<Fact>]
let ``script tags in the text are escaped`` () =
    let out = html "<script>alert(1)</script>"
    Assert.DoesNotContain("<script>", out)
    Assert.Contains("&lt;script&gt;", out)

[<Fact>]
let ``each attribute code gives one span`` () =
    let cases =
        [ "1", "font-weight:bold"
          "2", "opacity:.6"
          "3", "font-style:italic"
          "4", "text-decoration:underline"
          "21", "text-decoration:underline"
          "9", "text-decoration:line-through"
          "8", "visibility:hidden" ]

    for (code, style) in cases do
        Assert.Equal(body ("<span style=\"" + style + "\">x</span>"), html (sgr code + "x" + sgr "0"))

[<Fact>]
let ``underline and strike share a text-decoration`` () =
    Assert.Equal(body "<span style=\"text-decoration:underline line-through\">x</span>", html (sgr "4;9" + "x"))

[<Fact>]
let ``blink and unknown codes are ignored`` () =
    Assert.Equal(body "x", html (sgr "5" + "x"))
    Assert.Equal(body "x", html (sgr "6;53;99" + "x"))
    Assert.Equal(body "x", html (sgr "" + "x"))

[<Fact>]
let ``the 16 foreground and background colours use the palette`` () =
    let colours = Ansi.xtermPalette.Colours

    for i in 0..7 do
        Assert.Equal(body ("<span style=\"color:" + colours.[i] + "\">x</span>"), html (sgr (string (30 + i)) + "x"))
        Assert.Equal(body ("<span style=\"color:" + colours.[8 + i] + "\">x</span>"), html (sgr (string (90 + i)) + "x"))
        Assert.Equal(body ("<span style=\"background:" + colours.[i] + "\">x</span>"), html (sgr (string (40 + i)) + "x"))
        Assert.Equal(body ("<span style=\"background:" + colours.[8 + i] + "\">x</span>"), html (sgr (string (100 + i)) + "x"))

[<Fact>]
let ``256 colours use the palette below 16 and the cube and grey ramp above`` () =
    Assert.Equal(body ("<span style=\"color:" + Ansi.xtermPalette.Colours.[1] + "\">x</span>"), html (sgr "38;5;1" + "x"))
    Assert.Equal(body "<span style=\"color:#ff0000\">x</span>", html (sgr "38;5;196" + "x"))
    Assert.Equal(body "<span style=\"background:#808080\">x</span>", html (sgr "48;5;244" + "x"))
    Assert.Equal(body "<span style=\"color:#00005f\">x</span>", html (sgr "38;5;17" + "x"))

[<Fact>]
let ``RGB colours in semicolon and colon forms`` () =
    Assert.Equal(body "<span style=\"color:#12ab34\">x</span>", html (sgr "38;2;18;171;52" + "x"))
    Assert.Equal(body "<span style=\"background:#010203\">x</span>", html (sgr "48;2;1;2;3" + "x"))
    Assert.Equal(body "<span style=\"color:#12ab34\">x</span>", html (sgr "38:2::18:171:52" + "x"))
    Assert.Equal(body "<span style=\"color:#12ab34\">x</span>", html (sgr "38:2:18:171:52" + "x"))
    Assert.Equal(body "<span style=\"color:#ff0000\">x</span>", html (sgr "38:5:196" + "x"))
    // out of range values are clamped
    Assert.Equal(body "<span style=\"color:#ff0000\">x</span>", html (sgr "38;2;999;0;0" + "x"))

[<Fact>]
let ``colour codes after an extended colour still apply`` () =
    Assert.Equal(body "<span style=\"font-weight:bold;color:#010203\">x</span>", html (sgr "38;2;1;2;3;1" + "x"))
    Assert.Equal(body ("<span style=\"color:#010203;background:" + Ansi.xtermPalette.Colours.[4] + "\">x</span>"), html (sgr "38;2;1;2;3;44" + "x"))

[<Fact>]
let ``reset ends the span and later text is plain`` () =
    Assert.Equal(body "<span style=\"font-weight:bold\">a</span>b", html (sgr "1" + "a" + sgr "0" + "b"))
    Assert.Equal(body "<span style=\"font-weight:bold\">a</span>b", html (sgr "1" + "a" + esc + "[m" + "b"))

[<Fact>]
let ``attributes combine in one span and a change starts a new one`` () =
    let red = Ansi.xtermPalette.Colours.[1]
    let green = Ansi.xtermPalette.Colours.[2]

    Assert.Equal(
        body ("<span style=\"font-weight:bold;color:" + red + "\">a</span><span style=\"font-weight:bold;color:" + green + "\">b</span>c"),
        html (sgr "1" + sgr "31" + "a" + sgr "32" + "b" + sgr "0" + "c")
    )

    // the same state twice is one span, not two
    Assert.Equal(body ("<span style=\"color:" + red + "\">ab</span>"), html (sgr "31" + "a" + sgr "31" + "b"))

[<Fact>]
let ``off codes turn single attributes off`` () =
    let red = Ansi.xtermPalette.Colours.[1]
    Assert.Equal(body ("<span style=\"font-weight:bold;font-style:italic;color:" + red + "\">a</span><span style=\"font-style:italic;color:" + red + "\">b</span>"), html (sgr "1;3;31" + "a" + sgr "22" + "b"))
    Assert.Equal(body "<span style=\"font-style:italic\">a</span>b", html (sgr "3" + "a" + sgr "23" + "b"))
    Assert.Equal(body "<span style=\"text-decoration:underline\">a</span>b", html (sgr "4" + "a" + sgr "24" + "b"))
    Assert.Equal(body "<span style=\"text-decoration:line-through\">a</span>b", html (sgr "9" + "a" + sgr "29" + "b"))
    Assert.Equal(body "<span style=\"visibility:hidden\">a</span>b", html (sgr "8" + "a" + sgr "28" + "b"))
    Assert.Equal(body ("<span style=\"color:" + red + "\">a</span>b"), html (sgr "31" + "a" + sgr "39" + "b"))
    Assert.Equal(body ("<span style=\"background:" + red + "\">a</span>b"), html (sgr "41" + "a" + sgr "49" + "b"))
    // 22 turns off dim as well as bold
    Assert.Equal(body "<span style=\"font-weight:bold;opacity:.6\">a</span>b", html (sgr "1;2" + "a" + sgr "22" + "b"))

[<Fact>]
let ``reverse swaps the colours and uses the page colours for defaults`` () =
    let red = Ansi.xtermPalette.Colours.[1]
    Assert.Equal(body "<span style=\"color:#000000;background:#e5e5e5\">x</span>", html (sgr "7" + "x"))
    Assert.Equal(body ("<span style=\"color:#000000;background:" + red + "\">x</span>"), html (sgr "31;7" + "x"))
    let blue = Ansi.xtermPalette.Colours.[4]
    Assert.Equal(body ("<span style=\"color:" + blue + ";background:" + red + "\">x</span>"), html (sgr "31;44;7" + "x"))
    Assert.Equal(body "x", html (sgr "7" + sgr "27" + "x"))

[<Fact>]
let ``other escape sequences and control characters are dropped`` () =
    Assert.Equal(body "ab", html ("a" + esc + "[2K" + esc + "[1A" + esc + "[?25l" + "b"))
    Assert.Equal(body "ab", html ("a\u0007\u0008\rb"))
    Assert.Equal(body "ab", html ("a" + esc + "]0;a title\u0007" + "b"))
    Assert.Equal(body "ab", html ("a" + esc + "c" + "b"))
    // an escape sequence that never ends does not throw
    Assert.Equal(body "a", html ("a" + esc + "[31"))

[<Fact>]
let ``a hyperlink becomes an anchor`` () =
    Assert.Equal(body "see <a href=\"https://example.com/a\">docs</a> now", html ("see " + link "https://example.com/a" "docs" + " now"))
    // BEL terminated
    Assert.Equal(body "<a href=\"https://x.io\">t</a>", html (esc + "]8;;https://x.io\u0007t" + esc + "]8;;\u0007"))
    // params before the URI are ignored
    Assert.Equal(body "<a href=\"https://x.io\">t</a>", html (esc + "]8;id=1;https://x.io" + esc + "\\t" + esc + "]8;;" + esc + "\\"))

[<Fact>]
let ``styled text inside a link keeps its style and the anchor wraps the spans`` () =
    let red = Ansi.xtermPalette.Colours.[1]
    let text = link "https://x.io" (sgr "31" + "red" + sgr "0" + " plain")
    Assert.Equal(body ("<a href=\"https://x.io\"><span style=\"color:" + red + "\">red</span> plain</a>"), html text)

[<Fact>]
let ``a link closed while a style is open leaves the style running`` () =
    let red = Ansi.xtermPalette.Colours.[1]
    let text = sgr "31" + "a" + esc + "]8;;https://x.io" + esc + "\\" + "b" + esc + "]8;;" + esc + "\\" + "c"
    let expected = body ("<span style=\"color:" + red + "\">a</span><a href=\"https://x.io\"><span style=\"color:" + red + "\">b</span></a><span style=\"color:" + red + "\">c</span>")
    Assert.Equal(expected, html text)

[<Fact>]
let ``unsafe link targets are shown as plain text`` () =
    for url in [ "javascript:alert(1)"; "data:text/html,x"; "vbscript:x"; "//evil.example"; "ftp://x.io" ] do
        let out = html (link url "click")
        Assert.DoesNotContain("<a", out)
        Assert.DoesNotContain("href", out)
        Assert.Contains("click", out)

[<Fact>]
let ``allowed link schemes`` () =
    for url in [ "http://x.io"; "https://x.io"; "mailto:a@b.c"; "file:///tmp/a"; "HTTPS://X.IO" ] do
        Assert.Contains("<a href=\"", html (link url "t"))

[<Fact>]
let ``a link target is escaped in the attribute`` () =
    let out = html (link "https://x.io/?a=1&b=\"2\"<x>" "t")
    Assert.DoesNotContain("\"2\"", out)
    Assert.DoesNotContain("<x>", out)
    Assert.Contains("&amp;b=", out)

[<Fact>]
let ``a link with a control character is rejected`` () =
    Assert.DoesNotContain("<a", html (link ("https://x.io/\u0001") "t"))

[<Fact>]
let ``classes replace inline styles for the 16 colours and attributes`` () =
    let o = opts |> Ansi.withClasses
    let out = Ansi.toHtml o (sgr "1;31;44" + "x" + sgr "0" + sgr "38;2;1;2;3" + "y")
    Assert.Equal("<pre class=\"flap-ansi\"><span class=\"b fg1 bg4\">x</span><span style=\"color:#010203\">y</span></pre>", out)
    let css = Ansi.stylesheet o
    Assert.Contains(".fg1{color:" + Ansi.xtermPalette.Colours.[1] + "}", css)
    Assert.Contains(".bg15{background:" + Ansi.xtermPalette.Colours.[15] + "}", css)
    Assert.Contains(".b{font-weight:bold}", css)

[<Fact>]
let ``a full page is standalone`` () =
    let page = Ansi.toHtmlPage (opts |> Ansi.withTitle "Run <1> & more") (sgr "1" + "hi")
    Assert.StartsWith("<!doctype html>", page)
    Assert.Contains("<meta charset=\"utf-8\">", page)
    Assert.Contains("<title>Run &lt;1&gt; &amp; more</title>", page)
    Assert.Contains("body{margin:0;background:#000000}", page)
    Assert.Contains("<span style=\"font-weight:bold\">hi</span>", page)
    Assert.EndsWith("</html>\n", page)
    let classed = Ansi.toHtmlPage (opts |> Ansi.withClasses) (sgr "31" + "hi")
    Assert.Contains(".fg1{", classed)
    Assert.Contains("class=\"fg1\"", classed)

[<Fact>]
let ``a theme gives its own palette`` () =
    let p = Ansi.paletteOf Theme.cyberpunk
    Assert.Equal("#1a1b26", p.Background)
    Assert.Equal(16, p.Colours.Length)
    // red is the theme's failure colour, green its success colour
    Assert.Equal("#f7768e", p.Colours.[1])
    Assert.Equal("#9ece6a", p.Colours.[2])
    Assert.Equal(p.Colours.[1], p.Colours.[9])
    Assert.Equal("#c0caf5", p.Foreground)
    // black and white keep the xterm values
    Assert.Equal(Ansi.xtermPalette.Colours.[0], p.Colours.[0])
    let out = Ansi.toHtml (Ansi.defaultOptions |> Ansi.withTheme Theme.cyberpunk) (sgr "31" + "x")
    Assert.Contains("background:#1a1b26", out)
    Assert.Contains("color:#f7768e", out)

[<Fact>]
let ``the default and plain themes give the xterm palette`` () =
    Assert.Equal<string list>(Ansi.xtermPalette.Colours, (Ansi.paletteOf Theme.defaultTheme).Colours)
    Assert.Equal<string list>(Ansi.xtermPalette.Colours, (Ansi.paletteOf Theme.plain).Colours)
    Assert.Equal("#000000", (Ansi.paletteOf Theme.plain).Background)

[<Fact>]
let ``every named theme gives 16 valid colours`` () =
    for t in Theme.all do
        let p = Ansi.paletteOf t
        Assert.Equal(16, p.Colours.Length)

        for c in p.Foreground :: p.Background :: p.Colours do
            Assert.Matches("^#[0-9a-f]{6}$", c)

[<Fact>]
let ``toPlain removes escapes and keeps newlines and tabs`` () =
    Assert.Equal("a b\n\tc", Ansi.toPlain ("a " + sgr "1;31" + "b" + sgr "0" + "\n\tc"))
    Assert.Equal("click here", Ansi.toPlain (link "https://x.io" "click" + " here"))
    Assert.Equal("ab", Ansi.toPlain ("a" + esc + "[2K" + esc + "[1A" + "b"))
    Assert.Equal("日本👩‍💻", Ansi.toPlain (sgr "1" + "日本👩‍💻" + sgr "0"))

[<Fact>]
let ``settle keeps only what follows the last carriage return in a line`` () =
    Assert.Equal("done", Ansi.settle "a\rab\rdone")
    Assert.Equal("one\ntwo", Ansi.settle "one\r\ntwo")
    Assert.Equal("last\nkept", Ansi.settle "x\rlast\nkept")

[<Fact>]
let ``the converter works on the string a renderer returns`` () =
    let table =
        Table.empty
        |> Table.column "Name"
        |> Table.column "State"
        |> Table.rows [ [ "api"; "up" ]; [ "<db>"; "down" ] ]
        |> fun t -> Table.renderThemed Theme.cyberpunk TrueColour t 40

    let out = Ansi.toHtml (Ansi.defaultOptions |> Ansi.withTheme Theme.cyberpunk) table
    Assert.Contains("&lt;db&gt;", out)
    Assert.DoesNotContain("<db>", out)
    Assert.False(out.Contains esc)
    Assert.Contains("<span", out)
    // the visible text survives
    Assert.Contains("api", Ansi.toPlain table)

[<Fact>]
let ``emoji and wide text pass through`` () =
    Assert.Equal(body "日本 👩‍💻 🇳🇱", html "日本 👩‍💻 🇳🇱")

[<Fact>]
let ``image escapes are dropped whole`` () =
    let sixel = esc + "Pq\"1;1;2;6#0;2;100;0;0#0~~-~~" + esc + "\\"
    let kitty = esc + "_Ga=T,f=100;iVBORw0KGgo=" + esc + "\\"
    Assert.Equal("abc", Ansi.toPlain ("a" + sixel + "b" + kitty + "c"))
    Assert.Equal(body "abc", html ("a" + sixel + "b" + kitty + "c"))
    Assert.Equal("a", Ansi.toPlain ("a" + esc + "Pq#0~~"))
