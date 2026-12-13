namespace Flap.Tui

/// What a component did with a key, so its parent can decide what to do next. A component never knows what Enter
/// or Escape mean for the program: it reports them and leaves its state as it was.
[<RequireQualifiedAccess>]
type KeyOutcome =
    /// The component used the key and its content changed.
    | Edited
    /// The component used the key and its content did not change (the cursor moved, or there was nothing to do,
    /// such as Backspace at the start).
    | Moved
    /// Not the component's key: the parent keeps it (Tab, Up and Down meant for a list, Ctrl+C, an unbound
    /// chord, or an edit the component refused).
    | Ignored
    /// Enter. The state is unchanged; the parent reads it.
    | Submitted
    /// Escape. The state is unchanged; the parent decides what cancelling means.
    | Cancelled

[<RequireQualifiedAccess>]
module KeyOutcome =

    /// Whether the component used the key (`Edited` or `Moved`), so the parent should not act on it too.
    /// `Submitted` and `Cancelled` are reported, not consumed: the parent still has to answer them.
    let consumed (outcome: KeyOutcome) : bool =
        match outcome with
        | KeyOutcome.Edited
        | KeyOutcome.Moved -> true
        | KeyOutcome.Ignored
        | KeyOutcome.Submitted
        | KeyOutcome.Cancelled -> false

/// The result of giving a component a key or a paste: its new state and what became of the key.
///
/// Component conventions (`TextInput` is the first): a component is a plain record with `init`, `update` and
/// `view`, and the parent keeps it in its model and calls these. There is no hidden state and no registry. Focus
/// is a field the parent owns: it sends keys only to the focused component and passes `focused` to `view`.
/// `update` returns an `Updated`; `view` returns a `Frame` whose lines are the component's and whose cursor is
/// relative to the component's top-left corner (`Frame.shiftCursor` moves it to where the parent puts it).
type Updated<'state> = { State: 'state; Outcome: KeyOutcome }

/// The words key hints are built from, shared by the components' `hints` functions so they read the same.
module internal Hint =

    /// Up and Down: `↑↓`, or `Up/Down` with the ASCII glyph set.
    let upDown (look: Flap.Console.Look) : string =
        if look.Glyphs = Flap.Console.GlyphSet.Ascii then "Up/Down" else "↑↓"

    /// Left and Right: `←→`, or `Left/Right` with the ASCII glyph set.
    let leftRight (look: Flap.Console.Look) : string =
        if look.Glyphs = Flap.Console.GlyphSet.Ascii then "Left/Right" else "←→"
