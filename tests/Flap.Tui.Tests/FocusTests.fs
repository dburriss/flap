/// `Focus`: the ring helpers (next, previous, keep, move on Tab and Shift+Tab, shortcuts and text input).
module Flap.Tui.Tests.FocusTests

open Xunit
open Flap.Tui

let private ring = [ "filter"; "bar"; "table" ]

[<Fact>]
let ``next and previous wrap round`` () =
    Assert.Equal(Some "bar", Focus.next ring "filter")
    Assert.Equal(Some "filter", Focus.next ring "table")
    Assert.Equal(Some "table", Focus.previous ring "filter")
    Assert.Equal(Some "filter", Focus.previous ring "bar")

[<Fact>]
let ``a focus that is not in the ring goes to the first on next and the last on previous`` () =
    Assert.Equal(Some "filter", Focus.next ring "gone")
    Assert.Equal(Some "table", Focus.previous ring "gone")

[<Fact>]
let ``an empty ring has no next or previous`` () =
    Assert.Equal(None, Focus.next [] "a")
    Assert.Equal(None, Focus.previous [] "a")

[<Fact>]
let ``a ring of one stays on it`` () = Assert.Equal(Some "a", Focus.next [ "a" ] "a")

[<Fact>]
let ``keep holds a focus that is still in the ring and replaces one that is not`` () =
    Assert.Equal("bar", Focus.keep ring "filter" "bar")
    Assert.Equal("filter", Focus.keep ring "filter" "levels")

[<Fact>]
let ``Tab moves forward and Shift+Tab back, other keys are not moves`` () =
    let tab = KeyPress.plain KeyCode.Tab
    Assert.Equal(Some "table", Focus.move ring "bar" tab)
    Assert.Equal(Some "filter", Focus.move ring "bar" (KeyPress.withShift tab))
    Assert.Equal(None, Focus.move ring "bar" (KeyPress.withCtrl tab))
    Assert.Equal(None, Focus.move ring "bar" (KeyPress.plain KeyCode.Down))
    Assert.Equal(None, Focus.move ring "bar" (KeyPress.ofChar "q"))

[<Fact>]
let ``a text input keeps the characters but not Tab, arrows or chords from the shortcuts`` () =
    Assert.False(Focus.isShortcut true (KeyPress.ofChar "q"))
    Assert.False(Focus.isShortcut true (KeyPress.ofChar "Q"))
    Assert.True(Focus.isShortcut false (KeyPress.ofChar "q"))
    Assert.True(Focus.isShortcut true (KeyPress.plain KeyCode.Tab))
    Assert.True(Focus.isShortcut true (KeyPress.plain KeyCode.Down))
    Assert.True(Focus.isShortcut true (KeyPress.withCtrl (KeyPress.ofChar "c")))
