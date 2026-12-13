/// `Form`: focus order with Tab, Shift+Tab and the arrows, editing, checkboxes, buttons, validation messages that
/// come and go, the mouse, the view as snapshots, and a program run with `Scripted.run` that hosts a multiselect
/// `Picker` beside the form in one focus ring.
module Flap.Tui.Tests.FormTests

open Xunit
open Flap.Console
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

let private fields =
    [ FormField.text "name" "Name"
      FormField.textWith { TextInput.options with Echo = EchoMode.Masked '•' } "secret" "Password"
      FormField.checkbox "terms" "Accept terms"
      FormField.submit "save" "Save"
      FormField.cancel "cancel" "Cancel" ]

let private validate (f: Form) =
    [ if Form.textOf "name" f = "" then "name", "a name is needed"
      if (Form.textOf "secret" f).Length < 4 then "secret", "at least 4 characters"
      if not (Form.isChecked "terms" f) then "terms", "accept the terms to go on" ]

let private options = { Form.options fields with Validate = validate }
let private plain = Ask.defaultLook ColourLevel.NoColour
let private ascii = { plain with Glyphs = GlyphSet.Ascii }
let private colour = Ask.defaultLook ColourLevel.Colour16
let private key (code: KeyCode) = KeyPress.plain code
let private shiftTab = KeyPress.withShift (key KeyCode.Tab)

let private feed (o: FormOptions) (state: Form) (presses: KeyPress list) =
    presses
    |> List.fold
        (fun (s, outcomes) p ->
            let u = Form.update o p s
            u.State, outcomes @ [ u.Outcome ])
        (state, [])

let private typing (text: string) = [ for c in text -> KeyPress.ofChar (string c) ]

// ---- focus ------------------------------------------------------------------------------------------------------

[<Fact>]
let ``Tab and Shift+Tab go round every field; Up and Down and Enter move between fields`` () =
    let start = Form.init options
    Assert.Equal("name", Form.focused start)
    let order = [ 1..5 ] |> List.scan (fun s _ -> (Form.update options (key KeyCode.Tab) s).State) start |> List.map Form.focused
    Assert.Equal<string list>([ "name"; "secret"; "terms"; "save"; "cancel"; "name" ], order)
    Assert.Equal("cancel", Form.focused (fst (feed options start [ shiftTab ])))
    Assert.Equal("terms", Form.focused (fst (feed options start [ key KeyCode.Down; key KeyCode.Enter ])))
    Assert.Equal("name", Form.focused (fst (feed options start [ key KeyCode.Down; key KeyCode.Up ])))

[<Fact>]
let ``without Wrap, Tab past the last field and Shift+Tab before the first are the parent's`` () =
    let o = { options with Wrap = false }
    let last = Form.focusOn "cancel" (Form.init o)
    Assert.Equal(KeyOutcome.Ignored, (Form.update o (key KeyCode.Tab) last).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (Form.update o shiftTab (Form.init o)).Outcome)
    Assert.Equal(KeyOutcome.Moved, (Form.update o shiftTab last).Outcome)

[<Fact>]
let ``Left and Right move between the buttons; Up leaves them`` () =
    let s = Form.focusOn "save" (Form.init options)
    Assert.Equal("cancel", Form.focused (fst (feed options s [ key KeyCode.Right; key KeyCode.Right ])))
    Assert.Equal("save", Form.focused (fst (feed options s [ key KeyCode.Left ])))
    Assert.Equal("terms", Form.focused (fst (feed options s [ key KeyCode.Up ])))

// ---- editing ----------------------------------------------------------------------------------------------------

[<Fact>]
let ``typing edits the focused text field, a paste too; Space toggles a checkbox`` () =
    let s, outcomes = feed options (Form.init options) (typing "Ada")
    Assert.Equal("Ada", Form.textOf "name" s)
    Assert.True(outcomes |> List.forall ((=) KeyOutcome.Edited))
    let s = (Form.updatePaste options " Lovelace" s).State
    Assert.Equal("Ada Lovelace", Form.textOf "name" s)
    let s, _ = feed options s [ key KeyCode.Tab; key KeyCode.Tab; KeyPress.ofChar " " ]
    Assert.True(Form.isChecked "terms" s)
    Assert.False(Form.isChecked "terms" (fst (feed options s [ KeyPress.ofChar " " ])))
    // a paste on a checkbox is not its
    Assert.Equal(KeyOutcome.Ignored, (Form.updatePaste options "x" s).Outcome)
    Assert.True(Form.capturesText options (Form.init options))
    Assert.False(Form.capturesText options s)

