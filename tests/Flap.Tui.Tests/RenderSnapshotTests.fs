/// Frames and terminal output of scripted runs, pinned as snapshots (`snapshots/`). The `write` snapshots show
/// the escape sequences (`\e`) and carriage returns (`\r`) so a change in how the screen is updated shows up in
/// review.
module Flap.Tui.Tests.RenderSnapshotTests

open Xunit
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

let private altOptions = { ScreenSize = size 24 6; Mode = Mode.AlternateScreen }
let private inlineOptions = { ScreenSize = size 24 6; Mode = Mode.Inline }

let private counterScript = typed "++" @ [ send (press KeyCode.Left) ] @ typed "-p+" @ typed "q"

[<Fact>]
let ``counter frames`` () =
    let r = Scripted.run altOptions counter counterScript
    verify "tui/counter-frames.txt" (framesText r.Frames)

[<Fact>]
let ``counter in the alternate screen: terminal output`` () =
    let r = Scripted.run altOptions counter counterScript
    verify "tui/counter-alt-output.txt" (writes (r.Output @ [ r.Leave ]))

[<Fact>]
let ``counter inline: terminal output`` () =
    let r = Scripted.run inlineOptions counter counterScript
    verify "tui/counter-inline-output.txt" (writes (r.Output @ [ r.Leave ]))

let private fruit = [ "apple"; "apricot"; "banana"; "blueberry"; "cherry"; "date"; "elderberry"; "fig" ]

let private listScript =
    [ send (press KeyCode.Down); send (press KeyCode.Down); send (press KeyCode.PageDown) ]
    @ typed "an"
    @ [ send (press KeyCode.Backspace); send (press KeyCode.Backspace); send (press KeyCode.Enter) ]

[<Fact>]
let ``list frames`` () =
    let r = Scripted.run { altOptions with ScreenSize = size 24 5 } (listProgram fruit) listScript
    verify "tui/list-frames.txt" (framesText r.Frames)

[<Fact>]
let ``list in the alternate screen: terminal output`` () =
    let r = Scripted.run { altOptions with ScreenSize = size 24 5 } (listProgram fruit) listScript
    verify "tui/list-alt-output.txt" (writes (r.Output @ [ r.Leave ]))

[<Fact>]
let ``list inline: terminal output`` () =
    let r = Scripted.run { inlineOptions with ScreenSize = size 24 5 } (listProgram fruit) listScript
    verify "tui/list-inline-output.txt" (writes (r.Output @ [ r.Leave ]))

[<Fact>]
let ``a resize in the alternate screen`` () =
    let r =
        Scripted.run altOptions (listProgram fruit) [ send (Input.Event(Event.Resize(size 12 3))); send (press KeyCode.Down) ]

    verify "tui/resize-alt-output.txt" (writes (r.Output @ [ r.Leave ]))

[<Fact>]
let ``wide characters in a frame`` () =
    let program: Program<unit, unit> =
        { Init = fun _ -> (), Cmd.none
          Update = fun _ m -> m, Cmd.none
          View = fun _ () -> Frame.ofLines [ "日本語のテキスト"; "ab日本cd"; "emoji 👍🏽 ok"; "\u001b[31m赤い\u001b[0m文字" ]
          Subscribe = fun () -> [] }

    let narrow = Scripted.run { altOptions with ScreenSize = size 9 4 } program []
    // the frame the program returned is wider than the terminal; what is written is cut to 9 columns
    verify "tui/wide-frames.txt" (framesText narrow.Frames + "\n" + writes narrow.Output)
