/// `flap pager`: page through text full screen. The text comes from the arguments or stdin and the keys from the
/// controlling terminal (`Ports.FullScreen`), so `git log | flap pager` works. It is a `Flap.Tui` program on a
/// `DocView`: scrolling, sideways scrolling with wrapping off (the default, as in less), line numbers, and search
/// (`/`, `n`, `N`). When stdout is not a terminal, there is no controlling terminal, `CI` is set or `TERM` is
/// dumb, the text is printed as it is.
module Flap.Cli.Display.Pager

open System
open Flap
open Flap.Console
open Flap.Tui
open Flap.Cli

/// How the pager runs, fixed for the run.
type PagerSettings =
    { /// Wrap long lines instead of scrolling sideways.
      Wrap: bool
      /// Number the lines.
      LineNumbers: bool
      /// Search for this at the start, and show its first match.
      Search: string option
      /// The colour level, theme and glyphs to draw with.
      Look: Look }

/// Where a search pattern was found: the line (zero-based), the index of the match in the line's plain text, its
/// length, and the display column it starts at.
type PagerMatch =
    { Line: int
      Index: int
      Length: int
      Column: int }

/// The pager's state.
type PagerModel =
    { /// The text, a line each, tabs expanded (so a match's column is a display column).
      Lines: string list
      /// The lines drawn: `Lines` with the matches marked. The same list until a search changes it, so the view
      /// does not wrap the text again on every key.
      Shown: string list
      Doc: DocView
      Size: Size
      /// The search prompt, while it is open.
      Prompt: TextInput option
      /// The last pattern searched for; "" before any.
      Pattern: string
      Matches: PagerMatch[]
      /// The match `n` and `N` move from.
      Current: int
      /// A message for the status line, shown until the next key.
      Note: string }

let private docOptions (s: PagerSettings) : DocViewOptions =
    { DocView.options with
        Wrap = s.Wrap
        LineNumbers = s.LineNumbers
        ViKeys = true }

let private promptOptions: TextInputOptions = { TextInput.options with Prompt = "/" }

// The rows the document gets: all but the status line.
let private docHeight (size: Size) : int = max 1 (size.Height - 1)

// ---- search ---------------------------------------------------------------------------------------------

// Every match of `pattern` in the plain text of the lines. Smart case: a pattern with a capital letter matches case,
// one without ignores it.
let private find (pattern: string) (lines: string list) : PagerMatch[] =
    let comparison =
        if pattern |> Seq.exists Char.IsUpper then StringComparison.Ordinal else StringComparison.OrdinalIgnoreCase

    let found = ResizeArray<PagerMatch>()

    lines
    |> List.iteri (fun i line ->
        let plain = Width.stripAnsi line
        let mutable at = plain.IndexOf(pattern, comparison)

        while at >= 0 do
            found.Add
                { Line = i
                  Index = at
                  Length = pattern.Length
                  Column = Width.display (plain.Substring(0, at)) }

            at <- if at + pattern.Length < plain.Length then plain.IndexOf(pattern, at + pattern.Length, comparison) else -1)

    found.ToArray()

// The current match: the accent colour, inverse and bold, so it stands out from the others.
let private currentStyle (look: Look) : Style =
    Theme.styleOf ThemeElement.Accent look.Theme |> Style.inverse |> Style.bold

let private isSgr (e: string) = e.Length >= 3 && e.[1] = '[' && e.[e.Length - 1] = 'm'
let private isReset (e: string) = e = "\u001b[0m" || e = "\u001b[m"

// The line with its matches marked. `spans` are (index, length, current) in the line's plain text, in order;
// escapes are stepped over whole. A match is in inverse video, SGR 7 before and SGR 27 (inverse off) after, so the
// line's own colours stay. The current match is drawn in `currentStyle`, which ends in a reset, so the colours the
// line had set by then (its SGR escapes since its last reset) are written again after it.
let private markLine (look: Look) (line: string) (spans: (int * int * bool) list) : string =
    let sb = Text.StringBuilder()
    let active = ResizeArray<string>()
    let current = Text.StringBuilder()
    let mutable plainAt = 0
    let mutable pending = spans
    // where the open match ends, and whether it is the current one; -1 when none is open
    let mutable openUntil = -1
    let mutable openCurrent = false

    let close () =
        if openCurrent then
            sb.Append(Style.renderAt look.Level (currentStyle look) (current.ToString())) |> ignore
            current.Clear() |> ignore

            for e in active do
                sb.Append e |> ignore
        else
            sb.Append "\u001b[27m" |> ignore

        openUntil <- -1
        openCurrent <- false

    for part in Width.graphemes line do
        if part.Length > 0 && part.[0] = '\u001b' then
            if isReset part then active.Clear()
            elif isSgr part then active.Add part

            // inside the current match a colour change waits until after it (it is in `active`)
            if not openCurrent then sb.Append part |> ignore
            elif not (isSgr part) then current.Append part |> ignore
        else
            match pending with
            | (start, length, isCurrent) :: rest when openUntil < 0 && plainAt >= start ->
                openUntil <- start + length
                openCurrent <- isCurrent
                pending <- rest
                if not isCurrent then sb.Append "\u001b[7m" |> ignore
            | _ -> ()

            (if openCurrent then current else sb).Append part |> ignore
            plainAt <- plainAt + part.Length

            if openUntil >= 0 && plainAt >= openUntil then close ()

    if openUntil >= 0 then close ()
    sb.ToString()

