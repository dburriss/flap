module Flap.Console.Tests.YamlHighlightTests

open Xunit
open Flap.Console

let private split (s: string) = s.Split('\n') |> List.ofArray
let private plain (s: string) = Width.stripAnsi s
let private toks (s: string) = YamlHighlight.tokens s |> List.filter (fun (k, _) -> k <> YamlTokenKind.Space)
let private joined (s: string) = YamlHighlight.tokens s |> List.map snd |> String.concat ""

let private doc =
    "%YAML 1.2\n---\n# a comment\nname: flap  # trailing\nversion: 1.2.3\ncount: -42\nratio: 2.5e-3\nhex: 0x1F\nok: true\nno: False\nnothing: ~\nalso: null\n\"quoted key\": 'it''s'\nbase: &base\n  a: 1\nref: *base\ntagged: !!str 123\nlist:\n  - one\n  - two: 2\n    three: 3\n  -\n    - nested\nflow: [1, a b, {x: 1, y: \"z\"}]\njson: {\"a\": [1, 2], \"b\": null}\ntext: |\n  keep: this\n  # not a comment\n\n  and this\nfolded: >-\n  folded\n  text\nafter: done\n...\n---\nsecond: doc\n"

let private corpus =
    [ ""
      " "
      "\n\n"
      "\r\n"
      doc
      doc.Replace("\n", "\r\n")
      "key: \"unterminated"
      "key: 'unterminated\nnext: 1"
      "key: \"ends with a backslash\\"
      "a: [1, 2,"
      "a: {b: [c, {d:"
      "]]]}}}"
      ":::"
      "- - - -"
      "? complex\n: value"
      "key:\tvalue"
      "\t\tkey: v"
      "a: |\n"
      "a: |\n\n\n"
      "a: |2+\n   x\n y: 1"
      "---\n|\n text\n---"
      "- |\n  x\n- >\n y"
      "@reserved `tick"
      "&a *b !c !!d"
      "&"
      "*"
      "!"
      "#"
      "a:#b"
      "a :b: c"
      "日本語: 😀 é\n"
      "\u0001\u0002\u007f\u0080"
      "'"
      "\""
      String.replicate 1000 "[" + "x" + String.replicate 1000 "]" ]

[<Fact>]
let ``tokens of a small mapping`` () =
    let expected =
        [ YamlTokenKind.Key, "name"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.String, "flap"
          YamlTokenKind.Key, "n"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.Number, "1"
          YamlTokenKind.Key, "ok"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.Boolean, "true"
          YamlTokenKind.Key, "z"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.Null, "~" ]

    Assert.Equal<(YamlTokenKind * string) list>(expected, toks "name: flap\nn: 1\nok: true\nz: ~\n")

[<Fact>]
let ``comments need a space before the hash`` () =
    Assert.Equal<(YamlTokenKind * string) list>(
        [ YamlTokenKind.Comment, "# whole line" ],
        toks "# whole line"
    )

    Assert.Equal<(YamlTokenKind * string) list>(
        [ YamlTokenKind.Key, "a"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.String, "b#c"
          YamlTokenKind.Comment, "# real" ],
        toks "a: b#c # real"
    )

[<Fact>]
let ``plain scalars with spaces and colons stay whole`` () =
    Assert.Equal<(YamlTokenKind * string) list>(
        [ YamlTokenKind.Key, "url"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.String, "http://x.io:80/a b" ],
        toks "url: http://x.io:80/a b"
    )

[<Fact>]
let ``numbers booleans and nulls`` () =
    let kindOf (v: string) = toks ("k: " + v) |> List.last |> fst

    for v in [ "0"; "-1"; "+1"; "3.14"; ".5"; "1e10"; "1.5E-3"; "0x1F"; "0o17"; ".inf"; "-.inf"; ".nan" ] do
        Assert.True((kindOf v = YamlTokenKind.Number), v)

    for v in [ "true"; "True"; "FALSE" ] do
        Assert.True((kindOf v = YamlTokenKind.Boolean), v)

    for v in [ "null"; "Null"; "~" ] do
        Assert.True((kindOf v = YamlTokenKind.Null), v)

    for v in [ "1.2.3"; "1e"; "0x"; "yes"; "nullish"; "1 2"; "12abc"; "v1" ] do
        Assert.True((kindOf v = YamlTokenKind.String), v)

[<Fact>]
let ``quoted keys and values`` () =
    Assert.Equal<(YamlTokenKind * string) list>(
        [ YamlTokenKind.Key, "\"a: b\""
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.String, "'it''s'" ],
        toks "\"a: b\": 'it''s'"
    )

    Assert.Equal<(YamlTokenKind * string) list>(
        [ YamlTokenKind.Key, "k"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.String, "\"a \\\" # b\"" ],
        toks "k: \"a \\\" # b\""
    )

