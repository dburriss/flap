namespace Flap.Console

/// Why a prompt did not produce a value.
[<RequireQualifiedAccess>]
type PromptError =
    /// The user pressed Ctrl+C or Escape.
    | Cancelled
    /// The input ended (EOF) before the prompt was answered.
    | EndOfInput
    /// There was no terminal to ask on and no usable default (or the policy is `Fail`). The text says which
    /// prompt and why, ready to show.
    | NotInteractive of string

/// What a prompt does when it cannot ask: stdin or the output is not a terminal, or the `CI` environment
/// variable is set.
[<RequireQualifiedAccess>]
type NonInteractive =
    /// Take the prompt's default (select: the default item or the first one; multi-select: the items
    /// selected by default). Without a default the prompt fails with `PromptError.NotInteractive`.
    | UseDefault
    /// Always fail with `PromptError.NotInteractive`, even when there is a default.
    | Fail
    /// Ask anyway: on a terminal that is `CI`, ask as usual; without a terminal read the answer from
    /// stdin one line per question (the line is typed into the prompt, so a piped answer works).
    | Ask

/// Where a prompt writes and reads, and what it does when it cannot ask. Build one with `Ask.system ()`
/// (.NET) or `Ask.env`.
type PromptEnv =
    {
        /// Where the prompt is drawn. `Terminal.stderr ()` by default, so stdout stays pipeable.
        Output: Terminal
        /// Where keys and lines come from.
        Input: TerminalInput
        /// What to do when there is no terminal to ask on.
        NonInteractive: NonInteractive
        /// Whether this is a CI run (`Ask.isCi`); CI counts as not interactive.
        IsCi: bool
    }

/// The result of feeding one key to a prompt's state machine.
[<RequireQualifiedAccess>]
type PromptStep<'state, 'a> =
    /// Keep asking, with this new state.
    | Continue of 'state
    /// The answer.
    | Done of 'a
    /// The user cancelled.
    | Abort

/// How the characters typed into a text field are shown.
[<RequireQualifiedAccess>]
type EchoMode =
    /// As typed.
    | Plain
    /// Each character replaced by this one.
    | Masked of char
    /// Nothing at all.
    | Silent

/// A prompt as pure data: the state machine (`Update`), how a state looks (`View`) and how the answer
/// reads once collapsed. `Ask.run` drives one on a `PromptEnv`. Build one with a prompt module such as
/// `Ask.Text.machine`.
type PromptMachine<'state, 'a> =
    {
        /// The question, used in the collapsed line and in errors.
        Title: string
        /// The state before any key.
        Init: 'state
        /// State and key to the next step. Pure.
        Update: Key -> 'state -> PromptStep<'state, 'a>
        /// The lines to draw for a state, for a colour level and a width. Pure. The cursor ends on the last
        /// line, so a prompt that takes typed input puts its input line last.
        View: ColourLevel -> int -> 'state -> string list
        /// The answer as shown in the collapsed line, `✔ Title › answer`.
        Answer: 'a -> string
        /// What to take when no terminal is available (`NonInteractive.UseDefault`): the default, or the
        /// reason there is none.
        Fallback: unit -> Result<'a, string>
        /// Hide the terminal cursor while the prompt is drawn (restored afterwards).
        HideCursor: bool
    }

