/// `flap write`: ask for multi-line text in the person's editor (`VISUAL`, then `EDITOR`, then `vi`; `notepad` on
/// Windows) and print it on stdout, newline-terminated. The prompt (press Enter to open the editor) is drawn on
/// stderr. An editor needs a terminal: with nobody to ask (no terminal, `--non-interactive`,
/// `FLAP_NON_INTERACTIVE`, `CI`) the `--default` is printed, or the run exits 3. `--answers-from-stdin` takes all
/// of stdin, up to its end, as the answer and never opens the editor.
module Flap.Cli.Prompts.Write

open Flap
open Flap.Console
open Flap.Cli
open Flap.Cli.Prompts.Shared

/// What `flap write` was asked to do.
type Write =
    { Question: string
      /// What the file starts with, and the answer with nobody to ask.
      Default: string option
      /// The temp file's extension, with its dot (`.md`), so the editor picks a syntax.
      Extension: string
      Answers: Answers }

let private writeQuestion = question "Text"

let private writeDefault =
    Arg.create "default"
    |> Arg.long "default"
    |> Arg.valueName "TEXT"
    |> Arg.help "The text the editor starts with, and the answer with nobody to ask"
    |> Arg.typed Value.string

let private extension =
    Arg.create "extension"
    |> Arg.long "extension"
    |> Arg.valueName "EXT"
    |> Arg.defaultValue ".txt"
    |> Arg.help "The temp file's extension (md or .md), so the editor picks the right syntax"
    |> Arg.typed Value.string

/// `md` and `.md` both name the extension `.md`.
let normaliseExtension (ext: string) : string =
    let e = ext.Trim()
    if e = "" || e.StartsWith "." then e else "." + e

let mapWrite (ctx: Context) : Write =
    { Question = Context.get writeQuestion ctx
      Default = Context.tryGet writeDefault ctx
      Extension = normaliseExtension (Context.get extension ctx)
      Answers = answers ctx }

/// A shell script that runs its arguments with the terminal as stdin and the prompt's stream (stderr) as stdout:
/// an editor started from `x=$(flap write)` or `cat f | flap write` would otherwise inherit a pipe.
let terminalScript = "exec \"$@\" </dev/tty >&2"

/// The program and arguments that start the editor: directly when stdin and stdout are terminals (or on
/// Windows, where there is no `/dev/tty`), otherwise through `sh` so the editor gets the terminal.
let editorStart (isWindows: bool) (stdinTty: bool) (outTty: bool) (program: string) (args: string list) : string * string list =
    if isWindows || (stdinTty && outTty) then
        program, args
    else
        "sh", [ "-c"; terminalScript; "sh"; program ] @ args

/// The editor launcher over `Ports.Launch`: starts the editor (see `editorStart`), waits for it and returns its
/// exit code; a program that cannot start raises, which `Ask.Editor.edit` reports as the editor failing.
let private launcher (ports: Ports) : Ask.Editor.Launcher =
    fun program args ->
        let program, args = editorStart ports.IsWindows ports.StdinTty ports.OutTty program args
        match ports.Launch program args with
        | Ok launched -> launched.Wait()
        | Error message -> failwith message

let private write (ports: Ports) : Command =
    Command.create "write"
    |> Command.about "Ask for multi-line text in your editor and print it"
    |> Command.argKey writeQuestion
    |> Command.argKey writeDefault
    |> Command.argKey extension
    |> Command.arg failIfNoTtyArg
    |> Command.arg (answersFromStdinWith "Take all of stdin, up to its end, as the answer, instead of opening the editor")
    |> Command.handlerResult (fun ctx ->
        let cmd = mapWrite ctx
        let screen = Env.ofContext ports ctx
        let print (text: string) =
            screen.Out.Write(text + "\n")
            ExitCode.ok
        match cmd.Answers with
        | Answers.Lines ->
            match Ports.readLines ports with
            | [] -> Error(ExitCode.promptFailure PromptError.EndOfInput)
            | lines -> Ok(print (String.concat "\n" lines))
        | Answers.Keys when screen.NonInteractive ->
            match cmd.Default with
            | Some d -> Ok(print d)
            | None -> Error(ExitCode.promptFailure (PromptError.NotInteractive(cmd.Question + ": an editor needs a terminal and there is no --default")))
        | Answers.Keys
        | Answers.KeysOrFail ->
            let cfg =
                Ask.Editor.config cmd.Question
                |> Ask.Editor.withInitial (Option.defaultValue "" cmd.Default)
                |> Ask.Editor.withExtension cmd.Extension
            let command = Ask.Editor.command ports.Env ports.IsWindows
            Ask.Editor.askWith (launcher ports) command (env ports screen cmd.Answers) cfg
            |> finish print)

/// The write command.
let commands (ports: Ports) : Command list = [ write ports ]
