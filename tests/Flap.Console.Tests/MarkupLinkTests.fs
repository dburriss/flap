module Flap.Console.Tests.MarkupLinkTests

open Xunit
open Flap.Console

let private esc = "\u001b"
let private openL (u: string) = esc + "]8;;" + u + esc + "\\"
let private closeL = esc + "]8;;" + esc + "\\"
let private url = "https://flap.dev/docs"

let private lacks (needle: string) (s: string) =
    Assert.False(s.Contains(needle, System.StringComparison.Ordinal), "found " + needle)

let private spans (s: string) =
    match Markup.tryParse s with
    | Ok sp -> sp
    | Error e -> failwithf "parse failed: %s" (Markup.describe e)

let private opts level links = MarkupOptions.create level |> MarkupOptions.withLinks links

// ---- parsing links ----------------------------------------------------------------------------------

[<Fact>]
let ``link= makes a span with the link`` () =
    match spans "see [link=https://flap.dev/docs]the docs[/] now" with
    | [ a; b; c ] ->
        Assert.Equal("see ", a.Text)
        Assert.Equal(None, a.Style.Link)
        Assert.Equal("the docs", b.Text)
        Assert.Equal(Some url, b.Style.Link)
        Assert.Equal(" now", c.Text)
        Assert.Equal(None, c.Style.Link)
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``the URL keeps its case, though tag words are lower-cased`` () =
    match spans "[link=https://Example.com/A/b?Q=X]x[/]" with
    | [ s ] -> Assert.Equal(Some "https://Example.com/A/b?Q=X", s.Style.Link)
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``LINK= is accepted in any case`` () =
    match spans "[LINK=https://x/y]x[/]" with
    | [ s ] -> Assert.Equal(Some "https://x/y", s.Style.Link)
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``a bare link uses its own text as the URL`` () =
    match spans "go to [link]https://flap.dev/docs[/]!" with
    | [ _; b; _ ] ->
        Assert.Equal("https://flap.dev/docs", b.Text)
        Assert.Equal(Some url, b.Style.Link)
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``a bare link spanning styled text takes the URL from all of it`` () =
    let sp = spans "[link]https://[bold]flap[/].dev/docs[/]"
    Assert.Equal(3, sp.Length)

    for s in sp do
        Assert.Equal(Some url, s.Style.Link)

    Assert.True(sp.[1].Style.Bold)
    Assert.False(sp.[0].Style.Bold)

[<Fact>]
let ``link combines with styles in any order`` () =
    match spans "[bold red link=https://x/y]x[/]" with
    | [ s ] ->
        Assert.True(s.Style.Bold)
        Assert.Equal(Some Red, s.Style.Fg)
        Assert.Equal(Some "https://x/y", s.Style.Link)
    | other -> failwithf "unexpected %A" other

    match spans "[link=https://x/y underline]x[/]" with
    | [ s ] ->
        Assert.True(s.Style.Underline)
        Assert.Equal(Some "https://x/y", s.Style.Link)
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``a bare link combines with styles`` () =
    match spans "[bold link]https://x/y[/]" with
    | [ s ] ->
        Assert.True(s.Style.Bold)
        Assert.Equal(Some "https://x/y", s.Style.Link)
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``a link ends at its close and the outer style comes back`` () =
    match spans "[bold][link=https://x/y]a[/]b[/]" with
    | [ a; b ] ->
        Assert.Equal(Some "https://x/y", a.Style.Link)
        Assert.True(a.Style.Bold)
        Assert.Equal(None, b.Style.Link)
        Assert.True(b.Style.Bold)
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``an inner link wins inside an outer one and the outer comes back`` () =
    let sp = spans "[link=https://a/]x[link=https://b/]y[/]z[/]"
    Assert.Equal<string option list>([ Some "https://a/"; Some "https://b/"; Some "https://a/" ], sp |> List.map (fun s -> s.Style.Link))

[<Fact>]
let ``named closers work for links`` () =
    Assert.Equal(1, (spans "[link=https://x/y]a[/link=https://x/y]").Length)
    Assert.Equal(1, (spans "[link]https://x/y[/link]").Length)

[<Fact>]
let ``strip and width ignore the tag and count the text`` () =
    Assert.Equal("see docs here", Markup.strip "see [link=https://flap.dev/docs]docs[/] here")
    Assert.Equal(4, Markup.width "[link=https://flap.dev/docs]docs[/]")
    Assert.Equal("https://x/y", Markup.strip "[link]https://x/y[/]")

