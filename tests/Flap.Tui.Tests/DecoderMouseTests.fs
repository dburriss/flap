/// SGR mouse reports (`ESC [ < b ; x ; y M` or `m`): a table of what each button code means, positions, modifiers,
/// what is dropped, and mouse reports mixed with keys and paste.
module Flap.Tui.Tests.DecoderMouseTests

open Xunit
open Flap.Tui
open Flap.Tui.Tests.TestHelpers

let private sgr (b: int) (x: int) (y: int) (final: char) = sprintf "\u001b[<%d;%d;%d%c" b x y final

[<Theory>]
[<InlineData(0, 'M', "press-left@0,0")>]
[<InlineData(1, 'M', "press-middle@0,0")>]
[<InlineData(2, 'M', "press-right@0,0")>]
[<InlineData(0, 'm', "release-left@0,0")>]
[<InlineData(1, 'm', "release-middle@0,0")>]
[<InlineData(2, 'm', "release-right@0,0")>]
[<InlineData(64, 'M', "wheel-up@0,0")>]
[<InlineData(65, 'M', "wheel-down@0,0")>]
[<InlineData(66, 'M', "wheel-left@0,0")>]
[<InlineData(67, 'M', "wheel-right@0,0")>]
[<InlineData(70, 'M', "Shift+wheel-left@0,0")>]
[<InlineData(4, 'M', "Shift+press-left@0,0")>]
[<InlineData(8, 'M', "Alt+press-left@0,0")>]
[<InlineData(16, 'M', "Ctrl+press-left@0,0")>]
[<InlineData(28, 'M', "Ctrl+Alt+Shift+press-left@0,0")>]
[<InlineData(18, 'm', "Ctrl+release-right@0,0")>]
[<InlineData(80, 'M', "Ctrl+wheel-up@0,0")>]
[<InlineData(69, 'M', "Shift+wheel-down@0,0")>]
let ``a button code is an action and modifiers`` (code: int, final: char, expected: string) =
    // position 1;1 in the report is the top-left cell, 0,0 here
    Assert.Equal(expected, decodeText (sgr code 1 1 final))

[<Fact>]
let ``positions are zero-based, and large ones are kept`` () =
    Assert.Equal("press-left@9,4", decodeText (sgr 0 10 5 'M'))
    Assert.Equal("press-left@222,299", decodeText (sgr 0 223 300 'M')) // past what X10 could say
    Assert.Equal("press-left@9998,99998", decodeText (sgr 0 9999 99999 'M'))

[<Theory>]
[<InlineData(32)>] // motion with the left button down
[<InlineData(35)>] // motion, no button
[<InlineData(3)>] // no button
[<InlineData(128)>] // an unknown bit
let ``motion and unknown codes are dropped whole`` (code: int) =
    Assert.Equal("j", decodeText (sgr code 5 5 'M' + "j"))

[<Fact>]
let ``a wheel release is dropped`` () =
    Assert.Equal("j", decodeText (sgr 64 5 5 'm' + "j"))
    Assert.Equal("j", decodeText (sgr 66 5 5 'm' + "j"))

[<Theory>]
[<InlineData("\u001b[<0;10Mj")>] // two numbers
[<InlineData("\u001b[<0;10;5;7Mj")>] // four
[<InlineData("\u001b[<0;0;5Mj")>] // column 0 does not exist
[<InlineData("\u001b[<0;5;0Mj")>]
[<InlineData("\u001b[<0;;5Mj")>] // empty field
[<InlineData("\u001b[<Mj")>]
[<InlineData("\u001b[<0;100000;5Mj")>] // at the clamp: not a real position
[<InlineData("\u001b[<0;99999999999999;5Mj")>]
[<InlineData("\u001b[<0;5;5Xj")>] // another final
[<InlineData("\u001b[<0;5:1;5Mj")>] // sub-parameter
[<InlineData("\u001b[<0;5;5 Mj")>] // intermediate byte
[<InlineData("\u001b[1<0;5;5Mj")>] // `<` not first
let ``a malformed or out of range report is dropped and the next key is read`` (input: string) =
    Assert.Equal("j", decodeText input)

[<Fact>]
let ``a malformed report that ends at a control byte keeps the byte`` () =
    Assert.Equal("Enter j", decodeText "\u001b[<0;5\rj")
    Assert.Equal("Up", decodeText "\u001b[<0;5\u001b[A")

[<Fact>]
let ``reports are mixed with keys and with each other`` () =
    Assert.Equal(
        "a press-left@1,1 b wheel-down@3,3 release-left@1,1 Up",
        decodeText ("a" + sgr 0 2 2 'M' + "b" + sgr 65 4 4 'M' + sgr 0 2 2 'm' + "\u001b[A")
    )

[<Fact>]
let ``a report inside a paste is paste text`` () =
    let r = sgr 0 2 2 'M'
    Assert.Equal("paste[x" + r + "y] press-left@1,1", decodeText ("\u001b[200~x" + r + "y\u001b[201~" + r))

[<Fact>]
let ``a report cut short is held, then finished, or dropped by the timeout`` () =
    let r = bytes (sgr 0 12 7 'M')

    for cut in 1 .. r.Length - 1 do
        let events, decoder = feedChunks [ r.[.. cut - 1] ]
        Assert.Empty events
        // the rest arrives
        let _, finished = Decoder.step (DecoderInput.Bytes r.[cut ..]) decoder
        Assert.Equal("press-left@11,6", showAll finished)
        // or it never does: the timeout drops it, and nothing leaks as keys (ESC and ESC [ alone are Alt keys)
        if cut > 2 then
            Assert.Empty(fst (timeout decoder))

[<Fact>]
let ``byte by byte equals one read for reports`` () =
    let text =
        "j" + sgr 0 5 6 'M' + sgr 0 5 6 'm' + sgr 80 300 200 'M' + "é" + sgr 65 1 1 'M' + "\u001b[200~" + sgr 0 1 1 'M' + "\u001b[201~" + sgr 2 9 9 'M' + sgr 32 1 1 'M' + "k"

    let one = decodeText text
    let events, _ = feedChunks (byByte (bytes text))
    Assert.Equal(one, showAll events)
    Assert.Contains("Ctrl+wheel-up@299,199", one)
