module Flap.Console.Tests.ThemedOutputTests

open System
open Xunit
open Flap.Console

let private esc = "\u001b["

/// A themed terminal that records what is written to it.
let private fake (level: ColourLevel) (theme: Theme) =
    let log = ResizeArray<string>()
    let term = TestTerminal.make log.Add 40 true level |> Terminal.withTheme theme
    term, (fun () -> String.concat "" log)

let private answer (term: Terminal) : string =
    let keys = [ Key.Character 'D'; Key.Enter ]
    let env = Ask.env term (TerminalInput.scripted true keys [])
    Assert.Equal(Ok "D", Ask.text env (Ask.Text.config "Name"))
    ""

// A colour as the 24-bit foreground escape.
let private rgb (r: int) (g: int) (b: int) = esc + "38;2;" + string r + ";" + string g + ";" + string b + "m"

// ---- Terminal ---------------------------------------------------------------------------------------

[<Fact>]
let ``withTheme sets the terminal's theme`` () =
    let term, _ = fake Colour16 Theme.defaultTheme
    Assert.Equal(Theme.winter, (term |> Terminal.withTheme Theme.winter).Theme)

[<Fact>]
let ``the real terminals use the default theme`` () =
    Assert.Equal(Theme.defaultTheme, (Terminal.stderr ()).Theme)
    Assert.Equal(Theme.defaultTheme, (Terminal.system ()).Theme)

// ---- prompts ----------------------------------------------------------------------------------------

[<Fact>]
let ``a prompt with the default theme looks as it always has`` () =
    let term, out = fake Colour16 Theme.defaultTheme
    answer term |> ignore
    // bold cyan `?` while asking, then `✔` green and the answer cyan once answered
    Assert.Contains(esc + "1;36m?" + esc + "0m", out ())
    Assert.EndsWith(esc + "32m✔" + esc + "0m Name " + esc + "2m›" + esc + "0m " + esc + "36mD" + esc + "0m\n", out ())

[<Fact>]
let ``a prompt uses the terminal's theme`` () =
    let term, out = fake TrueColour Theme.winter
    answer term |> ignore
    // winter: success A3BE8C (163,190,140), accent BE9DB8 (190,157,184)
    Assert.Contains(rgb 163 190 140 + "✔", out ())
    Assert.Contains(rgb 190 157 184 + "D", out ())
    Assert.DoesNotContain(esc + "32m", out ())

[<Fact>]
let ``a themed prompt uses the basic variant at 16 colours`` () =
    let term, out = fake Colour16 Theme.winter
    answer term |> ignore
    Assert.Contains(esc + "92m✔", out ())
    Assert.DoesNotContain("38;2;", out ())

[<Fact>]
let ``a themed prompt is plain with no colour`` () =
    let term, out = fake NoColour Theme.winter
    answer term |> ignore
    Assert.DoesNotContain("\u001b[3", out ())
    Assert.EndsWith("✔ Name › D\n", out ())

[<Fact>]
let ``a failed parse shows its error in the theme's failure style`` () =
    let term, out = fake TrueColour Theme.coffee
    let asInt (s: string) = match Int32.TryParse s with | true, n -> Ok n | _ -> Error "not a number"
    let keys = [ Key.Character 'x'; Key.Enter; Key.Backspace; Key.Character '4'; Key.Enter ]
    let env = Ask.env term (TerminalInput.scripted true keys [])
    Assert.Equal(Ok 4, Ask.text env (Ask.Text.config "Port" |> Ask.Text.withParser asInt))
    // coffee failure B3261E (179,38,30)
    Assert.Contains(rgb 179 38 30 + "not a number", out ())

[<Fact>]
let ``the public view functions still take a colour level and use the default theme`` () =
    let cfg = Ask.Text.config "Name"
    let lines = Ask.Text.view cfg Colour16 40 (Ask.Text.init)
    Assert.Contains(esc + "1;36m?" + esc + "0m", String.concat "" lines)

// ---- driver and multi -------------------------------------------------------------------------------

[<Fact>]
let ``a finished spinner marks success and failure in the theme`` () =
    let term, out = fake TrueColour Theme.vampire
    let ticker (_: unit -> unit) = { new IDisposable with member _.Dispose() = () }
    let h = Driver.startWith ticker term Spinner.line "Working"
    Driver.succeed h "Done"
    // vampire success 50FA7B (80,250,123)
    Assert.Contains(rgb 80 250 123 + "✔", out ())

[<Fact>]
let ``a finished spinner with the default theme is green and red as before`` () =
    let term, out = fake Colour16 Theme.defaultTheme
    let ticker (_: unit -> unit) = { new IDisposable with member _.Dispose() = () }
    Driver.fail (Driver.startWith ticker term Spinner.line "Working") "Broke"
    Assert.Contains(esc + "31m✘" + esc + "0m Broke", out ())

[<Fact>]
let ``finishedLine is unchanged and finishedLineThemed uses the theme`` () =
    Assert.Equal(esc + "32m✔" + esc + "0m ok", Multi.finishedLine Colour16 true "ok" 20)
    Assert.Equal(esc + "31m✘" + esc + "0m no", Multi.finishedLine Colour16 false "no" 20)
    Assert.Equal(rgb 163 190 140 + "✔" + esc + "0m ok", Multi.finishedLineThemed Theme.winter TrueColour true "ok" 20)
    Assert.Equal("✔ ok", Multi.finishedLineThemed Theme.winter NoColour true "ok" 20)

// ---- tables -----------------------------------------------------------------------------------------

let private fruit =
    Table.empty
    |> Table.column "Name"
    |> Table.column "Qty"
    |> Table.row [ "apple"; "3" ]

[<Fact>]
let ``a themed table with no colour equals the plain table`` () =
    Assert.Equal(Table.render fruit 40, Table.renderThemed Theme.winter NoColour fruit 40)

[<Fact>]
let ``a themed table styles the header and the borders`` () =
    let s = Table.renderThemed Theme.defaultTheme Colour16 fruit 40
    let lines = s.Split('\n')
    // header bold underline, borders dim
    Assert.Contains(esc + "1;4mName" + esc + "0m", lines.[1])
    Assert.Contains(esc + "2m│" + esc + "0m", lines.[1])
    Assert.StartsWith(esc + "2m┌", lines.[0])
    // the body cells are left alone
    Assert.Contains(" apple ", lines.[3])
    Assert.DoesNotContain(esc + "1;4m", lines.[3])

[<Fact>]
let ``a themed table lines up with the plain one once styling is stripped`` () =
    let plainLines = (Table.render fruit 40).Split('\n')
    let themed = (Table.renderThemed Theme.winter TrueColour fruit 40).Split('\n') |> Array.map Width.stripAnsi
    Assert.Equal<string[]>(plainLines, themed)

// ---- progress ---------------------------------------------------------------------------------------

let private bar = Progress.bar |> Progress.withStyle Progress.ascii |> Progress.withPercent false

[<Fact>]
let ``a themed bar with no colour equals the plain bar`` () =
    Assert.Equal(Progress.render bar 0.5 20, Progress.renderThemed Theme.winter NoColour bar 0.5 20)

[<Fact>]
let ``a themed bar colours the filled part, the empty part and the brackets`` () =
    let s = Progress.renderThemed Theme.defaultTheme Colour16 bar 0.5 12
    Assert.Contains(esc + "36m#" + esc + "0m", s)
    Assert.Contains(esc + "2m-" + esc + "0m", s)
    Assert.Contains(esc + "2m[" + esc + "0m", s)
    Assert.Equal(Progress.render bar 0.5 12, Width.stripAnsi s)
