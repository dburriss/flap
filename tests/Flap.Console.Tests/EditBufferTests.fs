module Flap.Console.Tests.EditBufferTests

open Xunit
open Flap.Console

let private at text cursor : EditBuffer = { Text = text; Cursor = cursor }
let private same (text: string, cursor: int) (b: EditBuffer) = Assert.Equal((text, cursor), (b.Text, b.Cursor))

// A family emoji (ZWJ sequence), a flag, "e" + combining acute, a CJK character, a plain emoji.
let private family = "\U0001F468‍\U0001F469‍\U0001F467"
let private flag = "\U0001F1F3\U0001F1F1"
let private eAcute = "é"
let private cjk = "世"

// ---- construct -----------------------------------------------------------------------------------------

[<Fact>]
let ``ofText puts the cursor at the end in graphemes`` () =
    let b = EditBuffer.ofText ("a" + family + eAcute)
    Assert.Equal(3, b.Cursor)
    Assert.Equal(3, EditBuffer.length b)

[<Fact>]
let ``clear and empty are empty`` () =
    same ("", 0) EditBuffer.empty
    same ("", 0) (EditBuffer.clear (at "abc" 2))

[<Theory>]
[<InlineData(-4, 0)>]
[<InlineData(2, 2)>]
[<InlineData(99, 3)>]
let ``clamp limits the cursor`` (cursor: int, expected: int) =
    Assert.Equal(expected, (EditBuffer.clamp (at "abc" cursor)).Cursor)

// ---- insert --------------------------------------------------------------------------------------------

[<Theory>]
[<InlineData(0, "Xabc", 1)>]
[<InlineData(1, "aXbc", 2)>]
[<InlineData(3, "abcX", 4)>]
[<InlineData(50, "abcX", 4)>]
[<InlineData(-3, "Xabc", 1)>]
let ``insert at the start, middle and end and clamps`` (cursor: int, text: string, after: int) =
    same (text, after) (EditBuffer.insert "X" (at "abc" cursor))

[<Fact>]
let ``insert a pasted string moves the cursor past it`` () =
    same ("a12345bc", 6) (EditBuffer.insert "12345" (at "abc" 1))

[<Fact>]
let ``insert counts graphemes for the cursor`` () =
    same ("x" + family + eAcute + flag, 4) (EditBuffer.insert (family + eAcute + flag) (at "x" 1))

[<Fact>]
let ``a combining mark inserted after a letter joins it`` () =
    same (eAcute, 1) (EditBuffer.insert "́" (at "e" 1))

[<Fact>]
let ``paste turns line breaks and tabs into spaces`` () =
    same ("a b c d e", 9) (EditBuffer.insert "a\r\nb\rc\nd\te" EditBuffer.empty)

[<Fact>]
let ``paste drops control characters and escape sequences`` () =
    same ("redok", 5) (EditBuffer.insert "\u001b[31mred\u001b[0m\u0007\u007f\u0085ok" EditBuffer.empty)

[<Fact>]
let ``inserting only dropped characters changes nothing`` () =
    same ("abc", 3) (EditBuffer.insert "\u0007\u001b[0m" (at "abc" 9))

[<Fact>]
let ``ofText cleans the text`` () =
    same ("a b", 3) (EditBuffer.ofText "a\nb")

// ---- delete --------------------------------------------------------------------------------------------

[<Theory>]
[<InlineData(0, "abc", 0)>]
[<InlineData(1, "bc", 0)>]
[<InlineData(2, "ac", 1)>]
[<InlineData(3, "ab", 2)>]
let ``backspace at the start, middle and end`` (cursor: int, text: string, after: int) =
    same (text, after) (EditBuffer.backspace (at "abc" cursor))

[<Theory>]
[<InlineData(0, "bc", 0)>]
[<InlineData(1, "ac", 1)>]
[<InlineData(2, "ab", 2)>]
[<InlineData(3, "abc", 3)>]
let ``delete at the start, middle and end`` (cursor: int, text: string, after: int) =
    same (text, after) (EditBuffer.delete (at "abc" cursor))