[<Fact>]
let ``setText and setChecked are the parent setting values`` () =
    let s = Form.init options |> Form.setText "name" "Grace" |> Form.setChecked "terms" true
    Assert.Equal("Grace", Form.textOf "name" s)
    Assert.True(Form.isChecked "terms" s)
    Assert.Equal("", Form.textOf "nope" s)

// ---- submitting -------------------------------------------------------------------------------------------------

[<Fact>]
let ``Save on an invalid form shows the messages and moves to the first field with one`` () =
    let s = Form.init options |> Form.setText "name" "Ada" |> Form.focusOn "save"
    let u = Form.update options (key KeyCode.Enter) s
    Assert.Equal(KeyOutcome.Edited, u.Outcome)
    Assert.Equal("secret", Form.focused u.State)
    Assert.Equal<string list>([ "secret"; "terms" ], Form.errors u.State |> Map.toList |> List.map fst)
    Assert.Equal(None, Form.pressed u.State)

[<Fact>]
let ``a message goes as soon as its field is fixed, and the others stay`` () =
    let s = (Form.update options (key KeyCode.Enter) (Form.focusOn "save" (Form.init options))).State
    Assert.Equal(3, (Form.errors s).Count)
    let s, _ = feed options s (typing "A")
    Assert.False((Form.errors s).ContainsKey "name")
    Assert.Equal(2, (Form.errors s).Count)
    // a field without a message gets none while typing, before the next Save
    let s, _ = feed options s ([ key KeyCode.Tab ] @ typing "ab")
    Assert.Equal("at least 4 characters", (Form.errors s).["secret"])
    let s, _ = feed options s (typing "cd")
    Assert.False((Form.errors s).ContainsKey "secret")

[<Fact>]
let ``Save on a valid form is Submitted with the button; Cancel and Escape are Cancelled`` () =
    let valid = Form.init options |> Form.setText "name" "Ada" |> Form.setText "secret" "hunter2" |> Form.setChecked "terms" true
    let u = Form.update options (key KeyCode.Enter) (Form.focusOn "save" valid)
    Assert.Equal(KeyOutcome.Submitted, u.Outcome)
    Assert.Equal(Some "save", Form.pressed u.State)
    Assert.True((Form.errors u.State).IsEmpty)
    let c = Form.update options (KeyPress.ofChar " ") (Form.focusOn "cancel" valid)
    Assert.Equal(KeyOutcome.Cancelled, c.Outcome)
    Assert.Equal(Some "cancel", Form.pressed c.State)
    let e = Form.update options (key KeyCode.Escape) valid
    Assert.Equal(KeyOutcome.Cancelled, e.Outcome)
    Assert.Equal(None, Form.pressed e.State)

[<Fact>]
let ``a message for something that is not a field is shown for the whole form`` () =
    let o = { options with Validate = fun _ -> [ "", "the server said no" ] }
    let u = Form.update o (key KeyCode.Enter) (Form.focusOn "save" (Form.init o))
    Assert.Equal(KeyOutcome.Edited, u.Outcome)
    Assert.Equal("save", Form.focused u.State)
    Assert.Contains("the server said no", text (Form.view o plain true 40 u.State))

// ---- view -------------------------------------------------------------------------------------------------------

let private section (title: string) (frame: Frame) : string =
    title + "\n" + (frameText frame).Replace("\u001b", "\\e") + "\n"

[<Fact>]
let ``view snapshots`` () =
    let filled = Form.init options |> Form.setText "name" "Ada" |> Form.setText "secret" "abc" |> Form.setChecked "terms" true
    let invalid = (Form.update options (key KeyCode.Enter) (Form.focusOn "save" (Form.init options))).State

    let text =
        [ section "empty, focused" (Form.view options plain true 40 (Form.init options))
          section "filled, on the checkbox" (Form.view options plain true 40 (Form.focusOn "terms" filled))
          section "on Save" (Form.view options plain true 40 (Form.focusOn "save" filled))
          section "unfocused: no pointer, no cursor" (Form.view options plain false 40 filled)
          section "messages" (Form.view options plain true 40 invalid)
          section "ascii" (Form.view options ascii true 40 invalid)
          section "colour" (Form.view options colour true 40 (Form.focusOn "save" filled))
          section "narrow" (Form.view options plain true 16 filled) ]
        |> String.concat "\n"

    verify "tui/form-view.txt" text

[<Fact>]
let ``height counts the rows the view draws, and no line is wider than the width`` () =
    let invalid = (Form.update options (key KeyCode.Enter) (Form.focusOn "save" (Form.init options))).State

    for s in [ Form.init options; invalid ] do
        for w in 1..50 do
            let f = Form.view options plain true w s
            Assert.Equal(Form.height options s, f.Lines.Length)
            Assert.True(f.Lines |> List.forall (fun l -> Width.display l <= w), string w)

