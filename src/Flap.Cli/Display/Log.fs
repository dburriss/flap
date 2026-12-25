/// `flap log [--level LEVEL] [OPTIONS] [MESSAGE...]`: one log line per message, on stderr (stdout with `--stdout`),
/// as text with the level in the theme's colour (plain when the stream is not a coloured terminal), or as logfmt or
/// JSON for machines. With no MESSAGE every line on stdin is a message, so `cmd 2>&1 | flap log --level warn` works.
/// `--min-level` (env `FLAP_LOG_LEVEL`) drops the lines below it. `fatal` exits 1 after logging.
module Flap.Cli.Display.Log

open System
open System.Text
open Flap
open Flap.Console
open Flap.Cli

// ---- levels and lines (pure) --------------------------------------------------------------------------------

/// A log level, least severe first.
[<RequireQualifiedAccess>]
type Level =
    | Debug
    | Info
    | Warn
    | Error
    | Fatal

/// The level names, least severe first, as options and config keys spell them.
let levelNames = [ "debug"; "info"; "warn"; "error"; "fatal" ]

/// The level a name stands for (`warning` is `warn` too), ignoring case.
let levelOf (name: string) : Level option =
    match name.ToLowerInvariant() with
    | "debug" -> Some Level.Debug
    | "info" -> Some Level.Info
    | "warn"
    | "warning" -> Some Level.Warn
    | "error" -> Some Level.Error
    | "fatal" -> Some Level.Fatal
    | _ -> None

let private rank (level: Level) : int =
    match level with
    | Level.Debug -> 0
    | Level.Info -> 1
    | Level.Warn -> 2
    | Level.Error -> 3
    | Level.Fatal -> 4

/// The level's name, lower case.
let nameOf (level: Level) : string = List.item (rank level) levelNames

/// Whether a line at `level` is shown with `minimum` set.
let shows (minimum: Level) (level: Level) : bool = rank level >= rank minimum

/// How a line is written.
[<RequireQualifiedAccess>]
type Format =
    /// `10:00:00 WARN  deploy: disk is filling up path=/var used=91%`, the level coloured.
    | Text
    /// `time=... level=warn prefix=deploy msg="disk is filling up" path=/var used=91%`.
    | Logfmt
    /// `{"time":"...","level":"warn","prefix":"deploy","msg":"disk is filling up","path":"/var","used":"91%"}`.
    | Json

/// One log line, before it is written.
type Entry =
    { Level: Level
      /// The time, already formatted, when `--time` asked for one.
      Time: string option
      Prefix: string option
      Message: string
      /// `--field KEY=VALUE`, in order.
      Fields: (string * string) list }

/// A logfmt value: as it is, or quoted (with `"` and `\` escaped) when it is empty or holds a space, `=`, `"` or a
/// control character.
let logfmtValue (value: string) : string =
    let needs = value = "" || value |> Seq.exists (fun c -> c = ' ' || c = '=' || c = '"' || Char.IsControl c)
    if not needs then
        value
    else
        let sb = StringBuilder("\"")
        for c in value do
            match c with
            | '"' -> sb.Append "\\\"" |> ignore
            | '\\' -> sb.Append "\\\\" |> ignore
            | '\n' -> sb.Append "\\n" |> ignore
            | '\r' -> sb.Append "\\r" |> ignore
            | '\t' -> sb.Append "\\t" |> ignore
            | c -> sb.Append c |> ignore
        sb.Append('"').ToString()

/// A JSON string literal.
let jsonString (value: string) : string =
    let sb = StringBuilder("\"")
    for c in value do
        match c with
        | '"' -> sb.Append "\\\"" |> ignore
        | '\\' -> sb.Append "\\\\" |> ignore
        | '\n' -> sb.Append "\\n" |> ignore
        | '\r' -> sb.Append "\\r" |> ignore
        | '\t' -> sb.Append "\\t" |> ignore
        | c when c < ' ' -> sb.Append("\\u").Append((int c).ToString("x4")) |> ignore
        | c -> sb.Append c |> ignore
    sb.Append('"').ToString()

/// The entry as one logfmt line.
let toLogfmt (e: Entry) : string =
    [ yield! e.Time |> Option.map (fun t -> "time", t) |> Option.toList
      yield "level", nameOf e.Level
      yield! e.Prefix |> Option.map (fun p -> "prefix", p) |> Option.toList
      yield "msg", e.Message
      yield! e.Fields ]
    |> List.map (fun (k, v) -> k + "=" + logfmtValue v)
    |> String.concat " "

