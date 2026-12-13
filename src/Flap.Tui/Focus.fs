namespace Flap.Tui

/// A focus ring: the ordered ids of what can have the keyboard focus, as a plain list the parent builds from its
/// model (so what is not shown is simply not in it). Pure functions over `'id list`; the focus itself stays a field
/// of the parent's model, as the component conventions say. The shape is provisional: it has one client so far
/// (`samples/Flap.Demo.Plugins/tui`).
[<RequireQualifiedAccess>]
module Focus =

    /// The id after `current`, wrapping round. When `current` is not in the ring (what had the focus is no longer
    /// shown) it is the first one. `None` only for an empty ring.
    let next (ring: 'id list) (current: 'id) : 'id option =
        match List.tryFindIndex ((=) current) ring with
        | Some i -> List.tryItem ((i + 1) % ring.Length) ring
        | None -> List.tryHead ring

    /// The id before `current`, wrapping round. When `current` is not in the ring it is the last one.
    let previous (ring: 'id list) (current: 'id) : 'id option =
        match List.tryFindIndex ((=) current) ring with
        | Some i -> List.tryItem ((i + ring.Length - 1) % ring.Length) ring
        | None -> List.tryLast ring

    /// `current` while it is in the ring, else `fallback`: call it after the set of focusable items changed (a
    /// tab switch hid the one that had the focus).
    let keep (ring: 'id list) (fallback: 'id) (current: 'id) : 'id =
        if List.contains current ring then current else fallback

    /// Tab moves to the next id and Shift+Tab to the previous; any other key is `None`, so the parent goes on to
    /// give it to the focused component. Check it before the component when the component ignores Tab.
    let move (ring: 'id list) (current: 'id) (press: KeyPress) : 'id option =
        if press.Code = KeyCode.Tab && not press.Ctrl && not press.Alt then
            if press.Shift then previous ring current else next ring current
        else
            None

    /// Whether the key may be a program-wide shortcut (`q`, `/`, `1`): not when the focused item `capturesText`
    /// and the key is text for it (a character with no Ctrl or Alt). Keys that are not text (Tab, arrows, Ctrl
    /// chords) stay shortcuts either way.
    let isShortcut (capturesText: bool) (press: KeyPress) : bool =
        match press.Code with
        | KeyCode.Char _ when not press.Ctrl && not press.Alt -> not capturesText
        | _ -> true
