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
    /// The editor could not be started or exited with an error (`Ask.editor`). The text says why.
    | EditorFailed of string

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

/// How a prompt is drawn: the colour level of the terminal, its theme (already converted to that level) and the
/// glyphs to use (`✔`, `✘`, `›`, `❯`, `◉`, `•` or their ASCII forms).
type Look =
    { Level: ColourLevel
      Theme: Theme
      Glyphs: GlyphSet }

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
        /// The terminal's width and height, a key and the state to the next step. Pure. The size is there for a
        /// key that moves by a page (PageUp and PageDown in a list move by the rows that fit).
        Update: int -> int -> Key -> 'state -> PromptStep<'state, 'a>
        /// The lines to draw for a state, for a look and the terminal's width and height. Pure. The cursor ends on
        /// the last line, so a prompt that takes typed input puts its input line last. A frame taller than the
        /// height is cut to fit (a list keeps its first rows, other prompts their last), so a prompt that pages
        /// should show no more rows than fit. Asked on a pipe, where nothing is redrawn, the height is
        /// `System.Int32.MaxValue`.
        View: Look -> int -> int -> 'state -> string list
        /// The answer as shown in the collapsed line, `✔ Title › answer`.
        Answer: 'a -> string
        /// What to take when no terminal is available (`NonInteractive.UseDefault`): the default, or the
        /// reason there is none.
        Fallback: unit -> Result<'a, string>
        /// Hide the terminal cursor while the prompt is drawn (restored afterwards).
        HideCursor: bool
        /// The state to ask from again after a line typed on a pipe did not finish the prompt (an error, or
        /// the confirmation step of a password): typed text is dropped, what was learnt is kept.
        Reset: 'state -> 'state
    }

