module Flap.Tui.Tests.DecoderMalformedTests

open Xunit
open Flap.Tui
open Flap.Tui.Tests.TestHelpers

// An unknown sequence is dropped, and the keys after it are still read.

[<Theory>]
[<InlineData("\u001b[999zj", "j")>] // well formed, unknown final
[<InlineData("\u001b[?1;2cj", "j")>] // device attributes reply
[<InlineData("\u001b[<0;10Mj", "j")>] // an SGR mouse report with two numbers
[<InlineData("\u001b[Ij", "j")>] // focus in
[<InlineData("\u001b[Oj", "j")>] // focus out
[<InlineData("\u001b[1;5:3Aj", "j")>] // sub-parameters
[<InlineData("\u001b[1 qj", "j")>] // intermediate byte
[<InlineData("\u001b[99~j", "j")>] // unknown tilde key
[<InlineData("\u001b[201~j", "j")>] // a paste end with no start
[<InlineData("\u001bOzj", "j")>] // unknown SS3
let ``an unknown sequence is dropped whole`` (input: string, expected: string) =
    Assert.Equal(expected, decodeText input)

[<Theory>]
[<InlineData("\u001b[1\nj", "Ctrl+j j")>] // a control byte breaks the sequence and is read as a key
[<InlineData("\u001b[\u001b[A", "Up")>] // a new ESC breaks it and starts the next
[<InlineData("\u001b[1;5\u001b[A", "Up")>]
[<InlineData("\u001bO\u001b[A", "Up")>]
[<InlineData("\u001b[1\rx", "Enter x")>]
[<InlineData("\u001b[[zj", "z j")>] // not a Linux console key (A to E): only ESC [ [ is dropped
let ``a malformed sequence is dropped up to the byte that broke it`` (input: string, expected: string) =
    Assert.Equal(expected, decodeText input)

[<Fact>]
let ``unknown sequences between known keys leave both`` () =
    Assert.Equal("Up Down", decodeText "\u001b[A\u001b[777z\u001b[B")

[<Fact>]
let ``a huge parameter does not overflow`` () =
    Assert.Equal("j", decodeText "\u001b[99999999999999999999;99999999999999999999zj")

[<Fact>]
let ``invalid UTF-8 bytes are dropped and the keys around them kept`` () =
    Assert.Equal("a b", showAll (decode (Array.concat [ bytes "a"; raw [ 0xFF ]; bytes "b" ])))
    Assert.Equal("a b", showAll (decode (Array.concat [ bytes "a"; raw [ 0x80 ]; bytes "b" ]))) // stray continuation
    Assert.Equal("a b", showAll (decode (Array.concat [ bytes "a"; raw [ 0xF5 ]; bytes "b" ]))) // never valid

[<Fact>]
let ``a UTF-8 lead followed by a non-continuation keeps the following key`` () =
    Assert.Equal("A", showAll (decode (raw [ 0xC3; 0x41 ])))
    Assert.Equal("A", showAll (decode (raw [ 0xE2; 0x82; 0x41 ])))
    Assert.Equal("A", showAll (decode (raw [ 0xF0; 0x9F; 0x41 ])))

[<Fact>]
let ``overlong forms, surrogates and values above U+10FFFF are rejected`` () =
    Assert.Empty(decode (raw [ 0xC0; 0x80 ])) // overlong NUL
    Assert.Empty(decode (raw [ 0xE0; 0x80; 0x80 ])) // overlong
    Assert.Empty(decode (raw [ 0xED; 0xA0; 0x80 ])) // U+D800, a surrogate
    Assert.Empty(decode (raw [ 0xF4; 0x90; 0x80; 0x80 ])) // U+110000

[<Fact>]
let ``ESC followed by an invalid byte is dropped`` () =
    Assert.Empty(decode (raw [ 0x1B; 0xFF ]))
    Assert.Equal("j", showAll (decode (Array.concat [ raw [ 0x1B; 0xFF ]; bytes "j" ])))

[<Fact>]
let ``the largest and smallest valid scalars decode`` () =
    Assert.Equal("\u007f".Length, 1)
    Assert.Equal("\u0080", decodeText "\u0080")
    Assert.Equal("￿", showAll (decode (raw [ 0xEF; 0xBF; 0xBF ])))
    Assert.Equal("\U0010FFFF", showAll (decode (raw [ 0xF4; 0x8F; 0xBF; 0xBF ])))
