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
