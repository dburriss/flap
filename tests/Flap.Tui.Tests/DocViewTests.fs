/// `DocView`: scrolling keys and the wheel against the state, wrapping and cutting, the scrollbar, the position it
/// reports, styled lines from a highlighter, and a program run with `Scripted.run`.
module Flap.Tui.Tests.DocViewTests

open Xunit
open Flap.Console
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

let private doc = [ for i in 1..40 -> "line " + string i ]
let private options = DocView.options
let private noBar = { options with Scrollbar = false }
let private plain = Ask.defaultLook ColourLevel.NoColour
let private ascii = { plain with Glyphs = GlyphSet.Ascii }
let private colour = Ask.defaultLook ColourLevel.Colour16
let private key (code: KeyCode) = KeyPress.plain code
let private top (row: int) = DocView.scrollTo row DocView.empty
let private rowsOf (p: DocPosition) = p.First, p.Shown, p.Total

let private feed (o: DocViewOptions) (lines: string list) (state: DocView) (presses: KeyPress list) =
    presses
    |> List.fold
        (fun (s, outcomes) p ->
            let u = DocView.update o 20 10 lines p s
            u.State, outcomes @ [ u.Outcome ])
        (state, [])

// ---- keys -------------------------------------------------------------------------------------------------------

[<Fact>]
let ``arrows scroll a row, pages a page less one, Home and End the ends; all Moved, clamped`` () =
    let s, outcomes = feed options doc DocView.empty [ key KeyCode.Up; key KeyCode.Down; key KeyCode.Down ]
    Assert.Equal(2, s.Scroll)
    Assert.True(outcomes |> List.forall ((=) KeyOutcome.Moved))
    Assert.Equal(11, (fst (feed options doc s [ key KeyCode.PageDown ])).Scroll)
    Assert.Equal(0, (fst (feed options doc s [ key KeyCode.PageUp ])).Scroll)
    // 40 rows in a view 10 tall: the last top row is 30
    Assert.Equal(30, (fst (feed options doc s [ key KeyCode.End; key KeyCode.Down; key KeyCode.PageDown ])).Scroll)
    Assert.Equal(0, (fst (feed options doc s [ key KeyCode.End; key KeyCode.Home ])).Scroll)

[<Fact>]
let ``vi keys only when asked; Escape cancels, Enter and other keys are the parent's`` () =
    let vi = { options with ViKeys = true }
    Assert.Equal(KeyOutcome.Ignored, (DocView.update options 20 10 doc (KeyPress.ofChar "j") DocView.empty).Outcome)
    Assert.Equal(1, (fst (feed vi doc DocView.empty [ KeyPress.ofChar "j"; KeyPress.ofChar "j"; KeyPress.ofChar "k" ])).Scroll)
    Assert.Equal(30, (fst (feed vi doc DocView.empty [ KeyPress.ofChar "G" ])).Scroll)
    Assert.Equal(0, (fst (feed vi doc DocView.empty [ KeyPress.ofChar "G"; KeyPress.ofChar "g" ])).Scroll)
    Assert.Equal(KeyOutcome.Cancelled, (DocView.update options 20 10 doc (key KeyCode.Escape) DocView.empty).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (DocView.update options 20 10 doc (key KeyCode.Enter) DocView.empty).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (DocView.update options 20 10 doc (key KeyCode.Tab) DocView.empty).Outcome)

[<Fact>]
let ``a document that fits does not scroll, and an empty one does not throw`` () =
    let short = [ "a"; "b" ]
    Assert.Equal(0, (fst (feed options short DocView.empty [ key KeyCode.Down; key KeyCode.End; key KeyCode.PageDown ])).Scroll)
    Assert.Equal(0, (fst (feed options [] DocView.empty [ key KeyCode.Down; key KeyCode.End ])).Scroll)
    Assert.Equal<string list>([], (DocView.view options plain true 20 5 [] DocView.empty).Lines)

[<Fact>]
let ``wrapped lines count each row they take; scrolling is by rows`` () =
    let long = [ "one two three four five six seven eight nine ten"; "short" ]
    // 19 columns of text (one is the bar's): the long line takes 3 rows
    let p = DocView.position options 20 2 long DocView.empty
    Assert.Equal((0, 2, 4), rowsOf p)
    let s, _ = feed options long DocView.empty [ key KeyCode.End ]
    Assert.Equal(2, (DocView.update options 20 2 long (key KeyCode.End) DocView.empty).State.Scroll)
    ignore s
    // unwrapped, a line is a row and is cut with an ellipsis
    let cut = { noBar with Wrap = false }
    Assert.Equal(2, (DocView.position cut 20 2 long DocView.empty).Total)
    Assert.Equal("one two three four …", (DocView.view cut plain true 20 2 long DocView.empty).Lines.Head)

