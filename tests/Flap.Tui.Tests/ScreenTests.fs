module Flap.Tui.Tests.ScreenTests

open Xunit
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

[<Fact>]
let ``the setup and hand back text for both modes`` () =
    let drawn = { Render.initial (size 10 3) with Shown = [| "a"; "b" |]; Row = 1 }

    let text =
        [ "alternate start", Screen.start Mode.AlternateScreen MouseMode.Off
          "alternate stop", Screen.stop Mode.AlternateScreen MouseMode.Off drawn
          "inline start", Screen.start Mode.Inline MouseMode.Off
          "inline stop", Screen.stop Mode.Inline MouseMode.Off drawn ]
        |> List.map (fun (name, t) -> name + ":\n" + visible t + "\n")
        |> String.concat "\n"

    verify "tui/screen-start-stop.txt" text

[<Fact>]
let ``stop turns paste off before handing the screen back`` () =
    let stop = Screen.stop Mode.AlternateScreen MouseMode.Off (Render.initial (size 10 3))
    Assert.True(stop.IndexOf "?2004l" < stop.IndexOf "?1049l")

[<Fact>]
let ``mouse on and off are written only when asked for, in the alternate screen`` () =
    let state = Render.initial (size 10 3)
    let on = Screen.start Mode.AlternateScreen MouseMode.Buttons
    let off = Screen.stop Mode.AlternateScreen MouseMode.Buttons state
    Assert.EndsWith("\u001b[?1000h\u001b[?1006h", on)
    Assert.StartsWith("\u001b[?1006l\u001b[?1000l", off)
    // off before the screen is handed back
    Assert.True(off.IndexOf "?1000l" < off.IndexOf "?1049l")
    Assert.DoesNotContain("?100", Screen.start Mode.AlternateScreen MouseMode.Off)
    Assert.DoesNotContain("?100", Screen.stop Mode.AlternateScreen MouseMode.Off state)
    // inline: ignored, nothing is enabled and so nothing needs undoing
    Assert.DoesNotContain("?100", Screen.start Mode.Inline MouseMode.Buttons)
    Assert.DoesNotContain("?100", Screen.stop Mode.Inline MouseMode.Buttons state)
