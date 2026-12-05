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

    /// `⣾⣽⣻⢿⡿⣟⣯⣷` (Braille, a thicker dot).
    let dots2 = { Frames = [ "⣾"; "⣽"; "⣻"; "⢿"; "⡿"; "⣟"; "⣯"; "⣷" ] }

    /// `⠋⠙⠚⠞⠖⠦⠴⠲⠳⠓` (Braille, a wave).
    let dots3 =
        { Frames = [ "⠋"; "⠙"; "⠚"; "⠞"; "⠖"; "⠦"; "⠴"; "⠲"; "⠳"; "⠓" ] }

    /// `.  `, `.. `, `...`, three columns wide each. ASCII only.
    let simpleDots = { Frames = [ ".  "; ".. "; "..."; "   " ] }

    /// `.oO@*`. ASCII only.
    let balloon = { Frames = [ "."; "o"; "O"; "@"; "*" ] }

    /// `⠁⠂⠄⡀⢀⠠⠐⠈` (a Braille dot bouncing).
    let bounce = { Frames = [ "⠁"; "⠂"; "⠄"; "⡀"; "⢀"; "⠠"; "⠐"; "⠈" ] }

    /// `✶✸✹✺✹✷`
    let star = { Frames = [ "✶"; "✸"; "✹"; "✺"; "✹"; "✷" ] }

    /// `▁▃▄▅▆▇▆▅▄▃`
    let grow =
        { Frames = [ "▁"; "▃"; "▄"; "▅"; "▆"; "▇"; "▆"; "▅"; "▄"; "▃" ] }

    /// `⊶⊷`
    let toggle = { Frames = [ "⊶"; "⊷" ] }

    /// `◜◠◝◞◡◟` (an arc turning).
    let arc = { Frames = [ "◜"; "◠"; "◝"; "◞"; "◡"; "◟" ] }

    /// `◡⊙◠`
    let circle = { Frames = [ "◡"; "⊙"; "◠" ] }

    /// `┤┘┴└├┌┬┐`
    let pipe = { Frames = [ "┤"; "┘"; "┴"; "└"; "├"; "┌"; "┬"; "┐" ] }

    /// `🌑🌒🌓🌔🌕🌖🌗🌘` (two columns wide each).
    let moon =
        { Frames = [ "🌑"; "🌒"; "🌓"; "🌔"; "🌕"; "🌖"; "🌗"; "🌘" ] }

    /// ASCII only (same frames as `line`).
    let ascii = line

    /// Every built-in spinner with its name, as used by `tryName` and the `{spinner:name}` template argument.
    let all: (string * Spinner) list =
        [ "dots", dots
          "dots2", dots2
          "dots3", dots3
          "line", line
          "arrow", arrow
          "ascii", ascii
          "simpleDots", simpleDots
          "balloon", balloon
          "bounce", bounce
          "star", star
          "grow", grow
          "toggle", toggle
          "arc", arc
          "circle", circle
          "pipe", pipe
          "moon", moon ]

    /// A built-in spinner by name (see `all`), or `None`.
    let tryName (name: string) : Spinner option =
        all |> List.tryFind (fun (n, _) -> n = name) |> Option.map snd

    // Printable ASCII only (characters 32 to 126).
    let private isAscii (text: string) = text |> Seq.forall (fun c -> int c >= 32 && int c < 127)

    /// The spinner for a glyph set: itself for Unicode; for ASCII, itself when every frame is ASCII already,
    /// otherwise `line` (`-\|/`). A custom spinner with ASCII frames is left alone.
    let forGlyphs (glyphs: GlyphSet) (spinner: Spinner) : Spinner =
        match glyphs with
        | GlyphSet.Unicode -> spinner
        | GlyphSet.Ascii -> if spinner.Frames |> List.forall isAscii then spinner else line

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
