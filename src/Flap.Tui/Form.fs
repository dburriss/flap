namespace Flap.Tui

open Flap.Console

/// What a form field is.
[<RequireQualifiedAccess>]
type FormFieldKind =
    /// A one-line `TextInput` with these options.
    | Text of TextInputOptions
    /// A box that is checked or not.
    | Checkbox
    /// A button that submits the form: the form is validated first, and reports `Submitted` only when it is valid.
    | Submit
    /// A button that cancels the form: it reports `Cancelled`, as Escape does.
    | Cancel

/// A field of a form: an id the parent reads its value by, the label drawn beside it, and its kind. Buttons
/// (`Submit`, `Cancel`) are drawn together on one row after the other fields, in the order given.
type FormField =
    { Id: string
      Label: string
      Kind: FormFieldKind }

/// The state of a form: which field has the focus inside it, the text of each text field, the checked boxes, the
/// validation messages shown (by field id) and the button that ended the form, if one did.
type Form =
    { Focus: string
      Texts: Map<string, TextInput>
      Checked: Set<string>
      Errors: Map<string, string>
      Pressed: string option }

/// How a form behaves and what it holds.
type FormOptions =
    {
        /// The fields, in focus order (buttons last on screen whatever their place here, but in this order for Tab).
        Fields: FormField list
        /// The messages for a form that cannot be submitted, as `(field id, message)` pairs; an empty list is a
        /// valid form. Run when a `Submit` button is pressed, and again for a field that shows a message each time
        /// it changes, so the message goes as soon as it is fixed. A message for an id that is not a field (or is a
        /// button) is shown above the buttons, for the form as a whole.
        Validate: Form -> (string * string) list
        /// Tab on the last field goes to the first (and Shift+Tab on the first to the last). Off, those are
        /// `Ignored`, so the parent can move the focus out of the form, to a `Picker` it hosts beside it.
        Wrap: bool
    }

/// Building form fields.
[<RequireQualifiedAccess>]
module FormField =

    /// A text field with plain `TextInput` options.
    let text (id: string) (label: string) : FormField =
        { Id = id
          Label = label
          Kind = FormFieldKind.Text TextInput.options }

    /// A text field with these `TextInput` options (a placeholder, a mask for a password, a limit, a filter).
    let textWith (options: TextInputOptions) (id: string) (label: string) : FormField =
        { Id = id
          Label = label
          Kind = FormFieldKind.Text options }

    /// A checkbox.
    let checkbox (id: string) (label: string) : FormField =
        { Id = id
          Label = label
          Kind = FormFieldKind.Checkbox }

    /// A button that validates and submits the form.
    let submit (id: string) (label: string) : FormField =
        { Id = id
          Label = label
          Kind = FormFieldKind.Submit }

    /// A button that cancels the form.
    let cancel (id: string) (label: string) : FormField =
        { Id = id
          Label = label
          Kind = FormFieldKind.Cancel }

