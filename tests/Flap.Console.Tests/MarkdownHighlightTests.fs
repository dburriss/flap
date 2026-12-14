module Flap.Console.Tests.MarkdownHighlightTests

open Xunit
open Flap.Console

type K = MarkdownTokenKind

let private split (s: string) = s.Split('\n') |> List.ofArray
let private plain (s: string) = Width.stripAnsi s
let private all (s: string) = MarkdownHighlight.tokens s
let private toks (s: string) = all s |> List.filter (fun (k, _) -> k <> K.Space)
let private joined (s: string) = all s |> List.map snd |> String.concat ""

let private check (expected: (K * string) list) (s: string) =
    Assert.Equal<(K * string) list>(expected, toks s)

let private doc =
    "---\ntitle: Flap\ntags: [a, b]\n---\n# Title\n\nSome *emphasis*, **strong**, ***both***, `code` and ``co`de``.\nA [link](https://x.y \"t\") and ![alt](i.png) and <b>html</b> and <https://x.y>.\n\n> quote\n> > nested\n\n- one\n* two\n+ three\n1. first\n2) second\n\n---\n\n| a | b |\n|---|:-:|\n| 1 | `2` |\n\n```json\n{\"a\": 1}\n```\n\n~~~\nplain\n~~~\n\n### Deep ###\nsnake_case_name and 2 * 3 * 4\n"

let private corpus =
    [ ""
      " "
      "\n\n"
      "\r\n"
      doc
      doc.Replace("\n", "\r\n")
      "**unclosed"
      "*unclosed"
      "__unclosed"
      "`unclosed"
      "``mismatch`"
      "```\nnever closed"
      "```json\n{\"a\":"
      "[x]("
      "[x](y"
      "![x]("
      "[[[[x"
      "]]]]"
      "> > > >"
      ">"
      "#"
      "#######"
      "# "
      "|"
      "||||"
      "| a |"
      "|---|"
      "---\nnever closed front matter"
      "---"
      "-"
      "1."
      "9999999999. x"
      "<"
      "<a"
      "</"
      "<!-- comment"
      "\\"
      "\\*not emphasis\\*"
      "*"
      "**"
      "***"
      "****"
      "_a_b_"
      "\t\t- tabbed"
      "日本語 *é* `😀`\n"
      "\u0001\u0002\u007f\u0080"
      "a  \nb"
      "~~~\n```\n~~~"
      "``` `x`\ntext"
      String.replicate 1000 "> " + "x"
      String.replicate 1000 "*a " ]

[<Fact>]
let ``a heading has a marker and a level`` () =
    check [ K.HeadingMarker, "#"; K.Heading 1, "Title here" ] "# Title here"
    check [ K.HeadingMarker, "###"; K.Heading 3, "Three" ] "### Three  "

    for level in 1..6 do
        let hashes = String.replicate level "#"
        check [ K.HeadingMarker, hashes; K.Heading level, "x" ] (hashes + " x")

[<Fact>]
let ``seven hashes or no space is not a heading`` () =
    check [ K.Text, "#######" ] "#######"
    check [ K.Text, "#title" ] "#title"

[<Fact>]
let ``emphasis and strong keep their delimiters`` () =
    check [ K.Text, "a"; K.Emphasis, "*b*"; K.Text, "c" ] "a *b* c"

    check [ K.Text, "a"; K.Emphasis, "*b*"; K.Strong, "**c**"; K.Emphasis, "_d_"; K.Strong, "__e__" ] "a *b* **c** _d_ __e__"
    check [ K.Strong, "***both***" ] "***both***"

[<Fact>]
let ``unclosed or spaced delimiters are plain text`` () =
    check [ K.Text, "**unclosed"; K.Text, "text" ] "**unclosed text"
    check [ K.Text, "2"; K.Text, "*"; K.Text, "3"; K.Text, "*"; K.Text, "4" ] "2 * 3 * 4"
    check [ K.Text, "snake_case_name" ] "snake_case_name"

[<Fact>]
let ``inline code`` () =
    check [ K.Text, "a"; K.Code, "`b`"; K.Text, "c" ] "a `b` c"
    check [ K.Code, "``co`de``" ] "``co`de``"
    check [ K.Text, "`open" ] "`open"
    // markup inside code is not markup
    check [ K.Code, "`*x*`" ] "`*x*`"

