module Flap.Tui.Tests.ScreenTests

open Xunit
open Flap.Tui
open Flap.Tui.Tests.ProgramHelpers

[<Fact>]
let ``the setup and hand back text for both modes`` () =
    let drawn = { Render.initial (size 10 3) with Shown = [| "a"; "b" |]; Row = 1 }

    let text =
        [ "alternate start", Screen.start Mode.AlternateScreen
          "alternate stop", Screen.stop Mode.AlternateScreen drawn
          "inline start", Screen.start Mode.Inline
          "inline stop", Screen.stop Mode.Inline drawn ]
        |> List.map (fun (name, t) -> name + ":\n" + visible t + "\n")
        |> String.concat "\n"

    verify "tui/screen-start-stop.txt" text

[<Fact>]
let ``stop turns paste off before handing the screen back`` () =
    let stop = Screen.stop Mode.AlternateScreen (Render.initial (size 10 3))
    Assert.True(stop.IndexOf "?2004l" < stop.IndexOf "?1049l")
