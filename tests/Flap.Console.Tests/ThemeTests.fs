module Flap.Console.Tests.ThemeTests

open Xunit
open Flap.Console

let private named = Theme.all |> List.filter (fun t -> t.Name <> "default")

// The backgrounds each named theme is checked against: its own, and a typical one for its kind.
let private backgrounds (t: Theme) : Color list =
    let own =
        match t.Name with
        | "cyberpunk" -> "1A1B26"
        | "winter" -> "2E3440"
        | "vampire" -> "282A36"
        | "coffee" -> "FBF3E8"
        | "sand" -> "FDF6E3"
        | "harvest" -> "FBF1C7"
        | "smiley" -> "FFFFFF"
        | _ -> "000000"

    let typical =
        match t.Background with
        | Background.Light -> [ "FFFFFF"; "F5F5F5" ]
        | _ -> [ "1E1E1E"; "282828" ]

    (own :: typical) |> List.map (fun h -> (Color.tryHex h).Value)

let private fgOf (s: Style) : Color = s.Fg.Value

// ---- contrast ---------------------------------------------------------------------------------------

[<Fact>]
let ``contrastRatio is 21 for black on white and 1 for identical colours`` () =
    Assert.Equal(21.0, Color.contrastRatio (Rgb(0uy, 0uy, 0uy)) (Rgb(255uy, 255uy, 255uy)), 6)
    Assert.Equal(1.0, Color.contrastRatio (Rgb(9uy, 99uy, 199uy)) (Rgb(9uy, 99uy, 199uy)), 6)

[<Fact>]
let ``contrastRatio is symmetric`` () =
    let a, b = Rgb(10uy, 120uy, 30uy), Rgb(250uy, 240uy, 200uy)
    Assert.Equal(Color.contrastRatio a b, Color.contrastRatio b a, 9)

[<Fact>]
let ``every element of every named theme has at least 4.5 contrast on its backgrounds`` () =
    for t in named do
        for e in Theme.elements do
            for bg in backgrounds t do
                let ratio = Color.contrastRatio (fgOf (Theme.styleOf e t)) bg
                Assert.True(ratio >= 4.5, sprintf "%s %A on %A is %.2f" t.Name e bg ratio)

[<Fact>]
let ``smiley header stays readable on a dark terminal`` () =
    let header = fgOf (Theme.styleOf ThemeElement.Header Theme.smiley)

    for bg in [ "000000"; "1E1E1E" ] do
        let ratio = Color.contrastRatio header (Color.tryHex bg).Value
        // The header is bold, so the 3:1 bar for large and bold text applies on a background the theme isn't made for.
        Assert.True(ratio >= 3.0, sprintf "smiley Header on %s is %.2f" bg ratio)

// ---- lookup -----------------------------------------------------------------------------------------

[<Fact>]
let ``the named themes are default and three dark and four light themes`` () =
    Assert.Equal<string list>(
        [ "default"; "cyberpunk"; "winter"; "vampire"; "coffee"; "sand"; "harvest"; "smiley" ],
        Theme.names
    )

    let dark = named |> List.filter (fun t -> t.Background = Background.Dark) |> List.map (fun t -> t.Name)
    let light = named |> List.filter (fun t -> t.Background = Background.Light) |> List.map (fun t -> t.Name)
    Assert.Equal<string list>([ "cyberpunk"; "winter"; "vampire" ], dark)
    Assert.Equal<string list>([ "coffee"; "sand"; "harvest"; "smiley" ], light)
    Assert.Equal(Background.Adaptive, Theme.defaultTheme.Background)

[<Fact>]
let ``tryFind matches a name case-insensitively`` () =
    Assert.Equal(Some Theme.winter, Theme.tryFind "winter")
    Assert.Equal(Some Theme.winter, Theme.tryFind "WINTER")
    Assert.Equal(Some Theme.coffee, Theme.tryFind " Coffee ")
    Assert.Equal(Some Theme.defaultTheme, Theme.tryFind "Default")

[<Fact>]
let ``tryFind is None for an unknown name`` () =
    Assert.Equal(None, Theme.tryFind "neon")
    Assert.Equal(None, Theme.tryFind "plain")
    Assert.Equal(None, Theme.tryFind "")

[<Fact>]
let ``every theme in all is found by its own name`` () =
    for t in Theme.all do
        Assert.Equal(Some t, Theme.tryFind t.Name)

// ---- the default theme ------------------------------------------------------------------------------

[<Fact>]
let ``the default theme is the 16-colour styling output has always used`` () =
    let t = Theme.defaultTheme
    Assert.Equal(Style.empty |> Style.bold |> Style.underline, t.Header)
    Assert.Equal(Style.empty |> Style.fg Green, t.Literal)
    Assert.Equal(Style.empty |> Style.fg Cyan, t.Placeholder)
    Assert.Equal(Style.empty |> Style.dim, t.Muted)
    Assert.Equal(Style.empty |> Style.fg Cyan, t.Accent)
    Assert.Equal(Style.empty |> Style.fg Green, t.Success)
    Assert.Equal(Style.empty |> Style.fg Red, t.Failure)
    Assert.Equal(Style.empty |> Style.fg Green, t.Tip)

[<Fact>]
let ``the default theme only uses the 16 standard colours`` () =
    let isStandard c = match c with Rgb _ | Ansi256 _ -> false | _ -> true

    for e in Theme.elements do
        match (Theme.styleOf e Theme.defaultTheme).Fg with
        | Some c -> Assert.True(isStandard c, sprintf "%A" e)
        | None -> ()