module Ask =

    // ---- styling shared by the prompts -------------------------------------------------------------------

    let private paint (level: ColourLevel) (f: Style -> Style) (text: string) : string =
        Style.renderAt level (f Style.empty) text

    let private questionMark level = paint level (Style.fg Cyan >> Style.bold) "?"
    let private dim level text = paint level Style.dim text
    let private accent level text = paint level (Style.fg Cyan) text
    let private tick level = paint level (Style.fg Green) "✔"
    let private cross level = paint level (Style.fg Red) "✘"
    let private arrow level = dim level "›"

    /// The last `room` characters of `text` (the end is where the cursor is).
    let private tail (room: int) (text: string) : string =
        if room < 1 then ""
        elif text.Length > room then text.Substring(text.Length - room)
        else text

    let private echoed (echo: EchoMode) (buffer: string) : string =
        match echo with
        | EchoMode.Plain -> buffer
        | EchoMode.Masked c -> String.replicate buffer.Length (string c)
        | EchoMode.Silent -> ""

    /// The line `? message hint › typed`, shortened from the left so the end of the input stays visible.
    let private inputLine (level: ColourLevel) (width: int) (message: string) (hint: string) (shown: string) : string =
        let hintPlain = if hint = "" then "" else " " + hint
        let room = width - 1 - Width.display ("? " + message + hintPlain + " › ")

        questionMark level
        + " "
        + paint level Style.bold message
        + (if hint = "" then "" else " " + dim level hint)
        + " "
        + arrow level
        + " "
        + tail room shown

    let private errorLine (level: ColourLevel) (error: string) : string =
        cross level + " " + paint level (Style.fg Red) error

    /// The line left behind once a prompt is answered: `✔ Name › Devon`.
    let private answeredLine (level: ColourLevel) (width: int) (title: string) (answer: string) : string =
        let room = width - 1 - Width.display ("✔ " + title + " › ")
        tick level + " " + title + " " + arrow level + " " + accent level (Width.truncate (max 1 room) answer)

    /// The line left behind when a prompt is cancelled: `✘ Name · cancelled`.
    let private cancelledLine (level: ColourLevel) (title: string) : string =
        cross level + " " + title + " " + dim level "· cancelled"

    // ---- text --------------------------------------------------------------------------------------------

    /// A text prompt: a default taken on empty input, a parser that turns the text into a value (or an error
    /// that is shown while it asks again), and optional masking.
    module Text =

        /// What to ask and how to read the answer.
        type Config<'T> =
            {
                /// The question.
                Message: string
                /// Shown in brackets and taken when the answer is empty.
                Default: string option
                /// Turns the answer (or the default) into a value. An `Error` is shown and the prompt asks again.
                Parse: string -> Result<'T, string>
                /// How typed characters are shown.
                Echo: EchoMode
            }

        /// The typed text and the error from the last Enter, if any.
        type State = { Buffer: string; Error: string option }

        /// A prompt for any string (empty included).
        let config (message: string) : Config<string> =
            { Message = message
              Default = None
              Parse = Ok
              Echo = EchoMode.Plain }

        /// Take `value` when the answer is empty, and show it as `(value)`.
        let withDefault (value: string) (cfg: Config<'T>) : Config<'T> = { cfg with Default = Some value }

        /// Turn the answer into a value with `parse`, for example `Value.int`. Replaces any earlier parser.
        let withParser (parse: string -> Result<'U, string>) (cfg: Config<'T>) : Config<'U> =
            { Message = cfg.Message
              Default = cfg.Default
              Parse = parse
              Echo = cfg.Echo }

        /// Show each typed character as `mask`.
        let masked (mask: char) (cfg: Config<'T>) : Config<'T> = { cfg with Echo = EchoMode.Masked mask }

        /// A parser that rejects an empty or blank answer.
        let nonEmpty (text: string) : Result<string, string> =
            if System.String.IsNullOrWhiteSpace text then
                Error "a value is required"
            else
                Ok text

        let init: State = { Buffer = ""; Error = None }

        /// Edit the buffer, or on Enter parse it. Typing, Backspace and Ctrl+U edit; Ctrl+C and Escape (and
        /// Ctrl+D on an empty buffer) cancel. Any edit clears the error. Pure.
        let update (cfg: Config<'T>) (key: Key) (state: State) : PromptStep<State, 'T * string> =
            match key with
            | Key.Character c ->
                PromptStep.Continue
                    { Buffer = state.Buffer + string c
                      Error = None }
            | Key.Backspace when state.Buffer.Length > 0 ->
                PromptStep.Continue
                    { Buffer = state.Buffer.Substring(0, state.Buffer.Length - 1)
                      Error = None }
            | Key.Ctrl 'u' -> PromptStep.Continue init
            | Key.Ctrl 'c'
            | Key.Escape -> PromptStep.Abort
            | Key.Ctrl 'd' when state.Buffer = "" -> PromptStep.Abort
            | Key.Enter ->
                let raw =
                    match state.Buffer, cfg.Default with
                    | "", Some d -> d
                    | b, _ -> b

                match cfg.Parse raw with
                | Ok v -> PromptStep.Done(v, raw)
                | Error e -> PromptStep.Continue { state with Error = Some e }
            | _ -> PromptStep.Continue state

        /// The lines for a state: the error (if any), then the input line.
        let view (cfg: Config<'T>) (level: ColourLevel) (width: int) (state: State) : string list =
            let hint =
                match cfg.Default with
                | Some d -> "(" + d + ")"
                | None -> ""

            (state.Error |> Option.map (errorLine level) |> Option.toList)
            @ [ inputLine level width cfg.Message hint (echoed cfg.Echo state.Buffer) ]

        /// The prompt as a `PromptMachine`; its answer is the value and the text it came from.
        let machine (cfg: Config<'T>) : PromptMachine<State, 'T * string> =
            { Title = cfg.Message
              Init = init
              Update = update cfg
              View = view cfg
              Answer =
                (fun (_, raw) ->
                    match cfg.Echo with
                    | EchoMode.Plain -> raw
                    | _ -> "********")
              Fallback =
                (fun () ->
                    match cfg.Default with
                    | Some d ->
                        match cfg.Parse d with
                        | Ok v -> Ok(v, d)
                        | Error e -> Error("the default is not valid: " + e)
                    | None -> Error "no default")
              HideCursor = false }

    // ---- confirm -----------------------------------------------------------------------------------------

    /// A yes/no prompt: `y` or `n` answers at once, Enter takes the default.
    module Confirm =

        /// What to ask and what Enter means.
        type Config = { Message: string; Default: bool }

        /// Ask `message`; Enter means `defaultValue`.
        let config (message: string) (defaultValue: bool) : Config =
            { Message = message
              Default = defaultValue }

        /// `[Y/n]` when the default is yes, `[y/N]` when it is no.
        let hint (defaultValue: bool) : string = if defaultValue then "[Y/n]" else "[y/N]"

        /// `y`/`Y` is yes, `n`/`N` is no, Enter is the default, Ctrl+C and Escape cancel. Pure.
        let update (cfg: Config) (key: Key) (_: unit) : PromptStep<unit, bool> =
            match key with
            | Key.Character('y' | 'Y') -> PromptStep.Done true
            | Key.Character('n' | 'N') -> PromptStep.Done false
            | Key.Enter -> PromptStep.Done cfg.Default
            | Key.Ctrl 'c'
            | Key.Escape -> PromptStep.Abort
            | _ -> PromptStep.Continue()

        let view (cfg: Config) (level: ColourLevel) (width: int) (_: unit) : string list =
            [ inputLine level width cfg.Message (hint cfg.Default) "" ]

        let machine (cfg: Config) : PromptMachine<unit, bool> =
            { Title = cfg.Message
              Init = ()
              Update = update cfg
              View = view cfg
              Answer = (fun yes -> if yes then "Yes" else "No")
              Fallback = (fun () -> Ok cfg.Default)
              HideCursor = false }

    // ---- running a machine -------------------------------------------------------------------------------

    /// A `PromptEnv` for any output and input, with `NonInteractive.UseDefault` and not CI. For tests and
    /// other platforms; on .NET use `system`.
    let env (output: Terminal) (input: TerminalInput) : PromptEnv =
        { Output = output
          Input = input
          NonInteractive = NonInteractive.UseDefault
          IsCi = false }

    /// Choose what prompts do when there is no terminal to ask on.
    let withNonInteractive (policy: NonInteractive) (e: PromptEnv) : PromptEnv = { e with NonInteractive = policy }

    /// Treat the run as CI (or not).
    let withCi (isCi: bool) (e: PromptEnv) : PromptEnv = { e with IsCi = isCi }

    /// Whether `lookup` says this is a CI run: `CI` is set to anything but empty, `0` or `false`. Pure.
    let isCi (lookup: string -> string option) : bool =
        match lookup "CI" with
        | Some v -> v <> "" && v <> "0" && v.ToLowerInvariant() <> "false"
        | None -> false

    /// A short sentence for a prompt error, ready to print.
    let describe (error: PromptError) : string =
        match error with
        | PromptError.Cancelled -> "cancelled"
        | PromptError.EndOfInput -> "no more input"
        | PromptError.NotInteractive message -> message

    let private hideCursor = "\u001b[?25l"
    let private showCursor = "\u001b[?25h"

    let private up (lines: int) : string =
        if lines > 1 then "\u001b[" + string (lines - 1) + "A" else ""

    /// Ask with single key presses, redrawing in place, then collapse to one line.
    let private runKeys (e: PromptEnv) (m: PromptMachine<'s, 'a>) : Result<'a, PromptError> =
        let level = e.Output.ColourLevel
        let width = max 20 (e.Output.Width())
        let drawn = ref 0

        let draw (state: 's) =
            let lines = m.View level width state
            e.Output.Write(up drawn.Value + "\r\u001b[J" + String.concat "\n" lines)
            drawn.Value <- List.length lines

        let finish (line: string) = e.Output.Write(up drawn.Value + "\r\u001b[J" + line + "\n")

        let rec loop (state: 's) =
            match e.Input.ReadKey() with
            | None ->
                finish ""
                Error PromptError.EndOfInput
            | Some key ->
                match m.Update key state with
                | PromptStep.Continue next ->
                    draw next
                    loop next
                | PromptStep.Done a ->
                    finish (answeredLine level width m.Title (m.Answer a))
                    Ok a
                | PromptStep.Abort ->
                    finish (cancelledLine level m.Title)
                    Error PromptError.Cancelled

        try
            if m.HideCursor then
                e.Output.Write hideCursor

            draw m.Init
            loop m.Init
        finally
            if m.HideCursor then
                e.Output.Write showCursor

    /// Ask on a pipe: show the prompt, read a line, type it into the machine and press Enter. An answer the
    /// machine rejects is shown with its error and asked for again.
    let private runLines (e: PromptEnv) (m: PromptMachine<'s, 'a>) : Result<'a, PromptError> =
        let width = max 20 (e.Output.Width())

        let show (state: 's) =
            e.Output.Write(String.concat "\n" (m.View NoColour width state) + "\n> ")

        let feed (line: string) (state: 's) : PromptStep<'s, 'a> =
            let typed =
                line
                |> Seq.fold
                    (fun step c ->
                        match step with
                        | PromptStep.Continue s -> m.Update (Key.Character c) s
                        | other -> other)
                    (PromptStep.Continue state)

            match typed with
            | PromptStep.Continue s -> m.Update Key.Enter s
            | other -> other

        let rec loop () =
            show m.Init

            match e.Input.ReadLine() with
            | None ->
                e.Output.Write "\n"
                Error PromptError.EndOfInput
            | Some line ->
                match feed line m.Init with
                | PromptStep.Done a -> Ok a
                | PromptStep.Abort -> Error PromptError.Cancelled
                | PromptStep.Continue s ->
                    e.Output.Write(String.concat "\n" (m.View NoColour width s) + "\n")
                    loop ()

        loop ()

    /// Run a prompt. On a terminal (stdin and the output are terminals, and it is not CI) it draws the
    /// prompt and reads keys. Otherwise it follows `NonInteractive`: `UseDefault` takes the default or fails
    /// with `PromptError.NotInteractive`, `Fail` always fails, `Ask` reads a line from stdin per question.
    /// Cancelling returns `Error PromptError.Cancelled`; nothing throws.
    let run (e: PromptEnv) (m: PromptMachine<'s, 'a>) : Result<'a, PromptError> =
        let canKeys = e.Input.IsInputTty && e.Output.IsTty

        match e.NonInteractive with
        | _ when canKeys && not e.IsCi -> runKeys e m
        | NonInteractive.Ask when canKeys -> runKeys e m
        | NonInteractive.Ask -> runLines e m
        | NonInteractive.UseDefault ->
            match m.Fallback() with
            | Ok a -> Ok a
            | Error reason -> Error(PromptError.NotInteractive(m.Title + ": not interactive and " + reason))
        | NonInteractive.Fail -> Error(PromptError.NotInteractive(m.Title + ": not interactive"))

    // ---- asking ------------------------------------------------------------------------------------------

    /// Ask for text, or any value the config's parser produces (`Text.withParser`).
    let text (e: PromptEnv) (cfg: Text.Config<'T>) : Result<'T, PromptError> =
        run e (Text.machine cfg) |> Result.map fst

    /// Ask a yes/no question; Enter takes the default.
    let confirm (e: PromptEnv) (cfg: Confirm.Config) : Result<bool, PromptError> = run e (Confirm.machine cfg)

    /// Use `value` when it is there (the argument was given), otherwise ask. This is "pass `--name` or
    /// answer the prompt":
    /// `Ask.ifMissing (Matches.tryString "name" m) (fun () -> Ask.text env (Ask.Text.config "Name"))`.
    let ifMissing (value: 'T option) (ask: unit -> Result<'T, PromptError>) : Result<'T, PromptError> =
        match value with
        | Some v -> Ok v
        | None -> ask ()

#if !FABLE_COMPILER
    /// The real thing: prompts on stderr (so stdout stays pipeable), keys from stdin, and
    /// `NonInteractive.UseDefault`. `CI` in the environment counts as not interactive. .NET only.
    let system () : PromptEnv =
        { Output = Terminal.stderr ()
          Input = TerminalInput.system ()
          NonInteractive = NonInteractive.UseDefault
          IsCi =
            isCi (fun name ->
                match System.Environment.GetEnvironmentVariable name with
                | null -> None
                | v -> Some v) }
#endif
