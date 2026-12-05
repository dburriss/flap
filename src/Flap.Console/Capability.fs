namespace Flap.Console

/// Which characters to draw with: Unicode symbols, or ASCII only for terminals and logs that cannot show
/// them (the Linux console, a legacy Windows console, a non-UTF-8 locale). Chosen by
/// `Capability.glyphSet`, or set on a terminal with `Terminal.withGlyphs`.
[<RequireQualifiedAccess>]
type GlyphSet =
    | Unicode
    | Ascii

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
    /// 3. Inside a terminal multiplexer (`ZELLIJ`, `TMUX` or `STY` is set): off. The multiplexer sits between
    ///    the program and the terminal and may drop the sequence, and it leaves `TERM_PROGRAM` of the outer
    ///    terminal in place, so the checks below would wrongly say yes. `FORCE_HYPERLINK=1` overrides this.
    /// 4. `TERM_PROGRAM` `WezTerm`, `vscode`, `ghostty`, or `iTerm.app` from 3.1: on. `Apple_Terminal`,
    ///    `tmux`, or `TERM` starting with `screen` or `tmux`: off.
    /// 5. `WT_SESSION` (Windows Terminal), `KITTY_WINDOW_ID`, `KONSOLE_VERSION`, or `TERM` of `xterm-kitty`,
    ///    `xterm-ghostty`, `alacritty` or `foot*`: on.
    /// 6. `VTE_VERSION` of 5001 or more (GNOME Terminal and others; 5000 had a bug): on.
    /// 7. Anything else: off.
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
            elif (env "ZELLIJ").IsSome || (env "TMUX").IsSome || (env "STY").IsSome then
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

    // The charset part of a locale name: `UTF-8` in `en_US.UTF-8@euro`. None when the name has no charset.
    let private charsetOf (locale: string) : string option =
        match locale.IndexOf '.' with
        | -1 -> None
        | i ->
            let rest = locale.Substring(i + 1)
            let cs = (match rest.IndexOf '@' with | -1 -> rest | k -> rest.Substring(0, k)).Trim().ToLowerInvariant()
            if cs = "" then None else Some cs

    let private isUtf8 (charset: string) = charset = "utf-8" || charset = "utf8"

    // The first of LC_ALL, LC_CTYPE and LANG that is set and not empty.
    let private locale (env: string -> string option) : string option =
        [ "LC_ALL"; "LC_CTYPE"; "LANG" ]
        |> List.tryPick (fun n ->
            match env n with
            | Some v when v.Trim() <> "" -> Some(v.Trim())
            | _ -> None)

    // A Windows terminal that draws Unicode: Windows Terminal, an editor's terminal, ConEmu, a terminal
    // emulator that sets TERM. The legacy console host sets none of these.
    let private modernWindows (env: string -> string option) : bool =
        (env "WT_SESSION").IsSome
        || (env "TERM_PROGRAM").IsSome
        || (env "ConEmuTask").IsSome
        || (env "TERMINUS_SUBLIME").IsSome
        || (match lower (env "TERM") with
            | t -> t.StartsWith("xterm", System.StringComparison.Ordinal) || t = "alacritty" || t.StartsWith("rxvt", System.StringComparison.Ordinal))

    /// Which glyphs to draw with, from the environment (`env` looks up a variable) and whether the platform
    /// is Windows. It does not look at whether output is a terminal, so redirected output keeps its symbols.
    /// In order:
    /// 1. `TERM` is `linux` (the Linux console) or `dumb`: ASCII.
    /// 2. On Windows: Unicode for Windows Terminal (`WT_SESSION`), a `TERM_PROGRAM`, ConEmu, Terminus or a
    ///    `TERM` of `xterm*`, `alacritty` or `rxvt*`; otherwise (the legacy console) ASCII.
    /// 3. The locale, the first of `LC_ALL`, `LC_CTYPE` and `LANG` that is set: a UTF-8 charset is Unicode, any
    ///    other charset (`en_US.ISO-8859-1`, `ANSI_X3.4-1968`) is ASCII. `C`, `POSIX`, a name with no charset
    ///    and no locale at all are Unicode, so a container with `LANG=C` still shows its symbols.
    let glyphSet (env: string -> string option) (isWindows: bool) : GlyphSet =
        let term = lower (env "TERM")

        if term = "linux" || term = "dumb" then
            GlyphSet.Ascii
        elif isWindows then
            if modernWindows env then GlyphSet.Unicode else GlyphSet.Ascii
        else
            match locale env with
            | None -> GlyphSet.Unicode
            | Some l ->
                let lowerL = l.ToLowerInvariant()

                if lowerL.Contains "ansi_x3.4" then
                    GlyphSet.Ascii
                else
                    match charsetOf l with
                    | Some cs when not (isUtf8 cs) -> GlyphSet.Ascii
                    | _ -> GlyphSet.Unicode
