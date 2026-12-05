module Flap.Console.Tests.JsonHighlightTests

open Xunit
open Flap.Console

let private split (s: string) = s.Split('\n') |> List.ofArray
let private plain (s: string) = Width.stripAnsi s
let private levels = [ NoColour; Colour16; Colour256; TrueColour ]
let private kinds (s: string) = JsonHighlight.tokens s |> List.map fst
let private joined (s: string) = JsonHighlight.tokens s |> List.map snd |> String.concat ""

// The text without the whitespace between pieces: what `pretty` must not change.
let private compact (s: string) =
    JsonHighlight.tokens s
    |> List.filter (fun (k, _) -> k <> JsonTokenKind.Space)
    |> List.map snd
    |> String.concat ""

let private doc =
    """{"name":"flap","tags":["a","b"],"n":[1,-2.5,3e10,0.1E-3],"ok":true,"no":false,"nothing":null,"nested":{"x":{"y":[]},"z":{}}}"""

let private escapes = "{\"s\":\"a\\\"b\\\\c\\n\\u00e9\\ud83d\\ude00 tab\\t\"}"

let private corpus =
    [ ""
      " "
      "\n\n"
      doc
      escapes
      "{\"日本語\":\"😀 é ü ñ\",\"e\":\"\\u0000\"}"
      "{\"lone\":\"\ud83d\"}"
      "{\"big\":123456789012345678901234567890123456789012345678901234567890e99999}"
      "[1,2,"
      "{\"a\":"
      "{\"a\":\"unterminated"
      "{\"a\":\"unterminated\n,\"b\":1}"
      "{\"a\":\"ends with a backslash\\"
      "\"\\"
      "\\"
      "}}}]]]"
      "{,,,:::}"
      "tru nul falsey truee"
      "hello world"
      "-"
      "--1..2ee++"
      "// comment\n{\"a\":1} /* more */"
      "\u0001\u0002\u007f\u0080"
      "{\"a\" \n : \n 1}"
      "  {\n\t\"a\" : [ 1 , 2 ]\r\n}\r\n"
      "\"" ]

[<Fact>]
let ``tokens of a small document`` () =
    let toks = JsonHighlight.tokens """{"a": [1, "x", true, null]}"""

    let expected =
        [ JsonTokenKind.Punctuation, "{"
          JsonTokenKind.Key, "\"a\""
          JsonTokenKind.Punctuation, ":"
          JsonTokenKind.Space, " "
          JsonTokenKind.Punctuation, "["
          JsonTokenKind.Number, "1"
          JsonTokenKind.Punctuation, ","
          JsonTokenKind.Space, " "
          JsonTokenKind.String, "\"x\""
          JsonTokenKind.Punctuation, ","
          JsonTokenKind.Space, " "
          JsonTokenKind.Boolean, "true"
          JsonTokenKind.Punctuation, ","
          JsonTokenKind.Space, " "
          JsonTokenKind.Null, "null"
          JsonTokenKind.Punctuation, "]"
          JsonTokenKind.Punctuation, "}" ]

    Assert.Equal<(JsonTokenKind * string) list>(expected, toks)

[<Fact>]
let ``a key is a string followed by a colon even after spaces and line breaks`` () =
    Assert.Equal<JsonTokenKind list>([ JsonTokenKind.Key; JsonTokenKind.Space; JsonTokenKind.Punctuation ], kinds "\"a\" :")
    Assert.Equal<JsonTokenKind list>([ JsonTokenKind.Key; JsonTokenKind.Space; JsonTokenKind.Punctuation ], kinds "\"a\"\n  :")
    Assert.Equal<JsonTokenKind list>([ JsonTokenKind.String ], kinds "\"a\"")
    // a string value is not a key, and neither is one with no closing quote
    Assert.Equal<JsonTokenKind list>([ JsonTokenKind.String; JsonTokenKind.Punctuation ], kinds "\"a\",")
    Assert.Equal<JsonTokenKind list>([ JsonTokenKind.String ], kinds "\"a")

[<Fact>]
let ``escapes and unicode stay inside the string`` () =
    let toks = JsonHighlight.tokens escapes
    Assert.Equal(5, toks.Length) // { key : string }
    Assert.Equal(JsonTokenKind.String, fst toks.[3])
    Assert.Equal("\"a\\\"b\\\\c\\n\\u00e9\\ud83d\\ude00 tab\\t\"", snd toks.[3])

[<Fact>]
let ``a string ends at a line break so the rest of the document is still read`` () =
    let toks = JsonHighlight.tokens "{\"a\":\"oops\n,\"b\":1}"
    Assert.Contains((JsonTokenKind.Key, "\"b\""), toks)
    Assert.Contains((JsonTokenKind.Number, "1"), toks)

[<Fact>]
let ``numbers are never parsed so huge ones are fine`` () =
    let big = String.replicate 5000 "9" + ".5e+99999"
    Assert.Equal<(JsonTokenKind * string) list>([ JsonTokenKind.Number, big ], JsonHighlight.tokens big)