[<Fact>]
let ``position and percent say where the view is`` () =
    let at n = DocView.position options 20 10 doc (top n)
    Assert.Equal((0, 10, 40), rowsOf (at 0))
    Assert.Equal(0, DocView.percent (at 0))
    Assert.Equal(50, DocView.percent (at 15))
    Assert.Equal(100, DocView.percent (at 30))
    // a stale scroll past the end is clamped
    Assert.Equal((30, 10, 40), rowsOf (at 99))
    Assert.Equal(100, DocView.percent (DocView.position options 20 10 [ "a" ] DocView.empty))

// ---- view -------------------------------------------------------------------------------------------------------

let private section (title: string) (frame: Frame) : string =
    title + "\n" + (frameText frame).Replace("\u001b", "\\e") + "\n"

let private json =
    [ "{"
      "  \"name\": \"flap\","
      "  \"tags\": [\"cli\", \"tui\", \"terminal\", \"parser\", \"fsharp\"],"
      "  \"description\": \"a clap-style, pipe-friendly command line parser for F#\""
      "}" ]
    |> List.map (fun l -> Style.renderAt ColourLevel.Colour16 (Style.fg Color.Green Style.empty) l)

[<Fact>]
let ``view snapshots`` () =
    let text =
        [ section "top" (DocView.view options plain true 20 6 doc DocView.empty)
          section "middle" (DocView.view options plain true 20 6 doc (top 17))
          section "bottom" (DocView.view options plain true 20 6 doc (top 99))
          section "ascii" (DocView.view options ascii true 20 6 doc (top 17))
          section "no scrollbar" (DocView.view noBar plain true 20 6 doc (top 3))
          section "fits: no bar" (DocView.view options plain true 20 6 [ "a"; "b" ] DocView.empty)
          section "wrapped, indent kept" (DocView.view options plain true 24 8 (json |> List.map Width.stripAnsi) DocView.empty)
          section "styled lines, focused thumb in colour" (DocView.view options colour true 24 4 json (top 1))
          section "styled lines, unfocused" (DocView.view options colour false 24 4 json (top 1))
          section "width 1" (DocView.view options plain true 1 3 doc DocView.empty)
          section "unwrapped, scrolled sideways, with the bar"
              (DocView.view { options with Wrap = false } plain true 24 4 (json |> List.map Width.stripAnsi) (DocView.scrollToColumn 10 (top 1)))
          section "line numbers, unwrapped, styled, scrolled sideways"
              (DocView.view { options with Wrap = false; LineNumbers = true } colour true 24 4 json (DocView.scrollToColumn 10 DocView.empty))
          section "line numbers, wrapped, from the middle" (DocView.view { options with LineNumbers = true } plain true 20 6 doc (top 8)) ]
        |> String.concat "\n"

    verify "tui/docview-view.txt" text

[<Fact>]
let ``no line is wider than the width or more lines than the height, at any size and place`` () =
    let lines = json @ doc

    for width in 1..30 do
        for height in 1..8 do
            for scroll in [ 0; 3; 50 ] do
                let all =
                    [ options
                      noBar
                      { options with Wrap = false }
                      { options with Wrap = false; LineNumbers = true }
                      { options with LineNumbers = true } ]

                for o in all do
                    for column in [ 0; 7; 500 ] do
                        let f = DocView.view o colour true width height lines (DocView.scrollToColumn column (top scroll))
                        let who = $"w{width} h{height} s{scroll} c{column}"
                        Assert.True(f.Lines.Length <= height, who)
                        Assert.True(f.Lines |> List.forall (fun l -> Width.display l <= width), who)
                        Assert.True(f.Cursor.IsNone, who)

[<Fact>]
let ``the thumb is at the top at the top, at the bottom at the bottom, and there is always one`` () =
    let thumbRows (scroll: int) =
        (DocView.view options plain true 20 10 doc (top scroll)).Lines
        |> List.indexed
        |> List.filter (fun (_, l) -> l.EndsWith "█")
        |> List.map fst

    Assert.Equal(0, List.head (thumbRows 0))
    Assert.Equal(9, List.last (thumbRows 30))

    for s in 0..30 do
        Assert.NotEmpty(thumbRows s)

