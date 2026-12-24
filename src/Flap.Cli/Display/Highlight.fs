/// The display highlight group: `json`, `yaml` and `markdown`. Each reads a document from stdin and prints it with
/// Flap.Console's highlighter, on stdout with the colour `Env` gives stdout, so piped output is the document
/// unchanged (`json --pretty` is the one change, and it is for JSON only). The highlighters are lenient, so there
/// is no parse step and invalid input is shown as it is. Nothing on stdin from a terminal is a usage error rather
/// than a wait for typing.
module Flap.Cli.Display.Highlight

open Flap
open Flap.Console
open Flap.Cli

/// The document: the lines on stdin; a usage error when stdin is a terminal (nothing piped in).
let private document (ports: Ports) (what: string) : Result<string list, HandlerError> =
    if ports.StdinTty then
        Error(HandlerError.fail ("no input: pipe a " + what + " document on stdin") |> HandlerError.withCode ExitCode.usage)
    else
        Ok(Ports.readLines ports)

/// Writes the document, with `render` applied to its text (the lines joined by line breaks), and a final line
/// break. An empty document prints nothing.
let private writeDocument (s: Screen) (lines: string list) (render: string -> string) : unit =
    if not lines.IsEmpty then s.Out.Write(render (String.concat "\n" lines) + "\n")

// ---- json [--pretty] --------------------------------------------------------------------------------------

let private jsonPretty : Arg =
    Arg.create "pretty"
    |> Arg.long "pretty"
    |> Arg.flag
    |> Arg.help "Lay the JSON out with two spaces per level, one value per line"

let private json (ports: Ports) : Command =
    Command.create "json"
    |> Command.about "Print JSON from stdin, highlighted"
    |> Command.arg jsonPretty
    |> Command.handlerResult (fun ctx ->
        match document ports "JSON" with
        | Error e -> Error e
        | Ok lines ->
            let s = Env.ofContext ports ctx

            writeDocument s lines (fun text ->
                let text = if Context.flag "pretty" ctx then JsonHighlight.pretty 2 text else text
                JsonHighlight.renderStyled JsonStyle.themed s.Out.Theme s.Out.ColourLevel text)

            Ok ExitCode.ok)

// ---- yaml -------------------------------------------------------------------------------------------------

let private yaml (ports: Ports) : Command =
    Command.create "yaml"
    |> Command.about "Print YAML from stdin, highlighted"
    |> Command.handlerResult (fun ctx ->
        match document ports "YAML" with
        | Error e -> Error e
        | Ok lines ->
            let s = Env.ofContext ports ctx

            writeDocument s lines (YamlHighlight.renderStyled YamlStyle.themed s.Out.Theme s.Out.ColourLevel)
            Ok ExitCode.ok)

// ---- markdown ---------------------------------------------------------------------------------------------

let private markdown (ports: Ports) : Command =
    Command.create "markdown"
    |> Command.about "Print Markdown from stdin, highlighted"
    |> Command.handlerResult (fun ctx ->
        match document ports "Markdown" with
        | Error e -> Error e
        | Ok lines ->
            let s = Env.ofContext ports ctx

            writeDocument s lines (MarkdownHighlight.renderStyled MarkdownStyle.themed s.Out.Theme s.Out.ColourLevel)
            Ok ExitCode.ok)

/// The highlight commands, registered on the root.
let commands (ports: Ports) : Command list = [ json ports; yaml ports; markdown ports ]
