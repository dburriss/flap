/// `flap config`: the settings in effect and where each one came from (a flag, a variable, a config file with its
/// line and column, or the default), and `flap config --files`, the config files looked for. Also the check that
/// stops every command when a config file cannot be read (see `guard`).
module Flap.Cli.Meta.ConfigCmd

open Flap
open Flap.Console
open Flap.Cli

/// One setting as `flap config` shows it: its key, its value and where the value came from.
type Shown = { Key: string; Value: string; From: string }

let private onOff (b: bool) = if b then "true" else "false"

/// The settings in effect for these flags (the command line, the variables and `loaded`), each with its source.
/// Pure.
let shown (ports: Ports) (ctx: Context) (loaded: Loaded) : Shown list =
    let flags = Env.flags ports ctx
    let file (key: string) = Settings.originOf loaded key |> Option.defaultValue "a config file"
    let source (id: string) = Matches.valueSource id (Context.matches ctx)
    let given (id: string) = source id = Some ValueSource.CommandLine

    let theme =
        let envTheme = ports.Env Global.Variable.theme |> Option.filter (fun t -> (Theme.tryFind t).IsSome)
        match flags.Theme, envTheme, loaded.Settings.Theme with
        | Some t, _, _ -> { Key = "theme"; Value = t; From = "--theme" }
        | None, Some t, _ -> { Key = "theme"; Value = t; From = Global.Variable.theme }
        | None, None, Some t -> { Key = "theme"; Value = t; From = file "Theme" }
        | None, None, None -> { Key = "theme"; Value = Theme.defaultTheme.Name; From = "default" }

    let width =
        if given Global.Option.width then
            { Key = "width"; Value = string (Env.width ports flags); From = "--width" }
        else
            match loaded.Settings.Width with
            | Some w -> { Key = "width"; Value = string w; From = file "Width" }
            | None -> { Key = "width"; Value = string (ports.Width()); From = "the terminal" }

    let ascii =
        match given Global.Option.ascii, loaded.Settings.Ascii with
        | true, _ -> { Key = "ascii"; Value = "true"; From = "--ascii" }
        | false, Some b -> { Key = "ascii"; Value = onOff b; From = file "Ascii" }
        | false, None ->
            { Key = "ascii"
              Value = onOff (Env.glyphs ports flags = GlyphSet.Ascii)
              From = "the terminal" }

    let color =
        if flags.NoColor then
            { Key = "color"; Value = "false"; From = "--no-color" }
        else
            match ports.Env "NO_COLOR", ports.Env "FORCE_COLOR", loaded.Settings.Color with
            | Some _, _, _ -> { Key = "color"; Value = "false"; From = "NO_COLOR" }
            | None, Some _, _ -> { Key = "color"; Value = "true"; From = "FORCE_COLOR" }
            | None, None, Some b -> { Key = "color"; Value = onOff b; From = file "Color" }
            | None, None, None -> { Key = "color"; Value = "true"; From = "default (when the stream is a terminal)" }

    let nonInteractive =
        match given Global.Option.nonInteractive, source Global.Option.nonInteractive = Some ValueSource.EnvVar, loaded.Settings.NonInteractive with
        | true, _, _ -> { Key = "non-interactive"; Value = "true"; From = "--non-interactive" }
        | false, true, _ -> { Key = "non-interactive"; Value = "true"; From = Global.Variable.nonInteractive }
        | false, false, Some b -> { Key = "non-interactive"; Value = onOff b; From = file "Non-Interactive" }
        | false, false, None -> { Key = "non-interactive"; Value = "false"; From = "default" }

    let clear =
        match loaded.Settings.Clear with
        | Some b -> { Key = "clear"; Value = onOff b; From = file "Clear" }
        | None -> { Key = "clear"; Value = "false"; From = "default (--clear on a prompt)" }

    let logs =
        Settings.logLevels
        |> List.choose (fun level ->
            loaded.Settings.LogStyles
            |> Map.tryFind level
            |> Option.map (fun style -> { Key = "log." + level; Value = style; From = file ("Log:" + level) }))

    [ theme; width; ascii; color; nonInteractive; clear ] @ logs

/// The `config` command.
let command (ports: Ports) : Command =
    Command.create "config"
    |> Command.about "Show the settings in effect and where each came from (flags, variables, config files)"
    |> Command.arg (
        Arg.create "files"
        |> Arg.long "files"
        |> Arg.flag
        |> Arg.help "List the config files looked for, in the order they are read, and which exist"
    )
    |> Command.handlerResult (fun ctx ->
        let s = Env.ofContext ports ctx
        match ports.Config() with
        | Error problems -> Error(HandlerError.fail (String.concat "\n" problems) |> HandlerError.withCode ExitCode.usage)
        | Ok loaded ->
            let rows =
                if Context.flag "files" ctx then
                    loaded.Files |> List.map (fun f -> [ (if f.Found then "read" else "-"); f.Path ])
                else
                    shown ports ctx loaded |> List.map (fun r -> [ r.Key; r.Value; r.From ])
            let widths =
                rows
                |> List.collect (List.mapi (fun i c -> i, Width.display c))
                |> List.groupBy fst
                |> List.map (fun (i, ws) -> i, ws |> List.map snd |> List.max)
                |> Map.ofList
            for row in rows do
                let cells = row |> List.mapi (fun i c -> if i = row.Length - 1 then c else Width.pad Align.Left widths.[i] c)
                let line = String.concat "  " cells
                let painted =
                    match cells with
                    | first :: rest -> Theme.paint s.Out.ColourLevel s.Out.Theme ThemeElement.Header first + "  " + String.concat "  " rest
                    | [] -> line
                s.Out.Write(painted + "\n")
            Ok ExitCode.ok)

/// Root middleware: a config file that cannot be read ends every command with its errors and exit 2, before the
/// command runs (help, version and completions are not commands, and still work).
let guard (ports: Ports) (cmd: Command) : Command =
    cmd
    |> Command.middleware (fun ctx next ->
        match ports.Config() with
        | Ok _ -> next ctx
        | Error problems ->
            for p in problems do
                ctx.Err("error: " + p + "\n")
            ExitCode.usage)
