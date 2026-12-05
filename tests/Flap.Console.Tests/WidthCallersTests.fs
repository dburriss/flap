module Flap.Console.Tests.WidthCallersTests

open Xunit
open Flap.Console

let private cps (xs: int list) = xs |> List.map System.Char.ConvertFromUtf32 |> String.concat ""
let private tech = cps [ 0x1F469; 0x200D; 0x1F4BB ] // 👩‍💻
let private family = cps [ 0x1F468; 0x200D; 0x1F469; 0x200D; 0x1F467; 0x200D; 0x1F466 ]
let private flagNl = cps [ 0x1F1F3; 0x1F1F1 ]
let private thumbs = cps [ 0x1F44D; 0x1F3FD ]
let private eAcute = cps [ 0x65; 0x301 ]
let private smile = cps [ 0x263A; 0xFE0F ]
let private lines (s: string) = s.Split('\n') |> List.ofArray

// Text where a cut by code unit, or by code point, would land inside a cluster.
let private samples =
    [ "family and flags", family + flagNl + thumbs + tech + smile
      "accents", "caf" + eAcute + eAcute + eAcute + "x"
      "cjk and emoji", "日本" + tech + "語" + family
      "ascii", "hello world" ]

[<Fact>]
let ``truncate never cuts inside a cluster and always fits`` () =
    for (name, text) in samples do
        let clusters = Width.graphemes text

        for w in 0 .. Width.display text + 2 do
            let cut = Width.truncate w text
            Assert.True((Width.display cut <= w), sprintf "%s at %d: %d columns" name w (Width.display cut))

            if Width.display text > w && w > 0 then
                // what is kept is a whole number of the original clusters, then the ellipsis
                let body = cut.Substring(0, cut.Length - 1)
                Assert.EndsWith("…", cut)
                let kept = Width.graphemes body
                Assert.Equal<string list>(List.truncate kept.Length clusters, kept)
            elif Width.display text <= w then
                Assert.Equal(text, cut)

[<Fact>]
let ``truncate ends with an ellipsis that fits`` () =
    // 👩‍💻 is two columns, so in 4 columns only one fits next to the ellipsis
    Assert.Equal(tech + "…", Width.truncate 3 (tech + tech))
    Assert.Equal("…", Width.truncate 1 (tech + tech))
    Assert.Equal("", Width.truncate 0 (tech + tech))
    // a wide ellipsis is cut to what fits
    Assert.Equal("a" + tech, Width.truncateWith tech 3 "abcdef")
    Assert.Equal("", Width.truncateWith tech 1 "abcdef")
    Assert.Equal("日…", Width.truncate 3 "日本語")

[<Fact>]
let ``truncate keeps escapes and does not split a cluster around them`` () =
    let styled = "\u001b[31m" + family + family + "\u001b[0m"
    let cut = Width.truncate 3 styled
    Assert.Equal(3, Width.display cut)
    Assert.Equal<string list>([ family; "…" ], Width.graphemes (Width.stripAnsi cut))
    Assert.EndsWith("\u001b[0m", cut)

[<Fact>]
let ``wrap breaks a long word between clusters`` () =
    for (name, text) in samples do
        let clusters = Width.graphemes text

        for w in 2 .. 8 do
            let wrapped = Width.wrap w text
            let rejoined = wrapped |> List.collect Width.graphemes
            // words are never split inside a cluster: every piece is one of the original clusters
            for g in rejoined do
                Assert.True((List.contains g clusters), sprintf "%s at %d: %A is not a cluster of the text" name w g)

            for l in wrapped do
                Assert.True((Width.display l <= w), sprintf "%s at %d: line is %d wide" name w (Width.display l))

            if not (text.Contains " ") then
                Assert.Equal(text, String.concat "" wrapped)

[<Fact>]
let ``wrap measures a ZWJ sequence as one two-column unit`` () =
    Assert.Equal<string list>([ tech; tech; tech ], Width.wrap 3 (tech + tech + tech))
    Assert.Equal<string list>([ family + flagNl ], Width.wrap 4 (family + flagNl))
    Assert.Equal<string list>([ "ab"; family ], Width.wrap 3 ("ab" + family))

