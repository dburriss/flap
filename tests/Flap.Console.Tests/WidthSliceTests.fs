module Flap.Console.Tests.WidthSliceTests

open Xunit
open Flap.Console

let private red = "\u001b[31m"
let private reset = "\u001b[0m"
let private linkOpen = "\u001b]8;;https://example.com\u001b\\"
let private linkClose = "\u001b]8;;\u001b\\"
let private sixel = "\u001bPq#0;2;0;0;0#0~~\u001b\\"

// ---- sliceColumns ---------------------------------------------------------------------------------------

[<Fact>]
let ``sliceColumns takes the columns from start for width`` () =
    Assert.Equal("cde", Width.sliceColumns 2 3 "abcdefg")
    Assert.Equal("abc", Width.sliceColumns 0 3 "abcdefg")
    Assert.Equal("fg", Width.sliceColumns 5 10 "abcdefg")

[<Fact>]
let ``sliceColumns is empty past the end or with no width`` () =
    Assert.Equal("", Width.sliceColumns 7 3 "abcdefg")
    Assert.Equal("", Width.sliceColumns 20 3 "abcdefg")
    Assert.Equal("", Width.sliceColumns 2 0 "abcdefg")
    Assert.Equal("", Width.sliceColumns 0 5 "")

[<Fact>]
let ``sliceColumns treats a negative start as zero`` () =
    Assert.Equal("ab", Width.sliceColumns -3 2 "abc")

[<Fact>]
let ``sliceColumns carries a colour opened before the start`` () =
    let line = red + "abcdef" + reset
    let cut = Width.sliceColumns 3 2 line
    Assert.Equal("de", Width.stripAnsi cut)
    Assert.StartsWith(red, cut)
    Assert.EndsWith(reset, cut)

[<Fact>]
let ``sliceColumns carries a link opened before the start and keeps its close`` () =
    let line = "ab" + linkOpen + "cdef" + linkClose + "gh"
    let cut = Width.sliceColumns 3 2 line
    Assert.Equal("de", Width.stripAnsi cut)
    Assert.Contains(linkOpen + "de", cut)
    Assert.EndsWith(linkClose, cut)

[<Fact>]
let ``sliceColumns replaces half of a wide character at either edge with a space`` () =
    // 日本語: three characters of two columns each
    Assert.Equal(" 本", Width.sliceColumns 1 3 "日本語")
    Assert.Equal("本 ", Width.sliceColumns 2 3 "日本語")
    Assert.Equal(" ", Width.sliceColumns 1 1 "日本語")
    Assert.Equal(3, Width.display (Width.sliceColumns 1 3 "日本語"))

[<Fact>]
let ``sliceColumns keeps an emoji sequence whole or replaces it`` () =
    let tech = "\U0001F469‍\U0001F4BB"
    Assert.Equal("a" + tech, Width.sliceColumns 0 3 ("a" + tech + "b"))
    Assert.Equal(" b", Width.sliceColumns 2 2 ("a" + tech + "b"))

[<Fact>]
let ``sliceColumns leaves out an image outside the columns`` () =
    Assert.Equal("cd", Width.sliceColumns 2 2 ("a" + sixel + "bcd"))
    Assert.Equal(sixel + "cd", Width.sliceColumns 2 2 ("ab" + sixel + "cd"))

// ---- expandTabs ------------------------------------------------------------------------------------------

[<Fact>]
let ``expandTabs moves to the next tab stop`` () =
    Assert.Equal("        x", Width.expandTabs 8 "\tx")
    Assert.Equal("ab      x", Width.expandTabs 8 "ab\tx")
    Assert.Equal("abcdefgh        x", Width.expandTabs 8 "abcdefgh\tx")
    Assert.Equal("a   b   c", Width.expandTabs 4 "a\tb\tc")

[<Fact>]
let ``expandTabs measures display columns, not characters`` () =
    Assert.Equal("日本    x", Width.expandTabs 8 "日本\tx")
    Assert.Equal(red + "ab" + reset + "      x", Width.expandTabs 8 (red + "ab" + reset + "\tx"))

[<Fact>]
let ``expandTabs starts again after a line break`` () =
    Assert.Equal("abc     x\n        y", Width.expandTabs 8 "abc\tx\n\ty")

[<Fact>]
let ``expandTabs leaves text without tabs as it is`` () =
    let s = red + "no tabs" + reset
    Assert.Same(s, Width.expandTabs 8 s)

[<Fact>]
let ``expandTabs with a width under one gives one space a tab`` () =
    Assert.Equal("a b", Width.expandTabs 0 "a\tb")