[<Fact>]
let ``sequences and dashes`` () =
    Assert.Equal<(YamlTokenKind * string) list>(
        [ YamlTokenKind.Punctuation, "-"
          YamlTokenKind.String, "one"
          YamlTokenKind.Punctuation, "-"
          YamlTokenKind.Key, "k"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.Number, "-2" ],
        toks "- one\n- k: -2"
    )

[<Fact>]
let ``document markers and directives`` () =
    Assert.Equal<(YamlTokenKind * string) list>(
        [ YamlTokenKind.Marker, "%YAML 1.2"
          YamlTokenKind.Marker, "---"
          YamlTokenKind.Key, "a"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.Number, "1"
          YamlTokenKind.Marker, "..." ],
        toks "%YAML 1.2\n---\na: 1\n..."
    )

    // not a marker: indented, or followed by text
    Assert.Equal<(YamlTokenKind * string) list>([ YamlTokenKind.String, "---x" ], toks "---x")

[<Fact>]
let ``anchors aliases and tags`` () =
    Assert.Equal<(YamlTokenKind * string) list>(
        [ YamlTokenKind.Key, "a"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.Anchor, "&x"
          YamlTokenKind.Tag, "!!str"
          YamlTokenKind.Number, "1"
          YamlTokenKind.Key, "b"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.Anchor, "*x" ],
        toks "a: &x !!str 1\nb: *x"
    )

[<Fact>]
let ``flow collections`` () =
    Assert.Equal<(YamlTokenKind * string) list>(
        [ YamlTokenKind.Key, "f"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.Punctuation, "["
          YamlTokenKind.Number, "1"
          YamlTokenKind.Punctuation, ","
          YamlTokenKind.String, "a b"
          YamlTokenKind.Punctuation, ","
          YamlTokenKind.Punctuation, "{"
          YamlTokenKind.Key, "x"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.Number, "1"
          YamlTokenKind.Punctuation, "}"
          YamlTokenKind.Punctuation, "]" ],
        toks "f: [1, a b, {x: 1}]"
    )

    // JSON style: a quoted key followed straight by a colon
    Assert.Equal<(YamlTokenKind * string) list>(
        [ YamlTokenKind.Punctuation, "{"
          YamlTokenKind.Key, "\"a\""
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.Number, "1"
          YamlTokenKind.Punctuation, "}" ],
        toks "{\"a\":1}"
    )

[<Fact>]
let ``a comma outside a flow collection is part of the scalar`` () =
    Assert.Equal<(YamlTokenKind * string) list>(
        [ YamlTokenKind.Key, "a"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.String, "x, y" ],
        toks "a: x, y"
    )

[<Fact>]
let ``block scalars keep their content as strings`` () =
    let t = toks "text: |\n  keep: this\n  # not a comment\n\n  - nor this\nnext: 1"

    let expected =
        [ YamlTokenKind.Key, "text"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.Punctuation, "|"
          YamlTokenKind.String, "keep: this"
          YamlTokenKind.String, "# not a comment"
          YamlTokenKind.String, "- nor this"
          YamlTokenKind.Key, "next"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.Number, "1" ]

    Assert.Equal<(YamlTokenKind * string) list>(expected, t)

[<Fact>]
let ``block scalar headers with indicators and comments`` () =
    let t = toks "a: >-\n  x\nb: |2+ # c\n   y\nc: 1"
    Assert.Contains((YamlTokenKind.Punctuation, ">-"), t)
    Assert.Contains((YamlTokenKind.Punctuation, "|2+"), t)
    Assert.Contains((YamlTokenKind.Comment, "# c"), t)
    Assert.Contains((YamlTokenKind.String, "x"), t)
    Assert.Contains((YamlTokenKind.String, "y"), t)
    Assert.Equal((YamlTokenKind.Number, "1"), List.last t)

[<Fact>]
let ``a block scalar in a sequence ends at the next entry`` () =
    let t = toks "- |\n  one\n- two"

    Assert.Equal<(YamlTokenKind * string) list>(
        [ YamlTokenKind.Punctuation, "-"
          YamlTokenKind.Punctuation, "|"
          YamlTokenKind.String, "one"
          YamlTokenKind.Punctuation, "-"
          YamlTokenKind.String, "two" ],
        t
    )

[<Fact>]
let ``a pipe that is not a block header is a plain scalar`` () =
    Assert.Equal<(YamlTokenKind * string) list>(
        [ YamlTokenKind.Key, "a"
          YamlTokenKind.Punctuation, ":"
          YamlTokenKind.String, "| x" ],
        toks "a: | x"
    )

