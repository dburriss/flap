namespace Flap.Console

/// A spinner: the frames drawn in turn. An empty list is treated as a single blank frame.
type Spinner = { Frames: string list }

/// A spinner and the index of the next frame to draw.
type SpinnerState = { Spinner: Spinner; Index: int }

/// Pure spinner frame sequences and a pure `tick`. No I/O, no timers.
module Spinner =

    /// `⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏` (Braille dots).
    let dots =
        { Frames = [ "⠋"; "⠙"; "⠹"; "⠸"; "⠼"; "⠴"; "⠦"; "⠧"; "⠇"; "⠏" ] }

    /// `| / - \`: safe on any terminal.
    let line = { Frames = [ "|"; "/"; "-"; "\\" ] }

    /// `← ↖ ↑ ↗ → ↘ ↓ ↙`
    let arrow =
        { Frames = [ "←"; "↖"; "↑"; "↗"; "→"; "↘"; "↓"; "↙" ] }

    /// ASCII only (same frames as `line`).
    let ascii = line

    /// A built-in spinner by name (`dots`, `line`, `arrow`, `ascii`).
    let tryName (name: string) : Spinner option =
        match name with
        | "dots" -> Some dots
        | "line" -> Some line
        | "arrow" -> Some arrow
        | "ascii" -> Some ascii
        | _ -> None

    /// A spinner from your own frames.
    let ofFrames (frames: string list) : Spinner = { Frames = frames }

    /// The initial state: the next frame drawn is the first one.
    let start (spinner: Spinner) : SpinnerState = { Spinner = spinner; Index = 0 }

    /// The frame to draw at step `tick` (wraps around, negative ticks too). Pure: no state to carry.
    let frameAt (spinner: Spinner) (tick: int) : string =
        match spinner.Frames with
        | [] -> " "
        | fs ->
            let n = fs.Length
            List.item (((tick % n) + n) % n) fs

    /// Advance one step: returns the next state and the frame to draw now. Wraps around after the last frame.
    let tick (state: SpinnerState) : SpinnerState * string =
        let frames =
            match state.Spinner.Frames with
            | [] -> [ " " ]
            | fs -> fs

        let n = frames.Length
        let i = ((state.Index % n) + n) % n
        { state with Index = (i + 1) % n }, List.item i frames
