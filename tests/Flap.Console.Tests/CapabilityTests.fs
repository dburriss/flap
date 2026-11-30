module Flap.Console.Tests.CapabilityTests

open Xunit
open Flap.Console

[<Theory>]
// isTty, NO_COLOR, TERM, expected
[<InlineData(true, null, "xterm-256color", true)>]
[<InlineData(true, null, null, true)>]
[<InlineData(false, null, "xterm-256color", false)>]
[<InlineData(false, null, null, false)>]
[<InlineData(true, "1", "xterm-256color", false)>]
[<InlineData(true, "anything", null, false)>]
[<InlineData(true, "", "xterm-256color", true)>]
[<InlineData(false, "1", null, false)>]
[<InlineData(true, null, "dumb", false)>]
[<InlineData(true, "1", "dumb", false)>]
[<InlineData(false, null, "dumb", false)>]
let ``supportsColour matrix`` (isTty: bool, noColor: string, term: string, expected: bool) =
    let opt (s: string) = if isNull s then None else Some s
    Assert.Equal(expected, Capability.supportsColour isTty (opt noColor) (opt term))

[<Fact>]
let ``plain output when colour is disabled`` () =
    let enabled = Capability.supportsColour false None (Some "xterm")
    Assert.Equal("done", Style.renderIf enabled (Style.empty |> Style.fg Green) "done")

[<Theory>]
// isTty, TERM, expected
[<InlineData(true, "xterm-256color", true)>]
[<InlineData(true, null, true)>]
[<InlineData(false, "xterm-256color", false)>]
[<InlineData(false, null, false)>]
[<InlineData(true, "dumb", false)>]
[<InlineData(false, "dumb", false)>]
let ``supportsAnimation matrix`` (isTty: bool, term: string, expected: bool) =
    let opt (s: string) = if isNull s then None else Some s
    Assert.Equal(expected, Capability.supportsAnimation isTty (opt term))
