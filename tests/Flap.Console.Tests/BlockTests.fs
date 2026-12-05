module Flap.Console.Tests.BlockTests

open Xunit
open Flap.Console

let private red = Paint.red
let private rule = { Start = "╭"; Fill = "─"; Join = "┬"; End = "╮" }
let private split (s: string) = s.Split('\n') |> List.ofArray

[<Fact>]
let ``lines splits on LF and CRLF, empty is one line`` () =
    Assert.Equal<string list>([ "a"; "b"; "c" ], Block.lines "a\r\nb\nc")
    Assert.Equal<string list>([ "" ], Block.lines "")
    Assert.Equal(3, Block.height "a\nb\nc")

[<Fact>]
let ``width is the widest line, ANSI and wide aware`` () =
    Assert.Equal(5, Block.width ("ab\n" + red "hello"))
    Assert.Equal(4, Block.width "日本\nab")
    Assert.Equal(4, Block.width "🙂🙂")
    Assert.Equal(0, Block.width "")

[<Fact>]
let ``padTo aligns every line and never cuts`` () =
    Assert.Equal("ab   \nabcde", Block.padTo Left 5 "ab\nabcde")
    Assert.Equal("   ab\nabcde", Block.padTo Right 5 "ab\nabcde")
    Assert.Equal(" ab  ", Block.padTo Centre 5 "ab")
    Assert.Equal("abcdef", Block.padTo Left 3 "abcdef")
    Assert.Equal("日本 ", Block.padTo Left 5 "日本")

[<Fact>]
let ``rectangle pads to the widest line`` () =
    Assert.Equal("a  \nabc", Block.rectangle Left "a\nabc")

[<Fact>]
let ``indent skips empty lines`` () =
    Assert.Equal("  a\n\n  b", Block.indent 2 "a\n\nb")

[<Fact>]
let ``margin adds lines and spaces`` () =
    Assert.Equal("\n  ab \n  c  \n\n", Block.margin 1 1 2 2 "ab\nc")
    Assert.Equal("x", Block.margin 0 0 0 0 "x")

[<Fact>]
let ``joinH top middle bottom`` () =
    Assert.Equal<string list>([ "a"; "b  X"; "c" ], split (Block.joinH Middle 2 [ "a\nb\nc"; "X" ]))
    Assert.Equal<string list>([ "a"; "b"; "c  X" ], split (Block.joinH Bottom 2 [ "a\nb\nc"; "X" ]))

[<Fact>]
let ``joinH pads columns to their block width and leaves no trailing space`` () =
    let r = Block.joinH Top 1 [ "ab\nabcd"; "x\ny" ]
    Assert.Equal<string list>([ "ab   x"; "abcd y" ], split r)

[<Fact>]
let ``joinH measures wide characters and ANSI`` () =
    let r = Block.joinH Top 1 [ "日本\nab"; red "x" + "\ny" ]
    Assert.Equal<string list>([ "日本 " + red "x"; "ab   y" ], split r)
    let e = Block.joinH Top 1 [ "🙂\nab"; "x\ny" ]
    Assert.Equal<string list>([ "🙂 x"; "ab y" ], split e)

[<Fact>]
let ``joinH of nothing and of empty blocks`` () =
    Assert.Equal("", Block.joinH Top 1 [])
    Assert.Equal("  b", Block.joinH Top 2 [ ""; "b" ])
    Assert.Equal("a", Block.joinH Top 3 [ "a" ])

[<Fact>]
let ``joinV stacks with a gap and aligns`` () =
    Assert.Equal("a\n\nbcd", Block.joinV Left 1 [ "a"; "bcd" ])
    Assert.Equal("  a\nbcd", Block.joinV Right 0 [ "a"; "bcd" ])
    Assert.Equal(" a \nbcd", Block.joinV Centre 0 [ "a"; "bcd" ])
    Assert.Equal("", Block.joinV Left 1 [])

[<Fact>]
let ``columns wrap each block to its width`` () =
    let r = Block.columns [ 5; 6 ] 2 [ "aaa bbb ccc"; "xx yy" ]
    Assert.Equal<string list>([ "aaa    xx yy"; "bbb"; "ccc" ], split r)

[<Fact>]
let ``columns keep ANSI and wide text within the column`` () =
    let r = Block.columns [ 4; 4 ] 1 [ red "ab cd"; "日本語" ]
    let ls = split r
    Assert.Equal(2, ls.Length)
    for l in ls do
        Assert.True(Width.display l <= 9)
    Assert.Equal<string list>([ "ab   日本"; "cd   語" ], ls |> List.map Width.stripAnsi)

[<Fact>]
let ``columns narrower than a word break it and extra blocks keep their width`` () =
    let r = Block.columns [ 2 ] 1 [ "abcd"; "zz" ]
    Assert.Equal<string list>([ "ab zz"; "cd" ], split r)

[<Fact>]
let ``titledRule places the title left centre right`` () =
    Assert.Equal("╭─ Hi ─────╮", Block.titledRule rule Left "Hi" 12)
    Assert.Equal("╭───── Hi ─╮", Block.titledRule rule Right "Hi" 12)
    Assert.Equal("╭─── Hi ───╮", Block.titledRule rule Centre "Hi" 12)

[<Fact>]
let ``titledRule without a title or with no room`` () =
    Assert.Equal("╭──────╮", Block.titledRule rule Left "" 8)
    Assert.Equal("╭────╮", Block.titledRule rule Left "Hello" 6)
    Assert.Equal("╭╮", Block.titledRule rule Left "x" 2)

[<Fact>]
let ``titledRule shortens a title longer than the width`` () =
    let r = Block.titledRule rule Left "A very long title" 12
    Assert.Equal(12, Width.display r)
    Assert.Contains("…", r)
    Assert.StartsWith("╭─ ", r)
    Assert.EndsWith(" ─╮", r)

[<Fact>]
let ``titledRule measures wide titles and emoji`` () =
    Assert.Equal(12, Width.display (Block.titledRule rule Centre "日本" 12))
    Assert.Equal(12, Width.display (Block.titledRule rule Left "🙂ok" 12))

[<Fact>]
let ``titledRuleWith paints the line and title separately`` () =
    let r = Block.titledRuleWith (fun s -> "<" + s + ">") (fun s -> "[" + s + "]") rule Left "T" 9
    Assert.Equal("<╭><─>< >[T]< ><───><╮>", r)
    Assert.Equal(9, Width.display (Width.stripAnsi (Block.titledRuleWith Paint.dim Paint.bold rule Left "T" 9)))

[<Fact>]
let ``titledRule works with an ASCII rule and a newline in the title`` () =
    let ascii = { Start = "+"; Fill = "-"; Join = "+"; End = "+" }
    Assert.Equal("+- a b ---+", Block.titledRule ascii Left "a\nb" 11)
