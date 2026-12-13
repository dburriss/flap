/// `StatusLine`: padding, truncation, dropped hints and the theme's style. Plain looks are compared as text; one
/// coloured case checks the style is the theme's, made inverse.
module Flap.Tui.Tests.StatusLineTests

open Xunit
open Flap.Console
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

let private plain = Ask.defaultLook ColourLevel.NoColour
let private ascii = { plain with Glyphs = GlyphSet.Ascii }
let private colour = Ask.defaultLook ColourLevel.Colour16
let private hints = [ "q quit"; "? help"; "/ filter"; "Tab focus" ]

let private line (look: Look) (width: int) (left: string) (h: string list) =
    StatusLine.view look ThemeElement.Info width left h

[<Fact>]
let ``widths sweep: always exactly the width, hints right-aligned and dropped from the end`` () =
    let rows =
        [ for w in [ 0; 1; 2; 5; 12; 20; 30; 40; 50; 60 ] ->
              let l = line plain w "status | table" hints
              string w + " [" + l + "] " + string (Width.display l) ]

    for w in [ 1; 2; 5; 12; 20; 30; 40; 50; 60 ] do
        Assert.Equal(w, Width.display (line plain w "status | table" hints))

    verify "tui/statusline-sweep.txt" (String.concat "\n" rows + "\n")

[<Fact>]
let ``a width below 1 is an empty line`` () =
    Assert.Equal("", line plain 0 "x" hints)
    Assert.Equal("", line plain -3 "x" hints)

[<Fact>]
let ``no hints pads the text to the width`` () =
    Assert.Equal(" ready     ", line plain 11 "ready" [])

[<Fact>]
let ``text that does not fit is cut with the glyph set's ellipsis`` () =
    Assert.Equal(" abcdefg… ", line plain 10 "abcdefghijkl" hints)
    Assert.Equal(" abcdefg... ", line ascii 12 "abcdefghijkl" hints)

[<Fact>]
let ``the highest priority hints are the ones kept`` () =
    Assert.Equal(" ok    q quit ", line plain 14 "ok" hints)
    Assert.Equal(" ok  q quit  ? help ", line plain 20 "ok" hints)

[<Fact>]
let ``wide characters are measured in columns`` () =
    let l = line plain 18 "日本語" [ "q 終了" ]
    Assert.Equal(18, Width.display l)
    Assert.Equal(" 日本語    q 終了 ", l)

[<Fact>]
let ``the band is the theme's style for the element, inverse`` () =
    let expected = Style.renderAt colour.Level (Style.inverse (Theme.styleOf ThemeElement.Header colour.Theme)) " hi  "
    Assert.Equal(expected, StatusLine.view colour ThemeElement.Header 5 "hi" [])
    Assert.Contains("\u001b[", expected)

// ---- hints from the focused component ---------------------------------------------------------------------------

[<Fact>]
let ``merge puts the focused component's hints first and drops a program hint for a key it names`` () =
    Assert.Equal<string list>(
        [ "Enter choose"; "Esc back"; "q quit"; "? help" ],
        StatusLine.merge [ "Enter choose"; "Esc back" ] [ "Enter open"; "q quit"; "? help"; "" ]
    )

    Assert.Equal<string list>([ "q quit" ], StatusLine.merge [] [ "q quit"; "q quit" ])
    Assert.Equal<string list>([ "x" ], StatusLine.merge [ ""; "x" ] [])

[<Fact>]
let ``each component says its keys, and the arrows follow the glyph set`` () =
    let picker = Picker.options id
    let table = TableView.options Table.empty (fun (_: string) -> [])
    Assert.Equal<string list>([ "↑↓ move"; "Enter choose" ], Picker.hints picker plain)
    Assert.Equal<string list>([ "Up/Down move"; "Enter choose" ], Picker.hints picker ascii)
    Assert.Contains("Space toggle", Picker.hints { picker with Multi = true } plain)
    Assert.DoesNotContain("< > sort", TableView.hints table plain)
    Assert.Contains("< > sort", TableView.hints (TableView.sortable table) plain)
    Assert.Equal<string list>([ "←→ tab"; "1-9 jump" ], Tabs.hints (Tabs.options id) plain)
    Assert.Equal<string list>([ "Left/Right tab" ], Tabs.hints { Tabs.options id with NumberKeys = false } ascii)
    Assert.NotEmpty(TextInput.hints TextInput.options plain)

[<Fact>]
let ``a status line from a focused list's hints and the program's, cut to the width`` () =
    let hints = StatusLine.merge (Picker.hints (Picker.options id) plain) [ "q quit"; "? help" ]
    Assert.Equal(" 3 items    ↑↓ move  Enter choose  q quit  ? help ", line plain 50 "3 items" hints)
    // narrower, the program's hints at the end go first
    Assert.Equal(" 3 items      ↑↓ move  Enter choose ", line plain 36 "3 items" hints)
