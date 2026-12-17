namespace Flap.Console

/// Which terminal background a theme is designed for.
[<RequireQualifiedAccess>]
type Background =
    /// For a light background (dark text colours).
    | Light
    /// For a dark background (light text colours).
    | Dark
    /// Uses the terminal's own 16 colours, so it follows the user's palette: the `Default` theme.
    | Adaptive

/// The parts of console output that a theme styles.
[<RequireQualifiedAccess>]
type ThemeElement =
    /// Section headings, such as `Usage:` and `Options:`.
    | Header
    /// Things the user types as written: flags, commands, subcommands.
    | Literal
    /// Names for values the user supplies: `<FILE>`, `[OPTIONS]`.
    | Placeholder
    /// De-emphasised notes: defaults, environment variables, hints.
    | Muted
    /// Something to draw the eye to: a prompt's `?`, an answer, the selected row, a progress bar.
    | Accent
    /// Something worked: `✔`.
    | Success
    /// Something to be careful about.
    | Warning
    /// Something failed: `error:`, `✘`.
    | Failure
    /// Neutral information.
    | Info
    /// A suggestion: `tip:`.
    | Tip
    /// A hyperlink (see `Style.link`): used for `Terminal.link` and `[link=...]` markup when a theme is given.
    | Link

/// A set of styles, one per `ThemeElement`. Elements are base styles: callers may add attributes on top (for
/// example `error:` is the `Failure` style made bold). Build one with `Theme.create`, or copy a named theme with
/// `{ Theme.winter with ... }`.
type Theme =
    { /// The theme's name; `Theme.tryFind` matches it case-insensitively.
      Name: string
      /// The background the theme is designed for.
      Background: Background
      Header: Style
      Literal: Style
      Placeholder: Style
      Muted: Style
      Accent: Style
      Success: Style
      Warning: Style
      Failure: Style
      Info: Style
      Tip: Style
      /// How a hyperlink looks. Applied under any style given to the link, so `[bold link=...]` is bold too.
      Link: Style
      /// The theme to use on a terminal that only shows the 16 standard colours. Without one, colours are
      /// converted to the nearest of the 16 (see `Color.downgrade`), which can lose contrast.
      Basic: Theme option }

