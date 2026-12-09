/// `TextInput`: key sequences against the state (table driven), the view as snapshots, and a program that uses it
/// run with `Scripted.run`.
module Flap.Tui.Tests.TextInputTests

open Xunit
open Flap.Console
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

// ---- a tiny key script: plain text is typed; <Left>, <C-a>, <A-b>, <BS> ... are keys ----------------------------

let private named (name: string) : KeyPress =
    let code =
        match name with
        | "Left" -> KeyCode.Left
        | "Right" -> KeyCode.Right
        | "Up" -> KeyCode.Up
        | "Home" -> KeyCode.Home
        | "End" -> KeyCode.End
        | "BS" -> KeyCode.Backspace
        | "Del" -> KeyCode.Delete
        | "Enter" -> KeyCode.Enter
        | "Esc" -> KeyCode.Escape
        | "Tab" -> KeyCode.Tab
        | other -> KeyCode.Char other

    KeyPress.plain code

let private token (t: string) : KeyPress =
    if t.StartsWith "C-" then KeyPress.withCtrl (named (t.Substring 2))
    elif t.StartsWith "A-" then KeyPress.withAlt (named (t.Substring 2))
    elif t.StartsWith "S-" then KeyPress.withShift (named (t.Substring 2))
    else named t

/// `"ab<Left>c"` is the keys a, b, Left, c.
let private keys (script: string) : KeyPress list =
    let rec go (i: int) (acc: KeyPress list) =
        if i >= script.Length then
            List.rev acc
        elif script.[i] = '<' then
            let close = script.IndexOf('>', i)
            go (close + 1) (token (script.Substring(i + 1, close - i - 1)) :: acc)
        else
            go (i + 1) (KeyPress.ofChar (string script.[i]) :: acc)

    go 0 []

/// The state and the outcome of every key, after feeding `script` to `state`.
let private feed (options: TextInputOptions) (state: TextInput) (script: string) : TextInput * KeyOutcome list =
    keys script
    |> List.fold
        (fun (s, outcomes) k ->
            let u = TextInput.update options k s
            u.State, outcomes @ [ u.Outcome ])
        (state, [])

let private run (script: string) : TextInput = fst (feed TextInput.options TextInput.empty script)

/// The text with `|` at the cursor, so a case reads as what the user sees.
let private shown (s: TextInput) : string =
    let gs = Width.graphemes s.Buffer.Text
    String.concat "" (List.truncate s.Buffer.Cursor gs) + "|" + String.concat "" (List.skip s.Buffer.Cursor gs)

let private cases (rows: (string * string) list) : obj[] list =
    rows |> List.map (fun (script, expected) -> [| box script; box expected |])

let editing =
    cases
        [ "abc", "abc|"
          "abc<Left>", "ab|c"
          "abc<Left><Left><Left><Left>", "|abc"
          "abc<Right>", "abc|"
          "abc<Left>X", "abX|c"
          "abc<Home>", "|abc"
          "abc<Home><End>", "abc|"
          "abc<C-a>", "|abc"
          "abc<C-a><C-e>", "abc|"
          "abc<C-a><C-f>", "a|bc"
          "abc<C-b>", "ab|c"
          "abc<BS>", "ab|"
          "abc<C-h>", "ab|"
          "<BS>", "|"
          "abc<Home><Del>", "|bc"
          "abc<Home><C-d>", "|bc"
          "abc<Del>", "abc|"
          "ab<Left>X<BS>", "a|b"
          // wide characters and a combined grapheme are one step
          "日本<Left>", "日|本"
          "日本<Left><BS>", "|本"
          "éx<Left><Left>", "|éx" ]

[<Theory>]
[<MemberData(nameof editing)>]
let ``keys edit the text and move the cursor`` (script: string) (expected: string) =
    Assert.Equal(expected, shown (run script))

let words =
    cases
        [ "one two three<C-Left>", "one two |three"
          "one two three<C-Left><C-Left>", "one |two three"
          "one two three<A-Left>", "one two |three"
          "one two three<A-b>", "one two |three"
          "one two three<Home><C-Right>", "one| two three"
          "one two three<Home><A-Right>", "one| two three"
          "one two three<Home><A-f>", "one| two three"
          "one two three<C-w>", "one two |"
          "one two three<A-BS>", "one two |"
          "one two three<Home><A-d>", "| two three"
          "one two three<Home><C-Right><C-Right><A-d>", "one two|"
          "foo.bar<C-w>", "foo.|"
          "one two<C-k>", "one two|"
          "one two<Home><C-Right><C-k>", "one|"
          "one two<C-u>", "|"
          "one two<Left><Left><Left><C-u>", "|two"
          "  <C-w>", "|" ]

