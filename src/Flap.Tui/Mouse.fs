namespace Flap.Tui

open Flap.Console

/// A mouse button.
[<RequireQualifiedAccess>]
type MouseButton =
    | Left
    | Middle
    | Right

/// What happened to the mouse. Only what a program that asked for `MouseMode.Buttons` is told: motion and drag
/// reports (which need `?1002` or `?1003`) are not decoded.
[<RequireQualifiedAccess>]
type MouseAction =
    /// A button went down.
    | Press of MouseButton
    /// A button came up (the report says which, so it is not "some button").
    | Release of MouseButton
    /// The wheel turned away from the user (scroll up).
    | WheelUp
    /// The wheel turned toward the user (scroll down).
    | WheelDown
    /// The wheel tilted or swiped left (scroll left; SGR button 66). Many mice and terminals send none: a parent
    /// that scrolls sideways can also take Shift with `WheelUp` and `WheelDown`.
    | WheelLeft
    /// The wheel tilted or swiped right (scroll right; SGR button 67).
    | WheelRight

/// Whether a program asks the terminal for mouse reports.
[<RequireQualifiedAccess>]
type MouseMode =
    /// No mouse reports (the default): the terminal keeps its own wheel and text selection.
    | Off
    /// Press, release and wheel, in the SGR form (`ESC [ ? 1000 h` and `ESC [ ? 1006 h`). Only in the alternate
    /// screen: inline, where the terminal's scrollback and selection are the point, it is ignored. While it is on,
    /// the terminal no longer selects text with a plain drag (most still do with Shift held). Drag and motion
    /// reports (`?1002`, `?1003`) are not offered.
    | Buttons

/// A mouse report: what happened, where, and the modifiers held. `Column` and `Row` are zero-based cells counted
/// from the top-left of the screen (in the alternate screen that is the frame's top-left), the same as `Cursor`.
/// A terminal reports Shift, Alt and Ctrl; many keep Shift-click for their own text selection.
type MouseEvent =
    { Action: MouseAction
      Column: int
      Row: int
      Shift: bool
      Alt: bool
      Ctrl: bool }

module MouseEvent =

    /// A press of `button` at `column` and `row`, no modifiers.
    let press (button: MouseButton) (column: int) (row: int) : MouseEvent =
        { Action = MouseAction.Press button
          Column = column
          Row = row
          Shift = false
          Alt = false
          Ctrl = false }

    /// A release of `button` at `column` and `row`, no modifiers.
    let release (button: MouseButton) (column: int) (row: int) : MouseEvent =
        { press button column row with Action = MouseAction.Release button }

    /// A wheel turn at `column` and `row`, no modifiers.
    let wheel (action: MouseAction) (column: int) (row: int) : MouseEvent = { press MouseButton.Left column row with Action = action }

    /// Whether no modifier is held. Components act only on plain presses and wheel turns, so a parent can keep
    /// the modified ones.
    let isPlain (m: MouseEvent) : bool = not (m.Shift || m.Alt || m.Ctrl)

    /// Whether the cell is inside the box.
    let isIn (box: RegionBox) (m: MouseEvent) : bool =
        m.Column >= box.Column
        && m.Column < box.Column + box.Width
        && m.Row >= box.Row
        && m.Row < box.Row + box.Height

    /// The event with its position relative to the box's top-left cell, or `None` when it falls outside the box.
    /// This is the hit test: a parent finds a component's box with `Region.place`, asks `within`, and gives the
    /// component the result, so `Some` also says the component was hit.
    let within (box: RegionBox) (m: MouseEvent) : MouseEvent option =
        if isIn box m then
            Some { m with Column = m.Column - box.Column; Row = m.Row - box.Row }
        else
            None

    /// `within` for the box named `name` in the boxes `Region.place` returned (the first of that name).
    let hit (name: string) (boxes: (string * RegionBox) list) (m: MouseEvent) : MouseEvent option =
        boxes |> List.tryFind (fun (n, _) -> n = name) |> Option.bind (fun (_, box) -> within box m)
