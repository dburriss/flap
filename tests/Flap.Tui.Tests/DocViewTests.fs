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
    Assert.Equal({ First = 0; Shown = 2; Total = 4 }, p)
    let s, _ = feed options long DocView.empty [ key KeyCode.End ]
    Assert.Equal(2, (DocView.update options 20 2 long (key KeyCode.End) DocView.empty).State.Scroll)
    ignore s
    // unwrapped, a line is a row and is cut with an ellipsis
    let cut = { noBar with Wrap = false }
    Assert.Equal(2, (DocView.position cut 20 2 long DocView.empty).Total)
    Assert.Equal("one two three four …", (DocView.view cut plain true 20 2 long DocView.empty).Lines.Head)

[<Fact>]
let ``position and percent say where the view is`` () =
    let at n = DocView.position options 20 10 doc { Scroll = n }
    Assert.Equal({ First = 0; Shown = 10; Total = 40 }, at 0)
    Assert.Equal(0, DocView.percent (at 0))
    Assert.Equal(50, DocView.percent (at 15))
    Assert.Equal(100, DocView.percent (at 30))
    // a stale scroll past the end is clamped
    Assert.Equal({ First = 30; Shown = 10; Total = 40 }, at 99)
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
          section "middle" (DocView.view options plain true 20 6 doc { Scroll = 17 })
          section "bottom" (DocView.view options plain true 20 6 doc { Scroll = 99 })
          section "ascii" (DocView.view options ascii true 20 6 doc { Scroll = 17 })
          section "no scrollbar" (DocView.view noBar plain true 20 6 doc { Scroll = 3 })
          section "fits: no bar" (DocView.view options plain true 20 6 [ "a"; "b" ] DocView.empty)
          section "wrapped, indent kept" (DocView.view options plain true 24 8 (json |> List.map Width.stripAnsi) DocView.empty)
          section "styled lines, focused thumb in colour" (DocView.view options colour true 24 4 json { Scroll = 1 })
          section "styled lines, unfocused" (DocView.view options colour false 24 4 json { Scroll = 1 })
          section "width 1" (DocView.view options plain true 1 3 doc DocView.empty) ]
        |> String.concat "\n"

    verify "tui/docview-view.txt" text

[<Fact>]
let ``no line is wider than the width or more lines than the height, at any size and place`` () =
    let lines = json @ doc

    for width in 1..30 do
        for height in 1..8 do
            for scroll in [ 0; 3; 50 ] do
                for o in [ options; noBar; { options with Wrap = false } ] do
                    let f = DocView.view o colour true width height lines { Scroll = scroll }
                    let who = $"w{width} h{height} s{scroll}"
                    Assert.True(f.Lines.Length <= height, who)
                    Assert.True(f.Lines |> List.forall (fun l -> Width.display l <= width), who)
                    Assert.True(f.Cursor.IsNone, who)

[<Fact>]
let ``the thumb is at the top at the top, at the bottom at the bottom, and there is always one`` () =
    let thumbRows (scroll: int) =
        (DocView.view options plain true 20 10 doc { Scroll = scroll }).Lines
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
    Assert.Equal(2, (DocView.updateMouse options 20 10 doc (m MouseAction.WheelUp) { Scroll = 5 }).State.Scroll)
    Assert.Equal(0, (DocView.updateMouse options 20 10 doc (m MouseAction.WheelUp) { Scroll = 1 }).State.Scroll)
    Assert.Equal(1, (DocView.updateMouse { options with WheelStep = 1 } 20 10 doc (m MouseAction.WheelDown) DocView.empty).State.Scroll)

    let click column row = MouseEvent.press MouseButton.Left column row
    Assert.Equal(30, (DocView.updateMouse options 20 10 doc (click 19 9) DocView.empty).State.Scroll)
    Assert.Equal(0, (DocView.updateMouse options 20 10 doc (click 19 0) { Scroll = 20 }).State.Scroll)
    Assert.Equal(KeyOutcome.Moved, (DocView.updateMouse options 20 10 doc (click 19 5) DocView.empty).Outcome)

    for e in [ click 5 5; click 19 10; MouseEvent.release MouseButton.Left 19 5; { click 19 5 with Ctrl = true } ] do
        Assert.Equal(KeyOutcome.Ignored, (DocView.updateMouse options 20 10 doc e DocView.empty).Outcome)

    // no bar, no bar clicks
    Assert.Equal(KeyOutcome.Ignored, (DocView.updateMouse noBar 20 10 doc (click 19 5) DocView.empty).Outcome)

// ---- hints ------------------------------------------------------------------------------------------------------

[<Fact>]
let ``hints follow the glyph set`` () =
    Assert.Equal("↑↓ scroll", List.head (DocView.hints options plain))
    Assert.Equal("Up/Down scroll", List.head (DocView.hints options ascii))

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