// ---- mouse ------------------------------------------------------------------------------------------------------

[<Fact>]
let ``the wheel scrolls by WheelStep; a click on the bar jumps; other events are ignored`` () =
    let m action = MouseEvent.wheel action 3 3
    Assert.Equal(3, (DocView.updateMouse options 20 10 doc (m MouseAction.WheelDown) DocView.empty).State.Scroll)
    Assert.Equal(2, (DocView.updateMouse options 20 10 doc (m MouseAction.WheelUp) (top 5)).State.Scroll)
    Assert.Equal(0, (DocView.updateMouse options 20 10 doc (m MouseAction.WheelUp) (top 1)).State.Scroll)
    Assert.Equal(1, (DocView.updateMouse { options with WheelStep = 1 } 20 10 doc (m MouseAction.WheelDown) DocView.empty).State.Scroll)

    let click column row = MouseEvent.press MouseButton.Left column row
    Assert.Equal(30, (DocView.updateMouse options 20 10 doc (click 19 9) DocView.empty).State.Scroll)
    Assert.Equal(0, (DocView.updateMouse options 20 10 doc (click 19 0) (top 20)).State.Scroll)
    Assert.Equal(KeyOutcome.Moved, (DocView.updateMouse options 20 10 doc (click 19 5) DocView.empty).Outcome)

    for e in [ click 5 5; click 19 10; MouseEvent.release MouseButton.Left 19 5; { click 19 5 with Ctrl = true } ] do
        Assert.Equal(KeyOutcome.Ignored, (DocView.updateMouse options 20 10 doc e DocView.empty).Outcome)

    // no bar, no bar clicks
    Assert.Equal(KeyOutcome.Ignored, (DocView.updateMouse noBar 20 10 doc (click 19 5) DocView.empty).Outcome)

// ---- sideways ---------------------------------------------------------------------------------------------------

// 30 columns: 0-9, a-j, 0-9
let private wide = [ for _ in 1..12 -> "0123456789abcdefghij0123456789" ]
let private cut = { noBar with Wrap = false }

let private feedAt (o: DocViewOptions) (width: int) (lines: string list) (state: DocView) (presses: KeyPress list) =
    presses
    |> List.fold
        (fun (s, outcomes) p ->
            let u = DocView.update o width 5 lines p s
            u.State, outcomes @ [ u.Outcome ])
        (state, [])

[<Fact>]
let ``Left and Right move half the width, up to the widest line; all Moved`` () =
    let s, outcomes = feedAt cut 10 wide DocView.empty [ key KeyCode.Right ]
    Assert.Equal(5, s.Column)
    Assert.Equal<KeyOutcome list>([ KeyOutcome.Moved ], outcomes)
    // 30 columns in 10: the last first column is 20
    Assert.Equal(20, (fst (feedAt cut 10 wide DocView.empty (List.replicate 9 (key KeyCode.Right)))).Column)
    Assert.Equal(15, (fst (feedAt cut 10 wide DocView.empty (List.replicate 9 (key KeyCode.Right) @ [ key KeyCode.Left ]))).Column)
    let s, outcomes = feedAt cut 10 wide DocView.empty [ key KeyCode.Left ]
    Assert.Equal(0, s.Column)
    Assert.Equal<KeyOutcome list>([ KeyOutcome.Moved ], outcomes)
    // up and down keep the column
    Assert.Equal(5, (fst (feedAt cut 10 wide DocView.empty [ key KeyCode.Right; key KeyCode.Down; key KeyCode.End ])).Column)

[<Fact>]
let ``h and l with vi keys; sideways keys are the parent's when wrapping`` () =
    let vi = { cut with ViKeys = true }
    Assert.Equal(5, (fst (feedAt vi 10 wide DocView.empty [ KeyPress.ofChar "l"; KeyPress.ofChar "l"; KeyPress.ofChar "h" ])).Column)
    Assert.Equal(KeyOutcome.Ignored, (DocView.update cut 10 5 wide (KeyPress.ofChar "l") DocView.empty).Outcome)
    let wrapped = DocView.update noBar 10 5 wide (key KeyCode.Right) DocView.empty
    Assert.Equal(KeyOutcome.Ignored, wrapped.Outcome)
    Assert.Equal(0, wrapped.State.Column)

