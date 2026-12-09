module Flap.Tui.Tests.RenderTests

open Xunit
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

let private e = "\u001b["
let private alt = Mode.AlternateScreen
let private inl = Mode.Inline
let private s105 = size 10 5

let private frame (lines: string list) = Frame.ofLines lines

/// Draw each frame in turn, from `Render.initial`: the writes and the last state.
let private drawAll (mode: Mode) (sz: Size) (frames: Frame list) : string list * RenderState =
    let mutable state = Render.initial sz
    let writes = ResizeArray<string>()

    for f in frames do
        let text, next = Render.draw mode sz state f
        writes.Add text
        state <- next

    List.ofSeq writes, state

let private changes (mode: Mode) (sz: Size) (before: Frame list) (next: Frame) : Change list =
    let _, state = drawAll mode sz before
    Render.diff mode sz state next

// a line as the renderer writes it: reset attributes, erase the row, the text, reset again
let private put (text: string) = e + "0m" + e + "2K" + text + e + "0m"
let private at (row: int) (column: int) = e + string (row + 1) + ";" + string (column + 1) + "H"

// --- clip ------------------------------------------------------------------------------------------------------

[<Fact>]
let ``clip cuts a line to the width`` () =
    let lines, _ = Render.clip alt (size 5 3) (frame [ "abcdefgh" ])
    Assert.Equal<string[]>([| "abcde" |], lines)

[<Fact>]
let ``clip leaves a line that exactly fits`` () =
    let lines, _ = Render.clip alt (size 5 3) (frame [ "abcde" ])
    Assert.Equal<string[]>([| "abcde" |], lines)

[<Fact>]
let ``clip measures wide characters as two columns`` () =
    // three wide characters are six columns: only two fit in five, and a third would overflow
    let lines, _ = Render.clip alt (size 5 3) (frame [ "日本語" ])
    Assert.Equal<string[]>([| "日本" |], lines)
    let fits, _ = Render.clip alt (size 6 3) (frame [ "日本語" ])
    Assert.Equal<string[]>([| "日本語" |], fits)

[<Fact>]
let ``clip does not count ANSI escapes and keeps them`` () =
    let styled = "\u001b[31mabcd\u001b[0m"
    let lines, _ = Render.clip alt (size 4 3) (frame [ styled ])
    Assert.Equal<string[]>([| styled |], lines)

[<Fact>]
let ``clip keeps at most the height`` () =
    let lines, _ = Render.clip inl (size 10 2) (frame [ "a"; "b"; "c"; "d" ])
    Assert.Equal<string[]>([| "a"; "b" |], lines)

[<Fact>]
let ``clip splits a line that holds a newline`` () =
    let lines, _ = Render.clip alt s105 (frame [ "a\nb"; "c\r\nd" ])
    Assert.Equal<string[]>([| "a"; "b"; "c"; "d" |], lines)

[<Fact>]
let ``clip moves a cursor that is outside to the nearest place that exists`` () =
    let _, cursor = Render.clip alt (size 10 4) (Frame.ofLines [ "a" ] |> Frame.withCursor 9 40)
    Assert.Equal(Some { Row = 3; Column = 9 }, cursor)
    // inline: the cursor must stay within the UI's own rows
    let _, inlineCursor = Render.clip inl (size 10 4) (Frame.ofLines [ "a"; "b" ] |> Frame.withCursor 3 0)
    Assert.Equal(Some { Row = 1; Column = 0 }, inlineCursor)
    let _, negative = Render.clip alt s105 (Frame.ofLines [ "a" ] |> Frame.withCursor -2 -2)
    Assert.Equal(Some { Row = 0; Column = 0 }, negative)

// --- alternate screen -----------------------------------------------------------------------------------------

[<Fact>]
let ``alt: the first draw writes every non empty row with absolute moves`` () =
    let writes, _ = drawAll alt s105 [ frame [ "a"; ""; "c" ] ]
    Assert.Equal<string list>([ at 0 0 + put "a" + at 2 0 + put "c" ], writes)

