namespace Flap.Tui

/// The text that sets a terminal up for a program and hands it back, for both modes: `Render.enter` and
/// `Render.leave` plus the input modes the loop owns (bracketed paste, so a paste arrives as one `Event.Paste`,
/// and, when asked for, SGR mouse reports). Pure; the driver writes it, and writes `stop` exactly once on every way
/// out.
[<RequireQualifiedAccess>]
module Screen =

    /// The mouse mode that is really used: `Buttons` only in the alternate screen (see `MouseMode.Buttons`).
    let effectiveMouse (mode: Mode) (mouse: MouseMode) : MouseMode =
        match mode, mouse with
        | Mode.AlternateScreen, MouseMode.Buttons -> MouseMode.Buttons
        | _ -> MouseMode.Off

    /// Set up: the screen (see `Render.enter`), bracketed paste on, and mouse reporting on when `mouse` is
    /// `Buttons` and the mode is the alternate screen.
    let start (mode: Mode) (mouse: MouseMode) : string =
        let on =
            match effectiveMouse mode mouse with
            | MouseMode.Buttons -> "\u001b[?1000h\u001b[?1006h"
            | MouseMode.Off -> ""

        Render.enter mode + "\u001b[?2004h" + on

    /// Hand back, the reverse of `start`: mouse reporting off first (so no report arrives after the screen is
    /// given back), bracketed paste off, then the screen (see `Render.leave`; the cursor is shown again).
    let stop (mode: Mode) (mouse: MouseMode) (state: RenderState) : string =
        let off =
            match effectiveMouse mode mouse with
            | MouseMode.Buttons -> "\u001b[?1006l\u001b[?1000l"
            | MouseMode.Off -> ""

        off + "\u001b[?2004l" + Render.leave mode state
