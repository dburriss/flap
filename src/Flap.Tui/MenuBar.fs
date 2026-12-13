namespace Flap.Tui

open Flap.Console

/// An item of a menu: its label, an optional hint drawn at the right (a shortcut such as `Ctrl+S`, or ""), and the
/// value the parent gets when it is chosen.
type MenuItem<'v> = { Label: string; Hint: string; Value: 'v }

/// A line of a dropdown: an item, or a rule between groups of items.
[<RequireQualifiedAccess>]
type MenuEntry<'v> =
    | Item of MenuItem<'v>
    | Separator

/// A menu: the title on the bar and the entries of its dropdown.
type Menu<'v> = { Title: string; Entries: MenuEntry<'v> list }

/// The state of a menu bar: the menu that is highlighted (an index into the menus), the entry highlighted in its
/// dropdown (an index into its entries) and whether the dropdown is open. Both indices are kept when the menu
/// closes, so `MenuBar.current` reads the item that was chosen.
type MenuBar = { Selected: int; Entry: int; Open: bool }

/// A horizontal bar of menus, each with a dropdown drawn over the screen with `Overlay`. Pure; compiles under
/// Fable. It follows the component conventions (`Component.fs`): the parent owns the menus (passed to every
/// function, so they can change) and keeps the `MenuBar` in its model. The bar is modal while open: the parent
/// gives it keys and mouse events first when `MenuBar.isOpen`, and while it is closed gives it the keys that open
/// it (or every key, as it ignores the rest).
///
/// Keys it handles:
/// - Closed: F10 opens the last menu used (the first at the start); Alt with a letter opens the menu whose title
///   starts with it. Both report `Moved`; any other key is `Ignored`.
/// - Open: Left and Right go to the previous and next menu (wrapping); Up and Down to the previous and next item
///   (wrapping, over the separators); Home and End to the first and last item; a letter to the next item that
///   starts with it; Alt with a letter to that menu. All report `Moved`. Enter closes the menu and reports
///   `Submitted`: the parent reads the chosen value with `MenuBar.current`. Escape and F10 close it and report
///   `Cancelled`. A menu closes itself on both, unlike a field, because there is nothing left for the parent to
///   decide. Other keys (Tab, Ctrl+C) are `Ignored`.
/// Mouse input is `updateMouse`. Not covered: submenus, disabled items, checked items, a mnemonic other than the
/// first letter.
[<RequireQualifiedAccess>]
module MenuBar =

    /// A menu with this title and entries.
    let menu (title: string) (entries: MenuEntry<'v> list) : Menu<'v> = { Title = title; Entries = entries }

    /// An item with no hint.
    let item (label: string) (value: 'v) : MenuEntry<'v> =
        MenuEntry.Item { Label = label; Hint = ""; Value = value }

    /// An item with a hint drawn at the right, such as the shortcut that does the same thing.
    let itemWithHint (label: string) (hint: string) (value: 'v) : MenuEntry<'v> =
        MenuEntry.Item { Label = label; Hint = hint; Value = value }

    /// A rule between groups of items.
    let separator<'v> : MenuEntry<'v> = MenuEntry.Separator

    /// Closed, the first menu highlighted.
    let empty: MenuBar = { Selected = 0; Entry = 0; Open = false }

    /// Whether a dropdown is open, so the parent sends the bar its keys and mouse events first.
    let isOpen (state: MenuBar) : bool = state.Open

    /// The bar's height: one line (the dropdown is drawn over what is below it).
    let height: int = 1

    let private isItem (entry: MenuEntry<'v>) =
        match entry with
        | MenuEntry.Item _ -> true
        | MenuEntry.Separator -> false

    let private entriesOf (menus: Menu<'v> list) (index: int) : MenuEntry<'v> list =
        match List.tryItem index menus with
        | Some m -> m.Entries
        | None -> []

    let private firstItem (entries: MenuEntry<'v> list) : int =
        entries |> List.tryFindIndex isItem |> Option.defaultValue 0

    let private lastItem (entries: MenuEntry<'v> list) : int =
        entries |> List.tryFindIndexBack isItem |> Option.defaultValue 0

    /// The state with menu `index` open and its first item highlighted.
    let openAt (menus: Menu<'v> list) (index: int) (_: MenuBar) : MenuBar =
        let index = if List.isEmpty menus then 0 else Viewport.clamp 0 (menus.Length - 1) index

        { Selected = index
          Entry = firstItem (entriesOf menus index)
          Open = not (List.isEmpty menus) }

    /// The state with the dropdown closed (the highlighted menu and item are kept).
    let close (state: MenuBar) : MenuBar = { state with Open = false }

    /// The value of the highlighted item, or `None` when it is not an item (no menus, an empty menu). Read it after
    /// `Submitted`: the menu has closed, but it still knows what was chosen.
    let current (menus: Menu<'v> list) (state: MenuBar) : 'v option =
        match List.tryItem state.Entry (entriesOf menus state.Selected) with
        | Some(MenuEntry.Item i) -> Some i.Value
        | _ -> None

    // The first letter of a title, lower case: the letter Alt opens it with.
    let private mnemonic (title: string) : string =
        match Width.graphemes ((Width.stripAnsi title).TrimStart()) with
        | first :: _ -> first.ToLowerInvariant()
        | [] -> ""

    let private menuFor (menus: Menu<'v> list) (letter: string) : int option =
        let letter = letter.ToLowerInvariant()
        menus |> List.tryFindIndex (fun m -> mnemonic m.Title = letter && letter <> "")

    // ---- update ---------------------------------------------------------------------------------------------

    let private result (outcome: KeyOutcome) (state: MenuBar) : Updated<MenuBar> = { State = state; Outcome = outcome }

    // The next item from `entry` in `direction` (+1 or -1), wrapping round and over the separators.
    let private stepItem (entries: MenuEntry<'v> list) (entry: int) (direction: int) : int =
        let n = List.length entries

        if n = 0 then
            0
        else
            let rec go (i: int) (left: int) =
                if left = 0 then entry
                else
                    let j = ((i + direction) % n + n) % n
                    if isItem (List.item j entries) then j else go j (left - 1)

            go entry n

    // The next item after `entry` whose label starts with `letter`, wrapping round; `entry` when there is none.
    let private itemByLetter (entries: MenuEntry<'v> list) (entry: int) (letter: string) : int =
        let n = List.length entries
        let letter = letter.ToLowerInvariant()

        [ 1..n ]
        |> List.map (fun k -> (entry + k) % n)
        |> List.tryFind (fun j ->
            match List.item j entries with
            | MenuEntry.Item i -> (Width.stripAnsi i.Label).TrimStart().ToLowerInvariant().StartsWith letter
            | MenuEntry.Separator -> false)
        |> Option.defaultValue entry

    /// Give the bar a key.
    let update (menus: Menu<'v> list) (press: KeyPress) (state: MenuBar) : Updated<MenuBar> =
        let count = List.length menus
        let plain = not press.Ctrl && not press.Alt && not press.Shift

        let altLetter =
            match press.Code with
            | KeyCode.Char c when press.Alt && not press.Ctrl -> menuFor menus c
            | _ -> None

        if count = 0 then
            result KeyOutcome.Ignored state
        elif not state.Open then
            match press.Code with
            | KeyCode.F 10 when plain -> result KeyOutcome.Moved (openAt menus state.Selected state)
            | _ ->
                match altLetter with
                | Some i -> result KeyOutcome.Moved (openAt menus i state)
                | None -> result KeyOutcome.Ignored state
        else
            let entries = entriesOf menus state.Selected
            let moved entry = result KeyOutcome.Moved { state with Entry = entry }

            match altLetter with
            | Some i -> result KeyOutcome.Moved (openAt menus i state)
            | None ->
                match press.Code with
                | KeyCode.Left when plain -> result KeyOutcome.Moved (openAt menus ((state.Selected + count - 1) % count) state)
                | KeyCode.Right when plain -> result KeyOutcome.Moved (openAt menus ((state.Selected + 1) % count) state)
                | KeyCode.Up when plain -> moved (stepItem entries state.Entry -1)
                | KeyCode.Down when plain -> moved (stepItem entries state.Entry 1)
                | KeyCode.Home when plain -> moved (firstItem entries)
                | KeyCode.End when plain -> moved (lastItem entries)
                | KeyCode.Enter when plain ->
                    match List.tryItem state.Entry entries with
                    | Some(MenuEntry.Item _) -> result KeyOutcome.Submitted (close state)
                    | _ -> result KeyOutcome.Moved state
                | KeyCode.Escape when plain -> result KeyOutcome.Cancelled (close state)
                | KeyCode.F 10 when plain -> result KeyOutcome.Cancelled (close state)
                | KeyCode.Char c when not press.Ctrl && not press.Alt && c <> " " -> moved (itemByLetter entries state.Entry c)
                | _ -> result KeyOutcome.Ignored state

    // ---- layout ---------------------------------------------------------------------------------------------

    // Each title's first column and width on the bar: ` Title ` (or `[Title]` when open), side by side.
    let private titleSpans (menus: Menu<'v> list) : (int * int) list =
        menus
        |> List.fold
            (fun (column, acc) m ->
                let w = Width.display m.Title + 2
                column + w, acc @ [ column, w ])
            (0, [])
        |> snd

    let private pointerWidth (look: Look) : int = Width.display (Symbols.glyph look.Glyphs Symbol.Pointer + " ")

    // The inner width of a dropdown: the pointer column, the widest label, and the widest hint after two spaces.
    let private innerWidth (look: Look) (entries: MenuEntry<'v> list) : int * int * int =
        let items = entries |> List.choose (fun e -> match e with MenuEntry.Item i -> Some i | MenuEntry.Separator -> None)
        let labels = items |> List.fold (fun m i -> max m (Width.display i.Label)) 0
        let hints = items |> List.fold (fun m i -> max m (Width.display i.Hint)) 0
        pointerWidth look + labels + (if hints > 0 then 2 + hints else 0), labels, hints

    let private styled (look: Look) (element: ThemeElement) (text: string) : string =
        if text = "" then
            text
        else
            Style.renderAt look.Level (Theme.styleOf element look.Theme) text

    /// The open dropdown as a box: the column it starts at and its lines, a bordered list of the entries in the
    /// look's theme and glyph set. It starts under its title, moved left when needed so it fits in `width` (the
    /// bar's width). The highlighted item has the pointer (`❯`, `>` in ASCII) and is in the accent colour; a hint is
    /// muted and right of the labels; a separator is a rule. `None` when no menu is open. `MenuBar.overlay` draws
    /// it; this is for a parent that places it itself.
    let dropdown (look: Look) (width: int) (menus: Menu<'v> list) (state: MenuBar) : (int * string list) option =
        match state.Open, List.tryItem state.Selected menus, List.tryItem state.Selected (titleSpans menus) with
        | true, Some m, Some(column, _) when not (List.isEmpty m.Entries) ->
            let inner, labels, hints = innerWidth look m.Entries
            let pointer = Symbols.glyph look.Glyphs Symbol.Pointer + " "
            let pw = pointerWidth look
            let rule = if look.Glyphs = GlyphSet.Ascii then "-" else "─"

            let lines =
                m.Entries
                |> List.mapi (fun k e ->
                    match e with
                    | MenuEntry.Separator -> styled look ThemeElement.Muted (String.replicate inner rule)
                    | MenuEntry.Item i ->
                        let label = Width.pad Align.Left labels i.Label
                        let hint = if hints > 0 then "  " + Width.pad Align.Left hints i.Hint else ""

                        if k = state.Entry then
                            styled look ThemeElement.Accent (pointer + label + hint)
                        else
                            String.replicate pw " " + label + styled look ThemeElement.Muted hint)

            let box =
                Panel.create (String.concat "\n" lines)
                |> Panel.border Border.rounded
                |> Panel.forGlyphs look.Glyphs
                |> Panel.noWrap
                |> Panel.renderThemed look.Theme look.Level
                <| (inner + 4)

            let lines = box.Split('\n') |> List.ofArray
            let boxWidth = lines |> List.fold (fun m l -> max m (Width.display l)) 0
            Some(max 0 (min column (width - boxWidth)), lines)
        | _ -> None

    /// `lines` (a rendered frame for a screen of `size`) with the open dropdown drawn over it, just under the bar,
    /// which is at `row`; `lines` unchanged when no menu is open. Draw it last, over everything else.
    let overlay (look: Look) (size: Size) (row: int) (menus: Menu<'v> list) (state: MenuBar) (lines: string list) : string list =
        match dropdown look size.Width menus state with
        | Some(column, box) -> Overlay.at size (row + 1) column box lines
        | None -> lines

    /// Give the bar a mouse event; `mouse` is relative to the bar's top-left cell, so row 0 is the bar and the rows
    /// under it are where the dropdown is drawn (do not use `MouseEvent.within` with the bar's one-line box: the
    /// dropdown is outside it), and `width` is the bar's width, as given to `view`. Only plain left presses act on the bar and items: a press on a title opens its menu
    /// (`Moved`), or closes it when it is the open one (`Cancelled`); a press on an item chooses it, as Enter does
    /// (`Submitted`, the menu closed); a press anywhere else while a menu is open closes it (`Cancelled`). While a
    /// menu is open every other event (a separator, the border, the wheel, a release) is `Moved`, so the parent does
    /// not pass it on to what is under the dropdown; while it is closed they are `Ignored`.
    let updateMouse (look: Look) (width: int) (menus: Menu<'v> list) (mouse: MouseEvent) (state: MenuBar) : Updated<MenuBar> =
        let pressed =
            match mouse.Action with
            | MouseAction.Press MouseButton.Left -> MouseEvent.isPlain mouse
            | _ -> false

        let modal = if state.Open then KeyOutcome.Moved else KeyOutcome.Ignored

        if not pressed then
            result modal state
        elif mouse.Row = 0 then
            let hit =
                titleSpans menus
                |> List.tryFindIndex (fun (column, w) -> mouse.Column >= column && mouse.Column < column + w)

            match hit with
            | Some i when state.Open && i = state.Selected -> result KeyOutcome.Cancelled (close state)
            | Some i -> result KeyOutcome.Moved (openAt menus i state)
            | None when state.Open -> result KeyOutcome.Cancelled (close state)
            | None -> result KeyOutcome.Ignored state
        elif not state.Open then
            result KeyOutcome.Ignored state
        else
            match dropdown look width menus state with
            | Some(column, box) ->
                let boxWidth = box |> List.fold (fun m l -> max m (Width.display l)) 0
                let inside = mouse.Column >= column && mouse.Column < column + boxWidth && mouse.Row >= 1 && mouse.Row <= box.Length

                if not inside then
                    result KeyOutcome.Cancelled (close state)
                else
                    // the box's top border is row 1, so entry k is on row k + 2
                    match List.tryItem (mouse.Row - 2) (entriesOf menus state.Selected) with
                    | Some(MenuEntry.Item _) when mouse.Row >= 2 ->
                        result KeyOutcome.Submitted (close { state with Entry = mouse.Row - 2 })
                    | _ -> result KeyOutcome.Moved state
            | None -> result KeyOutcome.Cancelled (close state)

    // ---- view -----------------------------------------------------------------------------------------------

    /// The bar: one line `width` columns wide, in the theme's `Header` style made inverse (a band, as
    /// `StatusLine` draws), with each title as ` Title `. The open menu's title is `[Title]` in the accent colour,
    /// so it shows without colour too. Titles that do not fit are cut. A width under 1 gives an empty line.
    let view (look: Look) (width: int) (menus: Menu<'v> list) (state: MenuBar) : Frame =
        if width < 1 then
            Frame.ofLines [ "" ]
        else
            let band = Style.inverse (Theme.styleOf ThemeElement.Header look.Theme)
            let ellipsis = Symbols.glyph look.Glyphs Symbol.Ellipsis

            let cells =
                menus
                |> List.mapi (fun i m ->
                    if state.Open && i = state.Selected then
                        "[" + m.Title + "]", true
                    else
                        " " + m.Title + " ", false)

            // cut the titles to the width, then pad the band to it
            let rec fit (used: int) (cells: (string * bool) list) =
                match cells with
                | [] -> [ String.replicate (max 0 (width - used)) " ", false ]
                | (text, isOpen) :: rest ->
                    let w = Width.display text

                    if used + w <= width then
                        (text, isOpen) :: fit (used + w) rest
                    else
                        [ Width.truncateWith ellipsis (width - used) text, isOpen ]

            let line =
                fit 0 cells
                |> List.map (fun (text, isOpen) ->
                    if text = "" then text
                    elif isOpen then styled look ThemeElement.Accent text
                    else Style.renderAt look.Level band text)
                |> String.concat ""

            Frame.ofLines [ line ]

    // ---- hints ----------------------------------------------------------------------------------------------

    /// The key hints for the bar, most important first, for `StatusLine.view` (see `StatusLine.merge`): while a menu
    /// is open `Enter choose`, the arrows and `Esc close`; while it is closed `F10 menu`.
    let hints (look: Look) (state: MenuBar) : string list =
        if state.Open then
            [ "Enter choose"; Hint.leftRight look + " menu"; Hint.upDown look + " item"; "Esc close" ]
        else
            [ "F10 menu" ]