// ---- unsafe links -----------------------------------------------------------------------------------

[<Theory>]
[<InlineData("[link=]x[/]")>]
[<InlineData("[link=https://x/\u001b]0;t\u0007]x[/]")>]
[<InlineData("[link=https://x/\u009B]x[/]")>]
[<InlineData("[link=https://x/\u0007]x[/]")>]
let ``an unsafe or empty URL is a strict error`` (input: string) =
    match Markup.tryParse input with
    | Error(BadLink _) -> ()
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``a lenient parse leaves an unsafe link tag as literal text without its control characters`` () =
    let r = Markup.render Colour16 "[link=https://x/\u0007\u0000]hello[/]"
    lacks "\u0007" r
    lacks "\u0000" r
    Assert.Contains("hello", r)

[<Fact>]
let ``the text of a link cannot carry control characters into the output`` () =
    let input = "[link=https://x/y]a\u001bb\u0007c\u009Bd[/]"

    for links in [ true; false ] do
        let r = Markup.renderWith (opts NoColour links) input
        let inner = r.Replace(openL "https://x/y", "").Replace(closeL, "")
        lacks "\u0007" inner
        lacks "\u009B" inner
        lacks "\u001b" inner
        Assert.Contains("abcd", inner)

[<Fact>]
let ``a link's text cannot close the link early`` () =
    let input = "[link=https://a/]x" + closeL + "y[/]"
    let r = Markup.renderWith (opts NoColour true) input
    // the ESC bytes are dropped, so what is left of the sequence is only text inside the link
    Assert.Equal(openL "https://a/" + "x]8;;\\y" + closeL, r)

[<Fact>]
let ``a bare link whose text has a control character is a strict error and unlinked when lenient`` () =
    match Markup.tryParse "[link]https://x/\u001b[/]" with
    | Error(BadLink _) -> ()
    | other -> failwithf "unexpected %A" other

    for s in Markup.parse "[link]https://x/\u001b[/]" do
        Assert.Equal(None, s.Style.Link)

[<Fact>]
let ``an empty bare link is a strict error`` () =
    match Markup.tryParse "[link][/]" with
    | Error(BadLink _) -> ()
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``an unclosed link is a strict error and runs to the end when lenient`` () =
    match Markup.tryParse "[link=https://x/y]abc" with
    | Error(UnclosedTag _) -> ()
    | other -> failwithf "unexpected %A" other

    match Markup.parse "[link=https://x/y]abc" with
    | [ s ] -> Assert.Equal(Some "https://x/y", s.Style.Link)
    | other -> failwithf "unexpected %A" other

    match Markup.parse "[link]https://x/y" with
    | [ s ] -> Assert.Equal(Some "https://x/y", s.Style.Link)
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``the error text never repeats control characters`` () =
    match Markup.tryParse "[link=https://x/\u001b\u0007]x[/]" with
    | Error e -> lacks "\u001b" (Markup.describe e)
    | Ok _ -> failwith "expected an error"

// ---- Markup.link ------------------------------------------------------------------------------------

[<Fact>]
let ``Markup link builds a tag that parses back`` () =
    let m = Markup.link url "the docs"
    Assert.Equal("[link=" + url + "]the docs[/]", m)

    match spans m with
    | [ s ] ->
        Assert.Equal("the docs", s.Text)
        Assert.Equal(Some url, s.Style.Link)
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``Markup link escapes brackets and spaces in the URL and brackets in the text`` () =
    let m = Markup.link "https://x/?a[0]=1 b" "[x]"
    Assert.Equal("[link=https://x/?a%5B0%5D=1%20b][[x]][/]", m)

    match spans m with
    | [ s ] ->
        Assert.Equal("[x]", s.Text)
        Assert.Equal(Some "https://x/?a%5B0%5D=1%20b", s.Style.Link)
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``Markup link with an unsafe URL gives only the escaped text`` () =
    Assert.Equal("a[[b]]", Markup.link "https://x/\u001b" "a[b]")
    Assert.Equal("text", Markup.link "" "text")
    Assert.Equal("ab", Markup.link "https://x/" "a\u001b\u0007b" |> fun m -> Markup.strip m)

[<Fact>]
let ``Markup link keeps untrusted text from adding tags`` () =
    let m = Markup.link url "[bold]x[/]"
    Assert.Equal("[bold]x[/]", Markup.strip m)

    for s in spans m do
        Assert.False(s.Style.Bold)

// ---- rendering --------------------------------------------------------------------------------------