[<Fact>]
let ``the cursor is in the focused text field, after its text`` () =
    let s = Form.init options |> Form.setText "name" "Ada"
    let f = Form.view options plain true 40 s
    let line = (lines f).[0]
    Assert.Equal(Some { Row = 0; Column = line.IndexOf "Ada" + 3 }, f.Cursor)
    Assert.Equal(None, (Form.view options plain false 40 s).Cursor)
    Assert.Equal(None, (Form.view options plain true 40 (Form.focusOn "terms" s)).Cursor)

// ---- mouse ------------------------------------------------------------------------------------------------------

let private clickText (o: FormOptions) (needle: string) (state: Form) =
    let frame = Form.view o plain true 40 state

    match find needle frame with
    | Some(c, r) -> Form.updateMouse o plain 40 (MouseEvent.press MouseButton.Left c r) state
    | None -> failwith (needle + " not in\n" + text frame)

[<Fact>]
let ``a click focuses a text field and puts the cursor there; toggles a checkbox; presses a button`` () =
    let s = Form.init options |> Form.setText "secret" "abcdef"
    let onField = clickText options "Password" s
    Assert.Equal(KeyOutcome.Moved, onField.Outcome)
    Assert.Equal("secret", Form.focused onField.State)

    // on the second mask of the password: the cursor before the second character
    let frame = Form.view options plain true 40 onField.State
    let column, row = (find "••••••" frame).Value
    let inField = Form.updateMouse options plain 40 (MouseEvent.press MouseButton.Left (column + 1) row) onField.State
    Assert.Equal(1, TextInput.cursor inField.State.Texts.["secret"])

    let onBox = clickText options "Accept" s
    Assert.Equal(KeyOutcome.Edited, onBox.Outcome)
    Assert.True(Form.isChecked "terms" onBox.State)
    Assert.Equal("terms", Form.focused onBox.State)

    let save = clickText options "Save" s
    Assert.Equal(KeyOutcome.Edited, save.Outcome) // not valid
    Assert.Equal("name", Form.focused save.State)
    let cancel = clickText options "Cancel" s
    Assert.Equal(KeyOutcome.Cancelled, cancel.Outcome)

[<Fact>]
let ``a click on a message, the gap, between buttons or a modified click is ignored`` () =
    let invalid = (Form.update options (key KeyCode.Enter) (Form.focusOn "save" (Form.init options))).State
    Assert.Equal(KeyOutcome.Ignored, (clickText options "a name is needed" invalid).Outcome)
    let gap = Form.height options invalid - 2
    Assert.Equal(KeyOutcome.Ignored, (Form.updateMouse options plain 40 (MouseEvent.press MouseButton.Left 4 gap) invalid).Outcome)
    let buttons = Form.height options invalid - 1
    Assert.Equal(KeyOutcome.Ignored, (Form.updateMouse options plain 40 (MouseEvent.press MouseButton.Left 39 buttons) invalid).Outcome)
    let ctrl = { MouseEvent.press MouseButton.Left 3 0 with Ctrl = true }
    Assert.Equal(KeyOutcome.Ignored, (Form.updateMouse options plain 40 ctrl invalid).Outcome)

// ---- hints ------------------------------------------------------------------------------------------------------

[<Fact>]
let ``hints follow the focused field, and merge with the program's`` () =
    let s = Form.init options
    Assert.Equal<string list>([ "Enter next"; "Tab next"; "Esc cancel" ], Form.hints options plain s)
    Assert.Equal("Space toggle", List.head (Form.hints options plain (Form.focusOn "terms" s)))
    Assert.Equal("Enter press", List.head (Form.hints options plain (Form.focusOn "save" s)))
    // the form's Esc replaces the program's, and its other hints come after
    Assert.Equal<string list>(
        [ "Enter next"; "Tab next"; "Esc cancel"; "q quit" ],
        StatusLine.merge (Form.hints options plain s) [ "Esc back"; "q quit" ]
    )

// ---- in a program: a form and a multiselect Picker in one focus ring -------------------------------------------------

type private Stop =
    | InForm
    | InList

type private Model =
    { Form: Form
      Tags: Picker
      Focus: Stop
      Size: Size
      Result: string option }

let private signup =
    { Form.options [ FormField.text "name" "Name"; FormField.checkbox "news" "Newsletter"; FormField.submit "ok" "OK" ] with
        Validate = fun f -> [ if Form.textOf "name" f = "" then "name", "required" ]
        Wrap = false }

let private tags = [ "fsharp"; "cli"; "tui"; "aot" ]
let private tagOptions = { Picker.options id with Multi = true; ShowPosition = false }