[<Fact>]
let ``backspace and delete remove whole graphemes`` () =
    let text = "a" + family + eAcute + flag + cjk
    same ("a" + eAcute + flag + cjk, 1) (EditBuffer.backspace (at text 2))
    same ("a" + family + flag + cjk, 2) (EditBuffer.delete (at text 2))
    same ("a" + family + eAcute + flag, 4) (EditBuffer.backspace (at text 5))
    same ("a" + family + eAcute + cjk, 3) (EditBuffer.delete (at text 3))

[<Fact>]
let ``an out of range cursor is clamped by every edit`` () =
    same ("ab", 2) (EditBuffer.backspace (at "abc" 40))
    same ("abc", 3) (EditBuffer.delete (at "abc" 40))
    same ("bc", 0) (EditBuffer.delete (at "abc" -1))

// ---- move ----------------------------------------------------------------------------------------------

[<Fact>]
let ``left and right move by whole graphemes and stop at the ends`` () =
    let text = family + eAcute + flag + cjk
    let b = EditBuffer.ofText text
    let l1 = EditBuffer.left b
    Assert.Equal(3, l1.Cursor)
    Assert.Equal(0, (EditBuffer.left (at text 0)).Cursor)
    Assert.Equal(4, (EditBuffer.right (at text 4)).Cursor)
    Assert.Equal(2, (EditBuffer.right (at text 1)).Cursor)
    Assert.Equal(4, (EditBuffer.right (at text 40)).Cursor)

[<Fact>]
let ``toStart and toEnd`` () =
    Assert.Equal(0, (EditBuffer.toStart (at "abc" 2)).Cursor)
    Assert.Equal(3, (EditBuffer.toEnd (at "abc" 1)).Cursor)

// ---- words ---------------------------------------------------------------------------------------------

[<Theory>]
[<InlineData("hello world", 11, 6)>]
[<InlineData("hello world", 6, 0)>]
[<InlineData("hello world", 8, 6)>]
[<InlineData("hello   world", 8, 0)>]
[<InlineData("foo.bar-baz", 11, 8)>]
[<InlineData("foo.bar-baz", 8, 4)>]
[<InlineData("foo...  ", 8, 0)>]
[<InlineData("abc", 0, 0)>]
[<InlineData("ab12 cd", 4, 0)>]
let ``wordLeft`` (text: string, cursor: int, expected: int) =
    Assert.Equal(expected, (EditBuffer.wordLeft (at text cursor)).Cursor)

[<Theory>]
[<InlineData("hello world", 0, 5)>]
[<InlineData("hello world", 5, 11)>]
[<InlineData("hello world", 3, 5)>]
[<InlineData("hello   world", 5, 13)>]
[<InlineData("foo.bar-baz", 0, 3)>]
[<InlineData("foo.bar-baz", 3, 7)>]
[<InlineData("  ...", 0, 5)>]
[<InlineData("abc", 3, 3)>]
let ``wordRight`` (text: string, cursor: int, expected: int) =
    Assert.Equal(expected, (EditBuffer.wordRight (at text cursor)).Cursor)

[<Fact>]
let ``words work over emoji separators and CJK letters`` () =
    // An emoji separates words; a CJK character is a letter.
    let b = at ("ab" + family + "世界") 0
    Assert.Equal(2, (EditBuffer.wordRight b).Cursor)
    Assert.Equal(0, (EditBuffer.wordLeft { b with Cursor = 3 }).Cursor)
    Assert.Equal(3, (EditBuffer.wordLeft { b with Cursor = 5 }).Cursor)

[<Fact>]
let ``deleteWordLeft removes the word before the cursor`` () =
    same ("hello ", 6) (EditBuffer.deleteWordLeft (at "hello world" 11))
    same ("hello rld", 6) (EditBuffer.deleteWordLeft (at "hello world" 8))
    same ("world", 0) (EditBuffer.deleteWordLeft (at "hello world" 6))
    same ("abc", 0) (EditBuffer.deleteWordLeft (at "abc" 0))

[<Fact>]
let ``deleteWordRight removes the word after the cursor`` () =
    same ("hello ", 6) (EditBuffer.deleteWordRight (at "hello world" 6))
    same ("hello", 5) (EditBuffer.deleteWordRight (at "hello world" 5))
    same ("hel world", 3) (EditBuffer.deleteWordRight (at "hello world" 3))
    same ("abc", 3) (EditBuffer.deleteWordRight (at "abc" 3))

// ---- kill ----------------------------------------------------------------------------------------------