/// A container of labelled fields (text inputs, checkboxes, buttons) with its own focus order, validation messages
/// and submit and cancel outcomes. Pure; compiles under Fable. It follows the component conventions
/// (`Component.fs`): the parent keeps the `Form` in its model, sends it keys while the form has the focus and
/// passes `focused` to `view`; the form moves the focus between its own fields with the `Focus` module.
///
/// Keys it handles:
/// - Tab and Shift+Tab: the next and previous field (see `Wrap`); Up and Down too, except on a button.
/// - On a text field: the `TextInput` keys; Enter moves to the next field.
/// - On a checkbox: Space toggles it (`Edited`); Enter moves to the next field.
/// - On a button: Enter or Space presses it; Left and Right move between the buttons. A `Submit` button runs
///   `Validate`: with no messages it reports `Submitted` (`Form.pressed` says which button), otherwise it shows the
///   messages, moves the focus to the first field with one and reports `Edited`. A `Cancel` button reports
///   `Cancelled`.
/// - Escape: `Cancelled`, the state unchanged.
/// Everything else is `Ignored`. Mouse input is `updateMouse`: a click focuses a field, toggles a checkbox and
/// presses a button. A `Picker` (for a multiselect) is hosted by the parent beside the form: with `Wrap` off, Tab
/// past the last field is `Ignored` and the parent moves the focus to it. Not covered: fields side by side,
/// several-line text, a field's own help text, scrolling a form taller than its box.
[<RequireQualifiedAccess>]
module Form =

    /// The options for these fields: nothing to validate, Tab wraps round.
    let options (fields: FormField list) : FormOptions =
        { Fields = fields
          Validate = fun _ -> []
          Wrap = true }

    let private isButton (field: FormField) =
        match field.Kind with
        | FormFieldKind.Submit
        | FormFieldKind.Cancel -> true
        | _ -> false

    /// Every text field empty, every box unchecked, the focus on the first field.
    let init (options: FormOptions) : Form =
        { Focus =
            options.Fields
            |> List.tryHead
            |> Option.map (fun f -> f.Id)
            |> Option.defaultValue ""
          Texts =
            options.Fields
            |> List.choose (fun f ->
                match f.Kind with
                | FormFieldKind.Text _ -> Some(f.Id, TextInput.empty)
                | _ -> None)
            |> Map.ofList
          Checked = Set.empty
          Errors = Map.empty
          Pressed = None }

    /// The text of a text field ("" for an id that is not one).
    let textOf (id: string) (state: Form) : string =
        match state.Texts.TryFind id with
        | Some input -> TextInput.text input
        | None -> ""

    /// The state with this text in a text field (the cursor at its end), as the parent setting a value.
    let setText (id: string) (text: string) (state: Form) : Form =
        { state with Texts = state.Texts.Add(id, TextInput.init text) }

    /// Whether a checkbox is checked.
    let isChecked (id: string) (state: Form) : bool = state.Checked.Contains id

    /// The state with a checkbox checked or not.
    let setChecked (id: string) (value: bool) (state: Form) : Form =
        { state with Checked = (if value then state.Checked.Add id else state.Checked.Remove id) }

    /// The id of the field with the focus inside the form.
    let focused (state: Form) : string = state.Focus

    /// The state with the focus on this field (when the parent moves the focus back into the form).
    let focusOn (id: string) (state: Form) : Form = { state with Focus = id }

    /// The button that ended the form, after `Submitted` or `Cancelled` from a button (`None` for Escape).
    let pressed (state: Form) : string option = state.Pressed

    /// The validation messages shown, by field id.
    let errors (state: Form) : Map<string, string> = state.Errors

    let private fieldOf (options: FormOptions) (id: string) : FormField option =
        options.Fields |> List.tryFind (fun f -> f.Id = id)

    /// Whether the focused field takes text, so a parent keeps its one-letter shortcuts out of it
    /// (`Focus.isShortcut (Form.capturesText options state)`).
    let capturesText (options: FormOptions) (state: Form) : bool =
        match fieldOf options state.Focus with
        | Some { Kind = FormFieldKind.Text _ } -> true
        | _ -> false

    // ---- update ---------------------------------------------------------------------------------------------

    let private ring (options: FormOptions) : string list = options.Fields |> List.map (fun f -> f.Id)

    let private result (outcome: KeyOutcome) (state: Form) : Updated<Form> = { State = state; Outcome = outcome }

    // The focus moved one field forward or back: `Ignored` past either end unless the form wraps.
    let private step (options: FormOptions) (forward: bool) (state: Form) : Updated<Form> =
        let ids = ring options
        let atEnd = if forward then List.tryLast ids = Some state.Focus else List.tryHead ids = Some state.Focus

        if ids.IsEmpty || (atEnd && not options.Wrap) then
            result KeyOutcome.Ignored state
        else
            let next = if forward then Focus.next ids state.Focus else Focus.previous ids state.Focus

            match next with
            | Some id -> result KeyOutcome.Moved { state with Focus = id }
            | None -> result KeyOutcome.Ignored state

    // After an edit of `id`: re-run the validation for it when it shows a message, so a fixed field loses it.
    let private revalidate (options: FormOptions) (id: string) (state: Form) : Form =
        if state.Errors.ContainsKey id then
            match options.Validate state |> List.tryFind (fun (field, _) -> field = id) with
            | Some(_, message) -> { state with Errors = state.Errors.Add(id, message) }
            | None -> { state with Errors = state.Errors.Remove id }
        else
            state

    // A button pressed, by key or mouse.
    let private press (options: FormOptions) (field: FormField) (state: Form) : Updated<Form> =
        let state = { state with Focus = field.Id }

        match field.Kind with
        | FormFieldKind.Cancel -> result KeyOutcome.Cancelled { state with Pressed = Some field.Id }
        | FormFieldKind.Submit ->
            match options.Validate state with
            | [] -> result KeyOutcome.Submitted { state with Errors = Map.empty; Pressed = Some field.Id }
            | messages ->
                let errors = messages |> List.fold (fun (m: Map<string, string>) (id, text) -> if m.ContainsKey id then m else m.Add(id, text)) Map.empty

                let first =
                    options.Fields
                    |> List.tryFind (fun f -> not (isButton f) && errors.ContainsKey f.Id)
                    |> Option.map (fun f -> f.Id)
                    |> Option.defaultValue state.Focus

                result KeyOutcome.Edited { state with Errors = errors; Focus = first; Pressed = None }
        | _ -> result KeyOutcome.Ignored state

    let private toggle (options: FormOptions) (id: string) (state: Form) : Updated<Form> =
        let toggled = setChecked id (not (isChecked id state)) state
        result KeyOutcome.Edited (revalidate options id toggled)

    // Left and Right on a button: the previous or next button, staying put at the ends.
    let private nextButton (options: FormOptions) (forward: bool) (state: Form) : Updated<Form> =
        let buttons = options.Fields |> List.filter isButton |> List.map (fun f -> f.Id)

        match List.tryFindIndex ((=) state.Focus) buttons with
        | Some i ->
            let j = Viewport.clamp 0 (buttons.Length - 1) (if forward then i + 1 else i - 1)
            result KeyOutcome.Moved { state with Focus = List.item j buttons }
        | None -> result KeyOutcome.Ignored state

    /// Give the form a key. The parent sends keys only to the form when it has focus.
    let update (options: FormOptions) (key: KeyPress) (state: Form) : Updated<Form> =
        let plain = not key.Ctrl && not key.Alt && not key.Shift
        let field = fieldOf options state.Focus

        match key.Code with
        | KeyCode.Escape when plain -> result KeyOutcome.Cancelled state
        | KeyCode.Tab when not key.Ctrl && not key.Alt -> step options (not key.Shift) state
        | _ ->
            match field with
            | None ->
                // the focus is on no field (the fields changed): put it on the first
                match options.Fields with
                | first :: _ -> result KeyOutcome.Moved { state with Focus = first.Id }
                | [] -> result KeyOutcome.Ignored state
            | Some f ->
                match f.Kind, key.Code with
                | FormFieldKind.Text _, KeyCode.Enter when plain -> step options true state
                | FormFieldKind.Text _, KeyCode.Up when plain -> step options false state
                | FormFieldKind.Text _, KeyCode.Down when plain -> step options true state
                | FormFieldKind.Text textOptions, _ ->
                    let input = state.Texts.TryFind f.Id |> Option.defaultValue TextInput.empty
                    let u = TextInput.update textOptions key input
                    let next = { state with Texts = state.Texts.Add(f.Id, u.State) }

                    match u.Outcome with
                    | KeyOutcome.Edited -> result KeyOutcome.Edited (revalidate options f.Id next)
                    | outcome -> result outcome next
                | FormFieldKind.Checkbox, KeyCode.Char " " when plain -> toggle options f.Id state
                | FormFieldKind.Checkbox, KeyCode.Enter when plain -> step options true state
                | FormFieldKind.Checkbox, KeyCode.Up when plain -> step options false state
                | FormFieldKind.Checkbox, KeyCode.Down when plain -> step options true state
                | (FormFieldKind.Submit | FormFieldKind.Cancel), (KeyCode.Enter | KeyCode.Char " ") when plain -> press options f state
                | (FormFieldKind.Submit | FormFieldKind.Cancel), KeyCode.Left when plain -> nextButton options false state
                | (FormFieldKind.Submit | FormFieldKind.Cancel), KeyCode.Right when plain -> nextButton options true state
                | (FormFieldKind.Submit | FormFieldKind.Cancel), KeyCode.Up when plain -> step options false state
                | _ -> result KeyOutcome.Ignored state

    /// Give the form a paste: it goes to the focused text field (`TextInput.updatePaste`), and is `Ignored` on any
    /// other field.
    let updatePaste (options: FormOptions) (pasted: string) (state: Form) : Updated<Form> =
        match fieldOf options state.Focus with
        | Some { Id = id; Kind = FormFieldKind.Text textOptions } ->
            let input = state.Texts.TryFind id |> Option.defaultValue TextInput.empty
            let u = TextInput.updatePaste textOptions pasted input
            let next = { state with Texts = state.Texts.Add(id, u.State) }
            result u.Outcome (if u.Outcome = KeyOutcome.Edited then revalidate options id next else next)
        | _ -> result KeyOutcome.Ignored state

    // ---- layout ---------------------------------------------------------------------------------------------

    // A row of the form as drawn: a field, its message, the form's own messages, the gap before the buttons, the
    // buttons.
    [<RequireQualifiedAccess>]
    type private Row =
        | Field of FormField
        | Message of string
        | Gap
        | Buttons of FormField list

    let private rowsOf (options: FormOptions) (state: Form) : Row list =
        let fields = options.Fields |> List.filter (isButton >> not)
        let buttons = options.Fields |> List.filter isButton
        let fieldIds = fields |> List.map (fun f -> f.Id) |> Set.ofList

        let body =
            fields
            |> List.collect (fun f ->
                match state.Errors.TryFind f.Id with
                | Some message -> [ Row.Field f; Row.Message message ]
                | None -> [ Row.Field f ])

        let formMessages =
            state.Errors
            |> Map.toList
            |> List.filter (fun (id, _) -> not (fieldIds.Contains id))
            |> List.map (snd >> Row.Message)

        let tail =
            match buttons with
            | [] -> formMessages
            | _ -> (if body.IsEmpty && formMessages.IsEmpty then [] else [ Row.Gap ]) @ formMessages @ [ Row.Buttons buttons ]

        body @ tail

    /// The rows the form takes: one per field, one per message shown, and a gap and a row for the buttons.
    let height (options: FormOptions) (state: Form) : int = List.length (rowsOf options state)

    // The pointer column, then the labels padded to the widest and two spaces: where the controls start.
    let private pointerWidth (look: Look) : int = Width.display (Symbols.glyph look.Glyphs Symbol.Pointer + " ")

    let private controlColumn (options: FormOptions) (look: Look) : int =
        let labels =
            options.Fields
            |> List.filter (isButton >> not)
            |> List.map (fun f -> Width.display f.Label)

        pointerWidth look + (if labels.IsEmpty then 0 else List.max labels + 2)

    // The room for a text field's input: inside its brackets.
    let private inputWidth (options: FormOptions) (look: Look) (width: int) : int =
        max 1 (width - controlColumn options look - 2)

    // Each button's first column and width on the buttons row: a pointer column, then `[ Label ]`.
    let private buttonSpans (look: Look) (buttons: FormField list) : (FormField * int * int) list =
        let pw = pointerWidth look

        buttons
        |> List.fold
            (fun (column, acc) b ->
                let w = pw + Width.display b.Label + 4
                column + w + 1, acc @ [ b, column, w ])
            (0, [])
        |> snd

    /// Give the form a mouse event; `mouse` is relative to the form's top-left cell (see `MouseEvent.within`), and
    /// `look` and `width` are what it is drawn with (as given to `view`). Only plain left presses act: on a text
    /// field it takes the focus and puts the cursor under the pointer (`Moved`); on a checkbox row it takes the
    /// focus and toggles the box (`Edited`); on a button it presses it, as Enter does (`Submitted`, `Cancelled`, or
    /// `Edited` with the messages of a form that is not valid). Everything else is `Ignored`: a message, the gap,
    /// the space between buttons, the wheel, other buttons, releases and modified events.
    let updateMouse (options: FormOptions) (look: Look) (width: int) (mouse: MouseEvent) (state: Form) : Updated<Form> =
        let ignored = result KeyOutcome.Ignored state

        match mouse.Action with
        | MouseAction.Press MouseButton.Left when MouseEvent.isPlain mouse && mouse.Column >= 0 && mouse.Column < width ->
            match List.tryItem mouse.Row (rowsOf options state) with
            | Some(Row.Field f) ->
                match f.Kind with
                | FormFieldKind.Text textOptions ->
                    let input = state.Texts.TryFind f.Id |> Option.defaultValue TextInput.empty
                    let local = { mouse with Row = 0; Column = max 0 (mouse.Column - controlColumn options look - 1) }
                    let u = TextInput.updateMouse textOptions look (inputWidth options look width) local input
                    result KeyOutcome.Moved { state with Focus = f.Id; Texts = state.Texts.Add(f.Id, u.State) }
                | FormFieldKind.Checkbox -> toggle options f.Id { state with Focus = f.Id }
                | _ -> ignored
            | Some(Row.Buttons buttons) ->
                buttonSpans look buttons
                |> List.tryFind (fun (_, column, w) -> mouse.Column >= column && mouse.Column < column + w)
                |> Option.map (fun (b, _, _) -> press options b state)
                |> Option.defaultValue ignored
            | _ -> ignored
        | _ -> ignored

    // ---- view -----------------------------------------------------------------------------------------------

    let private styled (look: Look) (element: ThemeElement) (text: string) : string =
        if text = "" then
            text
        else
            Style.renderAt look.Level (Theme.styleOf element look.Theme) text

    /// The form drawn in `width` columns, one row per field (`height` rows in all). Each field has the pointer
    /// (`❯`, `>` in ASCII) in front when it has the focus and the form is `focused`, its label (in the accent colour
    /// when focused), and its control in a column after the widest label: a text field between `[` and `]`, a
    /// checkbox as a checked or unchecked box. A validation message is on the row under its field, after `✘` in the
    /// theme's failure colour. The buttons share the last row as `[ Label ]`, the focused one with the pointer and
    /// in inverse accent. When the form is focused and a text field has the focus, the frame's cursor is in it,
    /// relative to the form's top-left corner. Lines too wide are cut. A width under 1 gives no lines.
    let view (options: FormOptions) (look: Look) (focused: bool) (width: int) (state: Form) : Frame =
        if width < 1 then
            Frame.ofLines []
        else
            let pointer = Symbols.glyph look.Glyphs Symbol.Pointer + " "
            let pw = pointerWidth look
            let control = controlColumn options look
            let field = inputWidth options look width
            let ellipsis = Symbols.glyph look.Glyphs Symbol.Ellipsis
            let hasFocus (id: string) = focused && state.Focus = id

            let lead (id: string) =
                if hasFocus id then styled look ThemeElement.Accent pointer else String.replicate pw " "

            let label (f: FormField) =
                let text = Width.pad Align.Left (control - pw) f.Label
                if hasFocus f.Id then styled look ThemeElement.Accent text else text

            // each row's text, and the cursor when it is the focused text field
            let line (row: int) (r: Row) : string * Cursor option =
                match r with
                | Row.Field f ->
                    match f.Kind with
                    | FormFieldKind.Text textOptions ->
                        let input = state.Texts.TryFind f.Id |> Option.defaultValue TextInput.empty
                        let frame = TextInput.view textOptions look (hasFocus f.Id) field input
                        let text = frame.Lines |> List.tryHead |> Option.defaultValue ""
                        let padded = text + String.replicate (max 0 (field - Width.display text)) " "

                        let at = frame.Cursor |> Option.map (fun c -> { Row = row; Column = control + 1 + c.Column })
                        let bracket (s: string) = styled look ThemeElement.Muted s
                        lead f.Id + label f + bracket "[" + padded + bracket "]", at
                    | _ ->
                        let box = Symbols.glyph look.Glyphs (if isChecked f.Id state then Symbol.Checked else Symbol.Unchecked)
                        let boxText = if isChecked f.Id state then styled look ThemeElement.Accent box else box
                        lead f.Id + label f + boxText, None
                | Row.Message message ->
                    String.replicate control " "
                    + styled look ThemeElement.Failure (Symbols.glyph look.Glyphs Symbol.Failure + " " + message),
                    None
                | Row.Gap -> "", None
                | Row.Buttons buttons ->
                    buttonSpans look buttons
                    |> List.map (fun (b, _, _) ->
                        let face = "[ " + b.Label + " ]"

                        if hasFocus b.Id then
                            styled look ThemeElement.Accent pointer
                            + Style.renderAt look.Level (Style.inverse (Theme.styleOf ThemeElement.Accent look.Theme)) face
                        else
                            String.replicate pw " " + face)
                    |> String.concat " ",
                    None

            let drawn = rowsOf options state |> List.mapi line

            let lines =
                drawn
                |> List.map (fun (l, _) -> if Width.display l > width then Width.truncateWith ellipsis width l else l)

            let frame = Frame.ofLines lines
            let cursor = drawn |> List.tryPick snd

            match cursor with
            | Some c when c.Column < width -> Frame.withCursor c.Row c.Column frame
            | _ -> frame

    // ---- hints ----------------------------------------------------------------------------------------------

    /// The key hints for a focused form, most important first, for `StatusLine.view` (see `StatusLine.merge`):
    /// what the focused field's keys do, then `Tab next` and `Esc cancel`.
    let hints (options: FormOptions) (_: Look) (state: Form) : string list =
        let own =
            match fieldOf options state.Focus |> Option.map (fun f -> f.Kind) with
            | Some(FormFieldKind.Text _) -> [ "Enter next" ]
            | Some FormFieldKind.Checkbox -> [ "Space toggle" ]
            | Some FormFieldKind.Submit
            | Some FormFieldKind.Cancel -> [ "Enter press" ]
            | None -> []

        own @ [ "Tab next"; "Esc cancel" ]