[<Fact>]
let ``alt: the same frame again writes nothing`` () =
    let f = frame [ "a"; "b" ]
    let writes, _ = drawAll alt s105 [ f; f ]
    Assert.Equal("", writes.[1])
    Assert.Empty(changes alt s105 [ f ] f)

[<Fact>]
let ``alt: only the changed row is written`` () =
    let before = frame [ "a"; "b"; "c" ]
    let next = frame [ "a"; "X"; "c" ]
    Assert.Equal<Change list>([ Change.Write(1, "X"); Change.Place None ], changes alt s105 [ before ] next)
    let writes, _ = drawAll alt s105 [ before; next ]
    Assert.Equal(at 1 0 + put "X", writes.[1])

[<Fact>]
let ``alt: a row that becomes empty is erased`` () =
    Assert.Equal<Change list>(
        [ Change.Erase 1; Change.Place None ],
        changes alt s105 [ frame [ "a"; "b" ] ] (frame [ "a"; "" ])
    )

[<Fact>]
let ``alt: a shorter frame trims the rows that are gone`` () =
    let before = frame [ "a"; "b"; "c" ]
    let next = frame [ "a" ]
    Assert.Equal<Change list>([ Change.Trim 1; Change.Place None ], changes alt s105 [ before ] next)
    let writes, _ = drawAll alt s105 [ before; next ]
    Assert.Equal(at 1 0 + e + "J", writes.[1])

[<Fact>]
let ``alt: a taller frame writes only the new rows`` () =
    Assert.Equal<Change list>(
        [ Change.Write(1, "b"); Change.Write(2, "c"); Change.Place None ],
        changes alt s105 [ frame [ "a" ] ] (frame [ "a"; "b"; "c" ])
    )

[<Fact>]
let ``alt: a frame taller than the terminal is cut to its height`` () =
    let writes, state = drawAll alt (size 10 2) [ frame [ "a"; "b"; "c" ] ]
    Assert.Equal(2, state.Shown.Length)
    Assert.DoesNotContain("c", writes.[0])

[<Fact>]
let ``alt: a resize clears the screen and redraws everything`` () =
    let before = frame [ "a"; "b" ]
    let _, state = drawAll alt s105 [ before ]
    let wider = size 20 8
    Assert.Equal<Change list>([ Change.Reset 0; Change.Write(0, "a"); Change.Write(1, "b"); Change.Place None ], Render.diff alt wider state before)
    let text, next = Render.draw alt wider state before
    Assert.Equal(e + "2J" + e + "H" + at 0 0 + put "a" + at 1 0 + put "b", text)
    Assert.Equal(wider, next.Size)

[<Fact>]
let ``alt: after a resize the same frame is stable again`` () =
    let f = frame [ "a" ]
    let _, state = drawAll alt s105 [ f ]
    let _, resized = Render.draw alt (size 20 8) state f
    Assert.Empty(Render.diff alt (size 20 8) resized f)

[<Fact>]
let ``alt: a resize that cuts a line redraws it cut`` () =
    let f = frame [ "abcdefgh" ]
    let _, state = drawAll alt (size 10 3) [ f ]
    let text, _ = Render.draw alt (size 4 3) state f
    Assert.Contains(put "abcd", text)

[<Fact>]
let ``alt: the cursor is placed with an absolute move and shown`` () =
    let writes, state = drawAll alt s105 [ Frame.ofLines [ "ab" ] |> Frame.withCursor 0 2 ]
    Assert.Equal(at 0 0 + put "ab" + at 0 2 + e + "?25h", writes.[0])
    Assert.Equal(Some { Row = 0; Column = 2 }, state.Placed)

[<Fact>]
let ``alt: moving only the cursor writes only the move`` () =
    let f = Frame.ofLines [ "ab" ]
    let writes, _ = drawAll alt s105 [ f |> Frame.withCursor 0 1; f |> Frame.withCursor 0 2 ]
    Assert.Equal(at 0 2, writes.[1])

[<Fact>]
let ``alt: the cursor is hidden while rows are written and shown after`` () =
    let writes, _ =
        drawAll alt s105 [ Frame.ofLines [ "ab" ] |> Frame.withCursor 0 2; Frame.ofLines [ "xy" ] |> Frame.withCursor 0 2 ]

    Assert.Equal(e + "?25l" + at 0 0 + put "xy" + at 0 2 + e + "?25h", writes.[1])