module Ask =

    // ---- styling shared by the prompts -------------------------------------------------------------------

    /// How to draw on `term`: its colour level, its theme converted to that level and its glyphs.
    let look (term: Terminal) : Look =
        { Level = term.ColourLevel
          Theme = Theme.downgrade term.ColourLevel term.Theme
          Glyphs = term.Glyphs }

    /// The look of the default theme with Unicode glyphs on a terminal at `level`.
    let defaultLook (level: ColourLevel) : Look =
        { Level = level
          Theme = Theme.downgrade level Theme.defaultTheme
          Glyphs = GlyphSet.Unicode }

    let private paint (look: Look) (f: Style -> Style) (text: string) : string =
        Style.renderAt look.Level (f Style.empty) text

    // An element of the theme, with attributes added on top.
    let private themed (look: Look) (element: ThemeElement) (f: Style -> Style) (text: string) : string =
        Style.renderAt look.Level (f (Theme.styleOf element look.Theme)) text

    let private questionMark (look: Look) = themed look ThemeElement.Accent Style.bold "?"
    let private dim (look: Look) text = themed look ThemeElement.Muted id text
    let private accent (look: Look) text = themed look ThemeElement.Accent id text
    let private sym (look: Look) (symbol: Symbol) = Symbols.glyph look.Glyphs symbol
    let private tick (look: Look) = themed look ThemeElement.Success id (sym look Symbol.Success)
    let private cross (look: Look) = themed look ThemeElement.Failure id (sym look Symbol.Failure)
    let private arrow (look: Look) = dim look (sym look Symbol.Prompt)

    /// The last `room` columns of `text` (the end is where the cursor is), cut between grapheme clusters.
    let private tail (room: int) (text: string) : string =
        if room < 1 then "" else Width.takeEndColumns room text

    // The default mask `•` is drawn as `*` with ASCII glyphs; a mask you chose is kept.
    let private echoed (look: Look) (echo: EchoMode) (buffer: string) : string =
        match echo with
        | EchoMode.Plain -> buffer
        | EchoMode.Masked c ->
            let shown = if c = '•' then sym look Symbol.Mask else string c
            String.replicate buffer.Length shown
        | EchoMode.Silent -> ""

    /// The line `? message hint › typed`, shortened from the left so the end of the input stays visible.
    let private inputLine (look: Look) (width: int) (message: string) (hint: string) (shown: string) : string =
        let hintPlain = if hint = "" then "" else " " + hint
        let room = width - 1 - Width.display ("? " + message + hintPlain + " " + sym look Symbol.Prompt + " ")

        questionMark look
        + " "
        + paint look Style.bold message
        + (if hint = "" then "" else " " + dim look hint)
        + " "
        + arrow look
        + " "
        + tail room shown

    let private errorLine (look: Look) (error: string) : string =
        cross look + " " + themed look ThemeElement.Failure id error

    /// The line left behind once a prompt is answered: `✔ Name › Devon`.
    let private answeredLine (look: Look) (width: int) (title: string) (answer: string) : string =
        let room = width - 1 - Width.display (sym look Symbol.Success + " " + title + " " + sym look Symbol.Prompt + " ")
        tick look + " " + title + " " + arrow look + " " + accent look (Width.truncateWith (sym look Symbol.Ellipsis) (max 1 room) answer)

    /// The line left behind when a prompt is cancelled: `✘ Name · cancelled` (`x Name - cancelled` with ASCII glyphs).
    let private cancelledLine (look: Look) (title: string) : string =
        // `·` is not ASCII, so the ASCII glyph set uses a dash
        let dot = if look.Glyphs = GlyphSet.Ascii then "-" else "·"
        cross look + " " + title + " " + dim look (dot + " cancelled")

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
                    { Buffer = Width.dropLastGrapheme state.Buffer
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
        let viewLook (cfg: Config<'T>) (look: Look) (width: int) (state: State) : string list =
            let hint =
                match cfg.Default with
                | Some d -> "(" + d + ")"
                | None -> ""

            (state.Error |> Option.map (errorLine look) |> Option.toList)
            @ [ inputLine look width cfg.Message hint (echoed look cfg.Echo state.Buffer) ]

        /// As `viewLook`, with the default theme at colour level `level`.
        let view (cfg: Config<'T>) (level: ColourLevel) (width: int) (state: State) : string list =
            viewLook cfg (defaultLook level) width state

        /// The prompt as a `PromptMachine`; its answer is the value and the text it came from.
        let machine (cfg: Config<'T>) : PromptMachine<State, 'T * string> =
            { Title = cfg.Message
              Init = init
              Update = (fun _ _ key state -> update cfg key state)
              View = (fun look width _ state -> viewLook cfg look width state)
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
              HideCursor = false
              Reset = (fun s -> { s with Buffer = "" }) }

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

        let viewLook (cfg: Config) (look: Look) (width: int) (_: unit) : string list =
            [ inputLine look width cfg.Message (hint cfg.Default) "" ]

        /// As `viewLook`, with the default theme at colour level `level`.
        let view (cfg: Config) (level: ColourLevel) (width: int) (_: unit) : string list =
            viewLook cfg (defaultLook level) width ()

        let machine (cfg: Config) : PromptMachine<unit, bool> =
            { Title = cfg.Message
              Init = ()
              Update = (fun _ _ key state -> update cfg key state)
              View = (fun look width _ state -> viewLook cfg look width state)
              Answer = (fun yes -> if yes then "Yes" else "No")
              Fallback = (fun () -> Ok cfg.Default)
              HideCursor = false
              Reset = id }

    // ---- toggle ------------------------------------------------------------------------------------------

    /// A yes/no choice shown as two labels side by side: the arrow keys (or `h`/`l`, Tab) move the highlight
    /// and Enter takes it. `y` and `n` still answer at once, whatever the labels are.
    module Toggle =

        /// What to ask, which choice is highlighted first and how the two choices are labelled.
        type Config =
            { Message: string
              Default: bool
              Yes: string
              No: string }

        /// Ask `message` with the labels `Yes` and `No`; the highlight starts on `defaultValue`.
        let config (message: string) (defaultValue: bool) : Config =
            { Message = message
              Default = defaultValue
              Yes = "Yes"
              No = "No" }

        /// Label the two choices, the answering one first: `withLabels "Delete" "Keep"`. The first label is
        /// the `true` answer.
        let withLabels (yes: string) (no: string) (cfg: Config) : Config = { cfg with Yes = yes; No = no }

        /// The state is whether the first choice is highlighted. Left and `h` highlight the first choice,
        /// Right and `l` the second, Tab flips; Enter takes the highlighted one, `y` and `n` answer at once,
        /// Ctrl+C and Escape cancel. Pure.
        let update (_: Config) (key: Key) (first: bool) : PromptStep<bool, bool> =
            match key with
            | Key.Left
            | Key.Character 'h' -> PromptStep.Continue true
            | Key.Right
            | Key.Character 'l' -> PromptStep.Continue false
            | Key.Tab -> PromptStep.Continue(not first)
            | Key.Character('y' | 'Y') -> PromptStep.Done true
            | Key.Character('n' | 'N') -> PromptStep.Done false
            | Key.Enter -> PromptStep.Done first
            | Key.Ctrl 'c'
            | Key.Escape -> PromptStep.Abort
            | _ -> PromptStep.Continue first

        // The highlighted label is reversed; without colour it is wrapped in brackets instead, so the choice
        // still shows in plain output.
        let private choice (look: Look) (highlighted: bool) (label: string) : string =
            if highlighted then
                if look.Level = NoColour then
                    "[" + label + "]"
                else
                    themed look ThemeElement.Accent Style.inverse (" " + label + " ")
            elif look.Level = NoColour then
                " " + label + " "
            else
                dim look (" " + label + " ")

        let viewLook (cfg: Config) (look: Look) (width: int) (first: bool) : string list =
            let head = questionMark look + " " + paint look Style.bold cfg.Message + "  "
            let room = max 2 (width - 1 - Width.display ("? " + cfg.Message + "  "))
            let each = max 1 ((room - 5) / 2)
            let fit label = Width.truncateWith (sym look Symbol.Ellipsis) each label
            [ head + choice look first (fit cfg.Yes) + " " + choice look (not first) (fit cfg.No) ]

        /// As `viewLook`, with the default theme at colour level `level`.
        let view (cfg: Config) (level: ColourLevel) (width: int) (first: bool) : string list =
            viewLook cfg (defaultLook level) width first

        let machine (cfg: Config) : PromptMachine<bool, bool> =
            { Title = cfg.Message
              Init = cfg.Default
              Update = (fun _ _ key state -> update cfg key state)
              View = (fun look width _ state -> viewLook cfg look width state)
              Answer = (fun yes -> if yes then cfg.Yes else cfg.No)
              Fallback = (fun () -> Ok cfg.Default)
              HideCursor = true
              Reset = (fun _ -> cfg.Default) }

    // ---- password ----------------------------------------------------------------------------------------

    /// A secret: typed characters are masked (or not shown at all), and the prompt can ask for the value a
    /// second time. A secret is never taken from a default, so without a terminal it fails.
    module Password =

        /// What to ask and how to treat the answer.
        type Config =
            {
                /// The question.
                Message: string
                /// How typed characters are shown: `Masked '•'` by default, or `Silent`.
                Echo: EchoMode
                /// Ask for the value twice and require both to match.
                Confirm: bool
                /// The second question.
                ConfirmMessage: string
                /// Checks the first answer; an `Error` is shown and the prompt asks again.
                Validate: string -> Result<string, string>
            }

        /// What has been typed, the first answer while the confirmation is asked, and the last error.
        type State =
            { Buffer: string
              First: string option
              Error: string option }

        /// Ask for a secret, shown as `•`.
        let config (message: string) : Config =
            { Message = message
              Echo = EchoMode.Masked '•'
              Confirm = false
              ConfirmMessage = message + " (again)"
              Validate = Ok }

        /// Show each typed character as `mask`.
        let withMask (mask: char) (cfg: Config) : Config = { cfg with Echo = EchoMode.Masked mask }

        /// Show nothing while typing, not even the length.
        let silent (cfg: Config) : Config = { cfg with Echo = EchoMode.Silent }

        /// Ask a second time ("Token (again)") and require both answers to match.
        let withConfirm (cfg: Config) : Config = { cfg with Confirm = true }

        /// Ask the second time with this text.
        let withConfirmMessage (message: string) (cfg: Config) : Config = { cfg with Confirm = true; ConfirmMessage = message }

        /// Reject answers `validate` does not accept, for example a minimum length.
        let withValidation (validate: string -> Result<string, string>) (cfg: Config) : Config = { cfg with Validate = validate }

        let init: State =
            { Buffer = ""
              First = None
              Error = None }

        /// Typing, Backspace and Ctrl+U edit. Enter validates the first answer, then (if asked) requires the
        /// second to match; a failure clears what was typed and shows the error. Ctrl+C and Escape cancel. Pure.
        let update (cfg: Config) (key: Key) (state: State) : PromptStep<State, string> =
            match key with
            | Key.Character c ->
                PromptStep.Continue
                    { state with
                        Buffer = state.Buffer + string c
                        Error = None }
            | Key.Backspace when state.Buffer.Length > 0 ->
                PromptStep.Continue
                    { state with
                        Buffer = Width.dropLastGrapheme state.Buffer
                        Error = None }
            | Key.Ctrl 'u' -> PromptStep.Continue { state with Buffer = ""; Error = None }
            | Key.Ctrl 'c'
            | Key.Escape -> PromptStep.Abort
            | Key.Ctrl 'd' when state.Buffer = "" -> PromptStep.Abort
            | Key.Enter ->
                match state.First with
                | None ->
                    match cfg.Validate state.Buffer with
                    | Error e -> PromptStep.Continue { state with Buffer = ""; Error = Some e }
                    | Ok v when cfg.Confirm -> PromptStep.Continue { Buffer = ""; First = Some v; Error = None }
                    | Ok v -> PromptStep.Done v
                | Some first ->
                    if state.Buffer = first then
                        PromptStep.Done first
                    else
                        PromptStep.Continue
                            { Buffer = ""
                              First = None
                              Error = Some "the values do not match, try again" }
            | _ -> PromptStep.Continue state

        let viewLook (cfg: Config) (look: Look) (width: int) (state: State) : string list =
            let message = if state.First.IsSome then cfg.ConfirmMessage else cfg.Message

            (state.Error |> Option.map (errorLine look) |> Option.toList)
            @ [ inputLine look width message "" (echoed look cfg.Echo state.Buffer) ]

        /// As `viewLook`, with the default theme at colour level `level`.
        let view (cfg: Config) (level: ColourLevel) (width: int) (state: State) : string list =
            viewLook cfg (defaultLook level) width state

        let machine (cfg: Config) : PromptMachine<State, string> =
            { Title = cfg.Message
              Init = init
              Update = (fun _ _ key state -> update cfg key state)
              View = (fun look width _ state -> viewLook cfg look width state)
              Answer = (fun _ -> "********")
              Fallback = (fun () -> Error "a secret is never taken from a default; pass it as an argument or an environment variable")
              HideCursor = false
              Reset = (fun s -> { s with Buffer = "" }) }

    // ---- lists -------------------------------------------------------------------------------------------

    // The lines a list row takes in a field `room` columns wide: one, or with `wrap` as many as it wraps onto,
    // continuation lines indented by `hang` columns.
    let private rowLines (wrap: bool) (room: int) (hang: int) (row: string) : int =
        if wrap && Width.display row > room then
            max 1 (List.length (Width.wrapIndented "" (String.replicate (max 0 (min hang (room - 1))) " ") room row))
        else
            1

    // The first row in view and how many rows, on a terminal `width` wide: at most `page` rows and `budget` lines
    // (see `Viewport.windowLines`). `listView` draws this window and the list prompts page by it, so the two agree.
    let private listWindow (width: int) (budget: int) (page: int) (wrap: bool) (hang: int) (rows: string list) (cursor: int) : int * int =
        let rows = Array.ofList rows
        Viewport.windowLines (fun i -> rowLines wrap (max 1 (width - 3)) hang rows.[i]) budget page rows.Length cursor

    /// The header line (`? message hint › query`), the visible window of rows (the cursor row marked with
    /// `❯`), and a position footer when not every row is in view. A row too wide is cut with `…`, or with
    /// `wrap` continued on more lines, indented by `hang` columns more than the row's text. The window holds at
    /// most `page` rows and `budget` lines, with the cursor row near the middle; a cursor row taller than `budget`
    /// on its own is cut to it, ending with `…`.
    let private listView
        (look: Look)
        (width: int)
        (message: string)
        (hint: string)
        (query: string)
        (rows: string list)
        (cursor: int)
        (page: int)
        (budget: int)
        (wrap: bool)
        (hang: int)
        : string list =
        let count = List.length rows
        let start, shown = listWindow width budget page wrap hang rows cursor
        let room = max 1 (width - 3)
        let ellipsis = sym look Symbol.Ellipsis

        let body =
            if count = 0 then
                [ "  " + dim look "no matches" ]
            else
                let lines =
                    rows
                    |> List.skip start
                    |> List.truncate shown
                    |> List.mapi (fun i row ->
                        let current = start + i = cursor
                        let mark (first: bool) (text: string) =
                            let lead = if first && current then sym look Symbol.Pointer + " " else "  "
                            if current then accent look (lead + text) else lead + text

                        if wrap && Width.display row > room then
                            let indent = String.replicate (max 0 (min hang (room - 1))) " "
                            match Width.wrapIndented "" indent room row with
                            | first :: rest -> mark true first :: List.map (mark false) rest
                            | [] -> [ mark true "" ]
                        else
                            [ mark true (Width.truncateWith ellipsis room row) ])
                    |> List.concat

                let keep = max 1 budget

                if List.length lines <= keep then
                    lines
                else
                    let kept = List.truncate keep lines
                    let last = List.last kept
                    List.truncate (keep - 1) kept @ [ Width.truncateWith ellipsis (max 1 (width - 1)) (last + ellipsis) ]

        let footer =
            if shown < count then
                [ "  " + dim look ("(" + string (cursor + 1) + "/" + string count + ")") ]
            else
                []

        [ inputLine look width message hint query ] @ body @ footer

    // The screen rows the question line of a list takes on a terminal `width` wide (it wraps when wider).
    let private headerRows (look: Look) (width: int) (message: string) (hint: string) (query: string) : int =
        let shown = "? " + message + (if hint = "" then "" else " " + hint) + " " + sym look Symbol.Prompt + " " + query
        max 1 ((Width.display shown + width - 1) / max 1 width)

    // The lines left for a list's rows on a terminal `width` by `height`: below the question line (which may wrap)
    // and above the position footer.
    let private listBudget (look: Look) (width: int) (height: int) (message: string) (hint: string) (query: string) : int =
        height - headerRows look width message hint query - 1

    /// Pick one item from a list with the arrow keys. Optionally type to filter.
    module Select =

        /// What to ask and what to offer.
        type Config<'a> =
            {
                /// The question.
                Message: string
                /// The choices, in order.
                Items: 'a list
                /// How an item is shown (and filtered, and echoed once chosen).
                Label: 'a -> string
                /// The position of the item the cursor starts on, and the answer when there is no terminal.
                Default: int option
                /// How many rows to show at once; the list scrolls.
                PageSize: int
                /// Whether typing filters the list.
                Filterable: bool
                /// Whether a label too wide for the terminal continues on more lines instead of being cut with `…`.
                Wrap: bool
                /// How the typed filter scores a label (`query -> label -> score`, `None` to hide the item; best
                /// first): `Viewport.containsScore` by default, `Viewport.searchScore` for fzf-style search.
                Match: string -> string -> int option
            }

        /// The filter text typed so far and the cursor position within the visible rows.
        type State = { Query: string; Cursor: int }

        /// Choose from `items`, shown with `label`. A page of 7, no filter.
        let config (message: string) (label: 'a -> string) (items: 'a list) : Config<'a> =
            { Message = message
              Items = items
              Label = label
              Default = None
              PageSize = 7
              Filterable = false
              Wrap = false
              Match = Viewport.containsScore }

        /// Start on (and, without a terminal, take) the item at this position.
        let withDefault (index: int) (cfg: Config<'a>) : Config<'a> = { cfg with Default = Some index }

        /// Show this many rows at once (at least 1).
        let withPageSize (rows: int) (cfg: Config<'a>) : Config<'a> = { cfg with PageSize = max 1 rows }

        /// Let typing narrow the list: case-insensitive substring match on the label, matches at the start
        /// of the label first.
        let withFilter (cfg: Config<'a>) : Config<'a> = { cfg with Filterable = true }

        /// Wrap a label too wide for the terminal onto more lines instead of cutting it with `…`.
        let withWrap (cfg: Config<'a>) : Config<'a> = { cfg with Wrap = true }

        /// Score the typed filter with `score` (`query -> label -> score`, `None` to hide the item; best first):
        /// `withMatcher Viewport.searchScore` gives fzf-style search. Needs `withFilter` to have any effect.
        let withMatcher (score: string -> string -> int option) (cfg: Config<'a>) : Config<'a> = { cfg with Match = score }

        /// The items in view for `query`, with their position in `Items`, best match first.
        let visible (cfg: Config<'a>) (query: string) : (int * 'a) list =
            if query = "" then cfg.Items |> List.mapi (fun i item -> i, item)
            else Viewport.rank cfg.Match cfg.Label cfg.Items query

        let init (cfg: Config<'a>) : State =
            { Query = ""
              Cursor = Viewport.clamp 0 (max 0 (List.length cfg.Items - 1)) (defaultArg cfg.Default 0) }

        /// Up and Down (wrapping), PageUp, PageDown, Home and End move; Enter chooses (nothing when no item
        /// matches the filter); with a filter, typing, Backspace and Ctrl+U edit it; Ctrl+C and Escape
        /// cancel. Pure.
        let update (cfg: Config<'a>) (key: Key) (state: State) : PromptStep<State, 'a> =
            let rows = visible cfg state.Query
            let page = max 1 cfg.PageSize

            match Viewport.navigate page (List.length rows) state.Cursor key with
            | Some cursor -> PromptStep.Continue { state with Cursor = cursor }
            | None ->
                match key with
                | Key.Enter ->
                    match List.tryItem state.Cursor rows with
                    | Some(_, item) -> PromptStep.Done item
                    | None -> PromptStep.Continue state
                | Key.Character c when cfg.Filterable -> PromptStep.Continue { Query = state.Query + string c; Cursor = 0 }
                | Key.Backspace when cfg.Filterable && state.Query <> "" ->
                    PromptStep.Continue
                        { Query = Width.dropLastGrapheme state.Query
                          Cursor = 0 }
                | Key.Ctrl 'u' when cfg.Filterable -> PromptStep.Continue { Query = ""; Cursor = 0 }
                | Key.Ctrl 'c'
                | Key.Escape -> PromptStep.Abort
                | _ -> PromptStep.Continue state

        let private hint (cfg: Config<'a>) (state: State) : string =
            if state.Query <> "" then ""
            elif cfg.Filterable then "(type to filter)"
            else "(use the arrow keys)"

        let private rows (cfg: Config<'a>) (state: State) : string list =
            visible cfg state.Query |> List.map (snd >> cfg.Label)

        // As `viewLook`, with no more than `budget` lines of rows.
        let private viewIn (cfg: Config<'a>) (look: Look) (width: int) (budget: int) (state: State) : string list =
            listView look width cfg.Message (hint cfg state) state.Query (rows cfg state) state.Cursor (max 1 cfg.PageSize) budget cfg.Wrap 0

        let viewLook (cfg: Config<'a>) (look: Look) (width: int) (state: State) : string list =
            viewIn cfg look width System.Int32.MaxValue state

        /// As `viewLook`, with the default theme at colour level `level`.
        let view (cfg: Config<'a>) (level: ColourLevel) (width: int) (state: State) : string list =
            viewLook cfg (defaultLook level) width state

        /// The prompt as a `PromptMachine`. It shows no more rows than fit on the terminal (a label that wraps takes
        /// its lines), with the cursor row always in view, and PageUp and PageDown move by the rows shown.
        let machine (cfg: Config<'a>) : PromptMachine<State, 'a> =
            let budget look width height state = listBudget look width height cfg.Message (hint cfg state) state.Query
            { Title = cfg.Message
              Init = init cfg
              Update =
                (fun width height key state ->
                    let look = defaultLook NoColour
                    let page = max 1 cfg.PageSize
                    let _, shown = listWindow width (budget look width height state) page cfg.Wrap 0 (rows cfg state) state.Cursor
                    update { cfg with PageSize = max 1 shown } key state)
              View = (fun look width height state -> viewIn cfg look width (budget look width height state) state)
              Answer = cfg.Label
              Fallback =
                (fun () ->
                    match List.tryItem (init cfg).Cursor cfg.Items with
                    | Some item -> Ok item
                    | None -> Error "there is nothing to choose from")
              HideCursor = true
              Reset = (fun s -> { Query = ""; Cursor = 0 }) }

    /// Pick any number of items: Space toggles the item under the cursor.
    module MultiSelect =

        /// What to ask and what to offer.
        type Config<'a> =
            {
                /// The question.
                Message: string
                /// The choices, in order.
                Items: 'a list
                /// How an item is shown (and filtered, and echoed once chosen).
                Label: 'a -> string
                /// Positions of the items that start selected, and the answer when there is no terminal.
                Selected: Set<int>
                /// How many rows to show at once; the list scrolls.
                PageSize: int
                /// Whether typing filters the list.
                Filterable: bool
                /// Whether a label too wide for the terminal continues on more lines instead of being cut with `…`.
                Wrap: bool
                /// How the typed filter scores a label (`query -> label -> score`, `None` to hide the item; best
                /// first): `Viewport.containsScore` by default, `Viewport.searchScore` for fzf-style search.
                Match: string -> string -> int option
            }

        /// The filter text, the cursor position within the visible rows and the chosen positions (in the
        /// full list, so a selection survives changing the filter).
        type State =
            { Query: string
              Cursor: int
              Chosen: Set<int> }

        /// Choose any number of `items`, shown with `label`. Nothing selected, a page of 7, no filter.
        let config (message: string) (label: 'a -> string) (items: 'a list) : Config<'a> =
            { Message = message
              Items = items
              Label = label
              Selected = Set.empty
              PageSize = 7
              Filterable = false
              Wrap = false
              Match = Viewport.containsScore }

        /// Start with the items that satisfy `predicate` selected.
        let withSelected (predicate: 'a -> bool) (cfg: Config<'a>) : Config<'a> =
            { cfg with
                Selected =
                    cfg.Items
                    |> List.mapi (fun i item -> i, item)
                    |> List.filter (snd >> predicate)
                    |> List.map fst
                    |> Set.ofList }

        /// Show this many rows at once (at least 1).
        let withPageSize (rows: int) (cfg: Config<'a>) : Config<'a> = { cfg with PageSize = max 1 rows }

        /// Let typing narrow the list (see `Select.withFilter`). Space always toggles, so it cannot be typed.
        let withFilter (cfg: Config<'a>) : Config<'a> = { cfg with Filterable = true }

        /// Wrap a label too wide for the terminal onto more lines instead of cutting it with `…`.
        let withWrap (cfg: Config<'a>) : Config<'a> = { cfg with Wrap = true }

        /// Score the typed filter with `score` (see `Select.withMatcher`).
        let withMatcher (score: string -> string -> int option) (cfg: Config<'a>) : Config<'a> = { cfg with Match = score }

        /// The items in view for `query`, with their position in `Items`, best match first.
        let visible (cfg: Config<'a>) (query: string) : (int * 'a) list =
            if query = "" then cfg.Items |> List.mapi (fun i item -> i, item)
            else Viewport.rank cfg.Match cfg.Label cfg.Items query

        let init (cfg: Config<'a>) : State =
            { Query = ""
              Cursor = 0
              Chosen = cfg.Selected }

        let private chosenItems (cfg: Config<'a>) (chosen: Set<int>) : 'a list =
            cfg.Items |> List.mapi (fun i item -> i, item) |> List.filter (fun (i, _) -> chosen.Contains i) |> List.map snd

        /// Navigation as in `Select`; Space toggles the item under the cursor, Ctrl+A selects every visible
        /// item (or clears them when all are selected), Enter finishes with the selection in list order.
        /// Pure.
        let update (cfg: Config<'a>) (key: Key) (state: State) : PromptStep<State, 'a list> =
            let rows = visible cfg state.Query
            let page = max 1 cfg.PageSize

            match Viewport.navigate page (List.length rows) state.Cursor key with
            | Some cursor -> PromptStep.Continue { state with Cursor = cursor }
            | None ->
                match key with
                | Key.Enter -> PromptStep.Done(chosenItems cfg state.Chosen)
                | Key.Character ' ' ->
                    match List.tryItem state.Cursor rows with
                    | Some(i, _) ->
                        let chosen = if state.Chosen.Contains i then state.Chosen.Remove i else state.Chosen.Add i
                        PromptStep.Continue { state with Chosen = chosen }
                    | None -> PromptStep.Continue state
                | Key.Ctrl 'a' ->
                    let all = rows |> List.map fst
                    let allChosen = not (List.isEmpty all) && all |> List.forall state.Chosen.Contains

                    let chosen =
                        if allChosen then
                            all |> List.fold (fun (s: Set<int>) i -> s.Remove i) state.Chosen
                        else
                            all |> List.fold (fun (s: Set<int>) i -> s.Add i) state.Chosen

                    PromptStep.Continue { state with Chosen = chosen }
                | Key.Character c when cfg.Filterable ->
                    PromptStep.Continue
                        { state with
                            Query = state.Query + string c
                            Cursor = 0 }
                | Key.Backspace when cfg.Filterable && state.Query <> "" ->
                    PromptStep.Continue
                        { state with
                            Query = Width.dropLastGrapheme state.Query
                            Cursor = 0 }
                | Key.Ctrl 'u' when cfg.Filterable -> PromptStep.Continue { state with Query = ""; Cursor = 0 }
                | Key.Ctrl 'c'
                | Key.Escape -> PromptStep.Abort
                | _ -> PromptStep.Continue state

        let private hint (cfg: Config<'a>) (state: State) : string =
            if state.Query <> "" then ""
            elif cfg.Filterable then "(space toggles, type to filter)"
            else "(space toggles, enter confirms)"

        let private rows (cfg: Config<'a>) (look: Look) (state: State) : string list =
            visible cfg state.Query
            |> List.map (fun (i, item) -> (if state.Chosen.Contains i then sym look Symbol.Checked else sym look Symbol.Unchecked) + " " + cfg.Label item)

        // Continuation lines of a wrapped row start under the label, past the check box.
        let private hang (look: Look) : int = Width.display (sym look Symbol.Unchecked) + 1

        // As `viewLook`, with no more than `budget` lines of rows.
        let private viewIn (cfg: Config<'a>) (look: Look) (width: int) (budget: int) (state: State) : string list =
            listView look width cfg.Message (hint cfg state) state.Query (rows cfg look state) state.Cursor (max 1 cfg.PageSize) budget cfg.Wrap (hang look)

        let viewLook (cfg: Config<'a>) (look: Look) (width: int) (state: State) : string list =
            viewIn cfg look width System.Int32.MaxValue state

        /// As `viewLook`, with the default theme at colour level `level`.
        let view (cfg: Config<'a>) (level: ColourLevel) (width: int) (state: State) : string list =
            viewLook cfg (defaultLook level) width state

        /// The prompt as a `PromptMachine`, fitting the terminal as `Select.machine` does.
        let machine (cfg: Config<'a>) : PromptMachine<State, 'a list> =
            let budget look width height state = listBudget look width height cfg.Message (hint cfg state) state.Query
            { Title = cfg.Message
              Init = init cfg
              Update =
                (fun width height key state ->
                    let look = defaultLook NoColour
                    let page = max 1 cfg.PageSize
                    let _, shown = listWindow width (budget look width height state) page cfg.Wrap (hang look) (rows cfg look state) state.Cursor
                    update { cfg with PageSize = max 1 shown } key state)
              View = (fun look width height state -> viewIn cfg look width (budget look width height state) state)
              Answer =
                (fun items ->
                    if List.isEmpty items then
                        "none"
                    else
                        items |> List.map cfg.Label |> String.concat ", ")
              Fallback = (fun () -> Ok(chosenItems cfg cfg.Selected))
              HideCursor = true
              Reset = (fun s -> { s with Query = ""; Cursor = 0 }) }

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
        | PromptError.EditorFailed message -> message

    let private hideCursor = "\u001b[?25l"
    let private showCursor = "\u001b[?25h"

    // From the last of `rows` screen rows back up to the first.
    let private up (rows: int) : string =
        if rows > 1 then "\u001b[" + string (rows - 1) + "A" else ""

    // The screen rows a line takes on a terminal `columns` wide: a line wider than that wraps onto more rows. A
    // line exactly as wide leaves the cursor on its own row (the terminal wraps only when the next character comes).
    let private rowsOf (columns: int) (line: string) : int =
        line.Split('\n') |> Array.sumBy (fun part -> max 1 ((Width.display part + columns - 1) / columns))

    // The lines of a frame cut to `height` screen rows on a terminal `columns` wide, so the whole frame stays on the
    // screen and the next redraw can go back up to its first row (one scrolled off the top is out of reach). With
    // `fromTop` the first rows are kept (a list, whose question comes first); otherwise the last (a prompt that
    // takes typed input ends on its input line, where the cursor is). A line that does not fit whole is cut to the
    // rows left.
    let private fitRows (columns: int) (height: int) (fromTop: bool) (lines: string list) : string list =
        let rec keep (room: int) (acc: string list) (rest: string list) =
            match rest with
            | [] -> acc
            | _ when room <= 0 -> acc
            | line :: rest ->
                let line = line.Replace("\n", " ")
                let rows = rowsOf columns line
                if rows <= room then
                    keep (room - rows) (line :: acc) rest
                else
                    let part = if fromTop then Width.takeColumns (room * columns) line else Width.takeEndColumns (room * columns) line
                    part :: acc

        if List.sumBy (rowsOf columns) lines <= height then lines
        elif fromTop then keep height [] lines |> List.rev
        else keep height [] (List.rev lines)

    /// Ask with single key presses, redrawing in place, then collapse to one line. Each redraw reads the terminal's
    /// size again, counts the screen rows the frame takes (a line wider than the terminal wraps) and keeps the frame
    /// within the terminal's height, so going back up always reaches its first row. A resize (`Terminal.OnResize`)
    /// redraws the current state at once, without waiting for a key. Going back up counts the last frame's rows again
    /// at the terminal's width now, as most terminals rewrap their lines when resized (one that cuts them instead
    /// may keep a stray line after a resize). A resize draws while the key read may hold the terminal in raw
    /// mode, where `\n` does not go back to the first column, so its lines end with `\r\n`; the other draws come
    /// between keys, with the terminal's normal output.
    let private runKeys (e: PromptEnv) (m: PromptMachine<'s, 'a>) : Result<'a, PromptError> =
        let look = look e.Output
        // The key loop and a resize (on another thread) both draw: one at a time, and none after the answer.
        let sync = obj ()
        let shown = ref ([]: string list)
        let current = ref m.Init
        let finished = ref false

        let back () =
            up (List.sumBy (rowsOf (max 1 (e.Output.Width()))) shown.Value) + "\r\u001b[J"

        let draw (lineBreak: string) (state: 's) =
            let columns = max 1 (e.Output.Width())
            let height = max 1 (e.Output.Height())
            let lines = m.View look (max 20 columns) height state |> fitRows columns height m.HideCursor
            e.Output.Write(back () + String.concat lineBreak lines)
            shown.Value <- lines

        let step (state: 's) =
            lock sync (fun () ->
                current.Value <- state
                draw "\n" state)

        let finish (line: string) =
            lock sync (fun () ->
                finished.Value <- true
                e.Output.Write(back () + line + "\n"))

        let resized (_: int * int) =
            lock sync (fun () -> if not finished.Value then draw "\r\n" current.Value)

        let rec loop (state: 's) =
            match e.Input.ReadKey() with
            | None ->
                finish ""
                Error PromptError.EndOfInput
            | Some key ->
                match m.Update (max 20 (e.Output.Width())) (max 1 (e.Output.Height())) key state with
                | PromptStep.Continue next ->
                    step next
                    loop next
                | PromptStep.Done a ->
                    finish (answeredLine look (max 20 (e.Output.Width())) m.Title (m.Answer a))
                    Ok a
                | PromptStep.Abort ->
                    finish (cancelledLine look m.Title)
                    Error PromptError.Cancelled

        let unsubscribe = ref ignore

        try
            if m.HideCursor then
                e.Output.Write hideCursor

            step m.Init
            unsubscribe.Value <- e.Output.OnResize resized
            loop m.Init
        finally
            unsubscribe.Value ()

            if m.HideCursor then
                e.Output.Write showCursor

    /// Ask on a pipe: show the prompt, read a line, type it into the machine and press Enter. An answer the
    /// machine rejects is shown with its error and asked for again.
    let private runLines (e: PromptEnv) (m: PromptMachine<'s, 'a>) : Result<'a, PromptError> =
        let width = max 20 (e.Output.Width())

        let show (state: 's) =
            e.Output.Write(String.concat "\n" (m.View { Level = NoColour; Theme = Theme.plain; Glyphs = GlyphSet.Unicode } width System.Int32.MaxValue state) + "\n> ")

        let feed (line: string) (state: 's) : PromptStep<'s, 'a> =
            let typed =
                line
                |> Seq.fold
                    (fun step c ->
                        match step with
                        | PromptStep.Continue s -> m.Update width System.Int32.MaxValue (Key.Character c) s
                        | other -> other)
                    (PromptStep.Continue state)

            match typed with
            | PromptStep.Continue s -> m.Update width System.Int32.MaxValue Key.Enter s
            | other -> other

        let rec loop (state: 's) =
            show state

            match e.Input.ReadLine() with
            | None ->
                e.Output.Write "\n"
                Error PromptError.EndOfInput
            | Some line ->
                match feed line state with
                | PromptStep.Done a -> Ok a
                | PromptStep.Abort -> Error PromptError.Cancelled
                | PromptStep.Continue next -> loop (m.Reset next)

        loop m.Init

    /// Whether `run` asks with key presses in `e`: there is a terminal to read keys from and one to draw on, and
    /// the run is not CI (or the policy is `NonInteractive.Ask`, which reads keys even under CI when it can). A
    /// prompt asked this way leaves exactly one line behind, `✔ Question › answer` or `✘ Question · cancelled`,
    /// which a caller can erase. Pure.
    let usesKeys (e: PromptEnv) : bool =
        let canKeys = e.Input.IsInputTty && e.Output.IsTty
        canKeys && (not e.IsCi || e.NonInteractive = NonInteractive.Ask)

    /// Run a prompt. On a terminal (stdin and the output are terminals, and it is not CI) it draws the
    /// prompt and reads keys. Otherwise it follows `NonInteractive`: `UseDefault` takes the default or fails
    /// with `PromptError.NotInteractive`, `Fail` always fails, `Ask` reads a line from stdin per question.
    /// Cancelling returns `Error PromptError.Cancelled`; nothing throws.
    let run (e: PromptEnv) (m: PromptMachine<'s, 'a>) : Result<'a, PromptError> =
        match e.NonInteractive with
        | _ when usesKeys e -> runKeys e m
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

    /// Read a secret without echoing it (masked by default), optionally twice. Without a terminal it fails,
    /// because a secret is never defaulted.
    let password (e: PromptEnv) (cfg: Password.Config) : Result<string, PromptError> = run e (Password.machine cfg)

    /// Pick one item. Without a terminal, takes the default item (or the first).
    let select (e: PromptEnv) (cfg: Select.Config<'a>) : Result<'a, PromptError> = run e (Select.machine cfg)

    /// Pick any number of items. Without a terminal, takes the ones selected by default.
    let multiSelect (e: PromptEnv) (cfg: MultiSelect.Config<'a>) : Result<'a list, PromptError> =
        run e (MultiSelect.machine cfg)

    /// Ask a yes/no question; Enter takes the default.
    let confirm (e: PromptEnv) (cfg: Confirm.Config) : Result<bool, PromptError> = run e (Confirm.machine cfg)

    /// Ask a yes/no question as two labels side by side; the arrow keys move the highlight and Enter takes
    /// it (`y` and `n` answer at once). Without a terminal the default is taken.
    let toggle (e: PromptEnv) (cfg: Toggle.Config) : Result<bool, PromptError> = run e (Toggle.machine cfg)

    /// Use `value` when it is there (the argument was given), otherwise ask. This is "pass `--name` or
    /// answer the prompt":
    /// `Ask.ifMissing (Matches.tryString "name" m) (fun () -> Ask.text env (Ask.Text.config "Name"))`.
    let ifMissing (value: 'T option) (ask: unit -> Result<'T, PromptError>) : Result<'T, PromptError> =
        match value with
        | Some v -> Ok v
        | None -> ask ()

#if !FABLE_COMPILER
    /// Multi-line input in the user's editor: `Ask.editor`. .NET only.
    module Editor =

        /// What to ask and what to start the editor with.
        type Config =
            {
                /// The question, shown as `? Notes (press Enter to open the editor)`.
                Message: string
                /// The text the file starts with.
                Initial: string
                /// The temp file's extension, with the dot (`.md`), so the editor picks the right syntax.
                Extension: string
            }

        /// Ask for multi-line text; an empty file to start with, `.txt`.
        let config (message: string) : Config =
            { Message = message
              Initial = ""
              Extension = ".txt" }

        /// Start the file with this text.
        let withInitial (text: string) (cfg: Config) : Config = { cfg with Initial = text }

        /// Name the temp file with this extension (including the dot).
        let withExtension (extension: string) (cfg: Config) : Config = { cfg with Extension = extension }

        /// The editor command: `VISUAL`, then `EDITOR`, then `notepad` on Windows and `vi` elsewhere. Pure.
        let command (lookup: string -> string option) (isWindows: bool) : string =
            let set name =
                match lookup name with
                | Some v when v.Trim() <> "" -> Some v
                | _ -> None

            match set "VISUAL" with
            | Some v -> v
            | None ->
                match set "EDITOR" with
                | Some v -> v
                | None -> if isWindows then "notepad" else "vi"

        /// Split a command into the program and its arguments on spaces; double quotes group words
        /// (`"C:\\Program Files\\x.exe" -w`). Pure.
        let split (command: string) : string list =
            let finish (cur: System.Text.StringBuilder) (acc: string list) =
                if cur.Length > 0 then
                    let word = cur.ToString()
                    cur.Clear() |> ignore
                    word :: acc
                else
                    acc

            let cur = System.Text.StringBuilder()
            let mutable quoted = false
            let mutable acc = []

            for c in command do
                if c = '"' then quoted <- not quoted
                elif c = ' ' && not quoted then acc <- finish cur acc
                else cur.Append c |> ignore

            List.rev (finish cur acc)

        /// Starts a program with arguments, waits for it and returns its exit code. Injected so tests never
        /// start an editor.
        type Launcher = string -> string list -> int

        /// The real launcher: `Process.Start`, inheriting the terminal, waiting for exit.
        let systemLauncher: Launcher =
            fun program args ->
                let info = System.Diagnostics.ProcessStartInfo program

                for a in args do
                    info.ArgumentList.Add a

                info.UseShellExecute <- false
                use p = System.Diagnostics.Process.Start info
                p.WaitForExit()
                p.ExitCode

        let private trimNewline (text: string) : string =
            if text.EndsWith "\r\n" then text.Substring(0, text.Length - 2)
            elif text.EndsWith "\n" then text.Substring(0, text.Length - 1)
            else text

        /// Write `initial` to a temp file, run `command` on it and read the file back (without the single
        /// trailing newline editors add). The file is always deleted.
        let edit (launch: Launcher) (command: string) (cfg: Config) : Result<string, PromptError> =
            match split command with
            | [] -> Error(PromptError.EditorFailed "no editor is configured (set VISUAL or EDITOR)")
            | program :: args ->
                let path =
                    System.IO.Path.Combine(System.IO.Path.GetTempPath(), "flap-" + System.Guid.NewGuid().ToString("N") + cfg.Extension)

                try
                    try
                        System.IO.File.WriteAllText(path, cfg.Initial)

                        match launch program (args @ [ path ]) with
                        | 0 -> Ok(trimNewline (System.IO.File.ReadAllText path))
                        | code -> Error(PromptError.EditorFailed($"{program} exited with code {code}"))
                    with ex ->
                        Error(PromptError.EditorFailed($"could not run {program}: {ex.Message}"))
                finally
                    try
                        System.IO.File.Delete path
                    with _ ->
                        ()

        let private gate (cfg: Config) : PromptMachine<unit, unit> =
            { Title = cfg.Message
              Init = ()
              Update =
                (fun _ _ key () ->
                    match key with
                    | Key.Enter -> PromptStep.Done()
                    | Key.Ctrl 'c'
                    | Key.Escape -> PromptStep.Abort
                    | _ -> PromptStep.Continue())
              View = (fun look width _ () -> [ inputLine look width cfg.Message "(press Enter to open the editor)" "" ])
              Answer = (fun () -> "edited in your editor")
              Fallback = (fun () -> Error "an editor needs a terminal")
              HideCursor = false
              Reset = id }

        /// Wait for Enter, then open the editor through `launch` using `command`. An editor needs a
        /// terminal: without one (or in CI) this fails with `PromptError.NotInteractive` and never starts it.
        let askWith (launch: Launcher) (command: string) (e: PromptEnv) (cfg: Config) : Result<string, PromptError> =
            match run e (gate cfg) with
            | Error err -> Error err
            | Ok() when e.Input.IsInputTty && e.Output.IsTty && not e.IsCi -> edit launch command cfg
            | Ok() -> Error(PromptError.NotInteractive(cfg.Message + ": not interactive and an editor needs a terminal"))

    let private lookupEnv (name: string) : string option =
        match System.Environment.GetEnvironmentVariable name with
        | null -> None
        | v -> Some v

    /// Ask for multi-line text in `$VISUAL` / `$EDITOR` (`notepad` on Windows, `vi` otherwise): press Enter,
    /// edit the file, save and quit. Returns the text without the trailing newline the editor adds. Cancel
    /// with Escape before opening it. .NET only.
    let editor (e: PromptEnv) (cfg: Editor.Config) : Result<string, PromptError> =
        Editor.askWith
            Editor.systemLauncher
            (Editor.command lookupEnv (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform System.Runtime.InteropServices.OSPlatform.Windows))
            e
            cfg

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
