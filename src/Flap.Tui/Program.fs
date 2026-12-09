namespace Flap.Tui

open System
open System.Threading

/// What a program asks the loop to do. Commands are data: `Program.step` returns them without running
/// anything, so a test can inspect them.
[<RequireQualifiedAccess>]
type Cmd<'msg> =
    /// Stop the loop. The frame of the update that asked for it is still drawn.
    | Quit
    /// Several commands, in order. `Cmd.flatten` removes the nesting.
    | Batch of Cmd<'msg> list
    /// Deliver `msg` as `Input.Msg` after the delay (a delay of zero or less means as soon as possible).
    | After of TimeSpan * 'msg
    /// Run the function off the loop's thread and deliver its result as `Input.Msg`. The function must be
    /// thread-safe. The token is cancelled when the program quits, and a result that arrives after `Quit` is
    /// dropped, so a long command should watch the token and stop early; the loop does not wait for it.
    | Run of (CancellationToken -> 'msg)
    /// Write a line (or lines) above the UI, for inline mode where it stays in the scrollback. Ignored in the
    /// alternate screen, which has no scrollback to write to.
    | Print of string

[<RequireQualifiedAccess>]
module Cmd =

    /// No command.
    let none<'msg> : Cmd<'msg> = Cmd.Batch []

    /// The commands of `cmd` in order with every `Batch` unpacked: no `Batch` is left in the result, so the
    /// result is empty for `Cmd.none`.
    let flatten (cmd: Cmd<'msg>) : Cmd<'msg> list =
        let rec go (acc: Cmd<'msg> list) (c: Cmd<'msg>) : Cmd<'msg> list =
            match c with
            | Cmd.Batch cs -> List.fold go acc cs
            | single -> single :: acc

        go [] cmd |> List.rev

/// What a program wants to be told about while its model is in a given state. The type parameter is the
/// program's message type, for subscriptions that deliver one (only ticks so far, which deliver an `Event`).
[<RequireQualifiedAccess>]
type Sub<'msg> =
    /// An `Event.Tick` every interval, for as long as the subscription is in the list `Subscribe` returns. An
    /// interval of zero or less is ignored.
    | Tick of TimeSpan

/// Where the real terminal cursor goes: zero-based, within the frame.
type Cursor = { Row: int; Column: int }

/// What a program shows: the lines of the screen, top to bottom, and where the terminal cursor goes (`None`
/// hides it). Lines are ANSI text as the `Flap.Console` widgets return them. A line that holds a newline is
/// taken as several lines, a line wider than the terminal is cut to fit, and lines past the terminal's height
/// are dropped.
type Frame = { Lines: string list; Cursor: Cursor option }

[<RequireQualifiedAccess>]
module Frame =

    /// A frame of these lines with the cursor hidden.
    let ofLines (lines: string list) : Frame = { Lines = lines; Cursor = None }

    /// `frame` with the cursor at `row` and `column` (zero-based).
    let withCursor (row: int) (column: int) (frame: Frame) : Frame =
        { frame with Cursor = Some { Row = row; Column = column } }

    /// `frame` with its cursor moved down by `rows` and right by `columns`, for placing a component's frame (whose
    /// cursor is relative to the component) in a bigger one. The lines are not changed. No cursor stays none.
    let shiftCursor (rows: int) (columns: int) (frame: Frame) : Frame =
        { frame with
            Cursor =
                frame.Cursor
                |> Option.map (fun c -> { Row = c.Row + rows; Column = c.Column + columns }) }

/// What an update receives: something the terminal or loop reports, or a message the program sent itself
/// (with `Cmd.After` or `Cmd.Run`).
[<RequireQualifiedAccess>]
type Input<'msg> =
    | Event of Event
    | Msg of 'msg

/// A terminal program in the Elm style. Every function is pure, so a program is tested by feeding it inputs
/// (`Program.step`, `Scripted.run`) and looking at its frames, with no terminal.
type Program<'model, 'msg> =
    {
        /// The first model, for a terminal of this size, and the commands to start with.
        Init: Size -> 'model * Cmd<'msg>
        /// The next model for an input, and the commands to run.
        Update: Input<'msg> -> 'model -> 'model * Cmd<'msg>
        /// What to show for a model on a terminal of this size.
        View: Size -> 'model -> Frame
        /// The subscriptions that should be running while the model is in this state.
        Subscribe: 'model -> Sub<'msg> list
    }

[<RequireQualifiedAccess>]
module Program =

    /// A program with no messages of its own: `update` takes the `Event` directly, so there is no `Input.Msg` to
    /// match (the only message a `Cmd.After` or `Cmd.Run` can deliver is `()`, and it is ignored). It has no
    /// subscriptions; for ticks, set `Subscribe` on the result (`{ program with Subscribe = ... }`).
    let ofEvents
        (init: Size -> 'model * Cmd<unit>)
        (update: Event -> 'model -> 'model * Cmd<unit>)
        (view: Size -> 'model -> Frame)
        : Program<'model, unit> =
        { Init = init
          Update =
            fun input model ->
                match input with
                | Input.Event e -> update e model
                | Input.Msg() -> model, Cmd.none
          View = view
          Subscribe = fun _ -> [] }

    /// The first model and its commands, flattened (see `Cmd.flatten`).
    let init (program: Program<'model, 'msg>) (size: Size) : 'model * Cmd<'msg> list =
        let model, cmd = program.Init size
        model, Cmd.flatten cmd

    /// Feed one input to the program: the new model and the commands to run, flattened (see `Cmd.flatten`) with
    /// `Cmd.Quit` left in the list as data. Nothing runs and nothing is drawn.
    let step (program: Program<'model, 'msg>) (input: Input<'msg>) (model: 'model) : 'model * Cmd<'msg> list =
        let next, cmd = program.Update input model
        next, Cmd.flatten cmd

    /// Whether the commands ask to quit.
    let quits (cmds: Cmd<'msg> list) : bool =
        cmds |> List.exists (fun c -> match c with Cmd.Quit -> true | _ -> false)