[<Fact>]
let ``fenced code`` () =
    let t = toks "```json\n{\"a\": 1}\n\n  x\n```\nafter"

    Assert.Equal<(K * string) list>(
        [ K.CodeFence, "```json"
          K.CodeBlock, "{\"a\": 1}"
          K.CodeBlock, "  x"
          K.CodeFence, "```"
          K.Text, "after" ],
        t
    )

[<Fact>]
let ``a fence closes only on the same character and at least as long`` () =
    let t = toks "````\n```\n~~~\n````"
    Assert.Equal<(K * string) list>([ K.CodeFence, "````"; K.CodeBlock, "```"; K.CodeBlock, "~~~"; K.CodeFence, "````" ], t)

[<Fact>]
let ``an unclosed fence runs to the end`` () =
    let t = toks "~~~\n# not a heading\n- not a list"
    Assert.Equal<(K * string) list>([ K.CodeFence, "~~~"; K.CodeBlock, "# not a heading"; K.CodeBlock, "- not a list" ], t)

[<Fact>]
let ``block quotes`` () =
    check [ K.QuoteMarker, ">"; K.Text, "a" ] "> a"
    check [ K.QuoteMarker, ">"; K.QuoteMarker, ">"; K.Text, "a" ] ">> a"
    check [ K.QuoteMarker, ">"; K.HeadingMarker, "#"; K.Heading 1, "h" ] "> # h"

[<Fact>]
let ``lists`` () =
    check [ K.ListMarker, "-"; K.Text, "a" ] "- a"
    check [ K.ListMarker, "*"; K.Text, "a" ] "* a"
    check [ K.ListMarker, "+"; K.Text, "a" ] "+ a"
    check [ K.ListMarker, "12."; K.Text, "a" ] "12. a"
    check [ K.ListMarker, "3)"; K.Text, "a" ] "3) a"
    check [ K.ListMarker, "-"; K.Strong, "**a**" ] "- **a**"
    check [ K.Text, "-a" ] "-a"

[<Fact>]
let ``links and images`` () =
    check
        [ K.Punctuation, "["
          K.LinkText, "text"
          K.Punctuation, "]("
          K.LinkDestination, "https://x.y"
          K.Punctuation, ")" ]
        "[text](https://x.y)"

    check
        [ K.Punctuation, "!["
          K.Image, "alt"
          K.Punctuation, "]("
          K.LinkDestination, "i.png"
          K.Punctuation, ")" ]
        "![alt](i.png)"

    check [ K.Text, "[text]"; K.Text, "no" ] "[text] no"
    check [ K.Text, "[x]("] "[x]("

[<Fact>]
let ``thematic breaks`` () =
    check [ K.Text, "text"; K.Rule, "---" ] "text\n\n---"
    check [ K.Rule, "***" ] "***"
    check [ K.Rule, "_ _ _" ] "_ _ _"
    check [ K.Rule, "- - -" ] "- - -"

[<Fact>]
let ``tables`` () =
    check
        [ K.TablePipe, "|"
          K.Text, "a"
          K.TablePipe, "|"
          K.Text, "b"
          K.TablePipe, "|" ]
        "| a | b |"

    check [ K.Rule, "|---|:-:|" ] "|---|:-:|"
    check [ K.Text, "a"; K.TablePipe, "|"; K.Text, "b" ] "a | b"
    // a pipe in ordinary text is just text
    check [ K.Text, "a|b" ] "a|b"

[<Fact>]
let ``html tags`` () =
    check [ K.Html, "<b>"; K.Text, "x"; K.Html, "</b>" ] "<b> x </b>"
    check [ K.Html, "<https://x.y>" ] "<https://x.y>"
    check [ K.Text, "<"; K.Text, "3" ] "< 3"

[<Fact>]
let ``front matter only at the very start and only when it closes`` () =
    check [ K.FrontMatter, "---"; K.FrontMatter, "a: 1"; K.FrontMatter, "---"; K.Text, "text" ] "---\na: 1\n---\ntext"
    check [ K.FrontMatter, "---"; K.FrontMatter, "a: 1"; K.FrontMatter, "..." ] "---\na: 1\n..."
    // no closing line: a thematic break
    check [ K.Rule, "---"; K.Text, "a:"; K.Text, "1" ] "---\na: 1"
    // not on the first line
    check [ K.Text, "x"; K.Rule, "---"; K.Text, "a"; K.Rule, "---" ] "x\n---\na\n---"

