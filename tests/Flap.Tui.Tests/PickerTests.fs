/// `Picker`: key sequences against the state, the view as snapshots, and a program with a `TextInput` filter above
/// a `Picker` in a `Region` column run with `Scripted.run`.
module Flap.Tui.Tests.PickerTests

open Xunit
open Flap.Console
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

let private items = [ for i in 1..30 -> "item " + string i ]
let private options = Picker.options id
let private multi = { options with Multi = true }
let private key (code: KeyCode) = KeyPress.plain code
let private ctrl (c: string) = KeyPress.withCtrl (KeyPress.ofChar c)
let private space = KeyPress.ofChar " "

let private feed (o: PickerOptions<string>) (query: string) (state: Picker) (presses: KeyPress list) =
    presses
    |> List.fold
        (fun (s, outcomes) p ->
            let u = Picker.update o items query p s
            u.State, outcomes @ [ u.Outcome ])
        (state, [])

let private page5 = Picker.withPage 5 Picker.empty

// ---- moving ---------------------------------------------------------------------------------------------------

[<Fact>]
let ``arrows and ctrl p n move by one and clamp at the ends`` () =
    let s, outcomes =
        feed options "" page5 [ key KeyCode.Up; key KeyCode.Down; ctrl "n"; ctrl "n"; ctrl "p" ]

    Assert.Equal(2, s.Cursor) // clamped at 0, then 1, 2, 3, back to 2
    Assert.True(outcomes |> List.forall ((=) KeyOutcome.Moved))
    let s, _ = feed options "" Picker.empty [ key KeyCode.End; key KeyCode.Down ]
    Assert.Equal(29, s.Cursor)

[<Fact>]
let ``wrap goes round the ends`` () =
    let w = { options with Wrap = true }
    Assert.Equal(29, (fst (feed w "" page5 [ key KeyCode.Up ])).Cursor)
    Assert.Equal(0, (fst (feed w "" page5 [ key KeyCode.End; key KeyCode.Down ])).Cursor)

[<Fact>]
let ``paging moves by the page and stops at the ends, wrap or not`` () =
    let w = { options with Wrap = true }

    for o in [ options; w ] do
        let s, _ = feed o "" page5 [ key KeyCode.PageDown; key KeyCode.PageDown ]
        Assert.Equal(10, s.Cursor)
        Assert.Equal(0, (fst (feed o "" s [ key KeyCode.PageUp; key KeyCode.PageUp; key KeyCode.PageUp ])).Cursor)
        Assert.Equal(29, (fst (feed o "" page5 [ key KeyCode.End; key KeyCode.PageDown ])).Cursor)
        Assert.Equal(0, (fst (feed o "" s [ key KeyCode.Home ])).Cursor)

[<Fact>]
let ``vi keys only with the option, and characters are otherwise left to the parent`` () =
    let j = KeyPress.ofChar "j"
    let u = Picker.update options items "" j page5
    Assert.Equal(KeyOutcome.Ignored, u.Outcome)
    Assert.Equal(0, u.State.Cursor)
    let u = Picker.update { options with ViKeys = true } items "" j page5
    Assert.Equal(KeyOutcome.Moved, u.Outcome)
    Assert.Equal(1, u.State.Cursor)

[<Fact>]
let ``unbound keys are ignored`` () =
    for p in [ key KeyCode.Tab; KeyPress.ofChar "x"; ctrl "c"; key KeyCode.Left; KeyPress.withShift (key KeyCode.Up) ] do
        Assert.Equal(KeyOutcome.Ignored, (Picker.update options items "" p page5).Outcome)

// ---- the filter changes the count ------------------------------------------------------------------------------

[<Fact>]
let ``a cursor past the end of a shorter filtered list is clamped`` () =
    let s, _ = feed options "" page5 [ key KeyCode.End ]
    // "item 2" matches item 2 and item 20-29: 11 rows
    let u = Picker.update options items "item 2" (key KeyCode.Up) s
    Assert.Equal(9, u.State.Cursor)
    // a stale cursor reads as the last row
    Assert.Equal(Some(28, "item 29"), Picker.current options items "item 2" { s with Cursor = 99 })

