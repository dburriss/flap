namespace Demo.Cli

open Flap
open Flap.Console
open Demo.Domain

/// Slice: `flap-demo view <FILE> [--format json|yaml|markdown] [--pretty]`, highlighted in the theme on a terminal and plain
/// when piped or with NO_COLOR.
module ViewCli =

    let private formats = [ "json", Json; "yaml", Yaml; "markdown", Markdown ]

    let private file =
        Arg.create "file"
        |> Arg.positional 1
        |> Arg.required
        |> Arg.valueName "FILE"
        |> Arg.help "A JSON, YAML or Markdown file, or - to read stdin"
        |> Arg.typed Value.string

    let private format =
        Arg.create "format"
        |> Arg.short 'f'
        |> Arg.long "format"
        |> Arg.possibleValues (formats |> List.map fst)
        |> Arg.help "The format, when the extension does not say (stdin is JSON or YAML, guessed from its first character)"
        |> Arg.typed (Value.oneOf formats)

    let private pretty =
        Arg.create "pretty" |> Arg.long "pretty" |> Arg.flag |> Arg.help "Lay JSON out with one value per line"

    let map (ctx: Context) : ViewDocument.Command =
        { Source =
            (match Context.get file ctx with
             | "-" -> ViewDocument.Stdin
             | path -> ViewDocument.File path)
          Format = Context.tryGet format ctx }

    /// The one place a format becomes coloured text: add any other format here.
    let render (theme: Theme) (level: ColourLevel) (prettyJson: bool) (doc: ViewDocument.Document) : string =
        match doc.Format with
        | Json -> JsonHighlight.renderThemed theme level (if prettyJson then JsonHighlight.pretty 2 doc.Text else doc.Text)
        | Yaml -> YamlHighlight.renderThemed theme level doc.Text
        | Markdown -> MarkdownHighlight.renderThemed theme level doc.Text

    let command (deps: Deps) =
        Command.create "view"
        |> Command.about "Show a JSON, YAML or Markdown file, highlighted"
        |> Command.argKey file
        |> Command.argKey format
        |> Command.arg pretty
        |> Command.handlerResult (fun ctx ->
            ViewDocument.handle deps.Documents (map ctx)
            |> Output.report ctx (fun doc -> (render ctx.Theme ctx.Look.Level (Context.flag "pretty" ctx) doc).TrimEnd('\n')))
