/// `flap theme list` and `flap theme preview [NAME]`: the theme names for scripts, and a sample drawn in one theme
/// (or in every theme). The preview is drawn on stdout with the colour level `Env` gives stdout, so piped output
/// has no escape sequences.
module Flap.Cli.Meta.ThemeCmd

open Flap
open Flap.Console
open Flap.Cli

// ---- the preview (pure) ---------------------------------------------------------------------------------------

let private sampleJson = """{"name": "flap", "themed": true, "count": 3, "next": null}"""

let private backgroundOf (theme: Theme) =
    match theme.Background with
    | Background.Light -> "light background"
    | Background.Dark -> "dark background"
    | Background.Adaptive -> "the terminal's own colours"

/// A few lines in `theme` at `level`: a heading, a usage line, outcomes, a tip and highlighted JSON.
let previewLines (theme: Theme) (level: ColourLevel) (glyphs: GlyphSet) : string list =
    let t = Theme.downgrade level theme
    let p element text = Theme.paint level t element text
    let glyph symbol = Symbols.glyph glyphs symbol
    [ p ThemeElement.Header theme.Name + " " + p ThemeElement.Muted ("(" + backgroundOf theme + ")")
      "  " + p ThemeElement.Header "Usage:" + " " + p ThemeElement.Literal "flap confirm" + " " + p ThemeElement.Placeholder "[OPTIONS] <QUESTION>"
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
      "  " + JsonHighlight.renderThemed t level sampleJson ]

// ---- theme list -----------------------------------------------------------------------------------------------

let private list : Command =
    Command.create "list"
    |> Command.about "List the theme names, one per line"
    |> Command.handler (fun ctx ->
        for name in Theme.names do
            ctx.Out(name + "\n")
        ExitCode.ok)

// ---- theme preview [NAME] -------------------------------------------------------------------------------------

/// The theme to preview; without it, every theme.
let private name =
    Arg.create "name"
    |> Arg.positional 1
    |> Arg.valueName "NAME"
    |> Arg.possibleValues Theme.names
    |> Arg.help "The theme to preview (default: every theme)"
    |> Arg.typed Value.string

/// The mapper: the named theme, or `None` for every theme.
let mapPreview (ctx: Context) : string option = Context.tryGet name ctx

let private preview (ports: Ports) : Command =
    Command.create "preview"
    |> Command.about "Draw a sample in one theme, or in every theme"
    |> Command.argKey name
    |> Command.handler (fun ctx ->
        let screen = Env.ofContext ports ctx
        let themes =
            match mapPreview ctx with
            | Some n -> Theme.tryFind n |> Option.toList
            | None -> Theme.all
        themes
        |> List.iteri (fun i t ->
            if i > 0 then screen.Out.Write "\n"
            for line in previewLines t screen.Out.ColourLevel screen.Out.Glyphs do
                screen.Out.Write(line + "\n"))
        ExitCode.ok)

/// The `theme` command: `list` and `preview`. Without a subcommand it prints its help.
let command (ports: Ports) : Command =
    Command.create "theme"
    |> Command.about "List the colour themes, or preview them"
    |> Command.subcommand list
    |> Command.subcommand (preview ports)