/// Themes: named sets of styles for the elements of console output. Pure.
///
/// The named themes use 24-bit colours chosen to reach a 4.5:1 contrast ratio (WCAG AA) against a typical
/// background of their `Background`. Each has an explicit 16-colour variant (`Basic`).
module Theme =

    let private sty (f: Style -> Style) : Style = f Style.empty

    let private hex (h: string) : Style -> Style =
        Style.fg (Color.tryHex h |> Option.defaultValue Black)

    /// A theme that styles nothing: what colour off looks like.
    let plain : Theme =
        { Name = "plain"
          Background = Background.Adaptive
          Header = Style.empty
          Literal = Style.empty
          Placeholder = Style.empty
          Muted = Style.empty
          Accent = Style.empty
          Success = Style.empty
          Warning = Style.empty
          Failure = Style.empty
          Info = Style.empty
          Tip = Style.empty
          Link = Style.empty
          Basic = None }

    /// The default theme: the 16 standard colours, so it follows the terminal's palette. This is how output
    /// looked before themes existed.
    let defaultTheme : Theme =
        { plain with
            Name = "default"
            Header = sty (Style.bold >> Style.underline)
            Literal = sty (Style.fg Green)
            Placeholder = sty (Style.fg Cyan)
            Muted = sty Style.dim
            Accent = sty (Style.fg Cyan)
            Success = sty (Style.fg Green)
            Warning = sty (Style.fg Yellow)
            Failure = sty (Style.fg Red)
            Info = sty (Style.fg Cyan)
            Tip = sty (Style.fg Green)
            Link = sty (Style.underline >> Style.fg Cyan) }

    // 16-colour variants: regular colours for light backgrounds, bright ones for dark. Elements stay distinct.
    let private basicLight : Theme =
        { plain with
            Name = "basic-light"
            Background = Background.Light
            Header = sty (Style.bold >> Style.underline)
            Literal = sty (Style.fg Blue)
            Placeholder = sty (Style.fg Magenta)
            Muted = sty (Style.fg BrightBlack)
            Accent = sty (Style.fg Cyan)
            Success = sty (Style.fg Green)
            Warning = sty (Style.fg Yellow)
            Failure = sty (Style.fg Red)
            Info = sty (Style.fg Blue)
            Tip = sty (Style.fg Green)
            Link = sty (Style.underline >> Style.fg Blue) }

    let private basicDark : Theme =
        { plain with
            Name = "basic-dark"
            Background = Background.Dark
            Header = sty (Style.bold >> Style.underline >> Style.fg BrightWhite)
            Literal = sty (Style.fg BrightBlue)
            Placeholder = sty (Style.fg BrightMagenta)
            Muted = sty (Style.fg BrightBlack)
            Accent = sty (Style.fg BrightCyan)
            Success = sty (Style.fg BrightGreen)
            Warning = sty (Style.fg BrightYellow)
            Failure = sty (Style.fg BrightRed)
            Info = sty (Style.fg BrightCyan)
            Tip = sty (Style.fg BrightGreen)
            Link = sty (Style.underline >> Style.fg BrightBlue) }

    // Colours in element order: header, literal, placeholder, muted, accent, success, warning, error, info, tip.
    // Links are underlined in the info colour.
    let private palette
        (name: string)
        (background: Background)
        (basic: Theme)
        (colours: string list)
        : Theme =
        match colours with
        | [ header; literal; placeholder; muted; accent; success; warning; error; info; tip ] ->
            { Name = name
              Background = background
              Header = sty (Style.bold >> Style.underline >> hex header)
              Literal = sty (hex literal)
              Placeholder = sty (hex placeholder)
              Muted = sty (hex muted)
              Accent = sty (hex accent)
              Success = sty (hex success)
              Warning = sty (hex warning)
              Failure = sty (hex error)
              Info = sty (hex info)
              Tip = sty (hex tip)
              Link = sty (Style.underline >> hex info)
              Basic = Some basic }
        | _ -> plain

    /// Dark, neon blues and violets on a deep navy background. Inspired by Tokyo Night.
    let cyberpunk : Theme =
        palette "cyberpunk" Background.Dark basicDark
            [ "C0CAF5"; "7AA2F7"; "BB9AF7"; "8F9BC7"; "7DCFFF"; "9ECE6A"; "E0AF68"; "F7768E"; "2AC3DE"; "73DACA" ]

    /// Dark, cool frost blues and soft aurora accents. Inspired by Nord.
    let winter : Theme =
        palette "winter" Background.Dark basicDark
            [ "ECEFF4"; "88C0D0"; "8FB4DA"; "9DA9BD"; "BE9DB8"; "A3BE8C"; "EBCB8B"; "E08A93"; "8FBCBB"; "A3D3C2" ]

    /// Dark, vivid pink, purple and green on slate. Inspired by Dracula.
    let vampire : Theme =
        palette "vampire" Background.Dark basicDark
            [ "F8F8F2"; "FF79C6"; "8BE9FD"; "A3A8C0"; "BD93F9"; "50FA7B"; "F1FA8C"; "FF6E6E"; "8BE9FD"; "FFB86C" ]

    /// Light, warm browns and creams. Inspired by Catppuccin Latte.
    let coffee : Theme =
        palette "coffee" Background.Light basicLight
            [ "4C3A2E"; "7F4A1D"; "4C4F9A"; "6C5F55"; "8A3FA0"; "2F7A2A"; "8A5A00"; "B3261E"; "1F6C8F"; "0F766E" ]

    /// Light, muted teals and blues on warm paper. Inspired by Solarized Light.
    let sand : Theme =
        palette "sand" Background.Light basicLight
            [ "3B4A4F"; "2B6F77"; "2B6AA3"; "55686E"; "8A3B8F"; "56740A"; "8A5A00"; "B02A24"; "2B6AA3"; "2F7A5E" ]

    /// Light, earthy olive, ochre and brick. Inspired by Gruvbox Light.
    let harvest : Theme =
        palette "harvest" Background.Light basicLight
            [ "3C3836"; "6B6608"; "0B6378"; "665C54"; "8F3F71"; "5E6B0B"; "8A5A00"; "9D0006"; "0B6378"; "3A6F50" ]

    /// Light, blue and white with orange accents. The header is a mid-tone orange, not near-black, so it stays
    /// readable when the theme is chosen on a dark terminal.
    let smiley : Theme =
        palette "smiley" Background.Light basicLight
            [ "B05000"; "006BB0"; "B84E00"; "5F6975"; "9E4300"; "007A3D"; "9A5B00"; "D90000"; "006BB0"; "0B6378" ]

    /// Every named theme: `default` first, then the dark ones, then the light ones.
    let all : Theme list =
        [ defaultTheme; cyberpunk; winter; vampire; coffee; sand; harvest; smiley ]

    /// The names of the named themes, in the order of `all`.
    let names : string list = all |> List.map (fun t -> t.Name)

    /// Find a named theme by name, ignoring case.
    let tryFind (name: string) : Theme option =
        let n = name.Trim().ToLowerInvariant()
        all |> List.tryFind (fun t -> t.Name = n)

    /// Every element, in the order of the `ThemeElement` type.
    let elements : ThemeElement list =
        [ ThemeElement.Header
          ThemeElement.Literal
          ThemeElement.Placeholder
          ThemeElement.Muted
          ThemeElement.Accent
          ThemeElement.Success
          ThemeElement.Warning
          ThemeElement.Failure
          ThemeElement.Info
          ThemeElement.Tip
          ThemeElement.Link ]

    /// The style a theme gives an element.
    let styleOf (element: ThemeElement) (theme: Theme) : Style =
        match element with
        | ThemeElement.Header -> theme.Header
        | ThemeElement.Literal -> theme.Literal
        | ThemeElement.Placeholder -> theme.Placeholder
        | ThemeElement.Muted -> theme.Muted
        | ThemeElement.Accent -> theme.Accent
        | ThemeElement.Success -> theme.Success
        | ThemeElement.Warning -> theme.Warning
        | ThemeElement.Failure -> theme.Failure
        | ThemeElement.Info -> theme.Info
        | ThemeElement.Tip -> theme.Tip
        | ThemeElement.Link -> theme.Link

    /// A theme named `name` that styles nothing, to build up with the `with...` functions.
    let create (name: string) (background: Background) : Theme =
        { plain with Name = name; Background = background }

    /// Rename a theme, for example after overriding some elements of a named one.
    let rename (name: string) (theme: Theme) : Theme = { theme with Name = name }

    /// Set the style of one element.
    let withStyle (element: ThemeElement) (style: Style) (theme: Theme) : Theme =
        match element with
        | ThemeElement.Header -> { theme with Header = style }
        | ThemeElement.Literal -> { theme with Literal = style }
        | ThemeElement.Placeholder -> { theme with Placeholder = style }
        | ThemeElement.Muted -> { theme with Muted = style }
        | ThemeElement.Accent -> { theme with Accent = style }
        | ThemeElement.Success -> { theme with Success = style }
        | ThemeElement.Warning -> { theme with Warning = style }
        | ThemeElement.Failure -> { theme with Failure = style }
        | ThemeElement.Info -> { theme with Info = style }
        | ThemeElement.Tip -> { theme with Tip = style }
        | ThemeElement.Link -> { theme with Link = style }

    /// Set the theme to use on a 16-colour terminal.
    let withBasic (basic: Theme) (theme: Theme) : Theme = { theme with Basic = Some basic }

    let private mapColours (level: ColourLevel) (s: Style) : Style =
        { s with
            Fg = s.Fg |> Option.bind (Color.downgrade level)
            Bg = s.Bg |> Option.bind (Color.downgrade level) }

    /// The theme as a terminal at `level` shows it: at `NoColour` it is `plain`; at `Colour16` it is the
    /// theme's `Basic` variant when it has one; colours are converted to what the level can show. `Rgb`
    /// colours stay as they are at `TrueColour`. Attributes such as bold are kept at every level but `NoColour`.
    let downgrade (level: ColourLevel) (theme: Theme) : Theme =
        match level with
        | NoColour -> { plain with Name = theme.Name; Background = theme.Background }
        | TrueColour -> theme
        | _ ->
            let source =
                match level, theme.Basic with
                | Colour16, Some basic -> { basic with Name = theme.Name; Background = theme.Background }
                | _ -> theme

            { source with
                Header = mapColours level source.Header
                Literal = mapColours level source.Literal
                Placeholder = mapColours level source.Placeholder
                Muted = mapColours level source.Muted
                Accent = mapColours level source.Accent
                Success = mapColours level source.Success
                Warning = mapColours level source.Warning
                Failure = mapColours level source.Failure
                Info = mapColours level source.Info
                Tip = mapColours level source.Tip
                Link = mapColours level source.Link
                Basic = None }

    /// Render `text` in an element's style at `level`: the theme is downgraded to `level` first, so the text
    /// is plain at `NoColour`. Pass the result of `downgrade` and `Style.renderAt` yourself to render many
    /// pieces cheaply.
    let paint (level: ColourLevel) (theme: Theme) (element: ThemeElement) (text: string) : string =
        Style.renderAt level (styleOf element (downgrade level theme)) text
