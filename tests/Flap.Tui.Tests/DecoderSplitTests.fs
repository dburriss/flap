module Flap.Tui.Tests.DecoderSplitTests

open Xunit
open Flap.Tui
open Flap.Tui.Tests.TestHelpers

// The same bytes must decode to the same events however the reads cut them.

let corpus: string list =
    [ "jjj"
      "héllo wörld"
      "日本語😀"
      "\u001b[A\u001b[1;5C\u001b[3~\u001b[24~\u001bOP\u001b[Z"
      "a\u001bxb\u001b\r"
      "\u001b[200~hello\u001b[201~"
      "j\u001b[200~日本\nline\u001b[A two\u001b[201~k"
      "\u001b[200~\u001b[201~"
      "\u001b[200~a\u001b[20x\u001b[201~"
      "\u001b[999zj\u001b[?1;2c\u001b[<0;10;5Mk"
      "\u001b[1\nj\u001b[\u001b[A"
      "\u001b\u001b[A\u001b\u001bOB"
      "\u001b[[A\u001bOz\u001b[201~x" ]

let private oneRead (input: byte[]) =
    let events, decoder = feedChunks [ input ]
    showAll events, Decoder.isPending decoder, showAll (timeout decoder |> fst)

[<Fact>]
let ``feeding byte by byte gives the same events as one read`` () =
    for text in corpus do
        let input = bytes text
        let events, decoder = feedChunks (byByte input)
        Assert.Equal(oneRead input, (showAll events, Decoder.isPending decoder, showAll (timeout decoder |> fst)))

[<Fact>]
let ``every two-way split gives the same events as one read`` () =
    for text in corpus do
        let input = bytes text

        for cut in 0 .. input.Length do
            let chunks = [ input.[.. cut - 1]; input.[cut ..] ]
            let events, decoder = feedChunks chunks

            Assert.True(
                oneRead input = (showAll events, Decoder.isPending decoder, showAll (timeout decoder |> fst)),
                "cut at " + string cut + " of " + text.Replace("\u001b", "ESC")
            )

[<Theory>]
[<InlineData("é")>] // 2 bytes
[<InlineData("日")>] // 3 bytes
[<InlineData("😀")>] // 4 bytes
let ``a UTF-8 character split across reads arrives once, when complete`` (text: string) =
    let input = bytes text

    for cut in 1 .. input.Length - 1 do
        let first, decoder = feedChunks [ input.[.. cut - 1] ]
        Assert.Empty first
        Assert.True(Decoder.isPending decoder)

        let decoder, next = Decoder.step (DecoderInput.Bytes input.[cut ..]) decoder
        Assert.Equal<string>(text, showAll next)
        Assert.False(Decoder.isPending decoder)

[<Fact>]
let ``bytes after a split character are not lost`` () =
    let input = bytes "a日b"
    let events, _ = feedChunks [ input.[.. 2]; input.[3 ..] ]
    Assert.Equal("a 日 b", showAll events)
