/// Small programs and helpers the program, render and scripted-run tests share.
module Flap.Tui.Tests.ProgramHelpers

open System
open System.IO
open Flap.Console
open Flap.Testing
open Flap.Tui

let size (width: int) (height: int) : Size = { Width = width; Height = height }

/// An input for a key.
let press (code: KeyCode) : Input<'msg> = Input.Event(Event.Key(KeyPress.plain code))

/// An input for a character.
let char (c: string) : Input<'msg> = press (KeyCode.Char c)

/// Cues that type each character of `text`.
let typed (text: string) : Cue<'msg> list =
    [ for c in text -> Cue.Send(char (string c)) ]

let send (input: Input<'msg>) : Cue<'msg> = Cue.Send input

let seconds (n: float) : TimeSpan = TimeSpan.FromSeconds n

/// A command as text. `Cmd` holds a function (`Run`), so it has no equality: tests compare these instead.
let showCmd (cmd: Cmd<'msg>) : string =
    match cmd with
    | Cmd.Quit -> "Quit"
    | Cmd.Batch cmds -> "Batch of " + string cmds.Length
    | Cmd.After(delay, msg) -> "After " + string delay.TotalSeconds + "s " + string msg
    | Cmd.Run _ -> "Run"
    | Cmd.Print text -> "Print " + text

let showCmds (cmds: Cmd<'msg> list) : string list = List.map showCmd cmds

/// The lines of a frame as one string, a `|` at each cursor position.
let lines (frame: Frame) : string list = frame.Lines

// --- a counter: commands, subscriptions and Print --------------------------------------------------------------

type CounterMsg =
    | Inc
    | Fetched of int

type Counter = { Count: int; Ticks: int; Watching: bool }

/// `+` and `-` change the count, `l` adds one in two seconds, `f` fetches 10 in the background, `t` starts and stops
/// a one second tick that counts, `p` prints a line above the UI, `q` quits.
let counter: Program<Counter, CounterMsg> =
    { Init = fun _ -> { Count = 0; Ticks = 0; Watching = false }, Cmd.none
      Update =
        fun input m ->
            match input with
            | Input.Event(Event.Key { Code = KeyCode.Char "+" }) -> { m with Count = m.Count + 1 }, Cmd.none
            | Input.Event(Event.Key { Code = KeyCode.Char "-" }) -> { m with Count = m.Count - 1 }, Cmd.none
            | Input.Event(Event.Key { Code = KeyCode.Char "l" }) -> m, Cmd.After(seconds 2.0, Inc)
            | Input.Event(Event.Key { Code = KeyCode.Char "f" }) -> m, Cmd.Run(fun _ -> Fetched 10)
            | Input.Event(Event.Key { Code = KeyCode.Char "t" }) -> { m with Watching = not m.Watching }, Cmd.none
            | Input.Event(Event.Key { Code = KeyCode.Char "p" }) -> m, Cmd.Print("count is " + string m.Count)
            | Input.Event(Event.Key { Code = KeyCode.Char "b" }) ->
                m, Cmd.Batch [ Cmd.After(seconds 1.0, Inc); Cmd.Batch [ Cmd.Print "batched"; Cmd.Quit ] ]
            | Input.Event(Event.Key { Code = KeyCode.Char "q" }) -> m, Cmd.Quit
            | Input.Event(Event.Tick _) -> { m with Ticks = m.Ticks + 1 }, Cmd.none
            | Input.Msg Inc -> { m with Count = m.Count + 1 }, Cmd.none
            | Input.Msg(Fetched n) -> { m with Count = m.Count + n }, Cmd.none
            | _ -> m, Cmd.none
      View = fun _ m -> Frame.ofLines [ "Count: " + string m.Count; "Ticks: " + string m.Ticks ]
      Subscribe = fun m -> if m.Watching then [ Sub.Tick(seconds 1.0) ] else [] }

// --- a filterable list built on Viewport ---------------------------------------------------------------------

type ListModel =
    { Items: string list
      Query: string
      Cursor: int
      Height: int
      Chosen: string option }

let private shown (m: ListModel) : (int * string) list = Viewport.filter id m.Items m.Query

/// A list with a filter line on top and one row per item (a window that follows the cursor), `Up`/`Down`/
/// `PageUp`/`PageDown`/`Home`/`End` to move, typing to filter, Enter to choose, Escape to quit. The cursor sits at
/// the end of the filter text.
let listProgram (items: string list) : Program<ListModel, unit> =
    let page (m: ListModel) = max 1 (m.Height - 1)

    { Init = fun s -> { Items = items; Query = ""; Cursor = 0; Height = s.Height; Chosen = None }, Cmd.none
      Update =
        fun input m ->
            match input with
            | Input.Event(Event.Resize s) -> { m with Height = s.Height }, Cmd.none
            | Input.Event(Event.Key k) ->
                match k.Code with
                | KeyCode.Enter ->
                    let chosen = shown m |> List.tryItem m.Cursor |> Option.map snd
                    { m with Chosen = chosen }, Cmd.Quit
                | KeyCode.Escape -> m, Cmd.Quit
                | KeyCode.Backspace when m.Query <> "" ->
                    { m with Query = m.Query.Substring(0, m.Query.Length - 1); Cursor = 0 }, Cmd.none
                | KeyCode.Char c when not k.Ctrl && not k.Alt -> { m with Query = m.Query + c; Cursor = 0 }, Cmd.none
                | _ ->
                    match KeyPress.toKey k |> Option.bind (Viewport.navigate (page m) (List.length (shown m)) m.Cursor) with
                    | Some cursor -> { m with Cursor = cursor }, Cmd.none
                    | None -> m, Cmd.none
            | _ -> m, Cmd.none
      View =
        fun s m ->
            let rows = shown m
            let rowCount = max 1 (s.Height - 1)
            let start = Viewport.windowStart rows.Length rowCount m.Cursor

            let visible =
                rows
                |> List.skip start
                |> List.truncate rowCount
                |> List.mapi (fun i (_, label) -> (if start + i = m.Cursor then "> " else "  ") + label)

            Frame.ofLines (("Filter: " + m.Query) :: visible)
            |> Frame.withCursor 0 (8 + Width.display m.Query)
      Subscribe = fun _ -> [] }

// --- snapshots -------------------------------------------------------------------------------------------------

let private snapshots = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots"))

/// Compare `actual` with `snapshots/<name>`; `FLAP_UPDATE_SNAPSHOTS=1` rewrites the file (review the diff).
let verify (name: string) (actual: string) : unit = Snapshot.verify snapshots name actual

/// Terminal output made readable: escape as `\e`, carriage return as `\r`, and each newline ends a line, so a
/// snapshot shows the control sequences and diffs well. Each write is on its own line, marked `write N:`.
let visible (text: string) : string =
    text.Replace("\u001b", "\\e").Replace("\r", "\\r").Replace("\n", "\\n\n")

/// Writes (one per draw) as text for a snapshot.
let writes (output: string list) : string =
    output
    |> List.mapi (fun i w -> "write " + string (i + 1) + ":\n" + visible w + "\n")
    |> String.concat ""

/// Frames as text for a snapshot: each line between `|` bars so trailing spaces show, and the cursor.
let frameText (frame: Frame) : string =
    let rows = frame.Lines |> List.map (fun l -> "|" + l + "|")

    let cursor =
        match frame.Cursor with
        | Some c -> [ "cursor " + string c.Row + "," + string c.Column ]
        | None -> [ "no cursor" ]

    String.concat "\n" (rows @ cursor)

/// All frames of a run for a snapshot.
let framesText (frames: Frame list) : string =
    frames
    |> List.mapi (fun i f -> "frame " + string (i + 1) + "\n" + frameText f + "\n")
    |> String.concat "\n"