[<Fact>]
let ``other words and characters are left alone`` () =
    Assert.Equal<JsonTokenKind list>([ JsonTokenKind.Other ], kinds "hello")
    Assert.Equal<JsonTokenKind list>([ JsonTokenKind.Other ], kinds "truee")
    Assert.Equal<JsonTokenKind list>([ JsonTokenKind.Boolean; JsonTokenKind.Space; JsonTokenKind.Other ], kinds "true nul")
    Assert.Equal<JsonTokenKind list>([ JsonTokenKind.Other ], kinds "//")

[<Fact>]
let ``tokens always join back to the input`` () =
    for s in corpus do
        Assert.Equal(s, joined s)
        for (_, t) in JsonHighlight.tokens s do
            Assert.NotEqual<string>("", t)

[<Fact>]
let ``stripping the colour gives back the input at every level`` () =
    for s in corpus do
        for level in levels do
            let r = JsonHighlight.renderThemed Theme.winter level s
            Assert.Equal(s, plain r)

        Assert.Equal(s, JsonHighlight.renderThemed Theme.winter NoColour s)
        Assert.Equal(s, JsonHighlight.renderStyled JsonStyle.empty Theme.winter TrueColour s)

[<Fact>]
let ``every prefix of a document round trips`` () =
    for n in 0 .. doc.Length do
        let s = doc.Substring(0, n)
        Assert.Equal(s, plain (JsonHighlight.renderThemed Theme.cyberpunk TrueColour s))

    for n in 0 .. escapes.Length do
        let s = escapes.Substring(0, n)
        Assert.Equal(s, plain (JsonHighlight.renderThemed Theme.cyberpunk Colour256 s))

[<Fact>]
let ``random text round trips and never throws`` () =
    let alphabet = "{}[],:\"\\ \t\r\n-+.eE0123456789abtrufalsenul日😀é/\u0001\ud83d\ude00#*"
    let mutable seed = 7u

    let next () =
        seed <- seed * 1664525u + 1013904223u
        int (seed >>> 16)

    for _ in 1..300 do
        let len = next () % 60
        let s = System.String([| for _ in 1..len -> alphabet.[next () % alphabet.Length] |])
        Assert.Equal(s, joined s)
        Assert.Equal(s, plain (JsonHighlight.renderThemed Theme.winter TrueColour s))
        // pretty and wrapping must not throw either
        JsonHighlight.pretty 2 s |> ignore
        JsonHighlight.renderWrapped JsonStyle.themed Theme.winter Colour16 7 s |> ignore

[<Fact>]
let ``deep nesting is not a problem`` () =
    let deep = String.replicate 200000 "[" + "1" + String.replicate 200000 "]"
    Assert.Equal(deep, joined deep)
    Assert.Equal(deep, plain (JsonHighlight.renderThemed Theme.winter TrueColour deep))
    let opening = String.replicate 100000 "{\"a\":"
    Assert.Equal(opening, plain (JsonHighlight.renderThemed Theme.winter TrueColour opening))
    let p = JsonHighlight.pretty 2 (String.replicate 5000 "[")
    Assert.True(p.Length > 5000)

[<Fact>]
let ``each kind takes its own look`` () =
    let fg c = TableLook.Fixed(Style.empty |> Style.fg c)

    let style =
        JsonStyle.empty
        |> JsonStyle.keys (fg Red)
        |> JsonStyle.strings (fg Green)
        |> JsonStyle.numbers (fg Yellow)
        |> JsonStyle.booleans (fg Blue)
        |> JsonStyle.nulls (fg Magenta)
        |> JsonStyle.punctuation (fg Cyan)

    let r = JsonHighlight.renderStyled style Theme.plain Colour16 """{"a":"x","n":1,"t":true,"z":null}"""
    let c (code: int) (t: string) = sprintf "\u001b[%dm%s\u001b[0m" code t

    let expected =
        c 36 "{" + c 31 "\"a\"" + c 36 ":" + c 32 "\"x\"" + c 36 "," + c 31 "\"n\"" + c 36 ":" + c 33 "1"
        + c 36 "," + c 31 "\"t\"" + c 36 ":" + c 34 "true" + c 36 "," + c 31 "\"z\"" + c 36 ":" + c 35 "null" + c 36 "}"

    Assert.Equal(expected, r)

[<Fact>]
let ``spaces and unknown text are never styled`` () =
    let r = JsonHighlight.renderThemed Theme.winter TrueColour "  hello  "
    Assert.Equal("  hello  ", r)

[<Fact>]
let ``themed colours differ by kind and by theme`` () =
    let a = JsonHighlight.renderThemed Theme.winter TrueColour doc
    let b = JsonHighlight.renderThemed Theme.coffee TrueColour doc
    Assert.NotEqual<string>(a, b)
    Assert.True(a.Contains("\u001b["))
    Assert.False((JsonHighlight.renderThemed Theme.winter NoColour doc).Contains("\u001b["))
    // 16 colours use the theme's basic variant
    Assert.NotEqual<string>(a, JsonHighlight.renderThemed Theme.winter Colour16 doc)

