namespace Flap.Console

/// Everything the effectful layer needs from a terminal. A plain record of functions, so it can be faked
/// in tests or implemented for another platform (it compiles under Fable). On .NET, `Terminal.stderr`
/// builds the real one for status output (spinners, progress, prompts) and `Terminal.system` the real one
/// on stdout for data.
type Terminal =
    {
        /// Write text exactly as given (no newline is added).
        Write: string -> unit
        /// The current width in columns.
        Width: unit -> int
        /// Whether output is an interactive terminal that can redraw a line. False for pipes, redirects
        /// and `TERM=dumb`; the driver then prints static lines instead of animating.
        IsTty: bool
        /// Whether to emit colour. True when `ColourLevel` is not `NoColour`.
        SupportsColour: bool
        /// How many colours the terminal can show (see `Capability.colourLevel`). `Terminal.print` downgrades
        /// colours to this level.
        ColourLevel: ColourLevel
        /// Whether to write hyperlinks (OSC 8) rather than `text (url)` (see `Capability.supportsLinks`).
        /// `Terminal.print` and `Terminal.link` follow it; see `Terminal.withLinks`.
        Links: bool
        /// Which characters to draw with (see `Capability.glyphSet`): spinners, outcomes (`✔`, `✘`) and
        /// prompts follow it. See `Terminal.withGlyphs` and `Terminal.symbol`.
        Glyphs: GlyphSet
        /// The theme for the styled output drawn to this terminal: spinner and progress outcomes (`✔`, `✘`)
        /// and prompts. `Theme.defaultTheme` by default; see `Terminal.withTheme`.
        Theme: Theme
    }

/// Writing styled text to a `Terminal`, plus (on .NET only) the functions that read the real console and
/// environment.
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Terminal =

    /// The terminal with another theme, for example `Terminal.stderr () |> Terminal.withTheme Theme.winter`.
    let withTheme (theme: Theme) (term: Terminal) : Terminal = { term with Theme = theme }

    /// The terminal with hyperlinks forced on or off, whatever was detected: for a `--hyperlinks` option, or a
    /// terminal the detection does not know.
    let withLinks (links: bool) (term: Terminal) : Terminal = { term with Links = links }

    /// The terminal with Unicode or ASCII glyphs forced, whatever was detected: for an `--ascii` option, or a
    /// terminal the detection does not know.
    let withGlyphs (glyphs: GlyphSet) (term: Terminal) : Terminal = { term with Glyphs = glyphs }

    /// A symbol in the terminal's glyph set, styled by its theme (see `Symbols.paint`): plain without colour.
    let symbol (term: Terminal) (symbol: Symbol) : string =
        Symbols.paint term.ColourLevel term.Theme term.Glyphs symbol

    /// Write `text` in `style` with no newline, downgraded to the terminal's `ColourLevel`. Plain text (no
    /// escape codes) when the terminal does not support colour, so callers need no `renderIf`. A style with a
    /// link (`Style.link`) is written as a hyperlink when `Links` is true, otherwise as `text (url)`. Pure
    /// apart from calling `term.Write`; compiles under Fable.
    let print (term: Terminal) (style: Style) (text: string) : unit =
        term.Write(Style.renderFor term.ColourLevel term.Links style text)

    /// Like `print`, followed by a newline.
    let println (term: Terminal) (style: Style) (text: string) : unit =
        term.Write(Style.renderFor term.ColourLevel term.Links style text + "\n")

    /// A hyperlink to `url` showing `text`, styled by the terminal's theme (`ThemeElement.Link`), as a string:
    /// OSC 8 when `Links` is true, otherwise `text (url)` (just `text` when it is the URL). A URL with a control
    /// character is rejected and the text is returned plain (see `Link.tryUrl`); control characters in the text
    /// are removed.
    let link (term: Terminal) (url: string) (text: string) : string =
        let style =
            Theme.styleOf ThemeElement.Link (Theme.downgrade term.ColourLevel term.Theme)
            |> Style.link url

        Style.renderFor term.ColourLevel term.Links style (Link.sanitiseText text)

    /// Write a hyperlink (see `link`) followed by a newline.
    let printLink (term: Terminal) (url: string) (text: string) : unit = term.Write(link term url text + "\n")

    /// The options to render markup for this terminal: its colour level, whether it supports hyperlinks, its
    /// glyphs, and its theme for links and icons.
    let markupOptions (term: Terminal) : MarkupOptions =
        MarkupOptions.create term.ColourLevel
        |> MarkupOptions.withLinks term.Links
        |> MarkupOptions.withGlyphs term.Glyphs
        |> MarkupOptions.withTheme term.Theme

    /// Render markup for this terminal (see `Markup.renderWith`), for passing to anything that takes a plain
    /// string: a spinner message, a progress label or a table cell. Colours are downgraded to its `ColourLevel`,
    /// `[link=...]` is a hyperlink when `Links` is true (otherwise `text (url)`), and `[icon=...]` uses its
    /// `Glyphs` and theme. The width of the result ignores the styling and the link sequences.
    let markup (term: Terminal) (input: string) : string = Markup.renderWith (markupOptions term) input

    /// Write markup (see `Markup`) with no newline, rendered for the terminal like `markup`: tags are dropped
    /// when colour is off. Lenient: invalid markup is written as literal text. Escape untrusted text with
    /// `Markup.escape` first, and build links from untrusted URLs with `Markup.link`.
    let printMarkup (term: Terminal) (markup: string) : unit =
        term.Write(Markup.renderWith (markupOptions term) markup)

    /// Like `printMarkup`, followed by a newline.
    let printlnMarkup (term: Terminal) (markup: string) : unit =
        term.Write(Markup.renderWith (markupOptions term) markup + "\n")