[<Theory>]
[<MemberData(nameof words)>]
let ``word moves and kills`` (script: string) (expected: string) =
    Assert.Equal(expected, shown (run script))

[<Fact>]
let ``paste inserts at the cursor as one line`` () =
    let s = run "ab<Left>"
    let u = TextInput.updatePaste TextInput.options "X\r\nY\tZ\u001b[31m" s
    Assert.Equal("aX Y Z|b", shown u.State)
    Assert.Equal(KeyOutcome.Edited, u.Outcome)

[<Fact>]
let ``an empty paste changes nothing`` () =
    let u = TextInput.updatePaste TextInput.options "" (run "ab")
    Assert.Equal("ab|", shown u.State)
    Assert.Equal(KeyOutcome.Moved, u.Outcome)

[<Fact>]
let ``outcomes: edits, moves and nothing to do`` () =
    let _, outcomes = feed TextInput.options TextInput.empty "a<Left><Left><BS><Right><Del>"
    Assert.Equal<KeyOutcome list>(
        [ KeyOutcome.Edited // a
          KeyOutcome.Moved // Left
          KeyOutcome.Moved // Left at the start
          KeyOutcome.Moved // Backspace at the start
          KeyOutcome.Moved // Right
          KeyOutcome.Moved ], // Delete at the end has nothing to remove
        outcomes
    )

[<Fact>]
let ``Enter and Escape are reported and change nothing`` () =
    let s = run "abc<Left>"

    for script, expected in [ "<Enter>", KeyOutcome.Submitted; "<Esc>", KeyOutcome.Cancelled ] do
        let after, outcomes = feed TextInput.options s script
        Assert.Equal<KeyOutcome list>([ expected ], outcomes)
        Assert.Equal(s, after)
        Assert.False(KeyOutcome.consumed expected)

[<Fact>]
let ``keys that are not the input's are ignored and never inserted`` () =
    let s = run "abc<Left>"

    for script in [ "<Tab>"; "<Up>"; "<C-c>"; "<A-x>"; "<C-x>"; "<S-Left>"; "<A-Enter>" ] do
        let after, outcomes = feed TextInput.options s script
        Assert.Equal<KeyOutcome list>([ KeyOutcome.Ignored ], outcomes)
        Assert.Equal(s, after)

[<Fact>]
let ``Ctrl+D on an empty input is ignored, so a parent can use it as end of input`` () =
    let _, outcomes = feed TextInput.options TextInput.empty "<C-d>"
    Assert.Equal<KeyOutcome list>([ KeyOutcome.Ignored ], outcomes)

[<Fact>]
let ``a shifted character is inserted`` () =
    let u = TextInput.update TextInput.options (KeyPress.withShift (KeyPress.ofChar "A")) TextInput.empty
    Assert.Equal("A|", shown u.State)

[<Fact>]
let ``max length keeps what fits, for typing and for a paste`` () =
    let options = { TextInput.options with MaxLength = Some 5 }
    let s, outcomes = feed options TextInput.empty "abcdefg"
    Assert.Equal("abcde|", shown s)
    Assert.Equal<KeyOutcome list>(List.replicate 5 KeyOutcome.Edited @ List.replicate 2 KeyOutcome.Moved, outcomes)
    let u = TextInput.updatePaste options "XYZ" (run "ab<Left>")
    Assert.Equal("aXYZ|b", shown u.State)
    let full = TextInput.updatePaste options "XYZ" (TextInput.init "abcde")
    Assert.Equal("abcde|", shown full.State)

[<Fact>]
let ``max length counts graphemes`` () =
    let options = { TextInput.options with MaxLength = Some 2 }
    let s, _ = feed options TextInput.empty "日本語"
    Assert.Equal("日本|", shown s)