[<Fact>]
let ``a line cut on either side shows an ellipsis on that side`` () =
    let at column = (DocView.view cut plain true 10 1 wide (DocView.scrollToColumn column DocView.empty)).Lines.Head
    Assert.Equal("012345678…", at 0)
    Assert.Equal("…6789abcd…", at 5)
    Assert.Equal("…123456789", at 20)
    // a stale column past the end is clamped
    Assert.Equal("…123456789", at 99)
    // a short line scrolled out of view still says there is text to the left
    let mixed = [ "ab"; "0123456789abcdefghij" ]
    Assert.Equal<string list>([ "…"; "…789abcde…" ], (DocView.view cut plain true 10 2 mixed (DocView.scrollToColumn 6 DocView.empty)).Lines)

[<Fact>]
let ``sideways scrolling keeps a line's colour`` () =
    let red = Style.renderAt ColourLevel.Colour16 (Style.fg Color.Red Style.empty) "0123456789abcdefghij"
    let row = (DocView.view cut colour true 10 1 [ red ] (DocView.scrollToColumn 5 DocView.empty)).Lines.Head
    Assert.Equal("…6789abcd…", Width.stripAnsi row)
    Assert.Contains("\u001b[31m6789abcd", row)

[<Fact>]
let ``wide characters cut at the edge become spaces`` () =
    let row = (DocView.view cut plain true 6 1 [ "日本語日本語" ] (DocView.scrollToColumn 2 DocView.empty)).Lines.Head
    Assert.Equal("… 語 …", row)
    Assert.Equal(6, Width.display row)

[<Fact>]
let ``tabs go to tab stops before measuring`` () =
    let lines = [ "a\tb"; "\tc" ]
    Assert.Equal<string list>([ "a       b"; "        c" ], (DocView.view cut plain true 20 2 lines DocView.empty).Lines)
    Assert.Equal<string list>([ "a   b"; "    c" ], (DocView.view { cut with TabWidth = 4 } plain true 20 2 lines DocView.empty).Lines)
    Assert.Equal(9, (DocView.position cut 20 2 lines DocView.empty).Widest)

[<Fact>]
let ``line numbers stay put while the text scrolls sideways`` () =
    let numbered = { cut with LineNumbers = true }
    let f = DocView.view numbered plain true 13 3 wide (DocView.scrollToColumn 5 DocView.empty)
    // 12 lines: two digits and a space, ten columns of text
    Assert.Equal<string list>([ " 1 …6789abcd…"; " 2 …6789abcd…"; " 3 …6789abcd…" ], f.Lines)
    // the limit counts the text columns, not the gutter
    Assert.Equal(20, (fst (feedAt numbered 13 wide DocView.empty (List.replicate 9 (key KeyCode.Right)))).Column)

[<Fact>]
let ``line numbers on wrapped lines number the first row only`` () =
    let numbered = { noBar with LineNumbers = true }
    let lines = [ "one two three four"; "five" ]
    Assert.Equal<string list>([ "1 one two"; "  three"; "  four"; "2 five" ], (DocView.view numbered plain true 9 4 lines DocView.empty).Lines)

[<Fact>]
let ``position says the first column in view and the widest line`` () =
    let p = DocView.position cut 10 5 wide (DocView.scrollToColumn 7 DocView.empty)
    Assert.Equal(7, p.Column)
    Assert.Equal(30, p.Widest)
    Assert.Equal(20, (DocView.position cut 10 5 wide (DocView.scrollToColumn 70 DocView.empty)).Column)
    // wrapping, there is no sideways scroll
    Assert.Equal(0, (DocView.position noBar 10 5 wide (DocView.scrollToColumn 7 DocView.empty)).Column)

