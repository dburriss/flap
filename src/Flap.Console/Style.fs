namespace Flap.Console

/// A text style: optional foreground and background colour plus text attributes.
type Style =
    { Fg: Color option
      Bg: Color option
      Bold: bool
      Underline: bool
      Dim: bool
      Italic: bool
      Inverse: bool
      Strikethrough: bool
      Hidden: bool
      Blink: bool
      Overline: bool }

/// Pure, pipe-friendly style building and rendering. No I/O.
module Style =

    let private esc = "\u001b["
    let private reset = "\u001b[0m"

    /// The style that changes nothing.
    let empty =
        { Fg = None
          Bg = None
          Bold = false
          Underline = false
          Dim = false
          Italic = false
          Inverse = false
          Strikethrough = false
          Hidden = false
          Blink = false
          Overline = false }

    /// Set the foreground colour.
    let fg (c: Color) (s: Style) = { s with Fg = Some c }

    /// Set the background colour.
    let bg (c: Color) (s: Style) = { s with Bg = Some c }

    /// Make the text bold.
    let bold (s: Style) = { s with Bold = true }

    /// Underline the text.
    let underline (s: Style) = { s with Underline = true }

    /// Dim (faint) the text.
    let dim (s: Style) = { s with Dim = true }

    /// Italicise the text.
    let italic (s: Style) = { s with Italic = true }

    /// Swap foreground and background.
    let inverse (s: Style) = { s with Inverse = true }

    /// Strike the text through.
    let strikethrough (s: Style) = { s with Strikethrough = true }

    /// Hide the text (conceal). Not supported by every terminal.
    let hidden (s: Style) = { s with Hidden = true }

    /// Blink the text. Many terminals ignore it.
    let blink (s: Style) = { s with Blink = true }

    /// Draw a line over the text. Not supported by every terminal.
    let overline (s: Style) = { s with Overline = true }

    // Standard colours are 30-37 / 90-97 for the foreground; the background adds 10.
    let private colourCodes (background: bool) (c: Color) : string =
        let offset = if background then 10 else 0
        let basic (n: int) = string (n + offset)

        match c with
        | Black -> basic 30
        | Red -> basic 31
        | Green -> basic 32
        | Yellow -> basic 33
        | Blue -> basic 34
        | Magenta -> basic 35
        | Cyan -> basic 36
        | White -> basic 37
        | BrightBlack -> basic 90
        | BrightRed -> basic 91
        | BrightGreen -> basic 92
        | BrightYellow -> basic 93
        | BrightBlue -> basic 94
        | BrightMagenta -> basic 95
        | BrightCyan -> basic 96
        | BrightWhite -> basic 97
        | Ansi256 n -> (if background then "48;5;" else "38;5;") + string n
        | Rgb(r, g, b) ->
            (if background then "48" else "38")
            + ";2;"
            + string r
            + ";"
            + string g
            + ";"
            + string b

    /// Wrap text in the style's ANSI codes, followed by a reset. An empty style or empty text is returned unchanged.
    /// Text that already contains resets (`ESC[0m`, e.g. from a nested `render` or `Paint`) keeps this style:
    /// the opening codes are re-emitted after each inner reset (except one at the very end of the text).
    let render (s: Style) (text: string) : string =
        if text = "" then
            text
        else
            let codes =
                [ if s.Bold then "1"
                  if s.Dim then "2"
                  if s.Italic then "3"
                  if s.Underline then "4"
                  if s.Blink then "5"
                  if s.Inverse then "7"
                  if s.Hidden then "8"
                  if s.Strikethrough then "9"
                  if s.Overline then "53"
                  match s.Fg with
                  | Some c -> colourCodes false c
                  | None -> ()
                  match s.Bg with
                  | Some c -> colourCodes true c
                  | None -> () ]

            match codes with
            | [] -> text
            | _ ->
                let opening = esc + String.concat ";" codes + "m"

                let body =
                    if text.Contains reset then
                        let trailing = text.Substring(text.Length - reset.Length) = reset
                        let core = if trailing then text.Substring(0, text.Length - reset.Length) else text
                        core.Replace(reset, reset + opening) + (if trailing then reset else "")
                    else
                        text

                opening + body + reset

    /// Like `render`, but returns plain text when `enabled` is false (for piped output or NO_COLOR).
    let renderIf (enabled: bool) (s: Style) (text: string) : string =
        if enabled then render s text else text

    /// Like `render`, but first downgrades the colours to what a terminal at `level` can show (see
    /// `Color.downgrade`). At `NoColour` returns plain text, like `renderIf false`.
    let renderAt (level: ColourLevel) (s: Style) (text: string) : string =
        match level with
        | NoColour -> text
        | _ ->
            render
                { s with
                    Fg = s.Fg |> Option.bind (Color.downgrade level)
                    Bg = s.Bg |> Option.bind (Color.downgrade level) }
                text