[<Fact>]
let ``a document marker ends a block scalar`` () =
    let t = toks "a: |\n  x\n---\nb: 1"
    Assert.Contains((YamlTokenKind.Marker, "---"), t)
    Assert.Contains((YamlTokenKind.Key, "b"), t)

[<Fact>]
let ``tokens join back to the input and are never empty`` () =
    for s in corpus do
        Assert.Equal(s, joined s)
        Assert.True(YamlHighlight.tokens s |> List.forall (fun (_, t) -> t <> ""))

[<Fact>]
let ``stripping the styles gives back the input at every level`` () =
    for s in corpus do
        for level in [ NoColour; Colour16; Colour256; TrueColour ] do
            Assert.Equal(s, plain (YamlHighlight.renderThemed Theme.winter level s))

[<Fact>]
let ``invalid input never throws`` () =
    for s in corpus do
        YamlHighlight.renderWrapped YamlStyle.themed Theme.winter Colour16 7 s |> ignore

[<Fact>]
let ``deep flow nesting is not a problem`` () =
    let deep = String.replicate 200000 "[" + "1" + String.replicate 200000 "]"
    Assert.Equal(deep, joined deep)
    Assert.Equal(deep, plain (YamlHighlight.renderThemed Theme.winter TrueColour deep))

[<Fact>]
let ``each kind takes its own look`` () =
    let fg c = TableLook.Fixed(Style.empty |> Style.fg c)

    let style =
        YamlStyle.empty
        |> YamlStyle.keys (fg Red)
        |> YamlStyle.strings (fg Green)
        |> YamlStyle.numbers (fg Yellow)
        |> YamlStyle.booleans (fg Blue)
        |> YamlStyle.nulls (fg Magenta)
        |> YamlStyle.punctuation (fg Cyan)
        |> YamlStyle.comments (fg BrightBlack)
        |> YamlStyle.anchors (fg BrightRed)
        |> YamlStyle.tags (fg BrightGreen)
        |> YamlStyle.markers (fg BrightYellow)

    let r =
        YamlHighlight.renderStyled style Theme.plain Colour16 "---\na: x # c\nb: 1\nc: true\nd: ~\ne: &p !t y"

    let c (code: int) (t: string) = sprintf "\u001b[%dm%s\u001b[0m" code t

    let expected =
        c 93 "---" + "\n" + c 31 "a" + c 36 ":" + " " + c 32 "x" + " " + c 90 "# c" + "\n"
        + c 31 "b" + c 36 ":" + " " + c 33 "1" + "\n"
        + c 31 "c" + c 36 ":" + " " + c 34 "true" + "\n"
        + c 31 "d" + c 36 ":" + " " + c 35 "~" + "\n"
        + c 31 "e" + c 36 ":" + " " + c 91 "&p" + " " + c 92 "!t" + " " + c 32 "y"

    Assert.Equal(expected, r)

[<Fact>]
let ``spaces and unknown text are never styled`` () =
    Assert.Equal("  @x  ", YamlHighlight.renderThemed Theme.winter TrueColour "  @x  ")

[<Fact>]
let ``themed colours differ by kind and by theme`` () =
    let a = YamlHighlight.renderThemed Theme.winter TrueColour doc
    let b = YamlHighlight.renderThemed Theme.coffee TrueColour doc
    Assert.NotEqual<string>(a, b)
    Assert.True(a.Contains("\u001b["))
    Assert.Equal(doc, YamlHighlight.renderThemed Theme.winter NoColour doc)

[<Fact>]
let ``wrapping keeps lines within the width and closes styles at each line end`` () =
    let long = "k: " + String.replicate 40 "word " + "\nlist: [" + String.replicate 20 "item, " + "x]\n"

    for yaml in [ doc; long ] do
        for w in 4..60 do
            for level in [ NoColour; Colour16; TrueColour ] do
                let r = YamlHighlight.renderWrapped YamlStyle.themed Theme.winter level w yaml

                for l in split r do
                    Assert.True(Width.display l <= w, sprintf "'%s' wider than %d" l w)

                    if l.Contains("\u001b[") then
                        Assert.True(l.EndsWith("\u001b[0m", System.StringComparison.Ordinal), sprintf "'%s' leaks" l)

[<Fact>]
let ``wrapping a short document changes nothing`` () =
    let r = YamlHighlight.renderWrapped YamlStyle.themed Theme.winter TrueColour 200 doc
    Assert.Equal(YamlHighlight.renderThemed Theme.winter TrueColour doc, r)
