module Flap.Console.Tests.FigletStyleTests

open System.Text.RegularExpressions
open Xunit
open Flap.Console

let private split (s: string) = s.Split('\n') |> List.ofArray
let private plain (s: string) = Width.stripAnsi s
let private levels = [ NoColour; Colour16; Colour256; TrueColour ]
let private named = Theme.all |> List.filter (fun t -> t.Name <> "default")
let private reset = "\u001b[0m"

// The backgrounds each named theme is checked against: the same as the theme contrast test.
let private backgrounds (t: Theme) : Color list =
    let own =
        match t.Name with
        | "cyberpunk" -> "1A1B26"
        | "winter" -> "2E3440"
        | "vampire" -> "282A36"
        | "coffee" -> "FBF3E8"
        | "sand" -> "FDF6E3"
        | "harvest" -> "FBF1C7"
        | "summer" -> "FFFFFF"
        | _ -> "000000"

    let typical =
        match t.Background with
        | Background.Light -> [ "FFFFFF"; "F5F5F5" ]
        | _ -> [ "1E1E1E"; "282828" ]

    (own :: typical) |> List.map (fun h -> (Color.tryHex h).Value)

let private rgbs (s: string) : (byte * byte * byte) list =
    [ for m in Regex.Matches(s, @"38;2;(\d+);(\d+);(\d+)") ->
          byte (int m.Groups.[1].Value), byte (int m.Groups.[2].Value), byte (int m.Groups.[3].Value) ]

// ---- every built-in theme: its font in its colours ---------------------------------------------------------

[<Fact>]
let ``every built-in theme draws the same text in its own font`` () =
    let plains = Theme.all |> List.map (fun t -> Figlet.renderThemed t NoColour "Hi")
    Assert.Equal(8, plains |> List.distinct |> List.length)

    for t in Theme.all do
        Assert.Equal(Figlet.render (Figlet.forTheme t) "Hi", Figlet.renderThemed t NoColour "Hi")

[<Fact>]
let ``at NoColour the themed banner is the plain one in every theme`` () =
    for t in Theme.all do
        for w in [ 10; 40; 120 ] do
            Assert.Equal(Figlet.renderIn (Figlet.forTheme t) w "Hello world", Figlet.renderThemedIn t NoColour w "Hello world")

[<Fact>]
let ``colour never changes the text or the widths`` () =
    for t in Theme.all do
        for level in levels do
            for w in [ 12; 40; 200 ] do
                let styled = Figlet.renderThemedIn t level w "Hello world"
                let flat = Figlet.renderIn (Figlet.forTheme t) w "Hello world"
                Assert.Equal(flat, plain styled)
                Assert.Equal<int list>(split flat |> List.map Width.display, split styled |> List.map Width.display)

[<Fact>]
let ``each painted line closes its style`` () =
    for t in Theme.all do
        for level in levels do
            for l in split (Figlet.renderThemedIn t level 20 "Hello world") do
                if l.Contains "\u001b[" then
                    Assert.True(l.EndsWith reset, sprintf "%s: %s" t.Name (l.Replace("\u001b", "ESC")))

[<Fact>]
let ``the letters are the header colour at every level, the basic variant at 16 colours and never underlined`` () =
    for t in Theme.all do
        for level in levels do
            let style = { (Theme.styleOf ThemeElement.Header (Theme.downgrade level t)) with Underline = false }
            let rows = split (Figlet.render (Figlet.forTheme t) "Hi")
            let expected = rows |> List.map (fun r -> if r = "" then r else Style.renderAt level style r)
            Assert.Equal<string list>(expected, split (Figlet.renderThemed t level "Hi"))

[<Fact>]
let ``at 16 colours a named theme uses its basic variant`` () =
    for t in named do
        let line = (split (Figlet.renderThemed t Colour16 "Hi")).Head
        let basic = { t.Basic.Value.Header with Underline = false }
        Assert.Equal(Style.renderAt Colour16 basic (plain line), line)
        Assert.DoesNotContain("38;2;", line)
        Assert.DoesNotContain("38;5;", line)

[<Fact>]
let ``at true colour a named theme paints the 24-bit header colour`` () =
    for t in named do
        let line = (split (Figlet.renderThemed t TrueColour "Hi")).Head
        let r, g, b = Color.toRgb t.Header.Fg.Value
        Assert.Contains(sprintf "38;2;%d;%d;%d" r g b, line)

[<Fact>]
let ``at 256 colours the letters use a palette colour`` () =
    for t in named do
        let line = (split (Figlet.renderThemed t Colour256 "Hi")).Head
        Assert.Contains("38;5;", line)

[<Fact>]
let ``the header is not underlined, even though the theme's header is`` () =
    Assert.True(Theme.cyberpunk.Header.Underline)
    let line = (split (Figlet.renderThemed Theme.cyberpunk TrueColour "Hi")).Head
    Assert.Equal(Style.renderAt TrueColour { Theme.cyberpunk.Header with Underline = false } (plain line), line)
    Assert.NotEqual<string>(Style.renderAt TrueColour Theme.cyberpunk.Header (plain line), line)

[<Fact>]
let ``the default theme gives bold letters in the terminal's own colours`` () =
    let line = (split (Figlet.renderThemed Theme.defaultTheme Colour16 "Hi")).Head
    Assert.StartsWith("\u001b[1m", line)

// ---- contrast -----------------------------------------------------------------------------------------

