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
      Overline: bool
      /// A hyperlink target (OSC 8) for the text, or `None`. Set with `Style.link`, which checks the URL.
      Link: string option }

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
          Overline = false
          Link = None }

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

    /// Make the text a hyperlink to `url` (OSC 8). A URL that is empty, too long or contains a control
    /// character is rejected (see `Link.tryUrl`) and the style gets no link, so a link can never inject
    /// escape sequences. Where links are not supported the text is followed by ` (url)`; see `renderFor`.
    let link (url: string) (s: Style) : Style = { s with Link = Link.tryUrl url }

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

    // The text in the style's colours and attributes; the link is not part of it.
    let private renderCodes (s: Style) (text: string) : string =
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

    // The link target of a style, when it has a safe one.
    let private linkOf (s: Style) : string option = s.Link |> Option.bind Link.tryUrl

    // OSC 8 around `inner`. Text that already closes a link (a nested link) reopens this one after the close,
    // except at the very end, the way `renderCodes` re-emits styles after an inner reset.
    let private wrapLink (url: string) (inner: string) : string =
        if inner = "" then
            inner
        else
            let opening = Link.openSeq url
            let close = Link.closeSeq

            let body =
                if inner.Contains close then
                    let trailing = inner.EndsWith(close, System.StringComparison.Ordinal)
                    let core = if trailing then inner.Substring(0, inner.Length - close.Length) else inner
                    core.Replace(close, close + opening) + (if trailing then close else "")
                else
                    inner

            opening + body + close

    // What a terminal without link support shows: the text, then the URL unless the text is the URL.
    let private withUrl (url: string) (text: string) : string =
        if text = "" || text = url then text else text + " (" + url + ")"

    /// Wrap text in the style's ANSI codes, followed by a reset, and in an OSC 8 hyperlink when the style has a
    /// link. An empty style or empty text is returned unchanged. Text that already contains resets
    /// (`ESC[0m`, e.g. from a nested `render` or `Paint`) keeps this style: the opening codes are re-emitted
    /// after each inner reset (except one at the very end of the text); the same goes for a link and an inner
    /// link close. This always writes the escape sequences; see `renderFor` to adapt to a terminal.
    let render (s: Style) (text: string) : string =
        let styled = renderCodes s text

        match linkOf s with
        | Some url -> wrapLink url styled
        | None -> styled

    /// Like `render`, but returns plain text when `enabled` is false (for piped output or NO_COLOR). A style
    /// with a link gives `text (url)`.
    let renderIf (enabled: bool) (s: Style) (text: string) : string =
        if enabled then
            render s text
        else
            match linkOf s with
            | Some url -> withUrl url text
            | None -> text

    /// Like `render`, but for a terminal at colour `level` and with or without `links` (OSC 8) support: the
    /// colours are downgraded (see `Color.downgrade`), and a link is written as OSC 8 when `links` is true,
    /// otherwise as `text (url)`. At `NoColour` there are no colour codes, only the link when `links` is true.
    let renderFor (level: ColourLevel) (links: bool) (s: Style) (text: string) : string =
        let paint (t: string) =
            match level with
            | NoColour -> t
            | _ ->
                renderCodes
                    { s with
                        Fg = s.Fg |> Option.bind (Color.downgrade level)
                        Bg = s.Bg |> Option.bind (Color.downgrade level) }
                    t

        match linkOf s with
        | None -> paint text
        | Some url -> if links then wrapLink url (paint text) else paint (withUrl url text)

    /// Like `render`, but first downgrades the colours to what a terminal at `level` can show (see
    /// `Color.downgrade`). At `NoColour` returns plain text, like `renderIf false`. Links are not written
    /// (the text is followed by ` (url)`); use `renderFor` for a terminal that supports them.
    let renderAt (level: ColourLevel) (s: Style) (text: string) : string = renderFor level false s text
