module Flap.Console.Tests.InputTests

open Xunit
open Flap.Console

[<Fact>]
let ``scripted input hands out keys in order then ends`` () =
    let input = TerminalInput.scripted true [ Key.Up; Key.Enter ] []
    Assert.Equal(Some Key.Up, input.ReadKey())
    Assert.Equal(Some Key.Enter, input.ReadKey())
    Assert.Equal(None, input.ReadKey())

[<Fact>]
let ``scripted input hands out lines in order then ends`` () =
    let input = TerminalInput.scripted false [] [ "a"; "b" ]
    Assert.False input.IsInputTty
    Assert.Equal(Some "a", input.ReadLine())
    Assert.Equal(Some "b", input.ReadLine())
    Assert.Equal(None, input.ReadLine())

[<Fact>]
let ``typeText is one character key per character`` () =
    Assert.Equal<Key list>([ Key.Character 'h'; Key.Character 'i' ], TerminalInput.typeText "hi")

[<Fact>]
let ``scripted keys and lines are independent`` () =
    let input = TerminalInput.scripted true [ Key.Tab ] [ "x" ]
    Assert.Equal(Some "x", input.ReadLine())
    Assert.Equal(Some Key.Tab, input.ReadKey())

[<Fact>]
let ``a Terminal literal still infers next to TerminalInput`` () =
    // Field names differ, so neither record literal needs a type annotation.
    let term =
        { Write = ignore
          Width = fun () -> 80
          Height = fun () -> 24
          OnResize = Terminal.noResize
          IsTty = true
          SupportsColour = false
          ColourLevel = NoColour
          Links = false
          Glyphs = GlyphSet.Unicode
          Theme = Theme.plain }

    let input = { IsInputTty = true; ReadKey = (fun () -> None); ReadLine = (fun () -> None) }
    Assert.True(term.IsTty && input.IsInputTty)

[<Fact>]
let ``the real input is a terminal only when stdin is one`` () =
    // Under the test runner stdin is normally redirected; either way the two agree.
    let real = TerminalInput.system ()
    Assert.True(not real.IsInputTty || Terminal.isInputTty ())