[<Fact>]
let ``the banner colour of every named theme has at least 4.5 contrast on its backgrounds`` () =
    for t in named do
        let out = Figlet.renderThemed t TrueColour "Hi"
        let colours = rgbs out |> List.distinct
        Assert.NotEmpty colours

        for r, g, b in colours do
            for bg in backgrounds t do
                let ratio = Color.contrastRatio (Rgb(r, g, b)) bg
                Assert.True(ratio >= 4.5, sprintf "%s banner %d,%d,%d on %A is %.2f" t.Name (int r) (int g) (int b) bg ratio)

[<Fact>]
let ``the gradient colours of every named theme have at least 4.5 contrast on its backgrounds`` () =
    for t in named do
        let out = Figlet.renderStyled FigletStyle.themedGradient t TrueColour (Figlet.forTheme t) "Hi"
        let colours = rgbs out |> List.distinct
        Assert.True(colours.Length >= 2, t.Name)

        for r, g, b in colours do
            for bg in backgrounds t do
                let ratio = Color.contrastRatio (Rgb(r, g, b)) bg
                Assert.True(ratio >= 4.5, sprintf "%s gradient %d,%d,%d on %A is %.2f" t.Name (int r) (int g) (int b) bg ratio)

// ---- gradient -----------------------------------------------------------------------------------------

[<Fact>]
let ``the gradient goes from the first look at the top line to the second at the bottom`` () =
    let t = Theme.cyberpunk
    let font = Figlet.forTheme t
    let lines = split (Figlet.renderStyled FigletStyle.themedGradient t TrueColour font "Hi")
    let first = rgbs lines.Head
    let last = rgbs (List.last lines)
    Assert.Equal<(byte * byte * byte) list>([ Color.toRgb t.Header.Fg.Value ], first)
    Assert.Equal<(byte * byte * byte) list>([ Color.toRgb t.Accent.Fg.Value ], last)
    Assert.Equal(font.FontHeight, lines.Length)

[<Fact>]
let ``the gradient is one colour at 16 colours and none without colour`` () =
    let t = Theme.winter
    let font = Figlet.forTheme t
    let draw level = split (Figlet.renderStyled FigletStyle.themedGradient t level font "Hi")
    Assert.Equal(1, draw Colour16 |> List.map (fun l -> l.Substring(0, l.IndexOf 'm')) |> List.distinct |> List.length)
    Assert.Equal<string list>(split (Figlet.render font "Hi"), draw NoColour)

[<Fact>]
let ``a gradient needs colours on both ends`` () =
    let font = Figlet.standard
    // the default theme's header has no colour: no gradient, just the bold text
    let lines = split (Figlet.renderStyled FigletStyle.themedGradient Theme.defaultTheme TrueColour font "Hi")
    Assert.Equal(1, lines |> List.filter (fun l -> l <> "") |> List.map (fun l -> l.Substring(0, l.IndexOf 'm')) |> List.distinct |> List.length)

// ---- styles ---------------------------------------------------------------------------------------------

[<Fact>]
let ``an empty style leaves the banner plain at every level`` () =
    for level in levels do
        Assert.Equal(Figlet.render Figlet.small "Hi", Figlet.renderStyled FigletStyle.empty Theme.cyberpunk level Figlet.small "Hi")

[<Fact>]
let ``a fixed look is used as given`` () =
    let red = Style.empty |> Style.fg Red |> Style.underline
    let style = FigletStyle.empty |> FigletStyle.look (TableLook.Fixed red)
    let line = (split (Figlet.renderStyled style Theme.plain Colour16 Figlet.small "Hi")).Head
    Assert.Equal(Style.renderAt Colour16 red (plain line), line)
    Assert.Equal(Figlet.render Figlet.small "Hi", Figlet.renderStyled style Theme.plain NoColour Figlet.small "Hi")

[<Fact>]
let ``a custom theme is drawn in standard with its own colours`` () =
    let theme = Theme.create "mine" Background.Dark |> Theme.withStyle ThemeElement.Header (Style.empty |> Style.fg Red)
    let out = Figlet.renderThemed theme Colour16 "Hi"
    Assert.Equal(Figlet.render Figlet.standard "Hi", plain out)
    Assert.Contains("\u001b[31m", out)

[<Fact>]
let ``renderThemedWith draws an explicit font in the theme's colours`` () =
    let out = Figlet.renderThemedWith Figlet.mini Theme.vampire NoColour "Hi"
    Assert.Equal(Figlet.render Figlet.mini "Hi", out)

[<Fact>]
let ``alignment padding is not painted`` () =
    let options = FigletOptions.defaults |> FigletOptions.align Right
    let out = Figlet.renderStyledInWith options FigletStyle.themed Theme.vampire TrueColour Figlet.mini 20 "Hi"

    for l in split out do
        Assert.True(l.StartsWith " ", l.Replace("\u001b", "ESC"))
        Assert.Equal(20, Width.display l)

[<Fact>]
let ``a styled banner nests in a panel without changing its width`` () =
    for level in levels do
        let panel = Panel.contentWith (fun w -> Figlet.renderThemedIn Theme.sand level w "Flap") |> Panel.title "T" |> Panel.width 40
        let p = Panel.render panel 60
        let flat = Panel.render (Panel.contentWith (fun w -> Figlet.renderIn (Figlet.forTheme Theme.sand) w "Flap") |> Panel.title "T" |> Panel.width 40) 60
        Assert.Equal<int list>(split flat |> List.map Width.display, split p |> List.map Width.display)

[<Fact>]
let ``a banner too narrow to draw is painted as plain text`` () =
    let out = Figlet.renderThemedIn Theme.cyberpunk TrueColour 1 "Hi"
    Assert.Equal("…", plain out)