[<Fact>]
let ``a link renders as OSC 8 when links are on`` () =
    Assert.Equal("see " + openL url + "docs" + closeL + " now", Markup.renderWith (opts NoColour true) "see [link=https://flap.dev/docs]docs[/] now")

[<Fact>]
let ``a link renders as text and URL when links are off`` () =
    Assert.Equal("see docs (" + url + ") now", Markup.renderWith (opts NoColour false) "see [link=https://flap.dev/docs]docs[/] now")

[<Fact>]
let ``the URL is not repeated when the text is the URL`` () =
    Assert.Equal(url, Markup.renderWith (opts NoColour false) "[link]https://flap.dev/docs[/]")
    Assert.Equal(openL url + url + closeL, Markup.renderWith (opts NoColour true) "[link]https://flap.dev/docs[/]")

[<Fact>]
let ``a link split across styled spans is one link, with the URL once in the fallback`` () =
    let m = "[link=https://flap.dev/docs]the [bold]big[/] docs[/]"
    Assert.Equal(openL url + "the " + "\u001b[1mbig\u001b[0m" + " docs" + closeL, Markup.renderWith (opts Colour16 true) m)
    Assert.Equal("the \u001b[1mbig\u001b[0m docs (" + url + ")", Markup.renderWith (opts Colour16 false) m)

[<Fact>]
let ``two different links next to each other are two links`` () =
    let r = Markup.renderWith (opts NoColour true) "[link=https://a/]x[/][link=https://b/]y[/]"
    Assert.Equal(openL "https://a/" + "x" + closeL + openL "https://b/" + "y" + closeL, r)

[<Fact>]
let ``Markup render without options writes the fallback`` () =
    Assert.Equal("docs (" + url + ")", Markup.render NoColour "[link=https://flap.dev/docs]docs[/]")
    Assert.Equal("docs (" + url + ")", Markup.render TrueColour "[link=https://flap.dev/docs]docs[/]")

[<Fact>]
let ``tag styles around a link are applied to its text`` () =
    let r = Markup.renderWith (opts Colour16 true) "[red link=https://x/y]x[/]"
    Assert.Equal(openL "https://x/y" + "\u001b[31mx\u001b[0m" + closeL, r)

[<Fact>]
let ``with a theme a link is underlined in the theme's link colour`` () =
    let o = opts Colour16 true |> MarkupOptions.withTheme Theme.defaultTheme
    Assert.Equal(openL url + "\u001b[4;36mdocs\u001b[0m" + closeL, Markup.renderWith o "[link=https://flap.dev/docs]docs[/]")

[<Fact>]
let ``tags are applied on top of the theme's link style`` () =
    let o = opts Colour16 true |> MarkupOptions.withTheme Theme.defaultTheme
    Assert.Equal(openL "https://x/y" + "\u001b[1;4;36mx\u001b[0m" + closeL, Markup.renderWith o "[bold link=https://x/y]x[/]")
    Assert.Equal(openL "https://x/y" + "\u001b[4;31mx\u001b[0m" + closeL, Markup.renderWith o "[red link=https://x/y]x[/]")

[<Fact>]
let ``a theme link follows the colour level`` () =
    let o = opts TrueColour true |> MarkupOptions.withTheme Theme.winter
    Assert.Contains("\u001b[4;38;2;143;188;187m", Markup.renderWith o "[link=https://x/y]x[/]")
    let o0 = opts NoColour true |> MarkupOptions.withTheme Theme.winter
    Assert.Equal(openL "https://x/y" + "x" + closeL, Markup.renderWith o0 "[link=https://x/y]x[/]")

[<Fact>]
let ``text outside a link is not given the link style`` () =
    let o = opts Colour16 true |> MarkupOptions.withTheme Theme.defaultTheme
    Assert.StartsWith("plain " + openL "https://x/y", Markup.renderWith o "plain [link=https://x/y]x[/] plain")

[<Fact>]
let ``markup without links or icons renders exactly as before`` () =
    let m = "[bold red]Error:[/] file [underline]x[/] [[ok]]"
    Assert.Equal(Markup.render Colour16 m, Markup.renderWith (opts Colour16 true |> MarkupOptions.withTheme Theme.winter) m)
    Assert.Equal("\u001b[1;31mError:\u001b[0m file \u001b[4mx\u001b[0m [ok]", Markup.render Colour16 m)