[<Fact>]
let ``the sideways wheel and Shift with the wheel scroll sideways, twice WheelStep`` () =
    let m action = MouseEvent.wheel action 3 3
    let shifted action = { m action with Shift = true }
    let col o e s = (DocView.updateMouse o 10 5 wide e s).State.Column
    Assert.Equal(6, col cut (m MouseAction.WheelRight) DocView.empty)
    Assert.Equal(4, col cut (m MouseAction.WheelLeft) (DocView.scrollToColumn 10 DocView.empty))
    Assert.Equal(6, col cut (shifted MouseAction.WheelDown) DocView.empty)
    Assert.Equal(4, col cut (shifted MouseAction.WheelUp) (DocView.scrollToColumn 10 DocView.empty))
    Assert.Equal(20, col cut (m MouseAction.WheelRight) (DocView.scrollToColumn 18 DocView.empty))
    Assert.Equal(KeyOutcome.Moved, (DocView.updateMouse cut 10 5 wide (m MouseAction.WheelRight) DocView.empty).Outcome)
    // Shift with the wheel does not scroll up and down
    Assert.Equal(0, (DocView.updateMouse cut 10 5 doc (shifted MouseAction.WheelDown) DocView.empty).State.Scroll)

    for e in [ { m MouseAction.WheelRight with Ctrl = true }; { shifted MouseAction.WheelDown with Alt = true } ] do
        Assert.Equal(KeyOutcome.Ignored, (DocView.updateMouse cut 10 5 wide e DocView.empty).Outcome)

    // wrapping, sideways is the parent's
    for e in [ m MouseAction.WheelRight; shifted MouseAction.WheelDown ] do
        Assert.Equal(KeyOutcome.Ignored, (DocView.updateMouse noBar 10 5 wide e DocView.empty).Outcome)

// ---- finding a line ---------------------------------------------------------------------------------------------

[<Fact>]
let ``rowOfLine counts the rows wrapped lines take`` () =
    let lines = [ "one two three four"; "five"; "six seven" ]
    // at 9 columns: 3 rows, 1 row, 1 row
    Assert.Equal(0, DocView.rowOfLine noBar 9 lines 0)
    Assert.Equal(3, DocView.rowOfLine noBar 9 lines 1)
    Assert.Equal(4, DocView.rowOfLine noBar 9 lines 2)
    Assert.Equal(4, DocView.rowOfLine noBar 9 lines 9)
    Assert.Equal(0, DocView.rowOfLine noBar 9 lines -1)
    Assert.Equal(2, DocView.rowOfLine cut 9 lines 2)

[<Fact>]
let ``reveal scrolls a line and a column into view, and leaves what is in view alone`` () =
    // line 20, column 25: down to line 20, and sideways so column 25 is in view
    let s = DocView.reveal cut 10 5 (wide @ wide) 20 25 DocView.empty
    Assert.Equal(19, s.Scroll)
    Assert.True(s.Column <= 25 && 25 < s.Column + 10, string s.Column)
    let inView = DocView.scrollTo 18 DocView.empty
    Assert.Equal(inView, DocView.reveal cut 10 5 (wide @ wide) 20 3 inView)
    // wrapping, only the row moves
    Assert.Equal(0, (DocView.reveal noBar 10 5 wide 2 25 DocView.empty).Column)

// ---- big documents ----------------------------------------------------------------------------------------------

[<Fact>]
let ``a big document is wrapped once, not on every key`` () =
    let big = [ for i in 1..100000 -> "line " + string i + " with some words that wrap at a narrow width" ]
    let watch = System.Diagnostics.Stopwatch.StartNew()
    let mutable s = DocView.empty

    for _ in 1..200 do
        s <- (DocView.update options 30 20 big (key KeyCode.Down) s).State
        DocView.view options plain true 30 20 big s |> ignore
        DocView.position options 30 20 big s |> ignore

    Assert.Equal(200, s.Scroll)
    Assert.True(watch.Elapsed.TotalSeconds < 10.0, string watch.Elapsed)

[<Fact>]
let ``changing a few lines of a big document wraps only those again`` () =
    let big = [ for i in 1..100000 -> "line " + string i + " with some words that wrap at a narrow width" ]
    DocView.position options 30 20 big DocView.empty |> ignore
    let watch = System.Diagnostics.Stopwatch.StartNew()
    let mutable lines = big

    for n in 1..50 do
        // a new list each time, with one line changed: what a pager marking a search match does
        lines <- lines |> List.mapi (fun i l -> if i = n then l + " changed" else l)
        DocView.view options plain true 30 20 lines DocView.empty |> ignore

    Assert.True(watch.Elapsed.TotalSeconds < 10.0, string watch.Elapsed)

