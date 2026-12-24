/// The display text group: `panel`, `rule`, `banner`, `style`, `format` and `list`. Each draws on stdout with the
/// colour, glyphs and width `Env` gives stdout, so piped output is plain. The text is the positional arguments, or
/// else the lines on stdin (a usage error when stdin is a terminal, rather than a wait for typing).
module Flap.Cli.Display.Text

open Flap
open Flap.Console
open Flap.Cli

// ---- helpers (pure) ---------------------------------------------------------------------------------------

/// Apply `f` with the value when there is one.
let private maybe (value: 'a option) (f: 'a -> 'b -> 'b) (x: 'b) : 'b =
    match value with
    | Some a -> f a x
    | None -> x

/// The first error, or every value in order.
let private sequence (results: Result<'a, 'e> list) : Result<'a list, 'e> =
    let rec go acc rest =
        match rest with
        | [] -> Ok(List.rev acc)
        | Ok a :: tail -> go (a :: acc) tail
        | Error e :: _ -> Error e

    go [] results

/// The frame called `name` (`--border`).
let internal borderOf (name: string) : Border =
    match name with
    | "heavy" -> Border.heavy
    | "double" -> Border.double
    | "minimal" -> Border.minimal
    | "horizontal" -> Border.horizontal
    | _ -> Border.rounded

/// The bullets for `--style NAME`.
let private bulletsOf (name: string) : BulletOptions =
    match name with
    | "dash" -> BulletOptions.symbols [ "-" ] BulletOptions.defaults
    | "star" -> BulletOptions.symbols [ "*" ] BulletOptions.defaults
    | "number" -> BulletOptions.numbered NumberStyle.Decimal BulletOptions.defaults
    | "alpha" -> BulletOptions.numbered NumberStyle.Alpha BulletOptions.defaults
    | "roman" -> BulletOptions.numbered NumberStyle.Roman BulletOptions.defaults
    | _ -> BulletOptions.defaults

/// The alignment for `--align NAME`.
let private alignOf (name: string) : Align =
    match name with
    | "left" -> Align.Left
    | "right" -> Align.Right
    | _ -> Align.Centre

/// A colour from its name, hex or `ansi256:N`, or the message to show when it is none of those.
let private colourOf (text: string) : Result<Color, string> =
    match Color.tryParse text with
    | Some c -> Ok c
    | None -> Error("'" + text + "' is not a colour: use a name such as red, a hex such as #ff8800, or ansi256:N")

// ---- input ------------------------------------------------------------------------------------------------

/// The text: one argument per line, or none to read the lines on stdin.
let private textArg : ArgKey<string> =
    Arg.create "text"
    |> Arg.positional 1
    |> Arg.manyValues
    |> Arg.valueName "TEXT"
    |> Arg.help "The text, one argument per line (default: the lines on stdin)"
    |> Arg.typed Value.string

/// The lines a command draws: its text arguments, else the lines on stdin. With no arguments and a terminal on
/// stdin (nothing piped in), a usage error.
let private linesOf (ports: Ports) (ctx: Context) : Result<string list, HandlerError> =
    match Context.getAll textArg ctx with
    | [] when ports.StdinTty ->
        Error(HandlerError.fail "no text: give TEXT or pipe lines on stdin" |> HandlerError.withCode ExitCode.usage)
    | [] -> Ok(Ports.readLines ports)
    | args -> Ok args

/// Writes `text` and a newline to stdout.
let private writeLine (s: Screen) (text: string) : unit = s.Out.Write(text + "\n")

// ---- panel TEXT -------------------------------------------------------------------------------------------

let private panelTitle : ArgKey<string> =
    Arg.create "title"
    |> Arg.long "title"
    |> Arg.valueName "TEXT"
    |> Arg.help "Text set into the top edge"
    |> Arg.typed Value.string

let private panelSubtitle : ArgKey<string> =
    Arg.create "subtitle"
    |> Arg.long "subtitle"
    |> Arg.valueName "TEXT"
    |> Arg.help "Text set into the bottom edge"
    |> Arg.typed Value.string

let private panelBorder : ArgKey<string> =
    Arg.create "border"
    |> Arg.long "border"
    |> Arg.valueName "NAME"
    |> Arg.possibleValues [ "rounded"; "heavy"; "double"; "minimal"; "horizontal" ]
    |> Arg.help "The frame (default: rounded)"
    |> Arg.typed Value.string

let private panelPadding : ArgKey<int> =
    Arg.create "padding"
    |> Arg.long "padding"
    |> Arg.valueName "N"
    |> Arg.help "Spaces between the text and the frame on each side (default: 1)"
    |> Arg.typed Value.int

let private panelExpand : Arg =
    Arg.create "expand"
    |> Arg.long "expand"
    |> Arg.flag
    |> Arg.help "Draw the panel as wide as the terminal, not only as wide as its text"

let private panel (ports: Ports) : Command =
    Command.create "panel"
    |> Command.about "Draw text in a box, with an optional title and subtitle"
    |> Command.argKey textArg
    |> Command.argKey panelTitle
    |> Command.argKey panelSubtitle
    |> Command.argKey panelBorder
    |> Command.argKey panelPadding
    |> Command.arg panelExpand
    |> Command.handlerResult (fun ctx ->
        match linesOf ports ctx with
        | Error e -> Error e
        | Ok lines ->
            let s = Env.ofContext ports ctx
            let box =
                Panel.create (String.concat "\n" lines)
                |> maybe (Context.tryGet panelTitle ctx) Panel.title
                |> maybe (Context.tryGet panelSubtitle ctx) Panel.subtitle
                |> maybe (Context.tryGet panelBorder ctx) (fun name p -> Panel.border (borderOf name) p)
                |> maybe (Context.tryGet panelPadding ctx) (fun n p -> Panel.padding 0 (max 0 n) p)
                |> (fun p -> if Context.flag "expand" ctx then Panel.expand p else p)
                |> Panel.forGlyphs s.Out.Glyphs

            writeLine s (Panel.renderThemed s.Out.Theme s.Out.ColourLevel box (s.Out.Width()))
            Ok ExitCode.ok)

// ---- rule [--title TEXT] ----------------------------------------------------------------------------------

let private ruleTitle : ArgKey<string> =
    Arg.create "title"
    |> Arg.long "title"
    |> Arg.valueName "TEXT"
    |> Arg.help "Text set into the line"
    |> Arg.typed Value.string

let private ruleAlign : ArgKey<string> =
    Arg.create "align"
    |> Arg.long "align"
    |> Arg.valueName "SIDE"
    |> Arg.possibleValues [ "left"; "centre"; "right" ]
    |> Arg.help "Where the title sits on the line (default: centre)"
    |> Arg.typed Value.string

let private rule (ports: Ports) : Command =
    Command.create "rule"
    |> Command.about "Draw a line across the width, with an optional title"
    |> Command.argKey ruleTitle
    |> Command.argKey ruleAlign
    |> Command.handler (fun ctx ->
        let s = Env.ofContext ports ctx

        let line =
            Divider.create
            |> maybe (Context.tryGet ruleTitle ctx) Divider.title
            |> maybe (Context.tryGet ruleAlign ctx) (fun name d -> Divider.titleAlign (alignOf name) d)
            |> Divider.forGlyphs s.Out.Glyphs

        writeLine s (Divider.renderThemed s.Out.Theme s.Out.ColourLevel line (s.Out.Width()))
        ExitCode.ok)

// ---- banner TEXT ------------------------------------------------------------------------------------------

let private bannerFont : ArgKey<string> =
    Arg.create "font"
    |> Arg.long "font"
    |> Arg.valueName "NAME"
    |> Arg.possibleValues (Figlet.bundled |> List.map (fun f -> f.FontName))
    |> Arg.help "The FIGlet font (default: the one that suits the theme)"
    |> Arg.typed Value.string

let private banner (ports: Ports) : Command =
    Command.create "banner"
    |> Command.about "Draw text as large letters (FIGlet)"
    |> Command.argKey textArg
    |> Command.argKey bannerFont
    |> Command.handlerResult (fun ctx ->
        match linesOf ports ctx with
        | Error e -> Error e
        | Ok lines ->
            let s = Env.ofContext ports ctx
            let font =
                Context.tryGet bannerFont ctx
                |> Option.bind Figlet.tryFindFont
                |> Option.defaultWith (fun () -> Figlet.forTheme s.Out.Theme)

            let options =
                if s.Out.Glyphs = GlyphSet.Ascii then FigletOptions.ascii FigletOptions.defaults else FigletOptions.defaults

            let art =
                Figlet.renderStyledInWith
                    options
                    FigletStyle.themed
                    s.Out.Theme
                    s.Out.ColourLevel
                    font
                    (s.Out.Width())
                    (String.concat "\n" lines)

            writeLine s art
            Ok ExitCode.ok)

// ---- style [--fg C] [--bg C] [--bold ...] TEXT ------------------------------------------------------------

let private styleFg : ArgKey<Color> =
    Arg.create "fg"
    |> Arg.long "fg"
    |> Arg.valueName "COLOUR"
    |> Arg.help "Foreground colour: a name, hex (#ff8800) or ansi256:N"
    |> Arg.typed colourOf

let private styleBg : ArgKey<Color> =
    Arg.create "bg"
    |> Arg.long "bg"
    |> Arg.valueName "COLOUR"
    |> Arg.help "Background colour: a name, hex (#ff8800) or ansi256:N"
    |> Arg.typed colourOf

/// The text attributes, each a flag: `--bold` and so on, with their help.
let private attributes : (string * string * (Style -> Style)) list =
    [ "bold", "Bold text", Style.bold
      "dim", "Dimmed text", Style.dim
      "italic", "Italic text", Style.italic
      "underline", "Underlined text", Style.underline
      "inverse", "Swap the foreground and background", Style.inverse
      "strike", "Struck-through text", Style.strikethrough ]

let private attributeArg (id: string) (help: string) : Arg =
    Arg.create id |> Arg.long id |> Arg.flag |> Arg.help help

let private style (ports: Ports) : Command =
    let withAttributes (cmd: Command) =
        attributes |> List.fold (fun c (id, help, _) -> c |> Command.arg (attributeArg id help)) cmd

    Command.create "style"
    |> Command.about "Draw text in a colour and with text attributes"
    |> Command.argKey textArg
    |> Command.argKey styleFg
    |> Command.argKey styleBg
    |> withAttributes
    |> Command.handlerResult (fun ctx ->
        match linesOf ports ctx with
        | Error e -> Error e
        | Ok lines ->
            let s = Env.ofContext ports ctx

            let text =
                Style.empty
                |> maybe (Context.tryGet styleFg ctx) Style.fg
                |> maybe (Context.tryGet styleBg ctx) Style.bg
                |> (fun st ->
                    attributes
                    |> List.fold (fun acc (id, _, apply) -> if Context.flag id ctx then apply acc else acc) st)

            for line in lines do
                writeLine s (Style.renderAt s.Out.ColourLevel text line)

            Ok ExitCode.ok)

// ---- format TEXT ------------------------------------------------------------------------------------------

let private format (ports: Ports) : Command =
    Command.create "format"
    |> Command.about "Print text with Flap.Console markup, such as [bold red]alert[/]"
    |> Command.argKey textArg
    |> Command.handlerResult (fun ctx ->
        match linesOf ports ctx with
        | Error e -> Error e
        | Ok lines ->
            let s = Env.ofContext ports ctx
            let options = Terminal.markupOptions s.Out

            // Every line is checked before anything is printed, so a bad line prints nothing.
            lines
            |> List.map (Markup.tryRenderWith options)
            |> sequence
            |> Result.mapError (fun e -> HandlerError.fail (Markup.describe e))
            |> Result.map (fun rendered ->
                for line in rendered do
                    writeLine s line

                ExitCode.ok))

// ---- list TEXT --------------------------------------------------------------------------------------------

let private listStyle : ArgKey<string> =
    Arg.create "style"
    |> Arg.long "style"
    |> Arg.valueName "STYLE"
    |> Arg.possibleValues [ "bullet"; "dash"; "star"; "number"; "alpha"; "roman" ]
    |> Arg.help "The marker: bullet (default), dash, star, number, alpha or roman"
    |> Arg.typed Value.string

let private list (ports: Ports) : Command =
    Command.create "list"
    |> Command.about "Draw one item per line as a list"
    |> Command.argKey textArg
    |> Command.argKey listStyle
    |> Command.handlerResult (fun ctx ->
        match linesOf ports ctx with
        | Error e -> Error e
        | Ok lines ->
            let s = Env.ofContext ports ctx

            let options =
                Context.tryGet listStyle ctx
                |> Option.map bulletsOf
                |> Option.defaultValue BulletOptions.defaults
                |> BulletOptions.forGlyphs s.Out.Glyphs

            // No lines (an empty stdin, say) draws nothing, not a blank line.
            if not lines.IsEmpty then
                let items = Bullets.ofStrings lines
                writeLine s (Bullets.renderThemed s.Out.Theme s.Out.ColourLevel options items (s.Out.Width()))

            Ok ExitCode.ok)

/// The `text` commands, registered on the root.
let commands (ports: Ports) : Command list =
    [ panel ports; rule ports; banner ports; style ports; format ports; list ports ]