#if !FABLE_COMPILER
    let private env (name: string) =
        match System.Environment.GetEnvironmentVariable name with
        | null -> None
        | v -> Some v

    /// Whether stdin is a terminal (not redirected). False when input is piped or read from a file, so
    /// prompts know not to wait for a person.
    let isInputTty () : bool = not System.Console.IsInputRedirected

    /// Whether stdout is a terminal (not redirected).
    let isOutputTty () : bool = not System.Console.IsOutputRedirected

    /// Whether stderr is a terminal (not redirected).
    let isErrorTty () : bool = not System.Console.IsErrorRedirected

    /// How many colours stdout supports, from `Console.IsOutputRedirected` and the environment
    /// (see `Capability.colourLevel`).
    let colourLevel () : ColourLevel = Capability.colourLevel env (isOutputTty ())

    /// Whether stdout supports colour (`colourLevel () <> NoColour`).
    let supportsColour () : bool = colourLevel () <> NoColour

    let private consoleWidth () : int =
        try
            let w = System.Console.WindowWidth
            if w > 0 then w else 80
        with _ ->
            80

    let private isWindows =
        System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform System.Runtime.InteropServices.OSPlatform.Windows

    // The writer is looked up on every write, so `Console.SetOut`/`SetError` still take effect.
    let private make (writer: unit -> System.IO.TextWriter) (tty: bool) : Terminal =
        let level = Capability.colourLevel env tty
        // for a terminal set up for East Asian text (see `Width.ambiguousWide`)
        if env "FLAP_AMBIGUOUS_WIDE" = Some "1" then Width.ambiguousWide <- true

        { Write =
            fun s ->
                let w = writer ()
                w.Write s
                w.Flush()
          Width = consoleWidth
          IsTty = Capability.supportsAnimation tty (env "TERM")
          SupportsColour = level <> NoColour
          ColourLevel = level
          Links = Capability.supportsLinks env tty level
          Glyphs = Capability.glyphSet env isWindows
          Theme = Theme.defaultTheme }

    /// The real terminal on stdout, for data such as tables. `IsTty` is true only when stdout is a terminal
    /// and `TERM` is not `dumb` (see `Capability.supportsAnimation`); `SupportsColour` also honours `NO_COLOR`.
    /// For spinners and progress use `stderr` instead, so they stay out of piped output.
    let system () : Terminal =
        make (fun () -> System.Console.Out) (isOutputTty ())

    /// The real terminal on stderr, for status output: spinners, progress bars and prompts. With stdout
    /// piped (`tool | jq`) they still animate on the terminal and the data stays clean. `IsTty` and
    /// `SupportsColour` are decided from stderr, the same way as `system` does for stdout.
    let stderr () : Terminal =
        make (fun () -> System.Console.Error) (isErrorTty ())
#endif