[<Fact>]
let ``reset puts the cursor on the first row`` () =
    Assert.Equal(0, (Picker.reset { page5 with Cursor = 7 }).Cursor)

[<Fact>]
let ``current is the filtered row with its original index`` () =
    let s = { page5 with Cursor = 1 }
    Assert.Equal(Some(9, "item 10"), Picker.current options items "item 1" s)
    Assert.Equal(None, Picker.current options items "zzz" s)

// ---- Enter, Escape, Space ---------------------------------------------------------------------------------------

[<Fact>]
let ``Enter submits; single with no rows is ignored, multi still submits`` () =
    Assert.Equal(KeyOutcome.Submitted, (Picker.update options items "" (key KeyCode.Enter) page5).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (Picker.update options items "zzz" (key KeyCode.Enter) page5).Outcome)
    Assert.Equal(KeyOutcome.Submitted, (Picker.update multi items "zzz" (key KeyCode.Enter) page5).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (Picker.update options [] "" (key KeyCode.Enter) page5).Outcome)

[<Fact>]
let ``single: Escape cancels, Space and the multi keys are ignored`` () =
    Assert.Equal(KeyOutcome.Cancelled, (Picker.update options items "" (key KeyCode.Escape) page5).Outcome)

    for p in [ space; ctrl "a"; ctrl "d" ] do
        Assert.Equal(KeyOutcome.Ignored, (Picker.update options items "" p page5).Outcome)

[<Fact>]
let ``Space toggles the row under the cursor`` () =
    let s, outcomes = feed multi "" page5 [ space; key KeyCode.Down; key KeyCode.Down; space; space ]
    Assert.Equal<KeyOutcome list>([ KeyOutcome.Edited; KeyOutcome.Moved; KeyOutcome.Moved; KeyOutcome.Edited; KeyOutcome.Edited ], outcomes)
    Assert.Equal<string list>([ "item 1" ], Picker.chosen items s)
    Assert.Equal(KeyOutcome.Moved, (Picker.update multi items "zzz" space page5).Outcome)

[<Fact>]
let ``a choice survives a filter and is found by its original index`` () =
    let s, _ = feed multi "item 2" page5 [ key KeyCode.Down; space ]
    Assert.Equal<string list>([ "item 20" ], Picker.chosen items s)
    // with the filter cleared, the same item shows as chosen and a second Space un-chooses it
    let s, _ = feed multi "" (Picker.reset s) (List.replicate 19 (key KeyCode.Down) @ [ space ])
    Assert.True(Set.isEmpty s.Chosen)

[<Fact>]
let ``Ctrl+A chooses and Ctrl+D clears the visible rows only`` () =
    let s, outcomes = feed multi "item 2" page5 [ ctrl "a"; ctrl "a" ]
    Assert.Equal<KeyOutcome list>([ KeyOutcome.Edited; KeyOutcome.Moved ], outcomes)
    Assert.Equal(11, s.Chosen.Count)
    let s, _ = feed multi "item 1" s [ ctrl "a" ]
    Assert.Equal(22, s.Chosen.Count) // item 1 and 10-19 added to item 2 and 20-29
    let s, outcomes = feed multi "item 2" s [ ctrl "d"; ctrl "d" ]
    Assert.Equal<KeyOutcome list>([ KeyOutcome.Edited; KeyOutcome.Moved ], outcomes)
    Assert.Equal<string list>([ "item 1"; "item 10"; "item 11"; "item 12"; "item 13"; "item 14"; "item 15"; "item 16"; "item 17"; "item 18"; "item 19" ], Picker.chosen items s)

[<Fact>]
let ``Escape clears the chosen items first, then cancels; EscClears off always cancels`` () =
    let s, _ = feed multi "" page5 [ space ]
    let u = Picker.update multi items "zzz" (key KeyCode.Escape) s // also clears what the filter hides
    Assert.Equal(KeyOutcome.Edited, u.Outcome)
    Assert.True(Set.isEmpty u.State.Chosen)
    Assert.Equal(KeyOutcome.Cancelled, (Picker.update multi items "" (key KeyCode.Escape) u.State).Outcome)
    let u = Picker.update { multi with EscClears = false } items "" (key KeyCode.Escape) s
    Assert.Equal(KeyOutcome.Cancelled, u.Outcome)
    Assert.Equal(1, u.State.Chosen.Count)

