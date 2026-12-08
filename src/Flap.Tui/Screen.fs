namespace Flap.Tui

/// The text that sets a terminal up for a program and hands it back, for both modes: `Render.enter` and
/// `Render.leave` plus the input mode the loop owns (bracketed paste, so a paste arrives as one `Event.Paste`).
/// Pure; the driver writes it, and writes `stop` exactly once on every way out.
[<RequireQualifiedAccess>]
module Screen =

    /// Set up: the screen (see `Render.enter`) and bracketed paste on.
    let start (mode: Mode) : string = Render.enter mode + "\u001b[?2004h"

    /// Hand back, the reverse of `start`: bracketed paste off, then the screen (see `Render.leave`; the cursor is
    /// shown again).
    let stop (mode: Mode) (state: RenderState) : string = "\u001b[?2004l" + Render.leave mode state