// Line `line` (zero-based; `text` is its unmarked text) with its matches marked, the current one apart.
let private markOne (look: Look) (matches: PagerMatch[]) (current: int) (line: int) (text: string) : string =
    let spans =
        [ for k in 0 .. matches.Length - 1 do
              let x = matches.[k]
              if x.Line = line then x.Index, x.Length, (k = current) ]

    if spans.IsEmpty then text else markLine look text spans

// The lines with every match marked; the same list when there is nothing to mark or no colour to mark it with.
let private mark (look: Look) (lines: string list) (matches: PagerMatch[]) (current: int) : string list =
    if matches.Length = 0 || look.Level = ColourLevel.NoColour then
        lines
    else
        let lineOf = matches |> Array.map (fun m -> m.Line) |> Set.ofArray
        lines |> List.mapi (fun i line -> if lineOf.Contains i then markOne look matches current i line else line)

// The view moved so the current match is in view. `top` puts its line at the top of the view (a new search)
// rather than moving only when it is out of view (`n`, `N`).
let private reveal (s: PagerSettings) (top: bool) (m: PagerModel) : PagerModel =
    let o = docOptions s
    let found = m.Matches.[m.Current]

    let doc =
        if top then DocView.scrollTo (DocView.rowOfLine o m.Size.Width m.Shown found.Line) m.Doc else m.Doc

    { m with Doc = DocView.reveal o m.Size.Width (docHeight m.Size) m.Shown found.Line found.Column doc }

// Match `i` made current: only the lines of the old and the new current match are marked again, so the view
// rewraps those two and keeps the rows of the rest.
let private select (s: PagerSettings) (i: int) (m: PagerModel) : PagerModel =
    let before = m.Matches.[m.Current].Line
    let after = m.Matches.[i].Line

    let shown =
        if s.Look.Level = ColourLevel.NoColour || i = m.Current then
            m.Shown
        else
            List.mapi2
                (fun j text shown -> if j = before || j = after then markOne s.Look m.Matches i j text else shown)
                m.Lines
                m.Shown

    reveal s false { m with Current = i; Shown = shown }

// Search for `pattern` and show the first match at or below the top of the view (wrapping round to the first).
let private search (s: PagerSettings) (pattern: string) (m: PagerModel) : PagerModel =
    let matches = find pattern m.Lines

    if matches.Length = 0 then
        { m with
            Pattern = pattern
            Matches = matches
            Current = 0
            Shown = m.Lines
            Note = "no match for " + pattern }
    else
        let o = docOptions s
        let first = (DocView.position o m.Size.Width (docHeight m.Size) m.Shown m.Doc).First

        let current =
            matches
            |> Array.tryFindIndex (fun x -> DocView.rowOfLine o m.Size.Width m.Shown x.Line >= first)
            |> Option.defaultValue 0

        reveal
            s
            true
            { m with
                Pattern = pattern
                Matches = matches
                Current = current
                Shown = mark s.Look m.Lines matches current
                Note = "" }

// `n` (+1) and `N` (-1).
let private step (s: PagerSettings) (delta: int) (m: PagerModel) : PagerModel =
    let n = m.Matches.Length

    if n = 0 then
        { m with Note = if m.Pattern = "" then "press / to search" else "no match for " + m.Pattern }
    else
        select s (((m.Current + delta) % n + n) % n) m

// ---- the program ----------------------------------------------------------------------------------------

let private onDoc (s: PagerSettings) (press: KeyPress) (m: PagerModel) : PagerModel * Cmd<unit> =
    let u = DocView.update (docOptions s) m.Size.Width (docHeight m.Size) m.Shown press m.Doc
    if u.Outcome = KeyOutcome.Cancelled then m, Cmd.Quit else { m with Doc = u.State }, Cmd.none

