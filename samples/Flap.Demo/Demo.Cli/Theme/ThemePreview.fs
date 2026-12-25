namespace Demo.Cli

open Flap.Console

/// What a theme looks like, drawn with it: pure, so the same lines are shown under a prompt, by `theme preview`
/// and in the tests.
module ThemePreview =

    let private sampleJson = """{"name": "flap", "themed": true, "count": 3, "next": null}"""

    let private backgroundOf (theme: Theme) =
        match theme.Background with
        | Background.Light -> "light background"
        | Background.Dark -> "dark background"
        | Background.Adaptive -> "the terminal's own colours"

    /// A few lines in `theme` at `level`: a usage line, outcomes, a tip and highlighted JSON.
    let lines (theme: Theme) (level: ColourLevel) (glyphs: GlyphSet) : string list =
        let p element text = Theme.paint level theme element text
        let glyph symbol = Symbols.glyph glyphs symbol
        [ p ThemeElement.Header theme.Name + " " + p ThemeElement.Muted ("(" + backgroundOf theme + ")")
          "  " + p ThemeElement.Header "Usage:" + " " + p ThemeElement.Literal "flap-demo view" + " " + p ThemeElement.Placeholder "[OPTIONS] <FILE>"
          "  "
          + p ThemeElement.Success (glyph Symbol.Success + " installed")
          + "  "
          + p ThemeElement.Failure (glyph Symbol.Failure + " failed")
          + "  "
          + p ThemeElement.Warning "careful"
          + "  "
          + p ThemeElement.Info "info"
          + "  "
          + p ThemeElement.Accent "accent"
          "  " + p ThemeElement.Tip "tip:" + " " + p ThemeElement.Muted "a muted note"
          "  " + JsonHighlight.renderThemed theme level sampleJson ]

    /// One row per theme for `theme list`: a mark for the chosen one, the name, and swatches of its colours
    /// (left out when there is no colour to show).
    let row (current: string) (level: ColourLevel) (theme: Theme) : string =
        let mark = if theme.Name = current then "* " else "  "
        let name = theme.Name.PadRight 10
        let swatches =
            if level = NoColour then
                ""
            else
                [ ThemeElement.Accent; ThemeElement.Success; ThemeElement.Warning; ThemeElement.Failure; ThemeElement.Info; ThemeElement.Muted ]
                |> List.map (fun e -> Theme.paint level theme e "■")
                |> String.concat " "
        (mark + name + " " + swatches).TrimEnd()

    /// The theme picker: `Ask.Select` with the preview of the theme under the cursor drawn below the list, so
    /// moving the cursor shows each theme in turn. Starts on `current`.
    let picker (current: string) : PromptMachine<Ask.Select.State, Theme> =
        let cfg =
            Ask.Select.config "Choose a theme" (fun (t: Theme) -> t.Name) Theme.all
            |> Ask.Select.withDefault (Theme.all |> List.tryFindIndex (fun t -> t.Name = current) |> Option.defaultValue 0)
            |> Ask.Select.withPageSize Theme.all.Length
        let m = Ask.Select.machine cfg
        { m with
            View =
                fun look width height state ->
                    let preview =
                        match List.tryItem state.Cursor cfg.Items with
                        | Some t -> "" :: lines t look.Level look.Glyphs
                        | None -> []
                    m.View look width height state @ preview }

    /// The themes to compare: `Ask.MultiSelect` with the theme under the cursor previewed below the list. The
    /// chosen theme starts selected, so without a terminal the answer is just that one.
    let chooser (current: string) : PromptMachine<Ask.MultiSelect.State, Theme list> =
        let cfg =
            Ask.MultiSelect.config "Themes to compare" (fun (t: Theme) -> t.Name) Theme.all
            |> Ask.MultiSelect.withSelected (fun t -> t.Name = current)
            |> Ask.MultiSelect.withPageSize Theme.all.Length
        let m = Ask.MultiSelect.machine cfg
        { m with
            View =
                fun look width height state ->
                    let preview =
                        match List.tryItem state.Cursor cfg.Items with
                        | Some t -> "" :: lines t look.Level look.Glyphs
                        | None -> []
                    m.View look width height state @ preview }
