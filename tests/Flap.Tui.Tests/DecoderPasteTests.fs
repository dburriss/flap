module Flap.Tui.Tests.DecoderPasteTests

open Xunit
open Flap.Tui
open Flap.Tui.Tests.TestHelpers

[<Theory>]
[<InlineData("\u001b[200~hello\u001b[201~", "paste[hello]")>]
[<InlineData("\u001b[200~\u001b[201~", "paste[]")>]
[<InlineData("\u001b[200~a\nb\tc\u001b[201~", "paste[a\nb\tc]")>]
[<InlineData("\u001b[200~日本😀\u001b[201~", "paste[日本😀]")>]
[<InlineData("\u001b[200~x\u001b[A y\u001b[201~", "paste[x\u001b[A y]")>] // escapes inside are text
[<InlineData("\u001b[200~a\u001b[20x\u001b[201~", "paste[a\u001b[20x]")>] // a near miss of the end marker
[<InlineData("\u001b[200~x\u001b[201~j", "paste[x] j")>]
[<InlineData("j\u001b[200~x\u001b[201~", "j paste[x]")>]
[<InlineData("\u001b[200~a\u001b[201~\u001b[200~b\u001b[201~", "paste[a] paste[b]")>]
let ``a bracketed paste is one event`` (input: string, expected: string) =
    Assert.Equal(expected, decodeText input)

[<Fact>]
let ``a paste split across many reads is still one event`` () =
    let input = bytes "\u001b[200~日本語 text\u001b[201~"

    for size in [ 1; 2; 3; 5; 7 ] do
        let chunks = input |> Array.chunkBySize size |> List.ofArray
        Assert.Equal("paste[日本語 text]", showAll (feedChunks chunks |> fst))

[<Fact>]
let ``an unterminated paste waits for its end marker`` () =
    let events, decoder = feedChunks [ bytes "\u001b[200~abc" ]
    Assert.Empty events
    Assert.False(Decoder.isPending decoder) // no escape timeout is needed inside a paste

    let events, decoder = timeout decoder
    Assert.Empty events

    let _, more = Decoder.step (DecoderInput.Bytes(bytes "def\u001b[201~")) decoder
    Assert.Equal("paste[abcdef]", showAll more)

[<Fact>]
let ``invalid UTF-8 in a paste becomes U+FFFD`` () =
    let input = Array.concat [ bytes "\u001b[200~a"; raw [ 0xFF ]; bytes "b"; raw [ 0xE2; 0x82 ]; bytes "\u001b[201~" ]
    Assert.Equal("paste[a�b��]", showAll (decode input))