[<Theory>]
[<InlineData(0, "", 0)>]
[<InlineData(2, "ab", 2)>]
[<InlineData(5, "abcde", 5)>]
let ``killToEnd`` (cursor: int, text: string, after: int) =
    same (text, after) (EditBuffer.killToEnd (at "abcde" cursor))

[<Theory>]
[<InlineData(0, "abcde", 0)>]
[<InlineData(2, "cde", 0)>]
[<InlineData(5, "", 0)>]
let ``killToStart`` (cursor: int, text: string, after: int) =
    same (text, after) (EditBuffer.killToStart (at "abcde" cursor))

[<Fact>]
let ``kills keep graphemes whole`` () =
    same (family, 1) (EditBuffer.killToEnd (at (family + eAcute) 1))
    same (eAcute, 0) (EditBuffer.killToStart (at (family + eAcute) 1))

// ---- columns and window --------------------------------------------------------------------------------

[<Fact>]
let ``cursorColumn counts wide characters as two columns`` () =
    Assert.Equal(0, EditBuffer.cursorColumn (at "ab世" 0))
    Assert.Equal(2, EditBuffer.cursorColumn (at "ab世" 2))
    Assert.Equal(4, EditBuffer.cursorColumn (at "ab世" 3))
    Assert.Equal(4, EditBuffer.cursorColumn (at "ab世" 30))
    Assert.Equal(1, EditBuffer.cursorColumn (at (eAcute + "x") 1))

[<Fact>]
let ``window shows everything when it fits`` () =
    Assert.Equal(("abc", 3), EditBuffer.window 10 (at "abc" 3))
    Assert.Equal(("abc", 1), EditBuffer.window 10 (at "abc" 1))

[<Fact>]
let ``window scrolls so the cursor at the end is in view`` () =
    // Room 5: the last 4 characters and the cursor's own column.
    Assert.Equal(("6789", 4), EditBuffer.window 5 (at "0123456789" 10))

[<Fact>]
let ``window keeps the cursor on a character in view`` () =
    Assert.Equal(("01234", 0), EditBuffer.window 5 (at "0123456789" 0))
    Assert.Equal(("45678", 4), EditBuffer.window 5 (at "0123456789" 8))

[<Fact>]
let ``window never cuts a wide character`` () =
    // "世界世界" is 8 columns; room 5 at the end shows two characters (4 columns) and the cursor.
    Assert.Equal(("世界", 4), EditBuffer.window 5 (at "世界世界" 4))
    // Room 4 cannot hold two wide characters and the cursor: one is left.
    Assert.Equal(("界", 2), EditBuffer.window 4 (at "世界" 2))

[<Fact>]
let ``window clips a trailing wide character that does not fit`` () =
    // Cursor on "a" at 0; the text after it is "世世" (4 columns) and room is 4: only one wide character fits after "a".
    let t, c = EditBuffer.window 4 (at "a世世" 0)
    Assert.Equal("a世", t)
    Assert.Equal(0, c)

[<Theory>]
[<InlineData(2)>]
[<InlineData(3)>]
[<InlineData(4)>]
[<InlineData(5)>]
[<InlineData(6)>]
let ``window always shows the cursor and never overflows`` (room: int) =
    let text = "a世b界c" + family + "d"
    let n = EditBuffer.length (EditBuffer.ofText text)

    for cursor in 0..n do
        let t, c = EditBuffer.window room (at text cursor)
        Assert.True(Width.display t <= room, $"text too wide at {cursor}")
        Assert.True(c >= 0 && c < room, $"cursor column {c} out of view at {cursor}")
        // Joined back with what was scrolled out, the shown text is a run of whole graphemes.
        Assert.Contains(t, text)

[<Fact>]
let ``windowFrom keeps the start while the cursor stays inside`` () =
    let b = at "0123456789" 6
    let s, t, c = EditBuffer.windowFrom 3 5 b
    Assert.Equal((3, "34567", 3), (s, t, c))

[<Fact>]
let ``windowFrom moves back to a cursor before the start`` () =
    let s, t, c = EditBuffer.windowFrom 6 5 (at "0123456789" 2)
    Assert.Equal((2, "23456", 0), (s, t, c))

[<Fact>]
let ``windowFrom with no room is empty`` () =
    Assert.Equal((0, "", 0), EditBuffer.windowFrom 4 0 (at "abc" 1))
