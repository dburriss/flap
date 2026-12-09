module Flap.Tui.Tests.TestingTests

open Xunit
open Flap.Tui
open Flap.Tui.Testing

let private esc = "\u001b"
let private frame (lines: string list) = Frame.ofLines lines

[<Fact>]
let ``text and lines drop the styles`` () =
    let f = frame [ esc + "[1mbold" + esc + "[0m plain"; "next" ]
    Assert.Equal<string list>([ "bold plain"; "next" ], lines f)
    Assert.Equal("bold plain\nnext", text f)

[<Fact>]
let ``frameText keeps the line edges, the styles and the cursor`` () =
    let f = frame [ "ab "; esc + "[1mc" + esc + "[0m" ] |> Frame.withCursor 1 2
    Assert.Equal("|ab |\n|" + esc + "[1mc" + esc + "[0m|\ncursor 1,2", frameText f)
    Assert.EndsWith("no cursor", frameText (frame [ "x" ]))

[<Fact>]
let ``find gives the column and row of the first appearance`` () =
    let f = frame [ "one two"; "  two three"; "two" ]
    Assert.Equal(Some(4, 0), find "two" f)
    Assert.Equal(Some(6, 1), find "three" f)
    Assert.Equal(Some(0, 0), find "one" f)

[<Fact>]
let ``find is None when the text is not there or empty`` () =
    let f = frame [ "one two" ]
    Assert.Equal(None, find "three" f)
    Assert.Equal(None, find "" f)
    Assert.Equal(None, find "x" (frame []))

[<Fact>]
let ``find counts wide characters as two columns`` () =
    // each of the first three is 2 columns wide, the ✔ before `ok` is 1
    let f = frame [ "日本語 abc"; "é✔ ok" ]
    Assert.Equal(Some(7, 0), find "abc" f)
    Assert.Equal(Some(3, 1), find "ok" f)

[<Fact>]
let ``find looks at what is shown, not at the escape sequences`` () =
    let styled = esc + "[38;2;255;0;0m" + "red" + esc + "[0m" + " and " + esc + "[1mbold" + esc + "[0m"
    let f = frame [ styled ]
    Assert.Equal(Some(0, 0), find "red" f)
    Assert.Equal(Some(8, 0), find "bold" f)
    Assert.Equal(Some(0, 0), find "red and bold" f)
    Assert.Equal(None, find "[1m" f)

[<Fact>]
let ``find is ordinal: it does not fold case`` () =
    Assert.Equal(None, find "TWO" (frame [ "one two" ]))

[<Fact>]
let ``the input builders give the inputs the decoder would`` () =
    Assert.Equal<Input<unit>>(Input.Event(Event.Key(KeyPress.ofChar "q")), key "q")
    Assert.Equal<Input<unit>>(Input.Event(Event.Key(KeyPress.plain KeyCode.Tab)), press KeyCode.Tab)
    Assert.Equal<Input<unit> list>([ key "a"; key "é"; key "1" ], typed "aé1")
    Assert.Equal<Input<unit>>(Input.Event(Event.Mouse(MouseEvent.press MouseButton.Left 3 2)), click 3 2)
    Assert.Equal<Input<unit>>(Input.Event(Event.Mouse(MouseEvent.wheel MouseAction.WheelDown 3 2)), wheelDown 3 2)
    Assert.Equal<Input<unit>>(Input.Event(Event.Mouse(MouseEvent.wheel MouseAction.WheelUp 3 2)), wheelUp 3 2)

[<Fact>]
let ``clickOn clicks where find says`` () =
    let f = frame [ "日本 [Logs] Services" ]
    Assert.Equal<Input<unit>>(click 12 0, clickOn "Services" f)

[<Fact>]
let ``clickOn says what it looked at when the text is missing`` () =
    let ex = Assert.Throws<exn>(fun () -> clickOn "nope" (frame [ "one"; "two" ]) |> ignore)
    Assert.Contains("no \"nope\" in the frame", ex.Message)
    Assert.Contains("one\ntwo", ex.Message)