[<Fact>]
let ``alt: a frame without a cursor hides it`` () =
    let writes, state = drawAll alt s105 [ Frame.ofLines [ "ab" ] |> Frame.withCursor 0 2; frame [ "ab" ] ]
    Assert.Equal(e + "?25l", writes.[1])
    Assert.Equal(None, state.Placed)

[<Fact>]
let ``alt: Print writes nothing and keeps the state`` () =
    let _, state = drawAll alt s105 [ frame [ "a" ] ]
    let text, next = Render.print alt state "hello"
    Assert.Equal("", text)
    Assert.Equal(state, next)

// --- inline ----------------------------------------------------------------------------------------------------

[<Fact>]
let ``inline: the first draw writes down the screen with newlines and no absolute moves`` () =
    let writes, state = drawAll inl s105 [ frame [ "a"; "b" ] ]
    Assert.Equal("\r" + put "a" + "\r\n" + put "b", writes.[0])
    Assert.Equal(1, state.Row)
    Assert.DoesNotContain(";", writes.[0])

[<Fact>]
let ``inline: the same frame again writes nothing`` () =
    let f = frame [ "a"; "b" ]
    let writes, _ = drawAll inl s105 [ f; f ]
    Assert.Equal("", writes.[1])

[<Fact>]
let ``inline: a changed row is reached with a relative move`` () =
    let writes, state = drawAll inl s105 [ frame [ "a"; "b"; "c" ]; frame [ "X"; "b"; "c" ] ]
    // from row 2 up two rows, back to the first column, write; the cursor stays where it is
    Assert.Equal(e + "2A" + "\r" + put "X", writes.[1])
    Assert.Equal(0, state.Row)

[<Fact>]
let ``inline: several changed rows in one frame each start in the first column`` () =
    // after writing "X" the cursor is at the end of the text; the next row must not continue from there
    let writes, _ = drawAll inl s105 [ frame [ "a"; "b"; "c" ]; frame [ "X"; "b"; "Z" ] ]
    Assert.Equal(e + "2A" + "\r" + put "X" + e + "2B" + "\r" + put "Z", writes.[1])

[<Fact>]
let ``inline: rows are updated from where the cursor is without needless moves`` () =
    let writes, _ = drawAll inl s105 [ frame [ "a"; "b" ]; frame [ "a"; "X" ] ]
    Assert.Equal("\r" + put "X", writes.[1])

[<Fact>]
let ``inline: a taller frame grows with a newline per new row`` () =
    let writes, state = drawAll inl s105 [ frame [ "a" ]; frame [ "a"; "b"; "c" ] ]
    Assert.Equal("\r\n" + put "b" + "\r\n" + put "c", writes.[1])
    Assert.Equal(2, state.Row)

[<Fact>]
let ``inline: a new blank row is still added`` () =
    Assert.Equal<Change list>(
        [ Change.Grow 1; Change.Place None ],
        changes inl s105 [ frame [ "a" ] ] (frame [ "a"; "" ])
    )

[<Fact>]
let ``inline: a shorter frame erases from the first stale row and steps back up`` () =
    let writes, state = drawAll inl s105 [ frame [ "a"; "b"; "c" ]; frame [ "a" ] ]
    // from row 2 up to the first stale row (1), erase below it, then step back up to the last row that stays
    Assert.Equal(e + "1A" + "\r" + e + "J" + e + "1A", writes.[1])
    Assert.Equal(0, state.Row)
    Assert.Equal<Change list>(
        [ Change.Trim 1; Change.Place None ],
        changes inl s105 [ frame [ "a"; "b"; "c" ] ] (frame [ "a" ])
    )

[<Fact>]
let ``inline: a frame taller than the terminal is cut to its height`` () =
    let _, state = drawAll inl (size 10 3) [ frame [ "a"; "b"; "c"; "d"; "e" ] ]
    Assert.Equal<string[]>([| "a"; "b"; "c" |], state.Shown)
    Assert.Equal(2, state.Row)

