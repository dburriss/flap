namespace Flap.Console

/// A `Terminal` that remembers everything written to it. Make one with `Recording.tee` or `Recording.capture`,
/// draw to its `Terminal`, then export what was written with the `Recording` functions.
[<Sealed>]
type Recorder internal (terminal: Terminal, read: unit -> string, clear: unit -> unit) =
    /// The terminal to write to: the one it wraps, with every write also recorded.
    member _.Terminal: Terminal = terminal
    /// Everything written so far, exactly as written (with its escape sequences).
    member _.Text() : string = read ()
    /// Forget what was recorded.
    member _.Clear() : unit = clear ()

/// Recording what is written to a terminal, and exporting it as plain text or HTML. The recorder holds the raw
/// text; `plain` and `html` convert it with `Ansi`. Pure apart from the writes the terminal itself makes, and
/// compiles under Fable.
module Recording =

    let private make (forward: bool) (term: Terminal) : Recorder =
        let sb = System.Text.StringBuilder()
        let sync = obj ()

        let write (s: string) =
            lock sync (fun () -> sb.Append s |> ignore)
            if forward then term.Write s

        Recorder(
            { term with Write = write },
            (fun () -> lock sync (fun () -> sb.ToString())),
            (fun () -> lock sync (fun () -> sb.Clear() |> ignore))
        )

    /// Record what is written to `term` and still write it there. For a CLI that shows its output and also
    /// wants a copy for `--save-html`.
    let tee (term: Terminal) : Recorder = make true term

    /// Record what is written and write nothing to `term`: the terminal is used only for its width, height,
    /// colour level, glyphs and theme. For documentation, snapshot tests and exporting without printing. Make
    /// the terminal with the colour level you want recorded (`TrueColour` keeps RGB themes).
    let capture (term: Terminal) : Recorder = make false term

    /// Everything written, raw, with escape sequences. Same as `recorder.Text()`.
    let text (r: Recorder) : string = r.Text()

    /// What was written as plain text: carriage returns applied (`Ansi.settle`) and every escape sequence
    /// removed (`Ansi.toPlain`), so a snapshot test does not depend on colour.
    let plain (r: Recorder) : string = r.Text() |> Ansi.settle |> Ansi.toPlain

    /// The options to export with: the terminal's theme palette (`Ansi.withTheme`) and inline styles.
    let options (r: Recorder) : AnsiHtmlOptions = Ansi.defaultOptions |> Ansi.withTheme r.Terminal.Theme

    /// What was written as an HTML snippet (`Ansi.toHtml`), drawn with the recorder's theme palette.
    let html (r: Recorder) : string = r.Text() |> Ansi.settle |> Ansi.toHtml (options r)

    /// What was written as a standalone HTML page (`Ansi.toHtmlPage`), drawn with the recorder's theme palette.
    let htmlPage (r: Recorder) : string = r.Text() |> Ansi.settle |> Ansi.toHtmlPage (options r)

    /// Like `html`, with your own options (palette, classes, title).
    let htmlWith (o: AnsiHtmlOptions) (r: Recorder) : string = r.Text() |> Ansi.settle |> Ansi.toHtml o

    /// Like `htmlPage`, with your own options (palette, classes, title).
    let htmlPageWith (o: AnsiHtmlOptions) (r: Recorder) : string = r.Text() |> Ansi.settle |> Ansi.toHtmlPage o