let private onKey (s: PagerSettings) (press: KeyPress) (m: PagerModel) : PagerModel * Cmd<unit> =
    match m.Prompt with
    | Some prompt ->
        let u = TextInput.update promptOptions press prompt

        match u.Outcome with
        | KeyOutcome.Submitted ->
            let pattern = TextInput.text u.State
            let m = { m with Prompt = None }

            if pattern <> "" then search s pattern m, Cmd.none
            elif m.Pattern <> "" then step s 1 m, Cmd.none
            else m, Cmd.none
        | KeyOutcome.Cancelled -> { m with Prompt = None }, Cmd.none
        | _ -> { m with Prompt = Some u.State }, Cmd.none
    | None ->
        let m = { m with Note = "" }

        match press.Code, press.Ctrl, press.Alt with
        | KeyCode.Char("q" | "Q"), false, false -> m, Cmd.Quit
        | KeyCode.Char "/", false, false -> { m with Prompt = Some TextInput.empty }, Cmd.none
        | KeyCode.Char "n", false, false -> step s 1 m, Cmd.none
        | KeyCode.Char "N", false, false -> step s -1 m, Cmd.none
        | KeyCode.Char(" " | "f"), false, false -> onDoc s (KeyPress.plain KeyCode.PageDown) m
        | KeyCode.Char "b", false, false -> onDoc s (KeyPress.plain KeyCode.PageUp) m
        | _ -> onDoc s press m

let private update (s: PagerSettings) (input: Input<unit>) (m: PagerModel) : PagerModel * Cmd<unit> =
    match input with
    | Input.Event(Event.Key press) -> onKey s press m
    | Input.Event(Event.Paste text) ->
        match m.Prompt with
        | Some prompt -> { m with Prompt = Some (TextInput.updatePaste promptOptions text prompt).State }, Cmd.none
        | None -> m, Cmd.none
    | Input.Event(Event.Mouse mouse) when mouse.Row < docHeight m.Size ->
        let u = DocView.updateMouse (docOptions s) m.Size.Width (docHeight m.Size) m.Shown mouse m.Doc
        { m with Doc = u.State }, Cmd.none
    | Input.Event(Event.Resize size) -> { m with Size = size }, Cmd.none
    | _ -> m, Cmd.none

// Where the view is, for the status line: rows, percent, the column when scrolled sideways, and the search.
let private whereText (s: PagerSettings) (m: PagerModel) : string =
    let p = DocView.position (docOptions s) m.Size.Width (docHeight m.Size) m.Shown m.Doc

    if p.Total = 0 then
        "empty"
    else
        let rows = string (p.First + 1) + "-" + string (p.First + p.Shown) + "/" + string p.Total
        let column = if not s.Wrap && p.Column > 0 then "  col " + string (p.Column + 1) else ""

        let found =
            if m.Matches.Length > 0 then
                "  " + m.Pattern + " " + string (m.Current + 1) + "/" + string m.Matches.Length
            else
                ""

        rows + " " + string (DocView.percent p) + "%" + column + found

let private view (s: PagerSettings) (size: Size) (m: PagerModel) : Frame =
    let h = docHeight size
    let o = docOptions s
    let body = (DocView.view o s.Look true size.Width h m.Shown m.Doc).Lines
    let body = body @ List.replicate (max 0 (h - body.Length)) ""

    match m.Prompt with
    | Some prompt ->
        let f = TextInput.view promptOptions s.Look true size.Width prompt
        { Lines = body @ f.Lines
          Cursor = f.Cursor |> Option.map (fun c -> { c with Row = c.Row + h }) }
    | None ->
        let left = if m.Note <> "" then m.Note else whereText s m
        // the pager's own keys first: `view` drops hints from the end when they do not fit
        let hints = StatusLine.merge [ "/ search"; "q quit" ] (DocView.hints o s.Look @ [ "n/N match" ])
        Frame.ofLines (body @ [ StatusLine.view s.Look ThemeElement.Info size.Width left hints ])

