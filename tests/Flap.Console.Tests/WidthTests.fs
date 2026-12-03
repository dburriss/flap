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
