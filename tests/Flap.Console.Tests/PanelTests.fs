module Flap.Console.Tests.PanelTests

open Xunit
open Flap.Console

let private red = Paint.red
let private split (s: string) = s.Split('\n') |> List.ofArray
let private plain (s: string) = Width.stripAnsi s

let private presets : (string * Border) list =
    [ "unicode", Unicode
      "ascii", Ascii
      "none", NoBorder
      "rounded", Border.rounded
      "heavy", Border.heavy
      "double", Border.double
      "minimal", Border.minimal
      "horizontal", Border.horizontal
      "markdown", Border.markdown ]

[<Fact>]
let ``plain panel in the default border`` () =
    let r = Panel.create "hello" |> fun p -> Panel.render p 20
    Assert.Equal("┌───────┐\n│ hello │\n└───────┘", r)

[<Fact>]
let ``title left centre and right`` () =
    let p = Panel.create "0123456789" |> Panel.border Border.rounded
    Assert.Equal("╭─ T ────────╮", split (Panel.render (Panel.title "T" p) 30) |> List.head)
    Assert.Equal("╭──── T ─────╮", split (Panel.render (p |> Panel.title "T" |> Panel.titleAlign Centre) 30) |> List.head)
    Assert.Equal("╭──────── T ─╮", split (Panel.render (p |> Panel.title "T" |> Panel.titleAlign Right) 30) |> List.head)

[<Fact>]
let ``subtitle sits in the bottom border`` () =
    let r = Panel.create "0123456789" |> Panel.subtitle "3 items" |> Panel.subtitleAlign Right |> fun p -> Panel.render p 30
    Assert.Equal("└── 3 items ─┘", split r |> List.last)

[<Fact>]
let ``padding and margin`` () =
    let r = Panel.create "ab" |> Panel.padding 1 2 |> Panel.margin 1 1 |> fun p -> Panel.render p 30
    Assert.Equal<string list>(
        [ ""
          " ┌──────┐ "
          " │      │ "
          " │  ab  │ "
          " │      │ "
          " └──────┘ "
          "" ],
        split r)

[<Fact>]
let ``fixed width pads and a width larger than available is clamped`` () =
    let p = Panel.create "ab" |> Panel.width 10
    Assert.Equal("┌────────┐\n│ ab     │\n└────────┘", Panel.render p 40)
    Assert.Equal(6, split (Panel.render p 6) |> List.head |> Width.display)

[<Fact>]
let ``expand fills the available width`` () =
    let r = Panel.create "ab" |> Panel.expand |> fun p -> Panel.render p 12
    Assert.True(split r |> List.forall (fun l -> Width.display l = 12))

[<Fact>]
let ``multi-line content lines up`` () =
    let r = Panel.create "a\nlonger line\nb" |> fun p -> Panel.render p 40
    let ls = split r
    Assert.Equal(5, ls.Length)
    Assert.True(ls |> List.forall (fun l -> Width.display l = 15))

[<Fact>]
let ``content wraps at narrow widths and noWrap cuts`` () =
    let text = "alpha beta gamma delta"
    let ls = split (Panel.render (Panel.create text) 14)
    Assert.True(ls |> List.forall (fun l -> Width.display l = 14))
    Assert.Equal(5, ls.Length)
    let cut = split (Panel.render (Panel.create text |> Panel.noWrap) 14)
    Assert.Equal(3, cut.Length)
    Assert.Contains("…", cut.[1])
    Assert.Equal(14, Width.display cut.[1])

[<Fact>]
let ``every preset keeps lines within the width and includes the content`` () =
    for (name, b) in presets do
        for w in [ 40; 16; 9 ] do
            let r = Panel.create "alpha beta gamma" |> Panel.title "Title" |> Panel.subtitle "sub" |> Panel.border b |> fun p -> Panel.render p w
            for l in split r do
                Assert.True(Width.display l <= w, sprintf "%s at %d: '%s'" name w l)
            Assert.Contains("alpha", r)

[<Fact>]
let ``every preset with a frame draws equal-width lines`` () =
    for (name, b) in presets do
        let r = Panel.create "ab\ncde" |> Panel.title "T" |> Panel.padding 1 1 |> Panel.border b |> fun p -> Panel.render p 30
        let ws = split r |> List.filter (fun l -> l <> "") |> List.map Width.display |> List.distinct
        if name <> "none" && name <> "minimal" && name <> "markdown" && name <> "horizontal" then
            Assert.Equal(1, ws.Length)

[<Fact>]
let ``ascii switches any border to plus dash pipe`` () =
    let r = Panel.create "ab" |> Panel.border Border.double |> Panel.ascii |> Panel.title "T" |> fun p -> Panel.render p 20
    Assert.Equal("+- T -+\n| ab  |\n+-----+", r)
    Assert.False(r |> Seq.exists (fun c -> int c > 127))