[<Fact>]
let ``wrapping keeps lines within the width and closes styles at each line end`` () =
    let text = JsonHighlight.pretty 2 doc
    let longString = "{\"k\":\"" + String.replicate 80 "word " + "\"}"

    for json in [ text; longString ] do
        for w in 4..60 do
            for level in [ NoColour; Colour16; TrueColour ] do
                let r = JsonHighlight.renderWrapped JsonStyle.themed Theme.winter level w json

                for l in split r do
                    Assert.True(Width.display l <= w, sprintf "'%s' wider than %d" l w)
                    // a line that carries colour ends closed
                    let i = l.LastIndexOf("\u001b[", System.StringComparison.Ordinal)
                    if i >= 0 then Assert.True(l.EndsWith("\u001b[0m", System.StringComparison.Ordinal), sprintf "'%s' leaks" l)

[<Fact>]
let ``wrapping a short document changes nothing`` () =
    let r = JsonHighlight.renderWrapped JsonStyle.themed Theme.winter TrueColour 200 doc
    Assert.Equal(JsonHighlight.renderThemed Theme.winter TrueColour doc, r)
    Assert.Equal(doc, plain r)

[<Fact>]
let ``highlighted json inside a panel`` () =
    let json = JsonHighlight.pretty 2 doc

    let panel =
        Panel.contentWith (fun w -> JsonHighlight.renderWrapped JsonStyle.themed Theme.winter TrueColour w json)
        |> Panel.title "JSON"
        |> Panel.width 40

    let r = Panel.render panel 60
    for l in split r do
        Assert.True(Width.display l <= 40)
    Assert.Contains("\"name\"", plain r)

[<Fact>]
let ``pretty prints a document`` () =
    let expected =
        [ "{"
          "  \"a\": ["
          "    1,"
          "    2"
          "  ],"
          "  \"b\": {},"
          "  \"c\": [],"
          "  \"d\": \"x y\""
          "}" ]
        |> String.concat "\n"

    // an empty array with a space between the brackets is still empty
    Assert.Equal(expected, JsonHighlight.pretty 2 "{\"a\":[1,2],\"b\":{},\"c\":[ ],\"d\":\"x y\"}")

[<Fact>]
let ``pretty indent width and layout`` () =
    Assert.Equal("[\n    1,\n    2\n]", JsonHighlight.pretty 4 "[1,2]")
    Assert.Equal("[\n1,\n2\n]", JsonHighlight.pretty 0 "[1,2]")
    Assert.Equal("[\n1,\n2\n]", JsonHighlight.pretty -3 "[1,2]")
    Assert.Equal("{\n  \"a\": {\n    \"b\": 1\n  }\n}", JsonHighlight.pretty 2 "{ \"a\" :\n{\"b\":  1} }")
    Assert.Equal("", JsonHighlight.pretty 2 "")
    Assert.Equal("", JsonHighlight.pretty 2 "  \n ")

[<Fact>]
let ``pretty never changes strings or numbers`` () =
    let s = "{\"k\":\"  spaced  \\\"q\\\"  \",\"n\":1.50e+10}"
    let p = JsonHighlight.pretty 2 s
    Assert.Contains("\"  spaced  \\\"q\\\"  \"", p)
    Assert.Contains("1.50e+10", p)

[<Fact>]
let ``pretty keeps every piece in order for any text`` () =
    for s in corpus do
        // spaces inside "other" text may be normalised, so compare without them
        let strip (t: string) = t.Replace(" ", "")
        Assert.Equal(strip (compact s), strip (compact (JsonHighlight.pretty 2 s)))

[<Fact>]
let ``pretty is idempotent for valid documents`` () =
    for s in [ doc; escapes; "[]"; "{}"; "[1,[2,[3]]]" ] do
        let once = JsonHighlight.pretty 2 s
        Assert.Equal(once, JsonHighlight.pretty 2 once)

[<Fact>]
let ``pretty copes with invalid and truncated documents`` () =
    Assert.Equal("[\n  1,\n  2,", JsonHighlight.pretty 2 "[1,2,")
    Assert.Equal("{\n  \"a\": ", JsonHighlight.pretty 2 "{\"a\":")
    Assert.Equal("}\n}", JsonHighlight.pretty 2 "}}")
    Assert.Equal("hello world", JsonHighlight.pretty 2 "hello   world")

[<Fact>]
let ``pretty stops growing the indentation at 64 levels`` () =
    let p = JsonHighlight.pretty 2 (String.replicate 300 "[")
    let widest = split p |> List.map (fun l -> l.Length - l.TrimStart(' ').Length) |> List.max
    Assert.Equal(128, widest)
    Assert.Equal(300, (split p).Length)