[<Fact>]
let ``a filter can accept, rewrite or refuse an edit`` () =
    let digitsOnly (t: string) = if t |> Seq.forall System.Char.IsDigit then Some t else None
    let digits = { TextInput.options with Filter = Some digitsOnly }
    let s, outcomes = feed digits TextInput.empty "1a2"
    Assert.Equal("12|", shown s)
    Assert.Equal<KeyOutcome list>([ KeyOutcome.Edited; KeyOutcome.Ignored; KeyOutcome.Edited ], outcomes)

    let lower = { TextInput.options with Filter = Some(fun t -> Some(t.ToLowerInvariant())) }
    let s, _ = feed lower TextInput.empty "aBc"
    Assert.Equal("abc|", shown s)

[<Fact>]
let ``a masked input edits the real text`` () =
    let options = { TextInput.options with Echo = EchoMode.Masked '•' }
    let s, _ = feed options TextInput.empty "abc<Left>X"
    Assert.Equal("abX|c", shown s)

// ---- view ----------------------------------------------------------------------------------------------------

let private plain = Ask.defaultLook ColourLevel.NoColour
let private ascii = { plain with Glyphs = GlyphSet.Ascii }
let private colour = Ask.defaultLook ColourLevel.Colour16

/// The frame as the snapshot shows it, with escapes visible.
let private picture (frame: Frame) : string = (frameText frame).Replace("\u001b", "\\e")

let private section (title: string) (frame: Frame) : string = title + "\n" + picture frame + "\n"

let private prompted = { TextInput.options with Prompt = "> " }

[<Fact>]
let ``view snapshots`` () =
    let long = TextInput.init "the quick brown fox jumps"

    let atStart = { long with Buffer = EditBuffer.toStart long.Buffer }
    let middle = { long with Buffer = { long.Buffer with Cursor = 10 } }

    let text =
        [ section "focused" (TextInput.view prompted plain true 20 (TextInput.init "hello"))
          section "unfocused, no colour" (TextInput.view prompted plain false 20 (TextInput.init "hello"))
          section "focused, colour" (TextInput.view prompted colour true 20 (TextInput.init "hello"))
          section "unfocused, colour" (TextInput.view prompted colour false 20 (TextInput.init "hello"))
          section "cursor in the middle" (TextInput.view prompted plain true 20 (run "hello<Left><Left>"))
          section
              "placeholder, focused"
              (TextInput.view { prompted with Placeholder = "type here" } plain true 20 TextInput.empty)
          section
              "placeholder, unfocused, colour"
              (TextInput.view { prompted with Placeholder = "type here" } colour false 20 TextInput.empty)
          section "placeholder cut to the width" (TextInput.view { prompted with Placeholder = "a very long placeholder" } plain true 10 TextInput.empty)
          section "long text, cursor at the end" (TextInput.view prompted plain true 12 long)
          section "long text, cursor at the start" (TextInput.view prompted plain true 12 atStart)
          section "long text, cursor in the middle (no stored start)" (TextInput.view prompted plain true 12 middle)
          section "wide characters" (TextInput.view prompted plain true 9 (TextInput.init "日本語日本語"))
          section "wide character under the cursor" (TextInput.view prompted plain true 8 (run "日本語<Left>"))
          section "masked" (TextInput.view { prompted with Echo = EchoMode.Masked '•' } plain true 20 (TextInput.init "secret"))
          section "masked, ascii glyphs" (TextInput.view { prompted with Echo = EchoMode.Masked '•' } ascii true 20 (TextInput.init "secret"))
          section "masked with your own mask" (TextInput.view { prompted with Echo = EchoMode.Masked '#' } plain true 20 (TextInput.init "secret"))
          section "silent" (TextInput.view { prompted with Echo = EchoMode.Silent } plain true 20 (TextInput.init "secret"))
          section "no prompt" (TextInput.view TextInput.options plain true 10 (TextInput.init "abc"))
          section "width 3 drops a prompt that leaves no room" (TextInput.view { prompted with Prompt = "Name: " } plain true 3 (TextInput.init "abcd"))
          section "width 1" (TextInput.view prompted plain true 1 (TextInput.init "abc"))
          section "width 0" (TextInput.view prompted plain true 0 (TextInput.init "abc")) ]
        |> String.concat "\n"

    verify "tui/textinput-view.txt" text