/// The entry as one line of JSON (every value a string).
let toJson (e: Entry) : string =
    [ yield! e.Time |> Option.map (fun t -> "time", t) |> Option.toList
      yield "level", nameOf e.Level
      yield! e.Prefix |> Option.map (fun p -> "prefix", p) |> Option.toList
      yield "msg", e.Message
      yield! e.Fields ]
    |> List.map (fun (k, v) -> jsonString k + ":" + jsonString v)
    |> String.concat ","
    |> fun body -> "{" + body + "}"

/// The entry as text: the time and keys in the muted style, the prefix bold and the level label (`WARN `, five
/// columns) painted by `label`.
let toText (paintLabel: Level -> string -> string) (level: ColourLevel) (theme: Theme) (e: Entry) : string =
    let muted = Theme.paint level theme ThemeElement.Muted
    let label = (nameOf e.Level).ToUpperInvariant().PadRight 5
    [ yield! e.Time |> Option.map muted |> Option.toList
      yield paintLabel e.Level label
      yield! e.Prefix |> Option.map (fun p -> Style.renderAt level (Style.bold Style.empty) (p + ":")) |> Option.toList
      yield e.Message
      yield! e.Fields |> List.map (fun (k, v) -> muted (k + "=") + logfmtValue v) ]
    |> String.concat " "

/// The theme element of a level's label.
let elementOf (level: Level) : ThemeElement =
    match level with
    | Level.Debug -> ThemeElement.Muted
    | Level.Info -> ThemeElement.Info
    | Level.Warn -> ThemeElement.Warning
    | Level.Error
    | Level.Fatal -> ThemeElement.Failure

/// The named time formats of `--time-format`; anything else is a .NET custom format.
let timeFormatOf (name: string) : string =
    match name.ToLowerInvariant() with
    | "iso"
    | "rfc3339" -> "yyyy-MM-ddTHH:mm:ss"
    | "datetime" -> "yyyy-MM-dd HH:mm:ss"
    | "time" -> "HH:mm:ss"
    | "kitchen" -> "h:mmtt"
    | _ -> name

// ---- the command ----------------------------------------------------------------------------------------------

let private usage (message: string) : HandlerError = HandlerError.fail message |> HandlerError.withCode ExitCode.usage

let private messageArg : ArgKey<string> =
    Arg.create "message"
    |> Arg.positional 1
    |> Arg.manyValues
    |> Arg.valueName "MESSAGE"
    |> Arg.help "The message, its words joined with spaces (default: every line on stdin is a message)"
    |> Arg.typed Value.string

let private levelArg : ArgKey<string> =
    Arg.create "level"
    |> Arg.long "level"
    |> Arg.short 'l'
    |> Arg.valueName "LEVEL"
    |> Arg.possibleValues levelNames
    |> Arg.defaultValue "info"
    |> Arg.help "The level of the line; fatal exits 1 after logging"
    |> Arg.typed Value.string

let private minLevelArg : ArgKey<string> =
    Arg.create "min-level"
    |> Arg.long "min-level"
    |> Arg.env "FLAP_LOG_LEVEL"
    |> Arg.valueName "LEVEL"
    |> Arg.possibleValues levelNames
    |> Arg.help "Print nothing for a line below this level (still exit 0)"
    |> Arg.typed Value.string

let private prefixArg : ArgKey<string> =
    Arg.create "prefix"
    |> Arg.long "prefix"
    |> Arg.valueName "TEXT"
    |> Arg.help "A prefix before the message, such as the script's name"
    |> Arg.typed Value.string

let private timeArg : Arg =
    Arg.create "time"
    |> Arg.long "time"
    |> Arg.flag
    |> Arg.help "Start the line with the local time (ISO 8601; see --time-format)"

let private timeFormatArg : ArgKey<string> =
    Arg.create "time-format"
    |> Arg.long "time-format"
    |> Arg.valueName "FORMAT"
    |> Arg.help "The time's format, giving --time: iso, datetime, time, kitchen, or a .NET format such as 'HH:mm:ss.fff'"
    |> Arg.typed Value.string

