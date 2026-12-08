module Flap.Tui.Tests.KeyPressTests

open Xunit
open Flap.Console
open Flap.Tui

let allKeys: Key list =
    [ Key.Character 'a'
      Key.Character ' '
      Key.Character 'é'
      Key.Enter
      Key.Escape
      Key.Backspace
      Key.Delete
      Key.Tab
      Key.Up
      Key.Down
      Key.Left
      Key.Right
      Key.Home
      Key.End
      Key.PageUp
      Key.PageDown
      Key.Ctrl 'c'
      Key.Ctrl 'a' ]

[<Fact>]
let ``every Flap.Console key survives a round trip`` () =
    for key in allKeys do
        Assert.Equal(Some key, KeyPress.toKey (KeyPress.ofKey key))

[<Fact>]
let ``ofKey gives the plain key press`` () =
    Assert.Equal(KeyPress.plain KeyCode.Up, KeyPress.ofKey Key.Up)
    Assert.Equal(KeyPress.ofChar "x", KeyPress.ofKey (Key.Character 'x'))
    Assert.Equal(KeyPress.withCtrl (KeyPress.ofChar "c"), KeyPress.ofKey (Key.Ctrl 'c'))

[<Fact>]
let ``toKey is None for what Key cannot say`` () =
    let none (press: KeyPress) = Assert.Equal(None, KeyPress.toKey press)

    none (KeyPress.withCtrl (KeyPress.plain KeyCode.Right)) // Ctrl+Right
    none (KeyPress.withAlt (KeyPress.ofChar "x")) // Alt+x
    none (KeyPress.withShift (KeyPress.plain KeyCode.Tab)) // Shift+Tab
    none (KeyPress.withCtrl (KeyPress.ofChar "A")) // Ctrl with an upper case letter
    none (KeyPress.withCtrl (KeyPress.ofChar "1"))
    none (KeyPress.plain KeyCode.Insert)
    none (KeyPress.plain (KeyCode.F 5))
    none (KeyPress.ofChar "😀") // outside the Basic Multilingual Plane
