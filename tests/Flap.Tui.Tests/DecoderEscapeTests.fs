module Flap.Tui.Tests.DecoderEscapeTests

open Xunit
open Flap.Tui
open Flap.Tui.Tests.TestHelpers

[<Fact>]
let ``a lone ESC is held until the timeout, then it is Escape`` () =
    let events, decoder = feedChunks [ raw [ 0x1B ] ]
    Assert.Empty events
    Assert.True(Decoder.isPending decoder)

    let events, decoder = timeout decoder
    Assert.Equal("Escape", showAll events)
    Assert.False(Decoder.isPending decoder)

[<Fact>]
let ``ESC followed by a key before the timeout is Alt with the key`` () =
    let _, decoder = feedChunks [ raw [ 0x1B ] ]
    let next, events = Decoder.step (DecoderInput.Bytes(bytes "j")) decoder
    Assert.Equal("Alt+j", showAll events)
    Assert.False(Decoder.isPending next)

[<Fact>]
let ``ESC followed by the rest of a sequence in a later read is that sequence`` () =
    let _, decoder = feedChunks [ raw [ 0x1B ] ]
    let _, events = Decoder.step (DecoderInput.Bytes(bytes "[A")) decoder
    Assert.Equal("Up", showAll events)

[<Fact>]
let ``a timeout with nothing buffered does nothing`` () =
    let events, decoder = timeout Decoder.initial
    Assert.Empty events
    Assert.Equal(Decoder.initial, decoder)

[<Fact>]
let ``two ESC in a row are two Escapes, the first at once`` () =
    let events, decoder = feedChunks [ raw [ 0x1B; 0x1B ] ]
    Assert.Equal("Escape", showAll events)
    Assert.True(Decoder.isPending decoder)
    Assert.Equal("Escape", showAll (timeout decoder |> fst))

[<Fact>]
let ``a key press after a settled Escape is read normally`` () =
    let _, decoder = feedChunks [ raw [ 0x1B ] ]
    let _, decoder = timeout decoder
    let _, events = Decoder.step (DecoderInput.Bytes(bytes "j")) decoder
    Assert.Equal("j", showAll events)

[<Theory>]
[<InlineData("\u001b[", "Alt+[")>]
[<InlineData("\u001bO", "Alt+O")>]
let ``ESC [ and ESC O at the timeout are Alt keys`` (input: string, expected: string) =
    let _, decoder = feedChunks [ bytes input ]
    Assert.True(Decoder.isPending decoder)
    Assert.Equal(expected, showAll (timeout decoder |> fst))

[<Theory>]
[<InlineData("\u001b[1;")>]
[<InlineData("\u001b[1;5")>]
[<InlineData("\u001bO5")>]
[<InlineData("\u001b[[")>]
let ``a cut-off sequence is dropped at the timeout`` (input: string) =
    let events, decoder = feedChunks [ bytes input ]
    Assert.Empty events
    Assert.True(Decoder.isPending decoder)

    let events, decoder = timeout decoder
    Assert.Empty events
    Assert.False(Decoder.isPending decoder)

[<Fact>]
let ``a cut-off UTF-8 character is dropped at the timeout`` () =
    let events, decoder = feedChunks [ raw [ 0xE2; 0x82 ] ]
    Assert.Empty events
    Assert.True(Decoder.isPending decoder)

    let events, decoder = timeout decoder
    Assert.Empty events
    Assert.False(Decoder.isPending decoder)

[<Fact>]
let ``complete keys before a held ESC come out at once`` () =
    let events, decoder = feedChunks [ bytes "ab\u001b" ]
    Assert.Equal("a b", showAll events)
    Assert.True(Decoder.isPending decoder)