[<Fact>]
let ``takeColumns, takeEndColumns and dropLastGrapheme cut between clusters`` () =
    Assert.Equal(tech, Width.takeColumns 3 (tech + tech))
    Assert.Equal("", Width.takeColumns 1 tech)
    Assert.Equal("a" + eAcute, Width.takeColumns 2 ("a" + eAcute + "b"))
    Assert.Equal(tech, Width.takeEndColumns 3 (tech + tech))
    Assert.Equal("b", Width.takeEndColumns 1 (eAcute + "b"))
    Assert.Equal(eAcute + "b", Width.takeEndColumns 2 ("a" + eAcute + "b"))
    Assert.Equal("a", Width.dropLastGrapheme ("a" + family))
    Assert.Equal("a", Width.dropLastGrapheme ("a" + eAcute))
    Assert.Equal("ab", Width.dropLastGrapheme "abc")
    Assert.Equal("", Width.dropLastGrapheme "")

[<Fact>]
let ``pad aligns text containing emoji`` () =
    for text in [ tech; family; flagNl; thumbs; smile; eAcute; "日本" ] do
        Assert.Equal(8, Width.display (Width.pad Left 8 text))
        Assert.Equal(8, Width.display (Width.pad Right 8 text))
        Assert.Equal(8, Width.display (Width.pad Centre 8 text))

let private allSameWidth (output: string) =
    let widths = lines output |> List.map Width.display |> List.distinct
    Assert.True((widths.Length = 1), sprintf "lines differ in width %A in\n%s" widths output)

[<Fact>]
let ``a table with emoji stays aligned`` () =
    let t =
        Table.empty
        |> Table.column "Name"
        |> Table.column "Status"
        |> Table.rows
            [ [ "build"; "✅ ok" ]
              [ "deploy"; tech + " pairing" ]
              [ "family"; family ]
              [ "flags"; flagNl + flagNl ]
              [ "tone"; thumbs ]
              [ "accent"; "caf" + eAcute ]
              [ "cjk"; "日本語" ]
              [ "variation"; smile + " and ☺" ] ]

    for w in [ 40; 24; 16 ] do
        allSameWidth (Table.render t w)

[<Fact>]
let ``a narrow table cuts emoji whole`` () =
    let t =
        Table.empty
        |> Table.column "Who"
        |> Table.rows [ [ family + family + family ]; [ "x" ] ]

    let out = Table.render t 7

    for l in lines out do
        Assert.True((Width.display l <= 7), l)

    // the cell is made of whole families and an ellipsis, no half sequences
    for g in Width.graphemes (Width.stripAnsi out) do
        Assert.True((g.Length < 2 || g = family || g.Length = 1 || g = "\n" || g.StartsWith "─" ), sprintf "unexpected cluster %A" g)

[<Fact>]
let ``a panel with emoji stays aligned`` () =
    let p = Panel.create (tech + " pair programming " + family + " and the flags " + flagNl + flagNl + " 日本語") |> Panel.title ("t" + eAcute + tech)

    for w in [ 40; 20; 12 ] do
        allSameWidth (Panel.render p w)

[<Fact>]
let ``a tree and a bullet list with emoji stay within the width`` () =
    let tree = Tree.node (tech + " root") [ Tree.leaf (family + " child with a long label to wrap " + flagNl); Tree.leaf thumbs ]

    for w in [ 30; 14 ] do
        for l in lines (Tree.render tree w) do
            Assert.True((Width.display l <= w), l)

    let b = Bullets.ofStrings [ family + " a long bullet that has to wrap around " + tech; thumbs ]

    for w in [ 30; 14 ] do
        for l in lines (Bullets.render b w) do
            Assert.True((Width.display l <= w), l)

[<Fact>]
let ``a progress bar and task lines with emoji fit`` () =
    let bar = Progress.bar |> Progress.render
    let line = bar 0.5 20
    Assert.True((Width.display line <= 20))
    let truncated = Width.truncate 10 ("deploying " + family + family + family)
    Assert.True((Width.display truncated <= 10))