/// The pager over `lines` (one entry a line; line breaks inside an entry split it, tabs go to stops every 8
/// columns). Keys: the `DocView` ones with vi keys (arrows, `h` `j` `k` `l`, PageUp and PageDown, Home and End,
/// `g` and `G`), Space and `f` a page down, `b` a page up, `/` opens the search prompt (Enter searches, an empty
/// pattern repeats the last, Escape closes it), `n` and `N` the next and previous match, `q` and Escape quit. The
/// mouse wheel scrolls, sideways too. Pure: run it with `Tui.runWith`, or `Scripted.run` in tests.
let program (settings: PagerSettings) (lines: string list) : Program<PagerModel, unit> =
    let lines =
        lines
        |> List.collect (fun l -> List.ofArray (l.Replace("\r", "").Split('\n')))
        |> List.map (Width.expandTabs 8)

    { Init =
        fun size ->
            let m =
                { Lines = lines
                  Shown = lines
                  Doc = DocView.empty
                  Size = size
                  Prompt = None
                  Pattern = ""
                  Matches = [||]
                  Current = 0
                  Note = "" }

            let m =
                match settings.Search with
                | Some pattern when pattern <> "" -> search settings pattern m
                | _ -> m

            m, Cmd.none
      Update = update settings
      View = view settings
      Subscribe = fun _ -> [] }

// ---- the command ----------------------------------------------------------------------------------------

let private textArg: ArgKey<string> =
    Arg.create "text"
    |> Arg.positional 1
    |> Arg.manyValues
    |> Arg.valueName "TEXT"
    |> Arg.help "The text, one argument per line (default: the lines on stdin)"
    |> Arg.typed Value.string

let private wrapFlag: Arg =
    Arg.create "wrap"
    |> Arg.long "wrap"
    |> Arg.flag
    |> Arg.help "Wrap long lines instead of scrolling sideways"

let private lineNumbersFlag: Arg =
    Arg.create "line-numbers"
    |> Arg.long "line-numbers"
    |> Arg.short 'n'
    |> Arg.flag
    |> Arg.help "Number the lines"

let private searchOption: ArgKey<string> =
    Arg.create "search"
    |> Arg.long "search"
    |> Arg.valueName "PATTERN"
    |> Arg.help "Start at the first match of PATTERN (case is ignored unless it has a capital letter)"
    |> Arg.typed Value.string

let private linesOf (ports: Ports) (ctx: Context) : Result<string list, HandlerError> =
    match Context.getAll textArg ctx with
    | [] when ports.StdinTty ->
        Error(HandlerError.fail "no text: give TEXT or pipe lines on stdin" |> HandlerError.withCode ExitCode.usage)
    | [] -> Ok(Ports.readLines ports)
    | args -> Ok args

// The text as it came, for when there is nobody to page it for.
let private print (s: Screen) (lines: string list) : unit =
    for line in lines do
        s.Out.Write(line + "\n")

let private tuiOptions: Options =
    { Tui.options with
        Mode = Mode.AlternateScreen
        Mouse = MouseMode.Buttons }

/// The `pager` command.
let command (ports: Ports) : Command =
    Command.create "pager"
    |> Command.about "Page through text: scroll, scroll sideways and search"
    |> Command.longAbout
        "Shows the text full screen, reading keys from the terminal, so it can be piped in. Arrows, PgUp/PgDn, Home/End and h/j/k/l scroll; / searches (case is ignored unless the pattern has a capital), n and N go to the next and previous match (the current one in the accent colour, the others in inverse); q quits. Long lines scroll sideways unless --wrap is given. When stdout is not a terminal, the text is printed as it is."
    |> Command.argKey textArg
    |> Command.arg wrapFlag
    |> Command.arg lineNumbersFlag
    |> Command.argKey searchOption
    |> Command.handlerResult (fun ctx ->
        match linesOf ports ctx with
        | Error e -> Error e
        | Ok lines ->
            let s = Env.ofContext ports ctx

            let host = if ports.OutTty then ports.FullScreen s.Out else None

            match host with
            | None ->
                print s lines
                Ok ExitCode.ok
            | Some host ->
                let settings =
                    { Wrap = Context.flag "wrap" ctx
                      LineNumbers = Context.flag "line-numbers" ctx
                      Search = Context.tryGet searchOption ctx
                      Look = Ask.look s.Out }

                // `Program.fs` leaves a SIGINT to the loop while it runs, which hands the screen back.
                Ports.Child.enter ()

                let outcome =
                    try
                        Tui.runWith host tuiOptions NoTerminal.Custom (program settings lines)
                    finally
                        Ports.Child.leave ()

                match outcome with
                | Outcome.Quit(_, (QuitReason.CtrlC | QuitReason.Interrupted)) -> Ok ExitCode.cancelled
                | Outcome.Quit(_, QuitReason.Terminated) -> Ok(128 + 15)
                | Outcome.Quit _ -> Ok ExitCode.ok
                | Outcome.Failed message -> Error(HandlerError.fail message)
                | _ ->
                    print s lines
                    Ok ExitCode.ok)