[<Fact>]
let ``an empty list: moves do nothing and nothing throws`` () =
    for p in [ key KeyCode.Up; key KeyCode.Down; key KeyCode.PageDown; key KeyCode.End; space; ctrl "a" ] do
        for o in [ options; multi; { multi with Wrap = true } ] do
            let u = Picker.update o ([]: string list) "" p Picker.empty
            Assert.Equal(0, u.State.Cursor)

// ---- view ------------------------------------------------------------------------------------------------------

let private plain = Ask.defaultLook ColourLevel.NoColour
let private ascii = { plain with Glyphs = GlyphSet.Ascii }
let private colour = Ask.defaultLook ColourLevel.Colour16

let private section (title: string) (frame: Frame) : string =
    title + "\n" + (frameText frame).Replace("\u001b", "\\e") + "\n"

let private at (cursor: int) = { Picker.empty with Cursor = cursor }

[<Fact>]
let ``view snapshots`` () =
    let v o look focused w h query s = Picker.view o look focused w h items query s
    let picked = { Picker.empty with Cursor = 2; Chosen = set [ 0; 2; 5 ] }

    let wide = [ "日本語のラベル"; "short"; "😀 emoji row" ]

    let text =
        [ section "start, 5 rows" (v options plain true 20 5 "" (at 0))
          section "middle" (v options plain true 20 5 "" (at 14))
          section "end" (v options plain true 20 5 "" (at 29))
          section "height 10" (v options plain true 20 10 "" (at 3))
          section "height 2 (no footer)" (v options plain true 20 2 "" (at 14))
          section "height 1" (v options plain true 20 1 "" (at 14))
          section "height 0" (v options plain true 20 0 "" (at 0))
          section "fits: no footer" (Picker.view options plain true 20 5 [ "a"; "b"; "c" ] "" (at 1))
          section "no footer option" (v { options with ShowPosition = false } plain true 20 5 "" (at 0))
          section "filtered" (v options plain true 20 5 "item 2" (at 1))
          section "no matches" (v options plain true 20 5 "zzz" (at 0))
          section "no items" (Picker.view options plain true 20 5 [] "" (at 0))
          section "multi" (v multi plain true 20 6 "" picked)
          section "multi, ascii" (v multi ascii true 20 6 "" picked)
          section "single, ascii" (v options ascii true 20 3 "" (at 1))
          section "focused, colour" (v multi colour true 20 4 "" picked)
          section "unfocused, colour" (v multi colour false 20 4 "" picked)
          section "unfocused, no colour keeps the pointer" (v options plain false 20 3 "" (at 1))
          section "cut label" (v options plain true 9 3 "" (at 0))
          section "wide characters, width 9" (Picker.view options plain true 9 3 wide "" (at 0))
          section "wide characters, width 6 (cut never splits)" (Picker.view options plain true 6 3 wide "" (at 0))
          section "width 3 (multi drops the box)" (v multi plain true 3 3 "" picked)
          section "width 2 (no room for the pointer)" (v options plain true 2 3 "" (at 1))
          section "width 1" (v options plain true 1 3 "" (at 1))
          section "width 0" (v options plain true 0 3 "" (at 1))
          section "cursor past the end is clamped" (v options plain true 20 3 "item 2" (at 99)) ]
        |> String.concat "\n"

    verify "tui/picker-view.txt" text

[<Fact>]
let ``the cursor row is always in the window and no line is wider than the width`` () =
    for height in 1..12 do
        for width in 1..14 do
            for cursor in 0..29 do
                let f = Picker.view multi plain true width height items "" (at cursor)
                let who = "h" + string height + " w" + string width + " c" + string cursor
                Assert.True(List.length f.Lines <= height, who)
                Assert.True(f.Lines |> List.forall (fun l -> Width.display l <= width), who)
                Assert.True(f.Cursor.IsNone, who)

                // the row of the cursor is in view: its label (cut) is found when a pointer fits
                if width >= 8 then
                    let pointerRows = f.Lines |> List.filter (fun l -> l.StartsWith "❯")
                    Assert.Equal(1, pointerRows.Length)