[<Fact>]
let ``inline: an empty frame still owns one row`` () =
    let writes, state = drawAll inl s105 [ frame [ "a"; "b" ]; frame [] ]
    Assert.Equal(0, state.Row)
    Assert.Contains(e + "2K", writes.[1])

[<Fact>]
let ``inline: the cursor is placed relative to the UI`` () =
    let writes, state = drawAll inl s105 [ Frame.ofLines [ "ab"; "cd" ] |> Frame.withCursor 0 2 ]
    Assert.Equal("\r" + put "ab" + "\r\n" + put "cd" + e + "1A" + e + "3G" + e + "?25h", writes.[0])
    Assert.Equal(0, state.Row)

[<Fact>]
let ``inline: a resize to a narrower terminal goes up past the wrapped rows`` () =
    let long = "abcdefghij"
    let f = frame [ long; "xy" ]
    let _, state = drawAll inl s105 [ f ]
    // the first row now wraps to two rows at width 5, so the UI starts two rows above the cursor
    let narrow = size 5 5
    let changes = Render.diff inl narrow state f
    Assert.Equal(Change.Reset 2, List.head changes)
    let text, _ = Render.draw inl narrow state f
    Assert.StartsWith(e + "2A" + "\r" + e + "J", text)
    Assert.Contains(put "abcde", text)

[<Fact>]
let ``inline: a resize that does not change the width keeps the cursor row`` () =
    let f = frame [ "a"; "b" ]
    let _, state = drawAll inl s105 [ f ]
    let text, _ = Render.draw inl (size 10 9) state f
    // still one row up to the first row of the UI
    Assert.StartsWith(e + "1A" + "\r" + e + "J", text)

[<Fact>]
let ``inline: Print erases the UI, writes the lines and leaves an empty state`` () =
    let _, state = drawAll inl s105 [ frame [ "a"; "b" ] ]
    let text, next = Render.print inl state "done\nreally"
    Assert.Equal(e + "1A" + "\r" + e + "J" + "done" + e + "0m\r\n" + "really" + e + "0m\r\n", text)
    Assert.Equal(Render.initial s105, next)

[<Fact>]
let ``inline: Print drops one trailing newline`` () =
    let text, _ = Render.print inl (Render.initial s105) "line\n"
    Assert.Equal("\r" + e + "J" + "line" + e + "0m\r\n", text)

[<Fact>]
let ``inline: Print hides a visible cursor`` () =
    let _, state = drawAll inl s105 [ Frame.ofLines [ "a" ] |> Frame.withCursor 0 1 ]
    let text, next = Render.print inl state "x"
    Assert.StartsWith(e + "?25l", text)
    Assert.Equal(None, next.Placed)

[<Fact>]
let ``inline: the UI is redrawn in full after a Print`` () =
    let f = frame [ "a"; "b" ]
    let _, state = drawAll inl s105 [ f ]
    let _, afterPrint = Render.print inl state "x"
    let text, _ = Render.draw inl s105 afterPrint f
    Assert.Equal("\r" + put "a" + "\r\n" + put "b", text)

// --- setup and teardown -----------------------------------------------------------------------------------------

[<Fact>]
let ``enter and leave`` () =
    Assert.Equal(e + "?1049h" + e + "?25l" + e + "2J" + e + "H", Render.enter alt)
    Assert.Equal(e + "0m" + e + "?25h" + e + "?1049l", Render.leave alt (Render.initial s105))
    Assert.Equal(e + "?25l", Render.enter inl)

[<Fact>]
let ``inline leave moves below the UI and shows the cursor`` () =
    let _, state = drawAll inl s105 [ Frame.ofLines [ "a"; "b"; "c" ] |> Frame.withCursor 0 0 ]
    Assert.Equal(e + "2B" + "\r\n" + e + "0m" + e + "?25h", Render.leave inl state)

[<Fact>]
let ``inline leave without a UI does not add a blank line`` () =
    Assert.Equal("\r" + e + "0m" + e + "?25h", Render.leave inl (Render.initial s105))
