namespace Flap.Tui

open Flap.Console

/// How a picker behaves. The items are not here: the parent owns them and passes them to `update` and `view`.
type PickerOptions<'a> =
    {
        /// How an item is shown. It is also what the filter query is matched against (see `Viewport.filter`), so a
        /// parent that wants columns or an icon builds them into the label.
        Label: 'a -> string
        /// Several items can be chosen (Space, Ctrl+A, Ctrl+D) instead of one.
        Multi: bool
        /// Up and Down go from one end to the other. Off by default: held down, a wrapping list jumps from the
        /// last row to the first and loses the user's place. PageUp, PageDown, Home and End never wrap.
        Wrap: bool
        /// `j` and `k` move like Down and Up. The parent turns this on only when no text input has focus.
        ViKeys: bool
        /// Show `3/120` under the rows when the list is longer than its height (and the height is at least 3).
        ShowPosition: bool
        /// How many rows a turn of the mouse wheel moves the cursor by (see `Picker.updateMouse`).
        WheelStep: int
        /// Multi only: Escape first clears the chosen items (`Edited`) and reports `Cancelled` only when none are
        /// chosen. Off, Escape is always `Cancelled`.
        EscClears: bool
    }

/// The state of a list of items to pick from: the cursor (an index into the *filtered* rows), the chosen items
/// (indices into the *original* list, so a choice survives a change of filter) and the page size PageUp and
/// PageDown move by. `view` cannot store anything, and `update` cannot see the height, so the parent sets `Page`
/// with `Picker.withPage` when the height is known or changes. `Top` is set only by a mouse click: the window
/// otherwise follows the cursor (it is centred on it), so a click on a row would make the list jump under the
/// pointer; `Top` keeps the window where it was drawn until a key or the wheel moves the cursor (which clears it).
type Picker =
    { Cursor: int
      Chosen: Set<int>
      Page: int
      Top: int option }