[<Fact>]
let ``no border draws the content padded and the title on its own line`` () =
    let r = Panel.create "ab" |> Panel.border NoBorder |> Panel.title "T" |> fun p -> Panel.render p 20
    Assert.Equal("T\n ab", r)

[<Fact>]
let ``horizontal border draws only rules`` () =
    let r = Panel.create "ab" |> Panel.border Border.horizontal |> fun p -> Panel.render p 20
    let ls = split r
    Assert.Equal(3, ls.Length)
    Assert.StartsWith("─", ls.[0])
    Assert.Equal(" ab", ls.[1])

[<Fact>]
let ``title longer than the width is shortened and the panel never overflows`` () =
    let r = Panel.create "x" |> Panel.title "A very long title indeed" |> fun p -> Panel.render p 14
    let first = split r |> List.head
    Assert.Equal(14, Width.display first)
    Assert.Contains("…", first)
    Assert.StartsWith("┌─ ", first)
    Assert.EndsWith(" ─┐", first)

[<Fact>]
let ``fit grows to hold a title`` () =
    let r = Panel.create "x" |> Panel.title "Dependencies" |> fun p -> Panel.render p 40
    let first = split r |> List.head
    Assert.Equal(Width.display "┌─ Dependencies ─┐", Width.display first)
    Assert.Contains(" Dependencies ", first)
    Assert.Equal(first |> Width.display, split r |> List.last |> Width.display)

[<Fact>]
let ``empty content`` () =
    Assert.Equal("┌──┐\n│  │\n└──┘", Panel.render (Panel.create "" |> Panel.padding 0 1) 20)
    Assert.Equal("┌┐\n││\n└┘", Panel.render (Panel.create "" |> Panel.padding 0 0) 20)
    let t = Panel.create "" |> Panel.title "T" |> fun p -> Panel.render p 20
    Assert.Equal(3, split t |> List.length)

[<Fact>]
let ``wide characters and emoji line up`` () =
    let r = Panel.create "日本語\n🙂 ok\nabc" |> Panel.title "日本" |> fun p -> Panel.render p 40
    let ls = split r
    Assert.True(ls |> List.forall (fun l -> Width.display l = Width.display ls.[0]))
    Assert.Equal("│ 日本語 │", ls.[1])
    Assert.Equal("│ 🙂 ok  │", ls.[2])

[<Fact>]
let ``styled content lines up and keeps its colour`` () =
    let r = Panel.create (red "hello\nworld!") |> fun p -> Panel.render p 40
    let ls = split r
    Assert.Contains("\u001b[", r)
    Assert.True(ls |> List.forall (fun l -> Width.display l = 10))

[<Fact>]
let ``styled panel equals plain at NoColour and keeps widths at every level`` () =
    let p = Panel.create "alpha\nbeta" |> Panel.title "T" |> Panel.subtitle "s" |> Panel.border Border.rounded
    let plainText = Panel.render p 30
    Assert.Equal(plainText, Panel.renderThemed Theme.defaultTheme NoColour p 30)
    for level in [ Colour16; Colour256; TrueColour ] do
        let s = Panel.renderThemed Theme.winter level p 30
        Assert.Contains("\u001b[", s)
        Assert.Equal(plainText, plain s)

[<Fact>]
let ``renderStyled paints the parts it is given`` () =
    let st = PanelStyle.empty |> PanelStyle.heading (TableLook.Fixed(Style.empty |> Style.bold))
    let r = Panel.create "x" |> Panel.title "T" |> fun p -> Panel.renderStyled st Theme.defaultTheme Colour16 p 20
    Assert.Contains("T", r); Assert.Contains("\u001b[1m", r)
    Assert.DoesNotContain("\u001b[1m┌", r)

[<Fact>]
let ``nested panels line up`` () =
    let inner = Panel.contentWith (fun w -> Panel.render (Panel.create "in\nner" |> Panel.border Border.double |> Panel.title "i") w)
    let r = inner |> Panel.border Border.rounded |> Panel.title "outer" |> fun p -> Panel.render p 30
    let ls = split r
    Assert.True(ls |> List.forall (fun l -> Width.display l = Width.display ls.[0]))
    Assert.Contains("╔", r)
    Assert.Contains("╭─ outer", r)
    // nested at a narrow width still fits
    for l in split (Panel.render (inner |> Panel.padding 0 1) 12) do
        Assert.True(Width.display l <= 12)

[<Fact>]
let ``a table inside a panel is drawn to the inner width`` () =
    let t = Table.empty |> Table.column "Name" |> Table.column "Qty" |> Table.row [ "alpha"; "3" ]
    let r = Panel.contentWith (fun w -> Table.render t w) |> Panel.title "T" |> fun p -> Panel.render p 40
    Assert.Contains("alpha", r)
    for l in split r do
        Assert.True(Width.display l <= 40)
