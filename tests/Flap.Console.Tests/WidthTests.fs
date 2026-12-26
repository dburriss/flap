module Flap.Console.Tests.WidthTests

open Xunit
open Flap.Console

let private red = Paint.red

[<Fact>]
let ``display counts plain ASCII by length`` () =
    Assert.Equal(5, Width.display "hello")
    Assert.Equal(0, Width.display "")

[<Fact>]
let ``display ignores ANSI escapes`` () =
    Assert.Equal(5, Width.display (red "hello"))
    Assert.Equal(5, Width.display (Style.render (Style.empty |> Style.bold |> Style.fg Cyan) "hello"))

[<Fact>]
let ``display counts East Asian wide characters as two`` () =
    Assert.Equal(4, Width.display "日本")
    Assert.Equal(6, Width.display "日本語")

[<Fact>]
let ``display counts emoji as two and combining marks as zero`` () =
    Assert.Equal(2, Width.display "🙂")
    Assert.Equal(1, Width.display "é")

[<Fact>]
let ``stripAnsi removes escapes only`` () =
    Assert.Equal("hello world", Width.stripAnsi (red "hello" + " " + Paint.bold "world"))
    Assert.Equal("plain", Width.stripAnsi "plain")

[<Fact>]
let ``truncate leaves short text alone`` () =
    Assert.Equal("hello", Width.truncate 5 "hello")
    Assert.Equal("hello", Width.truncate 10 "hello")

[<Fact>]
let ``truncate adds an ellipsis`` () =
    Assert.Equal("hell…", Width.truncate 5 "hello!")
    Assert.Equal("…", Width.truncate 1 "hello")
    Assert.Equal("", Width.truncate 0 "hello")

[<Fact>]
let ``truncate keeps styled text styled and reset`` () =
    let s = red "hello world"
    Assert.Equal("\u001b[31mhello…\u001b[0m", Width.truncate 6 s)

[<Fact>]
let ``truncate never splits a wide character`` () =
    Assert.Equal("日本…", Width.truncate 5 "日本語")
    Assert.Equal("日…", Width.truncate 4 "日本語")

[<Fact>]
let ``pad aligns left right and centre`` () =
    Assert.Equal("ab   ", Width.pad Left 5 "ab")
    Assert.Equal("   ab", Width.pad Right 5 "ab")
    Assert.Equal(" ab  ", Width.pad Centre 5 "ab")

[<Fact>]
let ``pad measures display width`` () =
    Assert.Equal("日本 ", Width.pad Left 5 "日本")
    Assert.Equal(red "ab" + "   ", Width.pad Left 5 (red "ab"))

[<Fact>]
let ``pad never shortens`` () = Assert.Equal("hello", Width.pad Left 2 "hello")

[<Fact>]
let ``display counts BMP emoji with emoji presentation as two`` () =
    for e in [ "✅"; "⭐"; "❌"; "⚡"; "⌚"; "❓"; "➕"; "⬛"; "⛔"; "✨" ] do
        Assert.Equal(2, Width.display e)

[<Fact>]
let ``display counts newer supplementary-plane emoji as two`` () =
    for e in [ "🟢"; "🟥"; "🥳"; "🪐"; "🫠"; "🀄"; "🆗" ] do
        Assert.Equal(2, Width.display e)

[<Fact>]
let ``display keeps text-presentation symbols and ASCII narrow`` () =
    for c in [ "a"; "é"; "✓"; "✔"; "✘"; "→"; "•"; "…"; "©" ] do
        Assert.Equal(1, Width.display c)

[<Fact>]
let ``pad aligns a cell holding a BMP emoji`` () =
    Assert.Equal("✅   ", Width.pad Left 5 "✅")
    Assert.Equal(5, Width.display (Width.pad Right 5 "⭐"))

[<Fact>]
let ``table columns stay aligned with BMP emoji`` () =
    let widths =
        [ "✅ ok"; "⭐ star"; "plain" ]
        |> List.map (fun s -> Width.display (Width.pad Left 8 s))
    Assert.Equal<int list>([ 8; 8; 8 ], widths)

// --- wrap ---

let private esc = "\u001b["
let private reset = "\u001b[0m"

[<Fact>]
let ``wrap breaks at spaces and keeps every line within the width`` () =
    let lines = Width.wrap 10 "the quick brown fox jumps over the lazy dog"
    Assert.Equal<string list>([ "the quick"; "brown fox"; "jumps over"; "the lazy"; "dog" ], lines)

[<Fact>]
let ``wrap leaves short text alone and returns one empty line for empty text`` () =
    Assert.Equal<string list>([ "hello world" ], Width.wrap 80 "hello world")
    Assert.Equal<string list>([ "" ], Width.wrap 80 "")

