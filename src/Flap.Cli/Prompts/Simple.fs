/// The simple prompts: `input`, `password`, `confirm` and `toggle`. Each is drawn on stderr and prints only its
/// answer on stdout, newline-terminated (`confirm` prints nothing: its answer is the exit code, 0 for yes and 1
/// for no, so it works in `if`). With nobody to ask (no terminal, `--non-interactive`, `FLAP_NON_INTERACTIVE`,
/// `CI`) the `--default` is taken, or the run exits 3; `password` never has a default. See `Shared` for
/// `--fail-if-no-tty` and `--answers-from-stdin`.
module Flap.Cli.Prompts.Simple

open System
open System.Text.RegularExpressions
open Flap
open Flap.Console
open Flap.Cli
open Flap.Cli.Prompts.Shared

// ---- helpers (pure) ---------------------------------------------------------------------------------------

let private defaultArg (valueName: string) (help: string) : ArgKey<string> =
    Arg.create "default"
    |> Arg.long "default"
    |> Arg.valueName valueName
    |> Arg.help help
    |> Arg.typed Value.string

let private requiredArg : Arg =
    Arg.create "required"
    |> Arg.long "required"
    |> Arg.flag
    |> Arg.help "Reject an empty answer"

/// The fallback of a prompt with nobody to ask: its default, or the reason there is none.
let private orNoDefault (value: 'a option) : Result<'a, string> =
    match value with
    | Some v -> Ok v
    | None -> Error "no default"

/// The whole of `text` matches `pattern`.
let private matchesAll (pattern: string) (text: string) : bool =
    Regex.IsMatch(text, "\\A(?:" + pattern + ")\\z")

let private validRegex (pattern: string) : Result<unit, string> =
    try
        Regex(pattern) |> ignore
        Ok()
    with _ ->
        Error("'" + pattern + "' is not a valid regular expression")

/// Reads a typed answer: rejects an empty one when `required`, and one the `pattern` does not match.
let answerParser (required: bool) (pattern: string option) (text: string) : Result<string, string> =
    if required && String.IsNullOrWhiteSpace text then
        Error "a value is required"
    else
        match pattern with
        | Some p when not (matchesAll p text) -> Error("the answer must match " + p)
        | _ -> Ok text

/// Draw `text` after the input line while nothing is typed, in the theme's placeholder style, with the cursor
/// moved back to where typing starts. Only for prompts asked with keys: it moves the cursor.
let withPlaceholder (text: string) (m: PromptMachine<Ask.Text.State, 'a>) : PromptMachine<Ask.Text.State, 'a> =
    { m with
        View =
            fun look width height state ->
                let lines = m.View look width height state
                match List.rev lines with
                | last :: before when state.Buffer = "" && text <> "" ->
                    let room = width - 1 - Width.display last
                    if room < 2 then
                        lines
                    else
                        let shown = Width.truncateWith (Symbols.glyph look.Glyphs Symbol.Ellipsis) room text
                        let painted = Style.renderAt look.Level (Theme.styleOf ThemeElement.Placeholder look.Theme) shown
                        List.rev ((last + painted + "\u001b[" + string (Width.display shown) + "D") :: before)
                | _ -> lines }

// ---- input ------------------------------------------------------------------------------------------------

/// What `flap input` was asked to do.
type Input =
    { Question: string
      Default: string option
      Placeholder: string option
      Pattern: string option
      Required: bool
      Answers: Answers }

let private inputQuestion = question "Input"
let private inputDefault = defaultArg "TEXT" "The answer to take on an empty answer, and with nobody to ask"

let private placeholder =
    Arg.create "placeholder"
    |> Arg.long "placeholder"
    |> Arg.valueName "TEXT"
    |> Arg.help "A hint shown while nothing is typed"
    |> Arg.typed Value.string

let private pattern =
    Arg.create "pattern"
    |> Arg.long "pattern"
    |> Arg.valueName "REGEX"
    |> Arg.validate validRegex
    |> Arg.help "Accept only an answer the regular expression matches as a whole (the default too)"
    |> Arg.typed Value.string

let mapInput (ctx: Context) : Input =
    { Question = Context.get inputQuestion ctx
      Default = Context.tryGet inputDefault ctx
      Placeholder = Context.tryGet placeholder ctx
      Pattern = Context.tryGet pattern ctx
      Required = Context.flag "required" ctx
      Answers = answers ctx }

let private input (ports: Ports) : Command =
    Command.create "input"
    |> Command.about "Ask for a line of text and print it"
    |> Command.argKey inputQuestion
    |> Command.argKey inputDefault
    |> Command.argKey placeholder
    |> Command.argKey pattern
    |> Command.arg requiredArg
    |> withArgs
    |> Command.handlerResult (fun ctx ->
        let cmd = mapInput ctx
        let screen = Env.ofContext ports ctx
        let cfg =
            Ask.Text.config cmd.Question
            |> (match cmd.Default with
                | Some d -> Ask.Text.withDefault d
                | None -> id)
            |> Ask.Text.withParser (answerParser cmd.Required cmd.Pattern)
        let machine =
            match cmd.Placeholder, cmd.Answers with
            | Some p, (Answers.Keys | Answers.KeysOrFail) -> Ask.Text.machine cfg |> withPlaceholder p
            | _ -> Ask.Text.machine cfg
        let e = env ports screen cmd.Answers
        Ask.run e machine
        |> erase (clearing ports ctx) e
        |> finish (fun (value, _) ->
            screen.Out.Write(value + "\n")
            ExitCode.ok))

// ---- password ---------------------------------------------------------------------------------------------

/// What `flap password` was asked to do. There is no default: a secret is never taken from one.
type Password =
    { Question: string
      Confirm: bool
      Required: bool
      Answers: Answers }

let private passwordQuestion = question "Password"

let private confirmTwice : Arg =
    Arg.create "confirm"
    |> Arg.long "confirm"
    |> Arg.flag
    |> Arg.help "Ask a second time and require both answers to match"

let mapPassword (ctx: Context) : Password =
    { Question = Context.get passwordQuestion ctx
      Confirm = Context.flag "confirm" ctx
      Required = Context.flag "required" ctx
      Answers = answers ctx }

let private password (ports: Ports) : Command =
    Command.create "password"
    |> Command.about "Ask for a secret without showing it, and print it"
    |> Command.argKey passwordQuestion
    |> Command.arg confirmTwice
    |> Command.arg requiredArg
    |> withArgs
    |> Command.handlerResult (fun ctx ->
        let cmd = mapPassword ctx
        let screen = Env.ofContext ports ctx
        let cfg =
            Ask.Password.config cmd.Question
            |> (if cmd.Confirm then Ask.Password.withConfirm else id)
            |> (if cmd.Required then Ask.Password.withValidation Ask.Text.nonEmpty else id)
        let machine =
            { Ask.Password.machine cfg with
                Fallback = fun () -> Error "a password never has a default (pipe it in with --answers-from-stdin)" }
        let e = env ports screen cmd.Answers
        Ask.run e machine
        |> erase (clearing ports ctx) e
        |> finish (fun secret ->
            screen.Out.Write(secret + "\n")
            ExitCode.ok))

// ---- confirm ----------------------------------------------------------------------------------------------

/// What `flap confirm` was asked to do.
type Confirm =
    { Question: string
      /// `--default yes|no`. Enter at a terminal takes it, or no when there is none.
      Default: bool option
      Answers: Answers }

let private confirmQuestion = question "Are you sure?"

let private confirmDefault =
    Arg.create "default"
    |> Arg.long "default"
    |> Arg.valueName "ANSWER"
    |> Arg.possibleValues [ "yes"; "no" ]
    |> Arg.help "The answer Enter takes and the answer with nobody to ask; without it Enter means no and nobody to ask exits 3"
    |> Arg.typed (fun v -> Ok(v = "yes"))

let mapConfirm (ctx: Context) : Confirm =
    { Question = Context.get confirmQuestion ctx
      Default = Context.tryGet confirmDefault ctx
      Answers = answers ctx }

/// Reads a whole answer line: yes, no, their first letters, or empty for `onEnter`.
let confirmLine (onEnter: bool) (line: string) : Result<bool, string> =
    if line = "" then Ok onEnter
    elif isWord "yes" line then Ok true
    elif isWord "no" line then Ok false
    else Error "answer yes or no"

/// Ask the confirm question: keys a press at a time (with nobody to ask, the `--default`, failing without one),
/// or whole lines from stdin.
let askConfirm (e: PromptEnv) (cmd: Confirm) : Result<bool, PromptError> =
    let cfg = Ask.Confirm.config cmd.Question (Option.defaultValue false cmd.Default)
    let keys = Ask.Confirm.machine cfg
    match cmd.Answers with
    | Answers.Lines -> Ask.run e (lineChoice cmd.Question (fun look width height -> keys.View look width height ()) (confirmLine cfg.Default) keys.Answer)
    | Answers.Keys
    | Answers.KeysOrFail -> Ask.run e { keys with Fallback = fun () -> orNoDefault cmd.Default }

let private confirm (ports: Ports) : Command =
    Command.create "confirm"
    |> Command.about "Ask a yes/no question: exit 0 for yes, 1 for no"
    |> Command.argKey confirmQuestion
    |> Command.argKey confirmDefault
    |> withArgs
    |> Command.handlerResult (fun ctx ->
        let cmd = mapConfirm ctx
        let screen = Env.ofContext ports ctx
        let e = env ports screen cmd.Answers
        askConfirm e cmd
        |> erase (clearing ports ctx) e
        |> finish (fun yes -> if yes then ExitCode.ok else ExitCode.failure))

// ---- toggle -----------------------------------------------------------------------------------------------

/// What `flap toggle` was asked to do.
type Toggle =
    { Question: string
      Affirmative: string
      Negative: string
      /// `--default LABEL`, as given (checked against the labels by `toggleDefault`).
      Default: string option
      /// `--option LABEL`, repeated: two or more labels to choose from instead of the two of
      /// `--affirmative` and `--negative`.
      Options: string list
      Answers: Answers }

let private toggleQuestion = question "Are you sure?"
let private toggleDefault = defaultArg "LABEL" "The label highlighted first, and the answer with nobody to ask"

let private affirmative =
    Arg.create "affirmative"
    |> Arg.long "affirmative"
    |> Arg.valueName "LABEL"
    |> Arg.defaultValue "Yes"
    |> Arg.help "The first label"
    |> Arg.typed Value.string

let private negative =
    Arg.create "negative"
    |> Arg.long "negative"
    |> Arg.valueName "LABEL"
    |> Arg.defaultValue "No"
    |> Arg.help "The second label"
    |> Arg.typed Value.string

let private optionArg =
    Arg.create "option"
    |> Arg.long "option"
    |> Arg.append
    |> Arg.valueName "LABEL"
    |> Arg.conflictsWith "affirmative"
    |> Arg.conflictsWith "negative"
    |> Arg.help "A label to choose from; repeat it for two or more (instead of --affirmative and --negative)"
    |> Arg.typed Value.string

let mapToggle (ctx: Context) : Toggle =
    { Question = Context.get toggleQuestion ctx
      Affirmative = Context.get affirmative ctx
      Negative = Context.get negative ctx
      Default = Context.tryGet toggleDefault ctx
      Options = Context.getAll optionArg ctx
      Answers = answers ctx }

/// Which label `text` names: the label itself (any case), `true` for the first and `false` for the second.
let toggleLabel (cmd: Toggle) (text: string) : bool option =
    let same (a: string) (b: string) = String.Equals(a, b, StringComparison.OrdinalIgnoreCase)
    if same text cmd.Affirmative then Some true
    elif same text cmd.Negative then Some false
    else None

/// Reads a whole answer line: a label, yes or no (or their first letters), or empty for `onEnter`.
let toggleLine (cmd: Toggle) (onEnter: bool) (line: string) : Result<bool, string> =
    if line = "" then
        Ok onEnter
    else
        match toggleLabel cmd line with
        | Some b -> Ok b
        | None when isWord "yes" line -> Ok true
        | None when isWord "no" line -> Ok false
        | None -> Error("answer " + cmd.Affirmative + " or " + cmd.Negative)

/// Ask the toggle question for a `--default` already read (`first`: which label it named, if any): keys a press
/// at a time (with nobody to ask, the default, failing without one), or whole lines from stdin.
let askToggle (e: PromptEnv) (cmd: Toggle) (first: bool option) : Result<bool, PromptError> =
    let cfg =
        Ask.Toggle.config cmd.Question (Option.defaultValue true first)
        |> Ask.Toggle.withLabels cmd.Affirmative cmd.Negative
    let keys = Ask.Toggle.machine cfg
    match cmd.Answers with
    | Answers.Lines -> Ask.run e (lineChoice cmd.Question (fun look width height -> keys.View look width height cfg.Default) (toggleLine cmd cfg.Default) keys.Answer)
    | Answers.Keys
    | Answers.KeysOrFail -> Ask.run e { keys with Fallback = fun () -> orNoDefault first }

// ---- toggle with --option: any number of labels -------------------------------------------------------------

let private same (a: string) (b: string) = String.Equals(a, b, StringComparison.OrdinalIgnoreCase)

/// The position of the label `text` names, ignoring case.
let optionIndex (options: string list) (text: string) : int option = options |> List.tryFindIndex (same text)

/// The position of the only label that starts with `c`, ignoring case; none when no label or several do.
let optionByLetter (options: string list) (c: char) : int option =
    let starts =
        options
        |> List.indexed
        |> List.filter (fun (_, l) -> l <> "" && Char.ToLowerInvariant l.[0] = Char.ToLowerInvariant c)
    match starts with
    | [ (i, _) ] -> Some i
    | _ -> None

/// Labels side by side with one highlighted (the state is its position). Left and Right (Tab too) move the
/// highlight and wrap around; Enter takes it; a letter that starts exactly one label takes that label at
/// once; Ctrl+C and Escape cancel. Pure.
let optionsMachine (question: string) (options: string list) (first: int) : PromptMachine<int, int> =
    let n = List.length options
    let choice (look: Look) (highlighted: bool) (label: string) =
        if highlighted then
            if look.Level = NoColour then "[" + label + "]"
            else Style.renderAt look.Level (Style.inverse (Theme.styleOf ThemeElement.Accent look.Theme)) (" " + label + " ")
        elif look.Level = NoColour then " " + label + " "
        else Style.renderAt look.Level (Theme.styleOf ThemeElement.Muted look.Theme) (" " + label + " ")
    { Title = question
      Init = first
      Update =
        fun _ _ key i ->
            match key with
            | Key.Left -> PromptStep.Continue((i - 1 + n) % n)
            | Key.Right
            | Key.Tab -> PromptStep.Continue((i + 1) % n)
            | Key.Enter -> PromptStep.Done i
            | Key.Ctrl 'c'
            | Key.Escape -> PromptStep.Abort
            | Key.Character c ->
                match optionByLetter options c with
                | Some j -> PromptStep.Done j
                | None -> PromptStep.Continue i
            | _ -> PromptStep.Continue i
      View =
        fun look width _ i ->
            let mark = Style.renderAt look.Level (Style.bold (Theme.styleOf ThemeElement.Accent look.Theme)) "?"
            let head = mark + " " + Style.renderAt look.Level (Style.bold Style.empty) question + "  "
            let room = max 2 (width - 1 - Width.display ("? " + question + "  "))
            let each = max 1 ((room - 3 * n) / n)
            let fit label = Width.truncateWith (Symbols.glyph look.Glyphs Symbol.Ellipsis) each label
            [ head + (options |> List.mapi (fun j l -> choice look (j = i) (fit l)) |> String.concat " ") ]
      Answer = fun i -> List.item i options
      Fallback = fun () -> Error "no default"
      HideCursor = true
      Reset = fun _ -> first }

/// Reads a whole answer line for `--option` labels: a label (any case), or empty for `onEnter`.
let optionLine (options: string list) (onEnter: int) (line: string) : Result<int, string> =
    if line = "" then
        Ok onEnter
    else
        match optionIndex options line with
        | Some i -> Ok i
        | None -> Error("answer one of " + String.concat ", " options)

/// Ask the `--option` question for a `--default` already read (`first`: its position, if any): keys a press at
/// a time (with nobody to ask, the default, failing without one), or whole lines from stdin.
let askOptions (e: PromptEnv) (cmd: Toggle) (first: int option) : Result<string, PromptError> =
    let start = Option.defaultValue 0 first
    let keys = optionsMachine cmd.Question cmd.Options start
    let label (i: int) = List.item i cmd.Options
    match cmd.Answers with
    | Answers.Lines ->
        Ask.run e (lineChoice cmd.Question (fun look width height -> keys.View look width height start) (optionLine cmd.Options start) label)
        |> Result.map label
    | Answers.Keys
    | Answers.KeysOrFail -> Ask.run e { keys with Fallback = fun () -> orNoDefault first } |> Result.map label

let private usageError (message: string) : HandlerError =
    HandlerError.fail message |> HandlerError.withCode ExitCode.usage

let private runOptions (ports: Ports) (ctx: Context) (cmd: Toggle) : Result<int, HandlerError> =
    let first =
        match cmd.Options, cmd.Default with
        | [ _ ], _ -> Error(usageError "--option needs at least two labels")
        | _, None -> Ok None
        | _, Some d ->
            match optionIndex cmd.Options d with
            | Some i -> Ok(Some i)
            | None -> Error(usageError ("--default '" + d + "' is not one of the --option labels"))
    match first with
    | Error e -> Error e
    | Ok first ->
        let screen = Env.ofContext ports ctx
        let e = env ports screen cmd.Answers
        askOptions e cmd first
        |> erase (clearing ports ctx) e
        |> finish (fun label ->
            screen.Out.Write(label + "\n")
            ExitCode.ok)

let private toggle (ports: Ports) : Command =
    Command.create "toggle"
    |> Command.about "Choose one of two or more labels and print it"
    |> Command.argKey toggleQuestion
    |> Command.argKey affirmative
    |> Command.argKey negative
    |> Command.argKey optionArg
    |> Command.argKey toggleDefault
    |> withArgs
    |> Command.handlerResult (fun ctx ->
        let cmd = mapToggle ctx
        if not cmd.Options.IsEmpty then runOptions ports ctx cmd else
        let first =
            match cmd.Default with
            | None -> Ok None
            | Some d ->
                match toggleLabel cmd d with
                | Some b -> Ok(Some b)
                | None ->
                    Error(
                        HandlerError.fail ("--default '" + d + "' is neither '" + cmd.Affirmative + "' nor '" + cmd.Negative + "'")
                        |> HandlerError.withCode ExitCode.usage
                    )
        match first with
        | Error e -> Error e
        | Ok first ->
            let screen = Env.ofContext ports ctx
            let e = env ports screen cmd.Answers
            askToggle e cmd first
            |> erase (clearing ports ctx) e
            |> finish (fun yes ->
                screen.Out.Write((if yes then cmd.Affirmative else cmd.Negative) + "\n")
                ExitCode.ok))

/// The simple prompt commands, in the order help lists them.
let commands (ports: Ports) : Command list = [ input ports; password ports; confirm ports; toggle ports ]
