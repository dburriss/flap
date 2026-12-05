namespace Flap.Console

/// Pure colour-capability detection; callers supply the inputs.
module Capability =

    /// Whether to emit colour. False when output is not a terminal, when `NO_COLOR` is set to a
    /// non-empty value (https://no-color.org), or when `TERM` is `dumb`.
    let supportsColour (isTty: bool) (noColor: string option) (term: string option) : bool =
        let noColorSet =
            match noColor with
            | Some v -> v <> ""
            | None -> false

        let dumb =
            match term with
            | Some "dumb" -> true
            | _ -> false

        isTty && not noColorSet && not dumb

    /// Whether to animate (redraw a line in place). False when output is not a terminal or `TERM` is
    /// `dumb`. Unlike colour, `NO_COLOR` does not affect it.
    let supportsAnimation (isTty: bool) (term: string option) : bool =
        let dumb =
            match term with
            | Some "dumb" -> true
            | _ -> false

        isTty && not dumb

    let private lower (v: string option) =
        match v with
        | Some x -> x.ToLowerInvariant()
        | None -> ""

    // The best level the environment advertises, assuming colour is wanted. Defaults to 16 colours.
    let private detectLevel (env: string -> string option) : ColourLevel =
        let colorterm = lower (env "COLORTERM")
        let term = lower (env "TERM")
        let termProgram = lower (env "TERM_PROGRAM")

        if colorterm = "truecolor" || colorterm = "24bit" then TrueColour
        elif (env "WT_SESSION").IsSome then TrueColour
        elif term.EndsWith("-direct", System.StringComparison.Ordinal) || term.Contains "truecolor" || term.Contains "24bit" then TrueColour
        elif (env "GITHUB_ACTIONS").IsSome then TrueColour
        elif lower (env "ConEmuANSI") = "on" then TrueColour
        elif termProgram = "iterm.app" || termProgram = "vscode" || termProgram = "wezterm" || termProgram = "hyper" then TrueColour
        elif term.Contains "256color" || termProgram = "apple_terminal" then Colour256
        else Colour16

    /// How many colours to emit, from the environment (`env` looks up a variable) and whether output is a
    /// terminal. In order of precedence:
    /// 1. `NO_COLOR` set to a non-empty value: `NoColour`.
    /// 2. `FORCE_COLOR`: `0`/`false` is `NoColour`; `1`, `2`, `3` force 16, 256 or true colour; empty, `true` or
    ///    anything else forces colour at the detected level (at least 16).
    /// 3. `CLICOLOR_FORCE` set to a value other than empty or `0`: forces colour at the detected level.
    /// 4. `CLICOLOR=0`: `NoColour`.
    /// 5. Not a terminal, or `TERM=dumb`: `NoColour`.
    /// 6. Otherwise the detected level: true colour for `COLORTERM=truecolor|24bit`, `WT_SESSION`,
    ///    `TERM=*-direct`, `GITHUB_ACTIONS`, `ConEmuANSI=ON` and some `TERM_PROGRAM`s; 256 for `TERM=*256color`
    ///    and Apple Terminal; 16 otherwise.
    let colourLevel (env: string -> string option) (isTty: bool) : ColourLevel =
        let nonEmpty name =
            match env name with
            | Some v when v <> "" -> Some v
            | _ -> None

        let dumb = lower (env "TERM") = "dumb"

        match nonEmpty "NO_COLOR" with
        | Some _ -> NoColour
        | None ->
            let force =
                match env "FORCE_COLOR" with
                | Some v ->
                    match v.Trim().ToLowerInvariant() with
                    | "0"
                    | "false" -> Some NoColour
                    | "1" -> Some Colour16
                    | "2" -> Some Colour256
                    | "3" -> Some TrueColour
                    | _ -> Some(detectLevel env)
                | None ->
                    match nonEmpty "CLICOLOR_FORCE" with
                    | Some v when v <> "0" -> Some(detectLevel env)
                    | _ -> None

            match force with
            | Some level -> level
            | None ->
                if nonEmpty "CLICOLOR" = Some "0" || not isTty || dumb then
                    NoColour
                else
                    detectLevel env

    // Reads the leading digits of a string, e.g. "3" from "3.4.19" or "5001" from "5001".
    let private leadingInt (s: string) : int option =
        let digits = s.Trim() |> Seq.takeWhile System.Char.IsDigit |> Seq.toArray

        if digits.Length = 0 || digits.Length > 9 then
            None
        else
            Some(System.String(digits) |> int)

    // iTerm2 has had hyperlinks since 3.1. An unknown or missing version is assumed to be recent.
    let private itermLinks (env: string -> string option) : bool =
        match env "TERM_PROGRAM_VERSION" with
        | Some v ->
            match v.Split('.') |> Array.toList with
            | major :: rest ->
                match leadingInt major with
                | Some m when m < 3 -> false
                | Some 3 ->
                    match rest with
                    | minor :: _ ->
                        match leadingInt minor with
                        | Some mi -> mi >= 1
                        | None -> true
                    | [] -> true
                | _ -> true
            | [] -> true
        | None -> true

    /// Whether to write hyperlinks (OSC 8) rather than `text (url)`. In order of precedence:
    /// 1. `FORCE_HYPERLINK`: `0` or `false` is off; any other non-empty value is on, even for a pipe or with
    ///    colour off.
    /// 2. Output is not a terminal, colour is off (`NoColour`), or `TERM` is `dumb` or `linux`: off.
    /// 3. `TERM_PROGRAM` `WezTerm`, `vscode`, `ghostty`, or `iTerm.app` from 3.1: on. `Apple_Terminal`,
    ///    `tmux`, or `TERM` starting with `screen` or `tmux`: off.
    /// 4. `WT_SESSION` (Windows Terminal), `KITTY_WINDOW_ID`, `KONSOLE_VERSION`, or `TERM` of `xterm-kitty`,
    ///    `xterm-ghostty`, `alacritty` or `foot*`: on.
    /// 5. `VTE_VERSION` of 5001 or more (GNOME Terminal and others; 5000 had a bug): on.
    /// 6. Anything else: off.
    let supportsLinks (env: string -> string option) (isTty: bool) (level: ColourLevel) : bool =
        let forced =
            match env "FORCE_HYPERLINK" with
            | Some v ->
                match v.Trim().ToLowerInvariant() with
                | "" -> None
                | "0"
                | "false" -> Some false
                | _ -> Some true
            | None -> None

        match forced with
        | Some f -> f
        | None ->
            let term = lower (env "TERM")
            let termProgram = lower (env "TERM_PROGRAM")
            let startsWith (p: string) (s: string) = s.StartsWith(p, System.StringComparison.Ordinal)

            if not isTty || level = NoColour || term = "dumb" || term = "linux" then
                false
            elif termProgram = "wezterm" || termProgram = "vscode" || termProgram = "ghostty" then
                true
            elif termProgram = "iterm.app" then
                itermLinks env
            elif termProgram = "apple_terminal" || termProgram = "tmux" || startsWith "screen" term || startsWith "tmux" term then
                false
            elif (env "WT_SESSION").IsSome || (env "KITTY_WINDOW_ID").IsSome || (env "KONSOLE_VERSION").IsSome then
                true
            elif term = "xterm-kitty" || term = "xterm-ghostty" || term = "alacritty" || startsWith "foot" term then
                true
            else
                match env "VTE_VERSION" |> Option.bind leadingInt with
                | Some v -> v >= 5001
                | None -> false