[<Fact>]
let ``the cursor column counts wide characters as two`` () =
    let frame = TextInput.view prompted plain true 20 (TextInput.init "日本")
    Assert.Equal(Some { Row = 0; Column = 6 }, frame.Cursor)

[<Fact>]
let ``the cursor is hidden when unfocused`` () =
    Assert.Equal(None, (TextInput.view prompted plain false 20 (TextInput.init "x")).Cursor)

[<Fact>]
let ``a long line keeps the cursor in view whatever the width`` () =
    let state = TextInput.init "the quick brown fox jumps over the lazy dog"

    for width in 1..30 do
        for cursor in 0 .. state.Buffer.Text.Length do
            let s = { state with Buffer = { state.Buffer with Cursor = cursor } }
            let frame = TextInput.view prompted plain true width s
            let line = frame.Lines.Head
            Assert.True(Width.display line <= width, "width " + string width + " cursor " + string cursor)
            let c = frame.Cursor.Value.Column
            Assert.True(c >= 0 && c < max 1 width, "width " + string width + " cursor " + string cursor + " column " + string c)

[<Fact>]
let ``reveal keeps the window still while the cursor moves inside it`` () =
    let options = prompted
    let width = 12
    let s = TextInput.init "the quick brown fox jumps"
    let s = TextInput.reveal options plain width s
    let before = s.Start
    // moving left a few characters stays inside the window, so it must not scroll
    let moved = feed options s "<Left><Left><Left>" |> fst |> TextInput.reveal options plain width
    Assert.Equal(before, moved.Start)
    // without reveal the stored start stays 0, and the window is chosen again each frame
    Assert.Equal(0, (feed options (TextInput.init "the quick brown fox jumps") "<Left>" |> fst).Start)

[<Fact>]
let ``a parent shifts the cursor to where it places the input`` () =
    let frame = TextInput.view prompted plain true 20 (TextInput.init "ab") |> Frame.shiftCursor 3 5
    Assert.Equal(Some { Row = 3; Column = 9 }, frame.Cursor)
    Assert.Equal(None, (Frame.ofLines [ "x" ] |> Frame.shiftCursor 1 1).Cursor)

// ---- in a program, with Scripted.run -------------------------------------------------------------------------

type private Model =
    { Field: TextInput
      Submitted: string option }

let private options = { TextInput.options with Prompt = "Filter: "; Placeholder = "type to filter" }

let private fieldProgram: Program<Model, unit> =
    { Init = fun _ -> { Field = TextInput.empty; Submitted = None }, Cmd.none
      Update =
        fun input m ->
            let apply (u: Updated<TextInput>) = { m with Field = TextInput.reveal options plain 20 u.State }

            match input with
            | Input.Event(Event.Key k) ->
                let u = TextInput.update options k m.Field

                match u.Outcome with
                | KeyOutcome.Submitted -> { apply u with Submitted = Some(TextInput.text u.State) }, Cmd.Quit
                | KeyOutcome.Cancelled -> { apply u with Field = TextInput.clear u.State }, Cmd.none
                | _ -> apply u, Cmd.none
            | Input.Event(Event.Paste p) -> apply (TextInput.updatePaste options p m.Field), Cmd.none
            | _ -> m, Cmd.none
      View =
        fun size m ->
            // a title row above the field: the field's cursor moves down by one row
            let field = TextInput.view options plain true (min 20 size.Width) m.Field |> Frame.shiftCursor 1 0
            { field with Lines = "Search" :: field.Lines }
      Subscribe = fun _ -> [] }

let private fieldOptions = { ScreenSize = size 24 4; Mode = Mode.AlternateScreen }

[<Fact>]
let ``a program with a text input: frames and the reported cursor`` () =
    let cues =
        typed "fo"
        @ [ send (Input.Event(Event.Key(KeyPress.withCtrl (KeyPress.ofChar "a")))) ]
        @ typed "x"
        @ [ send (Input.Event(Event.Paste "bar\nbaz")); send (press KeyCode.Escape) ]
        @ typed "ok"
        @ [ send (press KeyCode.Left); send (press KeyCode.Enter) ]

    let r = Scripted.run fieldOptions fieldProgram cues
    verify "tui/textinput-program-frames.txt" (framesText r.Frames)
    Assert.True r.Quit
    Assert.Equal(Some "ok", r.Model.Submitted)
