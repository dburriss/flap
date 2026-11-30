namespace Flap.Console

/// A text style: optional foreground and background colour, bold and underline.
type Style =
    { Fg: Color option
      Bg: Color option
      Bold: bool
      Underline: bool }

/// Pure, pipe-friendly style building and rendering. No I/O.
module Style =

    let private esc = "\u001b["
    let private reset = "\u001b[0m"

    /// The style that changes nothing.
    let empty =
        { Fg = None
          Bg = None
          Bold = false
          Underline = false }

    /// Set the foreground colour.
    let fg (c: Color) (s: Style) = { s with Fg = Some c }

    /// Set the background colour.
    let bg (c: Color) (s: Style) = { s with Bg = Some c }

    /// Make the text bold.
    let bold (s: Style) = { s with Bold = true }

    /// Underline the text.
    let underline (s: Style) = { s with Underline = true }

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
        | Rgb(r, g, b) ->
            (if background then "48" else "38")
            + ";2;"
            + string r
            + ";"
            + string g
            + ";"
            + string b

    /// Wrap text in the style's ANSI codes, followed by a reset. An empty style or empty text is returned unchanged.
    let render (s: Style) (text: string) : string =
        if text = "" then
            text
        else
            let codes =
                [ if s.Bold then "1"
                  if s.Underline then "4"
                  match s.Fg with
                  | Some c -> colourCodes false c
                  | None -> ()
                  match s.Bg with
                  | Some c -> colourCodes true c
                  | None -> () ]

            match codes with
            | [] -> text
            | _ -> esc + String.concat ";" codes + "m" + text + reset

    /// Like `render`, but returns plain text when `enabled` is false (for piped output or NO_COLOR).
    let renderIf (enabled: bool) (s: Style) (text: string) : string =
        if enabled then render s text else text