[<Fact>]
let ``tryRenderWith reports an error and renders valid markup`` () =
    Assert.Equal(Ok("docs (" + url + ")"), Markup.tryRenderWith (opts NoColour false) "[link=https://flap.dev/docs]docs[/]")
    Assert.True((Markup.tryRenderWith (opts NoColour false) "[link=]x[/]" |> Result.isError))

// ---- wrapping ---------------------------------------------------------------------------------------

[<Fact>]
let ``a wrapped markup link stays linked on every line`` () =
    let lines = Markup.wrapWith (opts NoColour true) 12 "[link=https://flap.dev/docs]read the docs now[/]"
    Assert.Equal<string list>([ openL url + "read the" + closeL; openL url + "docs now" + closeL ], lines)

[<Fact>]
let ``a wrapped link in the fallback wraps its text and URL`` () =
    let lines = Markup.wrapWith (opts NoColour false) 30 "[link=https://flap.dev/docs]read the docs[/]"
    Assert.Equal<string list>([ "read the docs"; "(" + url + ")" ], lines |> List.map (fun l -> l))

[<Fact>]
let ``wrapIndentedWith keeps links out of the indent`` () =
    let lines = Markup.wrapIndentedWith (opts NoColour true) "- " "  " 10 "[link=https://flap.dev/docs]one two three[/]"
    Assert.Equal<string list>([ "- " + openL url + "one two" + closeL; "  " + openL url + "three" + closeL ], lines)

// ---- icons ------------------------------------------------------------------------------------------

[<Fact>]
let ``an icon is a span with its symbol and its Unicode glyph`` () =
    match spans "a [icon=success] b" with
    | [ a; b; c ] ->
        Assert.Equal("a ", a.Text)
        Assert.Equal("✔", b.Text)
        Assert.Equal(Some Symbol.Success, b.Icon)
        Assert.Equal(" b", c.Text)
        Assert.Equal(None, a.Icon)
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``icons are matched by name ignoring case`` () =
    match spans "[ICON=Warning]" with
    | [ s ] -> Assert.Equal(Some Symbol.Warning, s.Icon)
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``two icons in a row stay two spans`` () =
    let sp = spans "[icon=success][icon=success]"
    Assert.Equal(2, sp.Length)

[<Fact>]
let ``an unknown icon is a strict error and stays literal when lenient`` () =
    match Markup.tryParse "[icon=nope]" with
    | Error(UnknownIcon("nope", 0)) -> ()
    | other -> failwithf "unexpected %A" other

    Assert.Equal("[icon=nope]", Markup.strip "[icon=nope]")
    Assert.Equal("unknown icon 'nope' at 0", Markup.describe (UnknownIcon("nope", 0)))

[<Fact>]
let ``an escaped icon tag is literal text`` () =
    Assert.Equal("[icon=success]", Markup.strip "[[icon=success]]")

[<Fact>]
let ``strip and width use the Unicode glyph`` () =
    Assert.Equal("✔ done", Markup.strip "[icon=success] done")
    Assert.Equal(6, Markup.width "[icon=success] done")

[<Fact>]
let ``an icon is drawn in the glyph set`` () =
    let uni = opts NoColour false |> MarkupOptions.withGlyphs GlyphSet.Unicode
    let asc = opts NoColour false |> MarkupOptions.withGlyphs GlyphSet.Ascii
    Assert.Equal("✔ done", Markup.renderWith uni "[icon=success] done")
    Assert.Equal("OK done", Markup.renderWith asc "[icon=success] done")
    Assert.Equal("a -> b", Markup.renderWith asc "a [icon=arrow] b")
    Assert.Equal("a → b", Markup.renderWith uni "a [icon=arrow] b")

[<Fact>]
let ``every symbol can be written as an icon`` () =
    for s in Symbols.all do
        let m = "[icon=" + Symbols.name s + "]"
        Assert.Equal(Symbols.glyph GlyphSet.Ascii s, Markup.renderWith (opts NoColour false |> MarkupOptions.withGlyphs GlyphSet.Ascii) m)

[<Fact>]
let ``with a theme an icon is styled by its role`` () =
    let o = opts Colour16 false |> MarkupOptions.withTheme Theme.defaultTheme
    Assert.Equal("\u001b[32m✔\u001b[0m ok", Markup.renderWith o "[icon=success] ok")
    Assert.Equal("\u001b[31m✘\u001b[0m", Markup.renderWith o "[icon=failure]")
    Assert.Equal("\u001b[33m⚠\u001b[0m", Markup.renderWith o "[icon=warning]")
    Assert.Equal("→", Markup.renderWith o "[icon=arrow]")

