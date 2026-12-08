module Flap.Tui.Tests.DecoderTests

open Xunit
open Flap.Tui.Tests.TestHelpers

// Each row: the bytes (as text) and the events they decode to.

[<Theory>]
[<InlineData("j", "j")>]
[<InlineData("J", "J")>]
[<InlineData(" ", "Space")>]
[<InlineData("é", "é")>]
[<InlineData("日", "日")>]
[<InlineData("😀", "😀")>]
[<InlineData("\r", "Enter")>]
[<InlineData("\t", "Tab")>]
[<InlineData("\u007f", "Backspace")>]
[<InlineData("\b", "Backspace")>]
[<InlineData("\u0003", "Ctrl+c")>]
[<InlineData("\u0001", "Ctrl+a")>]
[<InlineData("\u001a", "Ctrl+z")>]
[<InlineData("\n", "Ctrl+j")>]
[<InlineData("\u0000", "Ctrl+Space")>]
[<InlineData("\u001d", "Ctrl+]")>]
let ``a single character or control byte`` (input: string, expected: string) =
    Assert.Equal(expected, decodeText input)

[<Theory>]
[<InlineData("jjj", "j j j")>]
[<InlineData("a\u001b[Ab", "a Up b")>]
[<InlineData("\u001b[A\u001b[B\u001b[C\u001b[D", "Up Down Right Left")>]
[<InlineData("héj", "h é j")>]
[<InlineData("\u001bOA\u001bOB", "Up Down")>]
[<InlineData("\u001b\u001b[A", "Escape Up")>]
[<InlineData("\r\r", "Enter Enter")>]
let ``several keys in one read`` (input: string, expected: string) =
    Assert.Equal(expected, decodeText input)

[<Theory>]
[<InlineData("\u001b[A", "Up")>]
[<InlineData("\u001b[B", "Down")>]
[<InlineData("\u001b[C", "Right")>]
[<InlineData("\u001b[D", "Left")>]
[<InlineData("\u001bOA", "Up")>]
[<InlineData("\u001bOB", "Down")>]
[<InlineData("\u001bOC", "Right")>]
[<InlineData("\u001bOD", "Left")>]
[<InlineData("\u001b[Z", "Shift+Tab")>]
let ``arrows and Shift+Tab, in CSI and SS3 form`` (input: string, expected: string) =
    Assert.Equal(expected, decodeText input)

[<Theory>]
[<InlineData("\u001b[1;5C", "Ctrl+Right")>]
[<InlineData("\u001b[1;5D", "Ctrl+Left")>]
[<InlineData("\u001b[1;2A", "Shift+Up")>]
[<InlineData("\u001b[1;3D", "Alt+Left")>]
[<InlineData("\u001b[1;4B", "Alt+Shift+Down")>]
[<InlineData("\u001b[1;6C", "Ctrl+Shift+Right")>]
[<InlineData("\u001b[1;7A", "Ctrl+Alt+Up")>]
[<InlineData("\u001b[1;8A", "Ctrl+Alt+Shift+Up")>]
[<InlineData("\u001b[1;9C", "Alt+Right")>] // Meta counts as Alt
[<InlineData("\u001b[1;5H", "Ctrl+Home")>]
[<InlineData("\u001b[1;2F", "Shift+End")>]
[<InlineData("\u001b[3;5~", "Ctrl+Delete")>]
[<InlineData("\u001b[5;2~", "Shift+PageUp")>]
[<InlineData("\u001b[1;1C", "Right")>] // modifier 1 is none
let ``modifiers in the xterm parameter`` (input: string, expected: string) =
    Assert.Equal(expected, decodeText input)

[<Theory>]
[<InlineData("\u001b[H", "Home")>]
[<InlineData("\u001b[F", "End")>]
[<InlineData("\u001bOH", "Home")>]
[<InlineData("\u001bOF", "End")>]
[<InlineData("\u001b[1~", "Home")>]
[<InlineData("\u001b[4~", "End")>]
[<InlineData("\u001b[7~", "Home")>] // rxvt
[<InlineData("\u001b[8~", "End")>] // rxvt
[<InlineData("\u001b[2~", "Insert")>]
[<InlineData("\u001b[3~", "Delete")>]
[<InlineData("\u001b[5~", "PageUp")>]
[<InlineData("\u001b[6~", "PageDown")>]
let ``Home, End, Insert, Delete, PageUp and PageDown variants`` (input: string, expected: string) =
    Assert.Equal(expected, decodeText input)

[<Theory>]
[<InlineData("\u001bOP", "F1")>]
[<InlineData("\u001bOQ", "F2")>]
[<InlineData("\u001bOR", "F3")>]
[<InlineData("\u001bOS", "F4")>]
[<InlineData("\u001b[11~", "F1")>]
[<InlineData("\u001b[12~", "F2")>]
[<InlineData("\u001b[13~", "F3")>]
[<InlineData("\u001b[14~", "F4")>]
[<InlineData("\u001b[15~", "F5")>]
[<InlineData("\u001b[17~", "F6")>]
[<InlineData("\u001b[18~", "F7")>]
[<InlineData("\u001b[19~", "F8")>]
[<InlineData("\u001b[20~", "F9")>]
[<InlineData("\u001b[21~", "F10")>]
[<InlineData("\u001b[23~", "F11")>]
[<InlineData("\u001b[24~", "F12")>]
[<InlineData("\u001b[[A", "F1")>] // Linux console
[<InlineData("\u001b[[E", "F5")>]
[<InlineData("\u001b[1;2P", "Shift+F1")>]
[<InlineData("\u001b[1;5S", "Ctrl+F4")>]
[<InlineData("\u001b[15;5~", "Ctrl+F5")>]
[<InlineData("\u001b[24;2~", "Shift+F12")>]
[<InlineData("\u001bO5P", "Ctrl+F1")>]
[<InlineData("\u001bO2Q", "Shift+F2")>]
let ``function keys F1 to F12`` (input: string, expected: string) =
    Assert.Equal(expected, decodeText input)

[<Theory>]
[<InlineData("\u001bx", "Alt+x")>]
[<InlineData("\u001bX", "Alt+X")>]
[<InlineData("\u001b ", "Alt+Space")>]
[<InlineData("\u001b\u007f", "Alt+Backspace")>]
[<InlineData("\u001b\r", "Alt+Enter")>]
[<InlineData("\u001bé", "Alt+é")>]
[<InlineData("\u001b\u0001", "Ctrl+Alt+a")>]
let ``Alt is ESC and a key`` (input: string, expected: string) =
    Assert.Equal(expected, decodeText input)

[<Theory>]
[<InlineData("\u001bOM", "Enter")>]
[<InlineData("\u001bOp", "0")>]
[<InlineData("\u001bOy", "9")>]
[<InlineData("\u001bOk", "+")>]
[<InlineData("\u001bOj", "*")>]
let ``the numeric keypad in application mode`` (input: string, expected: string) =
    Assert.Equal(expected, decodeText input)