[<Fact>]
let ``a changed line that splits into more lines moves the lines after it`` () =
    let lines = [ "a"; "b"; "c" ]
    let numbered = { cut with LineNumbers = true }
    Assert.Equal<string list>([ "1 a"; "2 b"; "3 c" ], (DocView.view numbered plain true 10 5 lines DocView.empty).Lines)
    let changed = [ "a"; "b1\nb2"; "c" ]
    Assert.Equal<string list>([ "1 a"; "2 b1"; "3 b2"; "4 c" ], (DocView.view numbered plain true 10 5 changed DocView.empty).Lines)
    Assert.Equal(3, DocView.rowOfLine numbered 10 changed 3)
    // and back
    Assert.Equal<string list>([ "1 a"; "2 b"; "3 c" ], (DocView.view numbered plain true 10 5 [ "a"; "b"; "c" ] DocView.empty).Lines)

[<Fact>]
let ``unchanged lines are reused across widths when not wrapping, and wrapped again when wrapping`` () =
    let lines = [ "one two three four"; "five" ]
    Assert.Equal(4, (DocView.position noBar 9 5 lines DocView.empty).Total)
    Assert.Equal(3, (DocView.position noBar 13 5 lines DocView.empty).Total)
    let changed = [ "one two three four"; "five six seven" ]
    Assert.Equal(4, (DocView.position noBar 13 5 changed DocView.empty).Total)
    Assert.Equal(2, (DocView.position cut 9 5 changed DocView.empty).Total)
    Assert.Equal(18, (DocView.position cut 30 5 changed DocView.empty).Widest)

[<Fact>]
let ``changed lines are wrapped again`` () =
    let lines = [ "one two three four" ]
    Assert.Equal(3, (DocView.position noBar 9 5 lines DocView.empty).Total)
    Assert.Equal(1, (DocView.position noBar 9 5 [ "one" ] DocView.empty).Total)
    Assert.Equal(2, (DocView.position noBar 13 5 lines DocView.empty).Total)
    Assert.Equal(1, (DocView.position cut 9 5 lines DocView.empty).Total)

// ---- hints ------------------------------------------------------------------------------------------------------

[<Fact>]
let ``hints follow the glyph set`` () =
    Assert.Equal("↑↓ scroll", List.head (DocView.hints options plain))
    Assert.Equal("Up/Down scroll", List.head (DocView.hints options ascii))

[<Fact>]
let ``hints name sideways scrolling only when lines are not wrapped`` () =
    Assert.DoesNotContain("←→ sideways", DocView.hints options plain)
    Assert.Contains("←→ sideways", DocView.hints cut plain)
    Assert.Contains("Left/Right sideways", DocView.hints cut ascii)

// ---- in a program -----------------------------------------------------------------------------------------------

type private Model = { Doc: DocView; Size: Size }

// The document fills the screen but the last line, a status line with the position.
let private program: Program<Model, unit> =
    let docHeight (s: Size) = max 1 (s.Height - 1)

    Program.ofEvents
        (fun size -> { Doc = DocView.empty; Size = size }, Cmd.none)
        (fun e m ->
            match e with
            | Event.Key k ->
                let u = DocView.update options m.Size.Width (docHeight m.Size) doc k m.Doc
                if u.Outcome = KeyOutcome.Cancelled then m, Cmd.Quit else { m with Doc = u.State }, Cmd.none
            | Event.Mouse mouse ->
                { m with Doc = (DocView.updateMouse options m.Size.Width (docHeight m.Size) doc mouse m.Doc).State }, Cmd.none
            | Event.Resize s -> { m with Size = s }, Cmd.none
            | _ -> m, Cmd.none)
        (fun size m ->
            let h = docHeight size
            let p = DocView.position options size.Width h doc m.Doc
            let where = string (p.First + 1) + "-" + string (p.First + p.Shown) + "/" + string p.Total + " " + string (DocView.percent p) + "%"
            let body = (DocView.view options plain true size.Width h doc m.Doc).Lines
            Frame.ofLines (body @ [ StatusLine.view plain ThemeElement.Info size.Width where (DocView.hints options plain) ]))

[<Fact>]
let ``a viewer program: keys, the wheel, a click on the bar and a resize`` () =
    let cues =
        [ send (press KeyCode.PageDown)
          send (wheelDown 3 2)
          send (click 23 2) // the middle of the bar: the middle of the document
          send (Input.Event(Event.Resize(size 24 4)))
          send (press KeyCode.End)
          send (press KeyCode.Escape) ]

    let r = Scripted.run { ScreenSize = size 24 6; Mode = Mode.AlternateScreen } program cues
    verify "tui/docview-program-frames.txt" (framesText r.Frames)
    Assert.True r.Quit
    Assert.Contains("38-40/40 100%", text (List.last r.Frames))