[<Fact>]
let ``named themes use explicit colours, not the dim attribute, for muted text`` () =
    for t in named do
        Assert.False(t.Muted.Dim)
        Assert.True(t.Muted.Fg.IsSome)

// ---- downgrading ------------------------------------------------------------------------------------

[<Fact>]
let ``true colour keeps a theme as it is`` () =
    for t in Theme.all do
        Assert.Equal(t, Theme.downgrade TrueColour t)

[<Fact>]
let ``at 256 colours no element is a 24-bit colour`` () =
    for t in named do
        let d = Theme.downgrade Colour256 t

        for e in Theme.elements do
            match (Theme.styleOf e d).Fg with
            | Some(Rgb _) -> failwithf "%s %A is still Rgb" t.Name e
            | Some _ -> ()
            | None -> failwithf "%s %A lost its colour" t.Name e

[<Fact>]
let ``at 16 colours a named theme uses its basic variant with only standard colours`` () =
    for t in named do
        let d = Theme.downgrade Colour16 t
        Assert.Equal(t.Name, d.Name)
        Assert.Equal(t.Background, d.Background)

        for e in Theme.elements do
            match (Theme.styleOf e d).Fg with
            | Some(Rgb _)
            | Some(Ansi256 _) -> failwithf "%s %A is not a standard colour" t.Name e
            | _ -> ()

[<Fact>]
let ``at 16 colours success, warning and error stay distinct`` () =
    for t in named do
        let d = Theme.downgrade Colour16 t
        let ok, warn, err = fgOf d.Success, fgOf d.Warning, fgOf d.Failure
        Assert.True(ok <> warn && warn <> err && ok <> err, t.Name)
        Assert.NotEqual(fgOf d.Literal, fgOf d.Placeholder)

[<Fact>]
let ``light themes use regular colours and dark themes bright ones at 16 colours`` () =
    let bright c =
        match c with
        | BrightRed | BrightGreen | BrightYellow | BrightBlue | BrightMagenta | BrightCyan | BrightWhite -> true
        | _ -> false

    for t in named do
        let d = Theme.downgrade Colour16 t
        let isBright = bright (fgOf d.Failure)
        Assert.Equal(t.Background = Background.Dark, isBright)

[<Fact>]
let ``with no colour every element is plain`` () =
    for t in Theme.all do
        let d = Theme.downgrade NoColour t

        for e in Theme.elements do
            Assert.Equal(Style.empty, Theme.styleOf e d)

[<Fact>]
let ``paint is plain text at no colour and styled otherwise`` () =
    Assert.Equal("x", Theme.paint NoColour Theme.winter ThemeElement.Failure "x")
    let styled = Theme.paint TrueColour Theme.winter ThemeElement.Failure "x"
    Assert.Equal("\u001b[38;2;224;138;147mx\u001b[0m", styled)

[<Fact>]
let ``paint with the default theme matches the styling output has always had`` () =
    Assert.Equal("\u001b[32mx\u001b[0m", Theme.paint Colour16 Theme.defaultTheme ThemeElement.Success "x")
    Assert.Equal("\u001b[2mx\u001b[0m", Theme.paint Colour16 Theme.defaultTheme ThemeElement.Muted "x")

// ---- custom themes ----------------------------------------------------------------------------------

[<Fact>]
let ``create starts from a theme that styles nothing`` () =
    let t = Theme.create "mine" Background.Dark
    Assert.Equal("mine", t.Name)
    Assert.Equal(Background.Dark, t.Background)

    for e in Theme.elements do
        Assert.Equal(Style.empty, Theme.styleOf e t)

[<Fact>]
let ``withStyle sets one element and leaves the rest`` () =
    let pink = Style.empty |> Style.fg (Rgb(255uy, 105uy, 180uy))
    let t = Theme.create "mine" Background.Dark |> Theme.withStyle ThemeElement.Accent pink
    Assert.Equal(pink, t.Accent)
    Assert.Equal(Style.empty, t.Failure)

[<Fact>]
let ``a named theme can be overridden with a record copy and renamed`` () =
    let red = Style.empty |> Style.fg (Rgb(200uy, 0uy, 0uy))
    let t = { Theme.winter with Failure = red } |> Theme.rename "winter-red"
    Assert.Equal("winter-red", t.Name)
    Assert.Equal(red, t.Failure)
    Assert.Equal(Theme.winter.Literal, t.Literal)
    Assert.Equal(None, Theme.tryFind "winter-red")

[<Fact>]
let ``a custom theme without a basic variant is converted to the nearest 16 colours`` () =
    let t = Theme.create "mine" Background.Dark |> Theme.withStyle ThemeElement.Failure (Style.empty |> Style.fg (Rgb(255uy, 0uy, 0uy)))
    Assert.Equal(BrightRed, fgOf (Theme.downgrade Colour16 t).Failure)

[<Fact>]
let ``withBasic gives a custom theme its own 16-colour variant`` () =
    let basic = Theme.create "b" Background.Dark |> Theme.withStyle ThemeElement.Failure (Style.empty |> Style.fg Magenta)
    let t = Theme.create "mine" Background.Dark |> Theme.withStyle ThemeElement.Failure (Style.empty |> Style.fg (Rgb(255uy, 0uy, 0uy))) |> Theme.withBasic basic
    Assert.Equal(Magenta, fgOf (Theme.downgrade Colour16 t).Failure)
    Assert.Equal(Rgb(255uy, 0uy, 0uy), fgOf (Theme.downgrade TrueColour t).Failure)
