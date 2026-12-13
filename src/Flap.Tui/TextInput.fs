namespace Flap.Tui

open Flap.Console

/// How a text input behaves and what it shows.
type TextInputOptions =
    {
        /// Drawn before the text (for example `"> "`). Left out when the width has no room for it, and in no
        /// colour an unfocused input shows blanks instead, so focus shows without colour too.
        Prompt: string
        /// Shown, muted, while the text is empty.
        Placeholder: string
        /// How the text is shown: as typed, each grapheme replaced by a mask, or not at all. The default mask `•`
        /// is drawn as `*` with the ASCII glyphs, as prompts do.
        Echo: EchoMode
        /// The most graphemes the text may have. Typing or pasting past it keeps what fits.
        MaxLength: int option
        /// Called with the text an edit would give. `Some text` accepts it (the text may be changed, for example
        /// lower-cased); `None` refuses the edit, which then reports `Ignored` and changes nothing.
        Filter: (string -> string option) option
    }

/// The state of a one-line text input: the text with its cursor, and the first grapheme in view when the text is
/// wider than the field. `Start` is a hint for a steady view: `view` cannot store it, so call
/// `TextInput.reveal` after `update` (it knows the width) if the window should not jump while the cursor moves
/// inside it.
type TextInput = { Buffer: EditBuffer; Start: int }