[<Fact>]
let ``tags around an icon are applied on top of its role`` () =
    let o = opts Colour16 false |> MarkupOptions.withTheme Theme.defaultTheme
    Assert.Equal("\u001b[1;32m✔\u001b[0m", Markup.renderWith o "[bold][icon=success][/]")

[<Fact>]
let ``without a theme an icon takes only the style of its tags`` () =
    Assert.Equal("✔", Markup.renderWith (opts Colour16 false) "[icon=success]")
    Assert.Equal("\u001b[1m✔\u001b[0m", Markup.renderWith (opts Colour16 false) "[bold][icon=success][/]")

[<Fact>]
let ``an icon and a link can sit together`` () =
    let m = "[icon=info] [link=https://x/y]more[/]"
    Assert.Equal("i more (https://x/y)", Markup.renderWith (opts NoColour false |> MarkupOptions.withGlyphs GlyphSet.Ascii) m)

// ---- Terminal ---------------------------------------------------------------------------------------

let private termWith (links: bool) (glyphs: GlyphSet) (level: ColourLevel) =
    let sb = System.Text.StringBuilder()
    let t = { TestTerminal.make (fun s -> sb.Append s |> ignore) 80 true level with Links = links; Glyphs = glyphs }
    t, sb

[<Fact>]
let ``Terminal markupOptions copies the terminal's settings`` () =
    let t, _ = termWith true GlyphSet.Ascii Colour256
    let o = Terminal.markupOptions t
    Assert.Equal(Colour256, o.MarkupLevel)
    Assert.True(o.MarkupLinks)
    Assert.Equal(GlyphSet.Ascii, o.MarkupGlyphs)
    Assert.Equal(Some t.Theme, o.MarkupTheme)

[<Fact>]
let ``Terminal markup writes links and icons for the terminal`` () =
    let t, _ = termWith true GlyphSet.Unicode NoColour
    Assert.Equal("✔ " + openL url + "docs" + closeL, Terminal.markup t "[icon=success] [link=https://flap.dev/docs]docs[/]")

[<Fact>]
let ``Terminal markup falls back on a terminal without links or Unicode`` () =
    let t, _ = termWith false GlyphSet.Ascii NoColour
    Assert.Equal("OK docs (" + url + ")", Terminal.markup t "[icon=success] [link=https://flap.dev/docs]docs[/]")

[<Fact>]
let ``Terminal printMarkup and printlnMarkup use the terminal's links, glyphs and theme`` () =
    let t, sb = termWith true GlyphSet.Ascii Colour16
    Terminal.printMarkup t "[icon=failure] "
    Terminal.printlnMarkup t "[link=https://x/y]x[/]"
    Assert.Equal("\u001b[31mx\u001b[0m " + openL "https://x/y" + "\u001b[4;36mx\u001b[0m" + closeL + "\n", sb.ToString())

[<Fact>]
let ``Terminal markup of text without links or icons is unchanged`` () =
    let t, _ = termWith true GlyphSet.Ascii Colour16
    Assert.Equal("\u001b[1mx\u001b[0m", Terminal.markup t "[bold]x[/]")

[<Fact>]
let ``a link from Terminal markup has the width of its text`` () =
    let t, _ = termWith true GlyphSet.Unicode Colour16
    Assert.Equal(4, Width.display (Terminal.markup t "[link=https://flap.dev/docs]docs[/]"))

// ---- progress templates and tables ------------------------------------------------------------------

[<Fact>]
let ``a progress template can contain a link and renders it as text and URL`` () =
    match Line.ofTemplate "[link=https://x/y]{msg}[/] {pos}/{len}" with
    | Ok cols ->
        let v = { Message = "job"; Pos = 1L; Len = Some 2L; Unit = Items; ElapsedMs = 0L; Finished = false; Tick = 0 }
        Assert.Equal("job (https://x/y) 1/2", Line.render NoColour cols v 40)
    | Error e -> failwithf "template failed: %A" e

[<Fact>]
let ``a table cell with a link has the width of its text`` () =
    let t, _ = termWith true GlyphSet.Unicode NoColour

    let table =
        Table.empty
        |> Table.column "Docs"
        |> Table.row [ Terminal.markup t "[link=https://flap.dev/docs]docs[/]" ]

    let rendered = Table.render table 20
    let lines = rendered.Split('\n')
    Assert.Equal(Width.display lines.[0], Width.display lines.[1])
    Assert.Equal(Width.display lines.[0], Width.display lines.[3])
