module Flap.Console.Tests.CalendarStyleTests

open System.Text.RegularExpressions
open Xunit
open Flap.Console

let private date y m d = (CalendarDate.tryCreate y m d).Value
let private lines (s: string) = s.Split('\n') |> List.ofArray
let private plain (s: string) = Width.stripAnsi s
let private levels = [ NoColour; Colour16; Colour256; TrueColour ]
let private named = Theme.all |> List.filter (fun t -> t.Name <> "default")

// The backgrounds each named theme is checked against: the same as the Figlet and theme contrast tests.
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

// A calendar that uses every part: title, weekdays, weekends, today, a marked day, neighbours, week numbers, border.
let private everything =
    Calendar.month 2026 12
    |> Calendar.today (date 2026 12 5)
    |> Calendar.markDates [ date 2026 12 24 ]
    |> Calendar.neighbours Neighbours.Shown
    |> Calendar.weekNumbers
    |> Calendar.border Border.rounded

let private widths (s: string) = lines s |> List.map Width.display

// ---- every theme, every level ---------------------------------------------------------------------------

[<Fact>]
let ``at every level and in every theme the text is the plain calendar and the widths do not change`` () =
    let expected = Calendar.render everything 80

    for t in Theme.all do
        for level in levels do
            let s = Calendar.renderThemed t level everything 80
            Assert.Equal(expected, plain s)
            Assert.Equal<int list>(widths expected, widths s)

[<Fact>]
let ``NoColour is exactly the plain render, for every theme and every width`` () =
    for t in Theme.all do
        for w in [ 0; 1; 10; 19; 20; 22; 24; 27; 80 ] do
            Assert.Equal(Calendar.render everything w, Calendar.renderThemed t NoColour everything w)

[<Fact>]
let ``narrow widths and months and years strip to the plain output at every level`` () =
    for t in Theme.all do
        for level in levels do
            for w in [ 1; 19; 22; 23; 26; 27 ] do
                Assert.Equal(Calendar.render everything w, plain (Calendar.renderThemed t level everything w))

            let months = Calendar.run everything 2026 10 3
            Assert.Equal(Calendar.renderMonths months 120, plain (Calendar.renderMonthsThemed t level months 120))
            Assert.Equal(Calendar.renderYearOf everything 2026 120, plain (Calendar.renderYearOfThemed t level everything 2026 120))
            Assert.Equal(Calendar.renderYear 2026 80, plain (Calendar.renderYearThemed t level 2026 80))

[<Fact>]
let ``every theme gives its own colours without per-theme code`` () =
    let outputs = named |> List.map (fun t -> Calendar.renderThemed t TrueColour everything 80)
    Assert.Equal(named.Length, (outputs |> List.distinct).Length)

[<Fact>]
let ``each part has the theme's element`` () =
    let t = Theme.winter
    let paint e text = Style.renderAt TrueColour (Theme.styleOf e t) text
    let s = Calendar.renderThemed t TrueColour everything 80
    Assert.Contains(paint ThemeElement.Muted "Mo", s)
    Assert.Contains(paint ThemeElement.Muted "Wk", s)
    Assert.Contains(paint ThemeElement.Muted "49", s)
    Assert.Contains(paint ThemeElement.Placeholder "6", s)
    Assert.Contains(paint ThemeElement.Placeholder "13", s)
    Assert.Contains(paint ThemeElement.Accent "5", s)
    Assert.Contains(paint ThemeElement.Warning "24", s)
    Assert.Contains(paint ThemeElement.Muted "╭", s)

[<Fact>]
let ``Colour16 uses the theme's 16 colour variant and no richer colour`` () =
    for t in named do
        let s = Calendar.renderThemed t Colour16 everything 80
        Assert.DoesNotContain("38;2;", s)
        Assert.DoesNotContain("38;5;", s)
        let basic = (Theme.downgrade Colour16 t).Warning
        Assert.Contains(Style.renderAt Colour16 basic "24", s)

[<Fact>]
let ``Colour256 uses 256-colour codes`` () =
    let s = Calendar.renderThemed Theme.winter Colour256 everything 80
    Assert.Contains("38;5;", s)
    Assert.DoesNotContain("38;2;", s)

[<Fact>]
let ``the title is not underlined, though the theme's header is`` () =
    Assert.True(Theme.cyberpunk.Header.Underline)
    let s = Calendar.renderThemed Theme.cyberpunk TrueColour everything 80
    let title = Style.renderAt TrueColour { Theme.cyberpunk.Header with Underline = false } "December 2026"
    Assert.Contains(title, s)
    Assert.DoesNotContain(Style.renderAt TrueColour Theme.cyberpunk.Header "December 2026", s)
    Assert.DoesNotContain("\u001b[1;4", s)
    Assert.DoesNotContain(";4;", s)
    // and the default theme at 16 colours
    let d = Calendar.renderThemed Theme.defaultTheme Colour16 everything 80
    Assert.DoesNotContain("\u001b[1;4m", d)
    Assert.Contains("\u001b[1mDecember 2026\u001b[0m", d)