let private fieldArg : ArgKey<string * string> =
    Arg.create "field"
    |> Arg.long "field"
    |> Arg.short 'f'
    |> Arg.append
    |> Arg.valueName "KEY=VALUE"
    |> Arg.help "A field after the message; repeat it for more"
    |> Arg.typed (fun v ->
        match v.IndexOf '=' with
        | i when i > 0 -> Ok(v.Substring(0, i), v.Substring(i + 1))
        | _ -> Error("'" + v + "' is not KEY=VALUE"))

let private formatArg : ArgKey<string> =
    Arg.create "format"
    |> Arg.long "format"
    |> Arg.valueName "FORMAT"
    |> Arg.possibleValues [ "text"; "logfmt"; "json" ]
    |> Arg.defaultValue "text"
    |> Arg.help "text for people (coloured on a terminal), logfmt or json for machines"
    |> Arg.typed Value.string

let private stdoutArg : Arg =
    Arg.create "stdout"
    |> Arg.long "stdout"
    |> Arg.flag
    |> Arg.help "Write to stdout instead of stderr"

/// How a level's label is painted on `term`: the config file's `log.<level>` style (markup, such as
/// `bold white on red`), else the theme's colour for the level.
let private painter (term: Terminal) (styles: Map<string, string>) : Result<Level -> string -> string, string> =
    let options = Terminal.markupOptions term
    let custom =
        styles
        |> Map.toList
        |> List.map (fun (name, style) ->
            match Markup.tryRenderWith options ("[" + style + "]x[/]") with
            | Ok _ -> Ok(name, style)
            | Error e -> Error("config key log." + name + ": '" + style + "' is not a style (" + Markup.describe e + ")"))
    match custom |> List.tryPick (function Error e -> Some e | Ok _ -> None) with
    | Some e -> Error e
    | None ->
        let styles = custom |> List.choose (function Ok s -> Some s | Error _ -> None) |> Map.ofList
        Ok(fun level text ->
            match Map.tryFind (nameOf level) styles with
            | Some style -> Markup.renderWith options ("[" + style + "]" + Markup.escape text + "[/]")
            | None ->
                let bold = level = Level.Error || level = Level.Fatal
                let style = Theme.styleOf (elementOf level) term.Theme
                Style.renderAt term.ColourLevel (if bold then Style.bold style else style) text)

/// The `log` command.
let command (ports: Ports) : Command =
    Command.create "log"
    |> Command.about "Print a log line at a level, coloured, or as logfmt or JSON"
    |> Command.argKey messageArg
    |> Command.argKey levelArg
    |> Command.argKey prefixArg
    |> Command.argKey fieldArg
    |> Command.arg timeArg
    |> Command.argKey timeFormatArg
    |> Command.argKey formatArg
    |> Command.argKey minLevelArg
    |> Command.arg stdoutArg
    |> Command.handlerResult (fun ctx ->
        let level = Context.get levelArg ctx |> levelOf |> Option.defaultValue Level.Info
        let minimum = Context.tryGet minLevelArg ctx |> Option.bind levelOf |> Option.defaultValue Level.Debug
        let messages =
            match Context.getAll messageArg ctx with
            | [] when ports.StdinTty -> Error(usage "no message: give MESSAGE arguments or pipe lines on stdin")
            | [] -> Ok(Ports.readLines ports)
            | words -> Ok [ String.Join(" ", words) ]
        match messages with
        | Error e -> Error e
        | Ok messages ->
            let s = Env.ofContext ports ctx
            let term = if Context.flag "stdout" ctx then s.Out else s.Err
            match painter term (Env.settings ports).LogStyles with
            | Error e -> Error(usage e)
            | Ok paint ->
                let time =
                    match Context.tryGet timeFormatArg ctx, Context.flag "time" ctx with
                    | Some f, _ ->
                        Some((ports.Now()).ToString(timeFormatOf f, Globalization.CultureInfo.InvariantCulture))
                    | None, true -> Some((ports.Now()).ToString(timeFormatOf "iso", Globalization.CultureInfo.InvariantCulture))
                    | None, false -> None
                let render =
                    match Context.get formatArg ctx with
                    | "logfmt" -> toLogfmt
                    | "json" -> toJson
                    | _ -> toText paint term.ColourLevel term.Theme
                if shows minimum level then
                    for m in messages do
                        let entry =
                            { Level = level
                              Time = time
                              Prefix = Context.tryGet prefixArg ctx
                              Message = m
                              Fields = Context.getAll fieldArg ctx }
                        term.Write(render entry + "\n")
                Ok(if level = Level.Fatal then ExitCode.failure else ExitCode.ok))