[<Fact>]
let ``escapes keep a delimiter from opening`` () =
    check [ K.Text, "\\*a\\*" ] "\\*a\\*"

[<Fact>]
let ``tokens join back to the input and are never empty`` () =
    for s in corpus do
        Assert.Equal(s, joined s)

        for (_, t) in all s do
            Assert.False(System.String.IsNullOrEmpty t)

[<Fact>]
let ``stripping the colours gives back the input`` () =
    for s in corpus do
        for level in [ NoColour; Colour16; TrueColour ] do
            Assert.Equal(s, plain (MarkdownHighlight.renderThemed Theme.winter level s))

[<Fact>]
let ``no colour leaves the text as it is`` () =
    Assert.Equal(doc, MarkdownHighlight.renderThemed Theme.winter NoColour doc)

[<Fact>]
let ``colour is applied`` () =
    let r = MarkdownHighlight.renderThemed Theme.winter TrueColour doc
    Assert.Contains("\u001b[", r)
    Assert.NotEqual<string>(doc, r)

[<Fact>]
let ``the empty style changes nothing`` () =
    Assert.Equal(doc, MarkdownHighlight.renderStyled MarkdownStyle.empty Theme.winter TrueColour doc)

[<Fact>]
let ``a style can be built and applied`` () =
    let style = MarkdownStyle.empty |> MarkdownStyle.strong (TableLook.Themed ThemeElement.Failure)
    let r = MarkdownHighlight.renderStyled style Theme.winter TrueColour "a **b** `c`"
    Assert.Equal("a **b** `c`", plain r)
    Assert.Contains("\u001b[", r)
    // only the strong span is painted
    Assert.Equal(MarkdownHighlight.renderStyled style Theme.winter TrueColour "a `c`", "a `c`")

[<Fact>]
let ``wrapping keeps lines within the width and closes styles at each line end`` () =
    let long = "# " + String.replicate 12 "heading " + "\n" + String.replicate 30 "word *emph* **bold** `code` " + "\n[" + String.replicate 10 "text " + "](http://example.com/a/b)\n```\n" + String.replicate 20 "code " + "\n```\n"

    for md in [ doc; long ] do
        for w in 4..60 do
            for level in [ NoColour; Colour16; TrueColour ] do
                let r = MarkdownHighlight.renderWrapped MarkdownStyle.themed Theme.winter level w md

                for l in split r do
                    Assert.True(Width.display l <= w, sprintf "'%s' wider than %d" l w)

                    // plain text may follow a closed style, but the last escape on a line must be a reset
                    let last = l.LastIndexOf("\u001b[", System.StringComparison.Ordinal)

                    if last >= 0 then
                        Assert.True(l.Substring(last).StartsWith("\u001b[0m", System.StringComparison.Ordinal), sprintf "'%s' leaks" l)

[<Fact>]
let ``wrapping a short document changes nothing`` () =
    let r = MarkdownHighlight.renderWrapped MarkdownStyle.themed Theme.winter TrueColour 200 doc
    Assert.Equal(MarkdownHighlight.renderThemed Theme.winter TrueColour doc, r)

[<Fact>]
let ``deep nesting is not a problem`` () =
    for u in [ ">"; "> "; "["; "*"; "_"; "`"; "<"; "!["; "(" ] do
        let deep = String.replicate 200000 u + "x" + String.replicate 200000 u
        Assert.Equal(deep, joined deep)

    let quotes = String.replicate 200000 "> " + "x"
    Assert.Equal(quotes, plain (MarkdownHighlight.renderThemed Theme.winter TrueColour quotes))

[<Fact>]
let ``unmatched openers on one long line stay linear`` () =
    // each would search to the end of the line if the searches were not remembered
    for u in [ "*a "; "_a "; "**a "; "[a "; "<a "; "`a "; "![a " ] do
        let line = String.replicate 100000 u
        Assert.Equal(line, joined line)

[<Fact>]
let ``a large document`` () =
    let big = String.replicate 5000 doc
    let t = all big
    Assert.Equal(big, t |> List.map snd |> String.concat "")
    Assert.Equal(big, plain (MarkdownHighlight.renderThemed Theme.winter TrueColour big))