[<Fact>]
let ``wrap drops spaces at a break but keeps them inside a line`` () =
    Assert.Equal<string list>([ "a  b"; "c" ], Width.wrap 4 "a  b   c")

[<Fact>]
let ``wrap keeps newlines as paragraph breaks and a paragraph's leading indentation`` () =
    let lines = Width.wrap 12 "Options:\n\n  - first item here\r\n  - second"
    Assert.Equal<string list>([ "Options:"; ""; "  - first"; "item here"; "  - second" ], lines)

[<Fact>]
let ``wrap breaks a word longer than the line by columns`` () =
    Assert.Equal<string list>([ "go"; "abcde"; "fghij"; "kl" ], Width.wrap 5 "go abcdefghijkl")

[<Fact>]
let ``wrap never splits a wide character`` () =
    let lines = Width.wrap 5 "日本語日本語"
    Assert.Equal<string list>([ "日本"; "語日"; "本語" ], lines)
    Assert.All(lines, fun l -> Assert.True(Width.display l <= 5))

[<Fact>]
let ``wrap ignores escapes when measuring`` () =
    let lines = Width.wrap 9 (red "red" + " plain " + Paint.bold "bold")
    Assert.Equal<string list>([ "red plain"; "bold" ], lines |> List.map Width.stripAnsi)

[<Fact>]
let ``wrap closes an open style at a break and reopens it on the next line`` () =
    let styled = Style.render (Style.empty |> Style.fg Red) "one two three"
    let lines = Width.wrapIndented "" "  " 7 styled
    Assert.Equal<string list>([ "one two"; "  three" ], lines |> List.map Width.stripAnsi)
    // first line ends with a reset; second starts with the indent, then the style again
    Assert.EndsWith(reset, lines.[0])
    Assert.StartsWith("  " + esc, lines.[1])
    Assert.EndsWith(reset, lines.[1])

[<Fact>]
let ``wrap adds no reset when no style is open at the break`` () =
    let lines = Width.wrap 5 (red "abc" + " defg")
    Assert.Equal<string list>([ red "abc"; "defg" ], lines)

[<Fact>]
let ``wrapIndented uses the initial indent first and the hanging indent after`` () =
    let lines = Width.wrapIndented "- " "  " 12 "alpha beta gamma delta\nepsilon"
    Assert.Equal<string list>([ "- alpha beta"; "  gamma"; "  delta"; "  epsilon" ], lines)
    Assert.All(lines, fun l -> Assert.True(Width.display l <= 12))

[<Fact>]
let ``wrap with a tiny width still makes progress`` () =
    Assert.Equal<string list>([ "a"; "b"; "c" ], Width.wrap 0 "abc")

// ---- images: sixel (DCS, `ESC P`) and kitty (APC, `ESC _`) ------------------------------------------

let private sixel = "\u001bPq\"1;1;2;6#0;2;100;0;0#0~~-~~\u001b\\"
let private kitty = "\u001b_Ga=T,f=100,s=1,v=1;iVBORw0KGgoAAAANSUhEUg==\u001b\\"

[<Fact>]
let ``an image escape takes no columns`` () =
    Assert.Equal(4, Width.display ("ab" + sixel + "cd"))
    Assert.Equal(4, Width.display ("ab" + kitty + "cd"))

[<Fact>]
let ``stripAnsi removes an image escape whole`` () =
    Assert.Equal("abcd", Width.stripAnsi ("ab" + sixel + "cd"))
    Assert.Equal("abcd", Width.stripAnsi ("ab" + kitty + "cd"))

[<Fact>]
let ``SOS and PM strings take no columns either`` () =
    Assert.Equal("ab", Width.stripAnsi ("a\u001bXhidden\u001b\\b"))
    Assert.Equal("ab", Width.stripAnsi ("a\u001b^hidden\u001b\\b"))

[<Fact>]
let ``an image escape ends only at ESC backslash, not BEL`` () =
    Assert.Equal("ab", Width.stripAnsi ("a\u001bPq#0\u0007~~\u001b\\b"))

[<Fact>]
let ``an image escape that never ends hides the rest of the text`` () =
    Assert.Equal("a", Width.stripAnsi ("a\u001b_Gf=100;iVBOR"))
    Assert.Equal(1, Width.display ("a\u001bPq#0~~"))

[<Fact>]
let ``truncate, pad and wrap keep an image escape whole`` () =
    Assert.Equal("ab" + kitty + "c…", Width.truncate 4 ("ab" + kitty + "cdef"))
    Assert.Equal(sixel + "ab  ", Width.pad Left 4 (sixel + "ab"))
    Assert.Equal<string list>([ "ab" + kitty; "cd" ], Width.wrap 3 ("ab" + kitty + " cd"))