/// A one-line text field built on `EditBuffer`. Pure; compiles under Fable. Not covered: several lines,
/// selection, undo, a yank buffer, selection by mouse. Mouse input is `updateMouse`.
///
/// Keys it handles (what the decoder gives for each):
/// - printable characters, with or without Shift: insert;
/// - Left, Right, Home, End, Ctrl+B, Ctrl+F, Ctrl+A, Ctrl+E: move;
/// - Ctrl+Left, Ctrl+Right, Alt+Left, Alt+Right, Alt+B, Alt+F: move by word (a terminal sends one of these for
///   Option or Ctrl with the arrows, depending on its settings; macOS terminals send Alt+B and Alt+F);
/// - Backspace (also Ctrl+H, which terminals send as Backspace), Delete, Ctrl+D (delete; `Ignored` when the text
///   is empty, so a parent can use it as end of input): delete a character;
/// - Ctrl+W and Alt+Backspace: delete the word before the cursor; Alt+D: delete the word after it;
/// - Ctrl+K: delete to the end; Ctrl+U: delete to the start;
/// - Enter: `Submitted`; Escape: `Cancelled`.
/// Everything else (Tab, Up, Down, PageUp, PageDown, Insert, function keys, Shift with a non-character key, and
/// any Ctrl or Alt chord not listed) is `Ignored`, and is never inserted as text.
[<RequireQualifiedAccess>]
module TextInput =

    /// Plain options: no prompt, no placeholder, shown as typed, no limit, no filter.
    let options: TextInputOptions =
        { Prompt = ""
          Placeholder = ""
          Echo = EchoMode.Plain
          MaxLength = None
          Filter = None }

    /// An empty input.
    let empty: TextInput = { Buffer = EditBuffer.empty; Start = 0 }

    /// An input holding `text` (cleaned as `EditBuffer.ofText` does) with the cursor at the end. The options'
    /// `MaxLength` and `Filter` are not applied: this is the parent setting a value, not the user typing.
    let init (text: string) : TextInput =
        { Buffer = EditBuffer.ofText text
          Start = 0 }

    /// The text.
    let text (state: TextInput) : string = state.Buffer.Text

    /// The cursor as a grapheme index (see `EditBuffer`).
    let cursor (state: TextInput) : int = state.Buffer.Cursor

    /// Replace the text, with the cursor at the end.
    let setText (text: string) (_: TextInput) : TextInput = init text

    /// Remove the text.
    let clear (_: TextInput) : TextInput = empty

    // ---- update ---------------------------------------------------------------------------------------------

    let private ignored (state: TextInput) : Updated<TextInput> =
        { State = state
          Outcome = KeyOutcome.Ignored }

    // The state after an edit made by `edit`, with the filter applied and the outcome worked out.
    let private applyEdit (options: TextInputOptions) (state: TextInput) (after: EditBuffer) : Updated<TextInput> =
        if after.Text = state.Buffer.Text then
            { State = { state with Buffer = after }
              Outcome = KeyOutcome.Moved }
        else
            let edited (b: EditBuffer) =
                { State = { state with Buffer = b }
                  Outcome = KeyOutcome.Edited }

            match options.Filter with
            | None -> edited after
            | Some accept ->
                match accept after.Text with
                | None -> ignored state
                | Some t when t = after.Text -> edited after
                | Some t ->
                    let b = EditBuffer.ofText t
                    edited { b with Cursor = min after.Cursor (EditBuffer.length b) }

    let private move (state: TextInput) (after: EditBuffer) : Updated<TextInput> =
        { State = { state with Buffer = after }
          Outcome = KeyOutcome.Moved }

    // Insert as much of `s` as the limit allows.
    let private insertText (options: TextInputOptions) (s: string) (b: EditBuffer) : EditBuffer =
        let clean = (EditBuffer.ofText s).Text

        match options.MaxLength with
        | None -> EditBuffer.insert clean b
        | Some limit ->
            let room = max 0 (limit - EditBuffer.length b)
            let gs = Width.graphemes clean

            if List.length gs <= room then
                EditBuffer.insert clean b
            else
                EditBuffer.insert (String.concat "" (List.truncate room gs)) b

    /// Give the input a pasted string: inserted at the cursor, with line breaks and tabs as spaces and escape
    /// sequences dropped (see `EditBuffer.insert`), then limited by `MaxLength` and the filter.
    let updatePaste (options: TextInputOptions) (pasted: string) (state: TextInput) : Updated<TextInput> =
        applyEdit options state (insertText options pasted state.Buffer)

    /// Give the input a key. The parent sends keys only to the input that has focus. See the module notes for
    /// what each key does and what is reported for it.
    let update (options: TextInputOptions) (press: KeyPress) (state: TextInput) : Updated<TextInput> =
        let b = state.Buffer
        let edit f = applyEdit options state (f b)
        let go f = move state (f b)

        match press.Code, press.Ctrl, press.Alt, press.Shift with
        | KeyCode.Char s, false, false, _ -> applyEdit options state (insertText options s b)
        // Ctrl
        | KeyCode.Char "a", true, false, false -> go EditBuffer.toStart
        | KeyCode.Char "e", true, false, false -> go EditBuffer.toEnd
        | KeyCode.Char "b", true, false, false -> go EditBuffer.left
        | KeyCode.Char "f", true, false, false -> go EditBuffer.right
        | KeyCode.Char "h", true, false, false -> edit EditBuffer.backspace
        | KeyCode.Char "d", true, false, false ->
            if b.Text = "" then ignored state else edit EditBuffer.delete
        | KeyCode.Char "w", true, false, false -> edit EditBuffer.deleteWordLeft
        | KeyCode.Char "k", true, false, false -> edit EditBuffer.killToEnd
        | KeyCode.Char "u", true, false, false -> edit EditBuffer.killToStart
        | KeyCode.Left, true, false, false -> go EditBuffer.wordLeft
        | KeyCode.Right, true, false, false -> go EditBuffer.wordRight
        // Alt
        | KeyCode.Char "b", false, true, false -> go EditBuffer.wordLeft
        | KeyCode.Char "f", false, true, false -> go EditBuffer.wordRight
        | KeyCode.Char "d", false, true, false -> edit EditBuffer.deleteWordRight
        | KeyCode.Left, false, true, false -> go EditBuffer.wordLeft
        | KeyCode.Right, false, true, false -> go EditBuffer.wordRight
        | KeyCode.Backspace, false, true, false -> edit EditBuffer.deleteWordLeft
        // no modifiers
        | KeyCode.Left, false, false, false -> go EditBuffer.left
        | KeyCode.Right, false, false, false -> go EditBuffer.right
        | KeyCode.Home, false, false, false -> go EditBuffer.toStart
        | KeyCode.End, false, false, false -> go EditBuffer.toEnd
        | KeyCode.Backspace, false, false, false -> edit EditBuffer.backspace
        | KeyCode.Delete, false, false, false -> edit EditBuffer.delete
        | KeyCode.Enter, false, false, false ->
            { State = state
              Outcome = KeyOutcome.Submitted }
        | KeyCode.Escape, false, false, false ->
            { State = state
              Outcome = KeyOutcome.Cancelled }
        | _ -> ignored state

    // ---- view -----------------------------------------------------------------------------------------------

    // What is drawn for the text: the buffer itself, one mask per grapheme, or nothing.
    let private shown (look: Look) (echo: EchoMode) (b: EditBuffer) : EditBuffer =
        match echo with
        | EchoMode.Plain -> b
        | EchoMode.Masked c ->
            let glyph = if c = '•' then Symbols.glyph look.Glyphs Symbol.Mask else string c

            { Text = String.replicate (EditBuffer.length b) glyph
              Cursor = b.Cursor }
        | EchoMode.Silent -> EditBuffer.empty

    // The prompt that fits, its width, the room left for the text, and the window onto the text.
    let private layout (options: TextInputOptions) (look: Look) (width: int) (state: TextInput) =
        let promptWidth = Width.display options.Prompt
        let prompt = if width > promptWidth then options.Prompt else ""
        let used = Width.display prompt
        let room = max 0 (width - used)
        let start, visible, column = EditBuffer.windowFrom state.Start room (shown look options.Echo state.Buffer)
        prompt, used, room, start, visible, column

    /// The state with its window moved just far enough to show the cursor in a field `width` columns wide (the
    /// whole input, prompt included). Call it after `update` for a view that stays put while the cursor moves
    /// inside it; leave it out and the cursor is always kept in view, with the window re-chosen each frame.
    let reveal (options: TextInputOptions) (look: Look) (width: int) (state: TextInput) : TextInput =
        let _, _, _, start, _, _ = layout options look width state
        { state with Start = start }

    /// Give the input a mouse event; `mouse` is relative to the input's top-left cell (see `MouseEvent.within`) and
    /// `width` is the width it is drawn in (the whole input, prompt included, as given to `view`, with the same
    /// `look`). A plain left press puts the cursor on the character under the pointer, counting columns as the
    /// terminal does: either cell of a wide character is that character, the prompt gives the first character in
    /// view, and past the end of the text gives the end. It reports `Moved`; the text does not change. Everything
    /// else is `Ignored`: other buttons, releases, the wheel, modified events, a press on another row, and any press
    /// when the text is not shown (`EchoMode.Silent`).
    let updateMouse
        (options: TextInputOptions)
        (look: Look)
        (width: int)
        (mouse: MouseEvent)
        (state: TextInput)
        : Updated<TextInput> =
        let ignored = { State = state; Outcome = KeyOutcome.Ignored }

        match mouse.Action with
        | MouseAction.Press MouseButton.Left when
            MouseEvent.isPlain mouse
            && mouse.Row = 0
            && mouse.Column >= 0
            && mouse.Column < width
            && options.Echo <> EchoMode.Silent
            ->
            let _, used, room, start, _, _ = layout options look width state
            let graphemes = Width.graphemes (shown look options.Echo state.Buffer).Text |> Array.ofList
            let target = mouse.Column - used
            // walk the characters from the first in view: the one whose columns hold `target`
            let mutable index = start
            let mutable x = 0
            let mutable found = target < 0

            while not found && index < graphemes.Length && x + Width.display graphemes.[index] <= room do
                let w = Width.display graphemes.[index]

                if target < x + w then found <- true
                else
                    x <- x + w
                    index <- index + 1

            let cursor = max 0 (min (EditBuffer.length state.Buffer) index)

            { State = { state with Buffer = { state.Buffer with Cursor = cursor } }
              Outcome = KeyOutcome.Moved }
        | _ -> ignored

    let private styled (look: Look) (element: ThemeElement) (text: string) : string =
        if text = "" then
            text
        else
            Style.renderAt look.Level (Theme.styleOf element look.Theme) text

    /// One line, `width` columns at most: the prompt, then the text (or the placeholder while it is empty),
    /// scrolled so the cursor is in view. Focused, the prompt is in the accent colour and the frame's cursor is
    /// where the real terminal cursor should go; unfocused, the prompt is muted (blank in no colour) and the
    /// cursor is `None`. The cursor is relative to the input's top-left corner, in columns as the terminal
    /// counts them (a wide character is two); `Frame.shiftCursor` moves it to where the parent places the input.
    /// A width under 1 gives an empty line and no cursor.
    let view (options: TextInputOptions) (look: Look) (focused: bool) (width: int) (state: TextInput) : Frame =
        if width < 1 then
            Frame.ofLines [ "" ]
        else
            let prompt, used, room, _, visible, column = layout options look width state

            let promptText =
                if focused then styled look ThemeElement.Accent prompt
                elif look.Level = ColourLevel.NoColour then String.replicate used " "
                else styled look ThemeElement.Muted prompt

            let empty = state.Buffer.Text = ""

            let body =
                if empty then
                    styled look ThemeElement.Muted (Width.takeColumns room options.Placeholder)
                else
                    visible

            let line = promptText + body
            let frame = Frame.ofLines [ line ]

            if focused then
                Frame.withCursor 0 (used + (if empty then 0 else column)) frame
            else
                frame

    // ---- hints ----------------------------------------------------------------------------------------------

    /// The key hints for a focused input, for `StatusLine.view` (see `StatusLine.merge`): `Ctrl+U clear` and
    /// `Ctrl+W word`. What Enter and Escape mean is the parent's, so they are not listed.
    let hints (_: TextInputOptions) (_: Look) : string list = [ "Ctrl+U clear"; "Ctrl+W word" ]
