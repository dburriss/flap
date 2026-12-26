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
        /// The current height in rows. `Terminal.system` and `stderr` fall back to 24 when it cannot be read
        /// (output redirected, no console), as `Width` falls back to 80.
        Height: unit -> int
        /// Subscribe to size changes: the handler gets the new `(width, height)` whenever either changes, and
        /// the function returned unsubscribes. The handler may run on another thread. A terminal that cannot
        /// tell (Fable, a fake) can use `Terminal.noResize`; `Terminal.resizable` makes one you drive by hand.
        /// On .NET: `SIGWINCH` through `PosixSignalRegistration` on net10.0 for Unix, otherwise polling every
        /// 250 ms; netstandard2.1 polls.
        OnResize: (int * int -> unit) -> (unit -> unit)
        /// Whether output is an interactive terminal that can redraw a line. False for pipes, redirects
        /// and `TERM=dumb`; the driver then prints static lines instead of animating.
        IsTty: bool
        /// Whether to emit colour. True when `ColourLevel` is not `NoColour`; see `Terminal.withColour`.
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

    /// A subscription for a terminal that never reports a resize: the handler is never called.
    let noResize (_handler: int * int -> unit) : unit -> unit = fun () -> ()

    /// The terminal's `(width, height)`.
    let size (term: Terminal) : int * int = term.Width(), term.Height()

    /// The terminal with a fixed size and no resize notifications, whatever it reported: for a `--width`
    /// option, tests, or documentation output.
    let withSize (width: int) (height: int) (term: Terminal) : Terminal =
        { term with
            Width = fun () -> width
            Height = fun () -> height
            OnResize = noResize }

    /// A terminal whose size you change by hand, and the function that changes it: `let term, resize =
    /// Terminal.resizable 80 24 baseTerm` then `resize 100 30` updates `Width` and `Height` and calls every
    /// subscribed `OnResize` handler (on the calling thread). For tests, and for platforms that learn about
    /// a resize some other way (a Fable app on a JS runtime can call it from its own `resize` event).
    let resizable (width: int) (height: int) (term: Terminal) : Terminal * (int -> int -> unit) =
        let current = ref (width, height)
        let handlers = ResizeArray<int * (int * int -> unit)>()
        let nextId = ref 0

        let subscribe (handler: int * int -> unit) : unit -> unit =
            let id = nextId.Value
            nextId.Value <- id + 1
            lock handlers (fun () -> handlers.Add((id, handler)))
            fun () -> lock handlers (fun () -> handlers.RemoveAll(fun (i, _) -> i = id) |> ignore)

        let resize (w: int) (h: int) =
            current.Value <- (w, h)
            let hs = lock handlers (fun () -> handlers |> Seq.map snd |> List.ofSeq)

            for handler in hs do
                handler (w, h)

        { term with
            Width = fun () -> fst current.Value
            Height = fun () -> snd current.Value
            OnResize = subscribe },
        resize

    /// The terminal with another theme, for example `Terminal.stderr () |> Terminal.withTheme Theme.winter`.
    let withTheme (theme: Theme) (term: Terminal) : Terminal = { term with Theme = theme }

    /// The terminal with another colour level, whatever was detected: `Terminal.withColour NoColour` for a
    /// `--no-color` option (detection only reads the environment, so `Terminal.stderr ()` still colours a
    /// spinner or prompt without it), or a level to force on. It sets `SupportsColour` with `ColourLevel`, so
    /// the two stay in step. A level above what the terminal can show is not checked.
    let withColour (level: ColourLevel) (term: Terminal) : Terminal =
        { term with
            ColourLevel = level
            SupportsColour = level <> NoColour }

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

    let private consoleHeight () : int =
        try
            let h = System.Console.WindowHeight
            if h > 0 then h else 24
        with _ ->
            24

    // Runs `action` `delayMs` after the last call of the returned `poke`, so a burst of pokes (a window being
    // dragged) runs it once, when they stop. `schedule ms f` runs `f` after `ms` and returns the function that
    // cancels it; a callback that fires anyway after a newer poke, or after `stop`, does nothing.
    let internal settleWith
        (schedule: int -> (unit -> unit) -> (unit -> unit))
        (delayMs: int)
        (action: unit -> unit)
        : (unit -> unit) * (unit -> unit) =
        let sync = obj ()
        let generation = ref 0
        let cancel = ref ignore
        let stopped = ref false

        let poke () =
            lock sync (fun () ->
                if not stopped.Value then
                    cancel.Value ()
                    generation.Value <- generation.Value + 1
                    let mine = generation.Value
                    cancel.Value <-
                        schedule delayMs (fun () ->
                            if lock sync (fun () -> mine = generation.Value && not stopped.Value) then action ()))

        let stop () =
            lock sync (fun () ->
                stopped.Value <- true
                cancel.Value ())

        poke, stop

    // `settleWith` on a `System.Threading.Timer`.
    let private timerSchedule (ms: int) (f: unit -> unit) : unit -> unit =
        let timer = new System.Threading.Timer((fun _ -> f ()), null, ms, System.Threading.Timeout.Infinite)
        fun () -> timer.Dispose()

    /// How long the console's size must stay put after a `SIGWINCH` before `watchResize` reports it.
    let private resizeSettleMs = 100

    /// Calls `handler` with the new `(width, height)` when the console is resized, and returns the function that
    /// stops it. `SIGWINCH` where .NET can register for it (net10.0 on Unix), reported once the signals have
    /// stopped for 100 ms: dragging a window's edge sends a burst of them, and the size read on the first may
    /// not be the new one yet. Otherwise a 250 ms poll.
    let watchResize (handler: int * int -> unit) : unit -> unit =
        let last = ref (consoleWidth (), consoleHeight ())

        let check () =
            let now = consoleWidth (), consoleHeight ()

            let changed =
                lock last (fun () ->
                    if now <> last.Value then
                        last.Value <- now
                        true
                    else
                        false)

            if changed then handler now

        let poll () =
            let timer = new System.Threading.Timer((fun _ -> check ()), null, 250, 250)
            fun () -> timer.Dispose()
#if NET6_0_OR_GREATER
        try
            let poke, stopSettling = settleWith timerSchedule resizeSettleMs check

            let registration =
                System.Runtime.InteropServices.PosixSignalRegistration.Create(
                    System.Runtime.InteropServices.PosixSignal.SIGWINCH,
                    fun _ -> poke ()
                )

            fun () ->
                registration.Dispose()
                stopSettling ()
        with _ ->
            // not supported here (Windows): poll instead
            poll ()
#else
        poll ()
#endif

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
          Height = consoleHeight
          OnResize = watchResize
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