let private layout (m: Model) =
    Region.row
        2
        [ Region.leafIn "form" RegionSize.Fill (fun w _ -> String.concat "\n" (Form.view signup plain (m.Focus = InForm) w m.Form).Lines)
          Region.leafIn "tags" (RegionSize.Fixed 14) (fun w h -> String.concat "\n" (Picker.view tagOptions plain (m.Focus = InList) w h tags "" m.Tags).Lines) ]

let private program: Program<Model, unit> =
    let submitted (m: Model) =
        let picked = Picker.chosen tags m.Tags |> String.concat ","
        { m with Result = Some(Form.textOf "name" m.Form + " " + string (Form.isChecked "news" m.Form) + " " + picked) }, Cmd.Quit

    Program.ofEvents
        (fun size -> { Form = Form.init signup; Tags = Picker.empty; Focus = InForm; Size = size; Result = None }, Cmd.none)
        (fun e m ->
            match e, m.Focus with
            | Event.Key k, InForm ->
                let u = Form.update signup k m.Form

                match u.Outcome with
                | KeyOutcome.Submitted -> submitted { m with Form = u.State }
                | KeyOutcome.Cancelled -> m, Cmd.Quit
                // Tab past the form's last field: on to the list
                | KeyOutcome.Ignored when k.Code = KeyCode.Tab -> { m with Form = u.State; Focus = InList }, Cmd.none
                | _ -> { m with Form = u.State }, Cmd.none
            | Event.Key k, InList ->
                match k.Code with
                | KeyCode.Tab -> { m with Focus = InForm; Form = Form.focusOn (if k.Shift then "ok" else "name") m.Form }, Cmd.none
                | _ -> { m with Tags = (Picker.update tagOptions tags "" k m.Tags).State }, Cmd.none
            | Event.Mouse mouse, _ ->
                let boxes = Region.place (layout m) m.Size.Width m.Size.Height

                match MouseEvent.hit "form" boxes mouse, MouseEvent.hit "tags" boxes mouse with
                | Some local, _ ->
                    let width = (Layout.box (layout m) "form" m.Size).Value.Width
                    let u = Form.updateMouse signup plain width local m.Form

                    match u.Outcome with
                    | KeyOutcome.Submitted -> submitted { m with Form = u.State; Focus = InForm }
                    | KeyOutcome.Ignored -> m, Cmd.none
                    | _ -> { m with Form = u.State; Focus = InForm }, Cmd.none
                | _, Some local ->
                    let box = (Layout.box (layout m) "tags" m.Size).Value
                    let u = Picker.updateMouse tagOptions plain box.Width box.Height tags "" local m.Tags
                    { m with Tags = u.State; Focus = InList }, Cmd.none
                | _ -> m, Cmd.none
            | _ -> m, Cmd.none)
        (fun size m ->
            let body = (Region.renderIn (layout m) size.Width (size.Height - 1)).Split('\n') |> List.ofArray

            let hints =
                match m.Focus with
                | InForm -> Form.hints signup plain m.Form
                | InList -> Picker.hints tagOptions plain

            let status = StatusLine.view plain ThemeElement.Info size.Width "" (StatusLine.merge hints [ "Esc quit" ])
            let frame = Form.view signup plain (m.Focus = InForm) (size.Width - 16) m.Form
            { Frame.ofLines (body @ [ status ]) with Cursor = (if m.Focus = InForm then frame.Cursor else None) })

[<Fact>]
let ``a form with a multiselect picker beside it: one focus ring, keys and clicks, validation, then submit`` () =
    let run cues = Scripted.run { ScreenSize = size 50 6; Mode = Mode.AlternateScreen } program cues
    let first = List.last (run []).Frames
    // Save with no name, then type it, check the box, Tab to the list, choose two tags (one by clicking its box)
    let cues =
        [ send (clickOn "[ OK ]" first) ]
        @ typed "Ada"
        @ [ send (press KeyCode.Tab)
            send (Testing.key " ")
            send (press KeyCode.Tab)
            send (press KeyCode.Tab)
            send (press KeyCode.Down)
            send (Testing.key " ") ]

    let before = List.last (run cues).Frames
    let tuiBox = (find "tui" before).Value
    // the box is the two columns before the label, after the pointer column
    let cues = cues @ [ send (click (fst tuiBox - 2) (snd tuiBox)) ]
    let shown = List.last (run cues).Frames
    let cues = cues @ [ send (clickOn "[ OK ]" shown) ]
    let r = run cues

    verify "tui/form-program-frames.txt" (framesText r.Frames)
    Assert.True r.Quit
    Assert.Equal(Some "Ada True cli,tui", r.Model.Result)