/// A list of items to pick one or several from, with a cursor, paging and an optional filter query. Pure;
/// compiles under Fable. The parent owns the items and the query (typically from a `TextInput` it also owns) and
/// passes both to `update` and `view`; after the query changes it calls `Picker.reset`.
///
/// Keys it handles:
/// - Up, Down, Ctrl+P, Ctrl+N (and `k`, `j` with `ViKeys`): move one row; PageUp, PageDown: move by `Page`;
///   Home, End: first and last row. All report `Moved`.
/// - Enter: `Submitted`. Single: `Ignored` when there are no rows. Read the result with `Picker.current` or
///   `Picker.chosen`.
/// - Escape: `Cancelled`; with `Multi` and `EscClears`, `Edited` (clearing the chosen items) while any are chosen.
/// - Multi only: Space toggles the row under the cursor; Ctrl+A chooses every visible row; Ctrl+D clears every
///   visible row (`Edited` when something changed, else `Moved`). Single, both are `Ignored`, so a parent can use
///   Ctrl+D as end of input.
/// Everything else (characters, Tab, Ctrl+C, other chords) is `Ignored` and left to the parent. Mouse input has
/// its own function, `updateMouse` (a click on a checkbox in `Multi` toggles it). Not covered: grouping, headers,
/// rows taller than one line, loading more rows.
[<RequireQualifiedAccess>]
module Picker =

    /// Single choice, clamped at the ends, no vi keys, with a position footer, Escape always cancels.
    let options (label: 'a -> string) : PickerOptions<'a> =
        { Label = label
          Multi = false
          Wrap = false
          ViKeys = false
          ShowPosition = true
          WheelStep = 3
          EscClears = true }

    /// Nothing chosen, the cursor on the first row, a page of 10 until the parent sets one.
    let empty: Picker =
        { Cursor = 0
          Chosen = Set.empty
          Page = 10
          Top = None }

    /// The state with the cursor on the first row: call it when the filter query changed.
    let reset (state: Picker) : Picker = { state with Cursor = 0; Top = None }

    /// The state with this page size (at least 1).
    let withPage (page: int) (state: Picker) : Picker = { state with Page = max 1 page }

    /// The rows a list `height` tall pages by: all of them, less one for the position footer when that is shown.
    /// `view` uses the same rule, so `withPage (Picker.pageOf options height)` keeps paging in step with it.
    let pageOf (options: PickerOptions<'a>) (height: int) : int =
        if options.ShowPosition && height >= 3 then height - 1 else max 1 height

    /// The state paging by what a list `height` tall shows: `withPage (pageOf options height)`. Pass the height of
    /// the list's own box (`Layout.heightOf`), so the page and the drawing come from the one layout.
    let withHeight (options: PickerOptions<'a>) (height: int) (state: Picker) : Picker = withPage (pageOf options height) state

    /// The state with nothing chosen.
    let clearChosen (state: Picker) : Picker = { state with Chosen = Set.empty }

    // The items that pass the query, with their index in the full list.
    let private rowsOf (options: PickerOptions<'a>) (items: 'a list) (query: string) : (int * 'a) list =
        Viewport.filter options.Label items query

    let private clampCursor (count: int) (cursor: int) : int =
        if count = 0 then 0 else Viewport.clamp 0 (count - 1) cursor

    /// The row under the cursor, as its index in the full list and the item, or `None` when no row is shown.
    let current (options: PickerOptions<'a>) (items: 'a list) (query: string) (state: Picker) : (int * 'a) option =
        let rows = rowsOf options items query
        List.tryItem (clampCursor (List.length rows) state.Cursor) rows

    /// The chosen items, in list order (also those the query hides).
    let chosen (items: 'a list) (state: Picker) : 'a list =
        items
        |> List.mapi (fun i item -> i, item)
        |> List.filter (fun (i, _) -> state.Chosen.Contains i)
        |> List.map snd

    // ---- update ---------------------------------------------------------------------------------------------

    let private result (outcome: KeyOutcome) (state: Picker) : Updated<Picker> = { State = state; Outcome = outcome }

    /// Give the list a key. The parent sends keys only to the list when it has focus.
    let update
        (options: PickerOptions<'a>)
        (items: 'a list)
        (query: string)
        (press: KeyPress)
        (state: Picker)
        : Updated<Picker> =
        let rows = rowsOf options items query
        let count = List.length rows
        let state = { state with Cursor = clampCursor count state.Cursor; Top = None }
        let page = max 1 state.Page
        let moved cursor = result KeyOutcome.Moved { state with Cursor = cursor }
        let step (delta: int) (wrapKey: Key) =
            if count = 0 then result KeyOutcome.Moved state
            elif options.Wrap then
                match Viewport.navigate page count state.Cursor wrapKey with
                | Some c -> moved c
                | None -> result KeyOutcome.Moved state
            else moved (Viewport.clamp 0 (count - 1) (state.Cursor + delta))

        let jump (key: Key) =
            match Viewport.navigate page count state.Cursor key with
            | Some c -> moved c
            | None -> result KeyOutcome.Moved state

        let visible = rows |> List.map fst

        let withChosen (chosen: Set<int>) =
            if chosen = state.Chosen then
                result KeyOutcome.Moved state
            else
                result KeyOutcome.Edited { state with Chosen = chosen }

        match press.Code, press.Ctrl, press.Alt, press.Shift with
        | KeyCode.Up, false, false, false -> step -1 Key.Up
        | KeyCode.Down, false, false, false -> step 1 Key.Down
        | KeyCode.Char "p", true, false, false -> step -1 Key.Up
        | KeyCode.Char "n", true, false, false -> step 1 Key.Down
        | KeyCode.Char "k", false, false, false when options.ViKeys -> step -1 Key.Up
        | KeyCode.Char "j", false, false, false when options.ViKeys -> step 1 Key.Down
        | KeyCode.PageUp, false, false, false -> jump Key.PageUp
        | KeyCode.PageDown, false, false, false -> jump Key.PageDown
        | KeyCode.Home, false, false, false -> jump Key.Home
        | KeyCode.End, false, false, false -> jump Key.End
        | KeyCode.Enter, false, false, false ->
            if count = 0 && not options.Multi then
                result KeyOutcome.Ignored state
            else
                result KeyOutcome.Submitted state
        | KeyCode.Escape, false, false, false ->
            if options.Multi && options.EscClears && not (Set.isEmpty state.Chosen) then
                result KeyOutcome.Edited { state with Chosen = Set.empty }
            else
                result KeyOutcome.Cancelled state
        | KeyCode.Char " ", false, false, false when options.Multi ->
            match List.tryItem state.Cursor rows with
            | None -> result KeyOutcome.Moved state
            | Some(i, _) ->
                withChosen (if state.Chosen.Contains i then state.Chosen.Remove i else state.Chosen.Add i)
        | KeyCode.Char "a", true, false, false when options.Multi ->
            withChosen (List.fold (fun (s: Set<int>) i -> s.Add i) state.Chosen visible)
        | KeyCode.Char "d", true, false, false when options.Multi ->
            withChosen (List.fold (fun (s: Set<int>) i -> s.Remove i) state.Chosen visible)
        | _ -> result KeyOutcome.Ignored state

    // ---- mouse ----------------------------------------------------------------------------------------------

    // The window of a list `height` tall with `count` rows and the cursor at `cursor`: whether the position footer
    // shows, how many rows the window holds, and the first row in it. `view` and `updateMouse` both use it, so a
    // click lands on the row that was drawn there.
    // `top` is the window a click left alone, used while it still holds the cursor.
    let private window (options: PickerOptions<'a>) (height: int) (count: int) (cursor: int) (top: int option) : bool * int * int =
        let footer = options.ShowPosition && height >= 3 && count > height
        let page = if footer then height - 1 else height

        let start =
            match top with
            | Some t when t >= 0 && t <= count - page && cursor >= t && cursor < t + page -> t
            | _ -> Viewport.windowStart count page cursor

        footer, page, start

    /// What the start of a row holds in a list `width` wide drawn with `look`: whether the pointer shows and its
    /// width, whether the checkbox shows (`Multi` only) and its width. `view` and `updateMouse` (here and in
    /// `TableView`) share it, so a click on a checkbox lands on the box that was drawn.
    let internal gutter (look: Look) (width: int) (multi: bool) : bool * int * bool * int =
        let pointerWidth = Width.display (Symbols.glyph look.Glyphs Symbol.Pointer + " ")

        let boxWidth =
            max
                (Width.display (Symbols.glyph look.Glyphs Symbol.Checked + " "))
                (Width.display (Symbols.glyph look.Glyphs Symbol.Unchecked + " "))

        let showPointer = width >= pointerWidth + 1
        let showBox = multi && showPointer && width >= pointerWidth + boxWidth + 1
        showPointer, pointerWidth, showBox, boxWidth

    /// Toggle the chosen mark of the item at `index` in the full list.
    let internal toggle (index: int) (chosen: Set<int>) : Set<int> =
        if chosen.Contains index then chosen.Remove index else chosen.Add index

    /// Give the list a mouse event; `mouse` is relative to the list's top-left cell (see `MouseEvent.within`), and
    /// `look`, `width` and `height` are what the list is drawn with (the same as given to `view`). Only plain
    /// events act:
    /// - a left press on a row moves the cursor to it (`Moved`) without scrolling the list (nothing else happens, so a parent decides what a click
    ///   means: reading `current` after the click, or treating a press on the cursor row as a choice);
    /// - in `Multi`, a left press on a row's checkbox also toggles that row (`Edited`); a press on the rest of the
    ///   row only moves the cursor, as in single choice;
    /// - the wheel moves the cursor up or down by `WheelStep` rows and stops at the ends (`Moved`). It moves the
    ///   cursor rather than the window because the window follows the cursor and keeps no position of its own.
    /// Everything else is `Ignored`: a press past the last row, on the position footer or outside the list, other
    /// buttons, a release, a modified event.
    let updateMouse
        (options: PickerOptions<'a>)
        (look: Look)
        (width: int)
        (height: int)
        (items: 'a list)
        (query: string)
        (mouse: MouseEvent)
        (state: Picker)
        : Updated<Picker> =
        let count = List.length (rowsOf options items query)
        let state = { state with Cursor = clampCursor count state.Cursor }

        let wheel (delta: int) =
            if count = 0 then
                result KeyOutcome.Moved state
            else
                let step = max 1 options.WheelStep
                result KeyOutcome.Moved { state with Cursor = Viewport.clamp 0 (count - 1) (state.Cursor + delta * step); Top = None }

        if not (MouseEvent.isPlain mouse) then
            result KeyOutcome.Ignored state
        else
            match mouse.Action with
            | MouseAction.WheelUp -> wheel -1
            | MouseAction.WheelDown -> wheel 1
            | MouseAction.Press MouseButton.Left ->
                let _, page, start = window options height count state.Cursor state.Top
                let shown = max 0 (min page (count - start))

                if height >= 1 && mouse.Row >= 0 && mouse.Row < shown && mouse.Column >= 0 && mouse.Column < width then
                    // the window stays as it was drawn, so the clicked row stays under the pointer
                    let moved = { state with Cursor = start + mouse.Row; Top = Some start }
                    let _, pointerWidth, showBox, boxWidth = gutter look width options.Multi

                    if showBox && mouse.Column >= pointerWidth && mouse.Column < pointerWidth + boxWidth then
                        let index, _ = List.item (start + mouse.Row) (rowsOf options items query)
                        result KeyOutcome.Edited { moved with Chosen = toggle index state.Chosen }
                    else
                        result KeyOutcome.Moved moved
                else
                    result KeyOutcome.Ignored state
            | _ -> result KeyOutcome.Ignored state

    // ---- view -----------------------------------------------------------------------------------------------

    let private styled (look: Look) (element: ThemeElement) (text: string) : string =
        if text = "" then
            text
        else
            Style.renderAt look.Level (Theme.styleOf element look.Theme) text

    /// The list drawn in `width` columns and `height` rows at most: the window of rows that keeps the cursor in
    /// view, then the position footer when it applies. The cursor row starts with the pointer (`❯`, `>` in ASCII)
    /// and is in the accent colour when `focused`; unfocused it keeps the pointer but is muted, so the position
    /// shows without colour too. In `Multi` each row has a checked or unchecked box. When the width is short the
    /// box goes first, then the pointer (the cursor row is then shown by its colour only). Labels are cut with an
    /// ellipsis without splitting a wide character. With no rows it shows `no matches` (or `no items`). The frame
    /// never has a terminal cursor. A width or height under 1 gives no lines.
    let view
        (options: PickerOptions<'a>)
        (look: Look)
        (focused: bool)
        (width: int)
        (height: int)
        (items: 'a list)
        (query: string)
        (state: Picker)
        : Frame =
        if width < 1 || height < 1 then
            Frame.ofLines []
        else
            let rows = rowsOf options items query
            let count = List.length rows

            if count = 0 then
                let text = if List.isEmpty items then "no items" else "no matches"
                Frame.ofLines [ styled look ThemeElement.Muted (Width.truncate width text) ]
            else
                let cursor = clampCursor count state.Cursor
                let footer, page, start = window options height count cursor state.Top

                let pointer = Symbols.glyph look.Glyphs Symbol.Pointer + " "
                let checkedBox = Symbols.glyph look.Glyphs Symbol.Checked + " "
                let uncheckedBox = Symbols.glyph look.Glyphs Symbol.Unchecked + " "
                let showPointer, pointerWidth, showBox, boxWidth = gutter look width options.Multi
                let room = width - (if showPointer then pointerWidth else 0) - (if showBox then boxWidth else 0)
                let ellipsis = Symbols.glyph look.Glyphs Symbol.Ellipsis
                let cursorElement = if focused then ThemeElement.Accent else ThemeElement.Muted

                let line (row: int) (index: int, item: 'a) =
                    let isChosen = state.Chosen.Contains index
                    let box = if isChosen then checkedBox else uncheckedBox
                    let label = Width.truncateWith ellipsis room (options.Label item)

                    if row = cursor then
                        styled
                            look
                            cursorElement
                            ((if showPointer then pointer else "") + (if showBox then box else "") + label)
                    else
                        (if showPointer then String.replicate pointerWidth " " else "")
                        + (if showBox then (if isChosen then styled look ThemeElement.Accent box else box) else "")
                        + label

                let body = rows |> List.skip start |> List.truncate page |> List.mapi (fun i r -> line (start + i) r)

                let foot =
                    if footer then
                        let text = "(" + string (cursor + 1) + "/" + string count + ")"
                        let indent = if width > pointerWidth + Width.display text then String.replicate pointerWidth " " else ""
                        [ styled look ThemeElement.Muted (Width.truncate width (indent + text)) ]
                    else
                        []

                Frame.ofLines (body @ foot)

    // ---- hints ----------------------------------------------------------------------------------------------

    /// The key hints for a focused list, most important first, for `StatusLine.view` (see `StatusLine.merge`):
    /// `↑↓ move` and `Enter choose`, and with `Multi` `Space toggle` and `Ctrl+A all` instead of choosing one. The
    /// arrows follow the look's glyph set. What Escape means is the parent's, so it is not listed.
    let hints (options: PickerOptions<'a>) (look: Look) : string list =
        if options.Multi then
            [ Hint.upDown look + " move"; "Space toggle"; "Enter done"; "Ctrl+A all" ]
        else
            [ Hint.upDown look + " move"; "Enter choose" ]