[<Fact>]
let ``every piece is closed, and padding and gaps are never painted`` () =
    for t in Theme.all do
        for level in [ Colour16; Colour256; TrueColour ] do
            let s = Calendar.renderThemed t level everything 80
            let resets = Regex.Matches(s, @"\u001b\[0m").Count
            // every escape that opens is paired with a reset
            Assert.Equal(Regex.Matches(s, @"\u001b\[(?!0m)[0-9;]+m").Count, resets)
            // a style never starts with, or ends after, a space
            Assert.False(Regex.IsMatch(s, @"\u001b\[(?!0m)[0-9;]+m "))
            Assert.False(Regex.IsMatch(s, @" \u001b\[0m"))

[<Fact>]
let ``ordinary days are not painted at all`` () =
    let s = Calendar.renderThemed Theme.winter TrueColour (Calendar.month 2026 12) 80
    Assert.Contains(" 7  8  9 10 11", s)

[<Fact>]
let ``every colour used reaches 4.5 to 1 against the theme's backgrounds`` () =
    for t in named do
        let out = Calendar.renderThemed t TrueColour everything 80
        let colours = rgbs out |> List.distinct
        Assert.True(colours.Length >= 5)

        for r, g, b in colours do
            for bg in backgrounds t do
                let ratio = Color.contrastRatio (Rgb(r, g, b)) bg
                Assert.True(ratio >= 4.5, sprintf "%s %d,%d,%d on %A is %.2f" t.Name (int r) (int g) (int b) bg ratio)

[<Fact>]
let ``the default theme has no colour that depends on a background`` () =
    let s = Calendar.renderThemed Theme.defaultTheme TrueColour everything 80
    Assert.DoesNotContain("38;2;", s)

// ---- your own styles ------------------------------------------------------------------------------------

[<Fact>]
let ``a style of your own, and a look chosen by the date of each marked day`` () =
    let red = TableLook.Fixed(Style.empty |> Style.fg Red)
    let green = TableLook.Fixed(Style.empty |> Style.fg Green)
    let c = Calendar.month 2026 12 |> Calendar.markDates [ date 2026 12 10; date 2026 12 20 ]

    let style =
        CalendarStyle.empty
        |> CalendarStyle.markedBy (fun d -> if d.DayOfMonth < 15 then Some red else Some green)

    let s = Calendar.renderStyled style Theme.plain Colour16 c 80
    Assert.Contains(Style.renderAt Colour16 (Style.empty |> Style.fg Red) "10", s)
    Assert.Contains(Style.renderAt Colour16 (Style.empty |> Style.fg Green) "20", s)
    Assert.Equal(Calendar.render c 80, plain s)

[<Fact>]
let ``an empty style paints nothing`` () =
    Assert.Equal(Calendar.render everything 80, Calendar.renderStyled CalendarStyle.empty Theme.winter TrueColour everything 80)

[<Fact>]
let ``a marked day wins over today, and today over the weekend`` () =
    let c = Calendar.month 2026 12 |> Calendar.today (date 2026 12 5) |> Calendar.markDates [ date 2026 12 5 ]
    let s = Calendar.renderThemed Theme.winter TrueColour c 80
    Assert.Contains(Style.renderAt TrueColour Theme.winter.Warning "5", s)
    let t = Calendar.month 2026 12 |> Calendar.today (date 2026 12 5)
    Assert.Contains(Style.renderAt TrueColour Theme.winter.Accent "5", Calendar.renderThemed Theme.winter TrueColour t 80)

[<Fact>]
let ``the cost of colour on a year view stays small`` () =
    let calendar = Calendar.month 2026 1 |> Calendar.today (date 2026 12 5)
    let plainLength = (Calendar.renderYearOf calendar 2026 80).Length
    let coloured = (Calendar.renderYearOfThemed Theme.winter TrueColour calendar 2026 80).Length
    Assert.True(coloured < plainLength * 5, sprintf "%d vs %d" coloured plainLength)

// ---- ASCII --------------------------------------------------------------------------------------------------

[<Fact>]
let ``an ASCII calendar has only ASCII, with every option on`` () =
    let c = everything |> Calendar.ascii
    let s = Calendar.render c 80
    Assert.All(s.ToCharArray(), fun ch -> Assert.True(int ch < 128, string ch))
    Assert.Contains("-", s)
    Assert.StartsWith("+", s)
    let narrow = Calendar.render c 10
    Assert.All(narrow.ToCharArray(), fun ch -> Assert.True(int ch < 128, string ch))
    let months = Calendar.renderMonths (Calendar.run c 2026 1 12) 100
    Assert.All(months.ToCharArray(), fun ch -> Assert.True(int ch < 128, string ch))
