/// What every prompt command shares: where its answer comes from when nobody is at a terminal
/// (`--fail-if-no-tty`, `--answers-from-stdin`), the prompt environment that follows from it, and how a prompt's
/// result becomes an exit code.
module Flap.Cli.Prompts.Shared

open Flap
open Flap.Console
open Flap.Cli

/// The option ids the prompt commands share.
module Option =
    let failIfNoTty = "fail-if-no-tty"
    let answersFromStdin = "answers-from-stdin"
    let clear = "clear"

/// Where a prompt's answer comes from.
[<RequireQualifiedAccess>]
type Answers =
    /// Keys at a terminal; with nobody to ask, the `--default` (or exit 3 when there is none).
    | Keys
    /// Keys at a terminal; with nobody to ask, exit 3 even when there is a default (`--fail-if-no-tty`).
    | KeysOrFail
    /// Lines on stdin, one per question, even at a terminal (`--answers-from-stdin`).
    | Lines

/// `--fail-if-no-tty`, for the prompts that cannot take `--answers-from-stdin` (their stdin is data).
let failIfNoTtyAlone : Arg =
    Arg.create Option.failIfNoTty
    |> Arg.long "fail-if-no-tty"
    |> Arg.flag
    |> Arg.help "With nobody to ask (no terminal, --non-interactive, CI), exit 3 even when there is a default"

/// `--fail-if-no-tty` for a prompt that also takes `--answers-from-stdin`.
let failIfNoTtyArg : Arg = failIfNoTtyAlone |> Arg.conflictsWith Option.answersFromStdin

/// `--answers-from-stdin` with its own help, for a prompt whose answer is not a line.
let answersFromStdinWith (help: string) : Arg =
    Arg.create Option.answersFromStdin
    |> Arg.long "answers-from-stdin"
    |> Arg.flag
    |> Arg.help help

let private answersFromStdinArg : Arg =
    answersFromStdinWith "Read the answer from stdin, one line per question, instead of asking"

/// `--clear`: erase the prompt once it is answered, leaving nothing on the screen.
let clearArg : Arg =
    Arg.create Option.clear
    |> Arg.long "clear"
    |> Arg.flag
    |> Arg.help "Erase the prompt once it is answered, instead of leaving the question and answer on screen"

/// Whether `--clear` was given, or a config file says `clear: true`.
let clearing (ports: Ports) (ctx: Context) : bool =
    Context.flag Option.clear ctx || (Env.settings ports).Clear = Some true

/// After a prompt asked with keys, erase the one line it left behind (`✔ Question › answer`, or the cancelled
/// line) when `clear` is set. A prompt answered from stdin or by its default drew nothing, so nothing is erased.
let erase (clear: bool) (e: PromptEnv) (result: Result<'a, PromptError>) : Result<'a, PromptError> =
    if clear && Ask.usesKeys e then
        e.Output.Write "\u001b[1A\r\u001b[2K"
    result

/// The options of every prompt command, in the order help lists them.
let args : Arg list = [ failIfNoTtyArg; answersFromStdinArg; clearArg ]

/// Add the shared options to a prompt command.
let withArgs (cmd: Command) : Command = args |> List.fold (fun c a -> c |> Command.arg a) cmd

/// The mapper of the shared options.
let answers (ctx: Context) : Answers =
    if Context.flag Option.answersFromStdin ctx then Answers.Lines
    elif Context.flag Option.failIfNoTty ctx then Answers.KeysOrFail
    else Answers.Keys

/// The prompt environment for `answers`: the screen's (keys at a terminal, the default otherwise), or failing
/// without a terminal, or reading lines from stdin (`Ports.ReadLine`) whatever the terminal and `CI` say.
let env (ports: Ports) (screen: Screen) (answers: Answers) : PromptEnv =
    match answers with
    | Answers.Keys -> screen.Prompt
    | Answers.KeysOrFail -> screen.Prompt |> Ask.withNonInteractive NonInteractive.Fail
    | Answers.Lines ->
        { screen.Prompt with
            Input =
                { IsInputTty = false
                  ReadKey = fun () -> None
                  ReadLine = ports.ReadLine }
            NonInteractive = NonInteractive.Ask }

/// A prompt's result as the handler's: `onAnswer` gives the exit code of an answer. Cancelling exits 130 with no
/// `error:` line (the prompt has already drawn `✘ Question · cancelled`); any other failure is an `error:` line
/// and `ExitCode.ofPromptError`'s code (3 with nobody to ask, 1 when stdin ended).
let finish (onAnswer: 'a -> int) (result: Result<'a, PromptError>) : Result<int, HandlerError> =
    match result with
    | Ok a -> Ok(onAnswer a)
    | Error PromptError.Cancelled -> Ok ExitCode.cancelled
    | Error e -> Error(ExitCode.promptFailure e)

/// The prompt's question: the first positional argument, or `fallback`.
let question (fallback: string) : ArgKey<string> =
    Arg.create "question"
    |> Arg.positional 1
    |> Arg.valueName "QUESTION"
    |> Arg.defaultValue fallback
    |> Arg.help "The question to ask"
    |> Arg.typed Value.string

/// `--height N` of a list prompt that shows `rows` rows without it.
let heightArg (rows: int) : ArgKey<int> =
    Arg.create "height"
    |> Arg.long "height"
    |> Arg.valueName "N"
    |> Arg.validate (fun v ->
        match System.Int32.TryParse v with
        | true, n when n >= 1 -> Ok()
        | _ -> Error "must be a whole number of at least 1")
    |> Arg.help ("How many rows of the list to show at once (default: " + string rows + ")")
    |> Arg.typed Value.int

// ---- a choice answered a line at a time -------------------------------------------------------------------

/// What has been typed on the line, and why the last line was not an answer.
type LineState = { Typed: string; Error: string option }

/// A prompt for answers read a line at a time (`--answers-from-stdin`) that takes the whole line as the answer,
/// where `confirm` and `toggle` would act on each character (`maybe` holds a `y`). `view` draws the question (for a look, width and height),
/// `parse` reads a whole line (an `Error` is shown and the next line read), `fallback` is the machine's default.
let lineChoice
    (title: string)
    (view: Look -> int -> int -> string list)
    (parse: string -> Result<'a, string>)
    (answer: 'a -> string)
    : PromptMachine<LineState, 'a> =
    let init = { Typed = ""; Error = None }
    { Title = title
      Init = init
      Update =
        fun _ _ key state ->
            match key with
            | Key.Character c -> PromptStep.Continue { state with Typed = state.Typed + string c }
            | Key.Enter ->
                match parse (state.Typed.Trim()) with
                | Ok a -> PromptStep.Done a
                | Error e -> PromptStep.Continue { Typed = ""; Error = Some e }
            | Key.Ctrl 'c'
            | Key.Escape -> PromptStep.Abort
            | _ -> PromptStep.Continue state
      View =
        fun look width height state ->
            (state.Error
             |> Option.map (fun e -> Symbols.glyph look.Glyphs Symbol.Failure + " " + e)
             |> Option.toList)
            @ view look width height
      Answer = answer
      Fallback = fun () -> Error "no default"
      HideCursor = false
      Reset = fun s -> { s with Typed = "" } }

/// Whether `text` is `word` or its first letter, ignoring case (`y`, `yes`, `YES`).
let isWord (word: string) (text: string) : bool =
    let t = text.ToLowerInvariant()
    t = word || t = word.Substring(0, 1)