[<Fact>]
let ``pageOf follows the footer rule`` () =
    Assert.Equal(9, Picker.pageOf options 10)
    Assert.Equal(2, Picker.pageOf options 2)
    Assert.Equal(1, Picker.pageOf options 0)
    Assert.Equal(10, Picker.pageOf { options with ShowPosition = false } 10)

// ---- in a program: a TextInput filter above a Picker in a Region column -----------------------------------------

type private Model =
    { Filter: TextInput
      List: Picker
      Size: Size
      FilterFocused: bool
      Chosen: string option }

let private filterOptions = { TextInput.options with Prompt = "/ " }
let private listOptions = { options with ShowPosition = true }
let private heightOfList (s: Size) = max 1 (s.Height - 1) // the filter row

let private program: Program<Model, unit> =
    { Init =
        fun size ->
            { Filter = TextInput.empty
              List = Picker.withPage (Picker.pageOf listOptions (heightOfList size)) Picker.empty
              Size = size
              FilterFocused = true
              Chosen = None },
            Cmd.none
      Update =
        fun input m ->
            let query = TextInput.text m.Filter

            match input with
            | Input.Event(Event.Resize s) ->
                { m with
                    Size = s
                    List = Picker.withPage (Picker.pageOf listOptions (heightOfList s)) m.List },
                Cmd.none
            | Input.Event(Event.Key k) when m.FilterFocused ->
                let u = TextInput.update filterOptions k m.Filter

                match u.Outcome with
                | KeyOutcome.Edited -> { m with Filter = u.State; List = Picker.reset m.List }, Cmd.none
                | KeyOutcome.Moved -> { m with Filter = u.State }, Cmd.none
                | KeyOutcome.Ignored when k = KeyPress.plain KeyCode.Tab -> { m with FilterFocused = false }, Cmd.none
                | KeyOutcome.Ignored ->
                    // arrows and paging go to the list even while typing
                    let l = Picker.update listOptions items query k m.List
                    { m with List = l.State }, Cmd.none
                | _ -> m, Cmd.none
            | Input.Event(Event.Key k) ->
                let l = Picker.update listOptions items query k m.List

                match l.Outcome with
                | KeyOutcome.Submitted ->
                    { m with Chosen = Picker.current listOptions items query l.State |> Option.map snd }, Cmd.Quit
                | _ -> { m with List = l.State }, Cmd.none
            | _ -> m, Cmd.none
      View =
        fun size m ->
            let query = TextInput.text m.Filter
            let filter = TextInput.view filterOptions plain m.FilterFocused size.Width m.Filter

            let region =
                Region.column
                    0
                    [ Region.leaf "filter" (RegionSize.Fixed 1) (fun _ -> filter.Lines.Head)
                      Region.leafIn "list" RegionSize.Fill (fun w h ->
                          String.concat "\n" (Picker.view listOptions plain (not m.FilterFocused) w h items query m.List).Lines) ]

            { Frame.shiftCursor 1 0 filter with Lines = (Region.renderIn region size.Width size.Height).Split('\n') |> List.ofArray }
      Subscribe = fun _ -> [] }

[<Fact>]
let ``a filter above a list in a region: typing narrows, paging moves, a resize keeps the cursor in view`` () =
    let cues =
        [ send (press KeyCode.Down)
          send (press KeyCode.PageDown) ]
        @ typed "item 2"
        @ [ send (press KeyCode.Down)
            send (Input.Event(Event.Resize(size 20 4)))
            send (press KeyCode.PageDown)
            send (press KeyCode.Tab)
            send (press KeyCode.End)
            send (Input.Event(Event.Resize(size 20 9)))
            send (press KeyCode.Enter) ]

    let r = Scripted.run { ScreenSize = size 20 6; Mode = Mode.AlternateScreen } program cues
    verify "tui/picker-program-frames.txt" (framesText r.Frames)
    Assert.True r.Quit
    Assert.Equal(Some "item 29", r.Model.Chosen)

    // the cursor row (marked) is on screen in every frame that has rows
    for f in r.Frames do
        Assert.True(f.Lines |> List.exists (fun l -> l.StartsWith "❯"))
