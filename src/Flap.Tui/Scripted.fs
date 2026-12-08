namespace Flap.Tui

open System
open System.Threading

/// One step of a scripted run.
[<RequireQualifiedAccess>]
type Cue<'msg> =
    /// Deliver this input now.
    | Send of Input<'msg>
    /// Let this much (virtual) time pass: the `Cmd.After` messages and ticks that fall due are delivered, in
    /// the order they fall due.
    | Advance of TimeSpan

/// What a scripted run starts from.
type ScriptOptions =
    {
        /// The terminal size the program starts with (a `Resize` input changes it).
        ScreenSize: Size
        /// Whether the output is drawn for the alternate screen or inline.
        Mode: Mode
    }

/// What a scripted run produced.
type ScriptResult<'model, 'msg> =
    {
        /// The model when the run ended.
        Model: 'model
        /// The frame after `Init` and after every input the program handled, in order.
        Frames: Frame list
        /// The text the loop would have written to the terminal, in order: the setup, then each draw and each
        /// `Cmd.Print` (a draw that changed nothing writes nothing and is not listed).
        Output: string list
        /// The text that hands the terminal back at the end.
        Leave: string
        /// Every command the program returned, flattened, in the order it returned them.
        Cmds: Cmd<'msg> list
        /// Whether the run ended because the program quit (rather than because the script ran out).
        Quit: bool
    }

/// Runs a program from a script, with no terminal, no threads and no waiting, as the real loop would except
/// that time is virtual: `Cue.Advance` moves the clock, and `Cmd.After` and tick subscriptions fall due on it.
[<RequireQualifiedAccess>]
module Scripted =

    // More deliveries than this means a program that keeps making work for itself (an `After` of zero that
    // asks for another one); stop rather than hang the test.
    let private maxDeliveries = 100000

    /// Run `program` through `cues` and return what it drew and asked for.
    ///
    /// - `Init` runs first; then each `Cue.Send` is delivered, and a frame is drawn after every input.
    /// - A `Cmd.After` is delivered once the clock reaches its delay; a `Cmd.Run` function is called at once,
    ///   in place, with a token that is never cancelled, and its result is delivered next. When several are
    ///   due at the same time, `After` messages go first (in the order they were asked for), then ticks
    ///   (shortest interval first).
    /// - A `Sub.Tick` runs while the model's `Subscribe` lists it: it starts when it first appears and stops
    ///   when it disappears, and delivers `Event.Tick` each interval.
    /// - A `Resize` input changes the size the next views and draws use.
    /// - The run stops at `Cmd.Quit`, after drawing that update's frame; later cues, `After` messages and
    ///   ticks are dropped.
    let run (options: ScriptOptions) (program: Program<'model, 'msg>) (cues: Cue<'msg> list) : ScriptResult<'model, 'msg> =
        let mode = options.Mode
        let size = ref options.ScreenSize
        let clock = ref TimeSpan.Zero
        let deliveries = ref 0
        let quit = ref false
        let state = ref (Render.initial options.ScreenSize)
        let timers = ref Timers.empty<'msg>
        let frames = ResizeArray<Frame>()
        let output = ResizeArray<string>()
        let cmds = ResizeArray<Cmd<'msg>>()
        output.Add(Render.enter mode)

        let schedule (delay: TimeSpan) (msg: 'msg) =
            timers.Value <- Timers.after clock.Value delay msg timers.Value

        let write (text: string) = if text <> "" then output.Add text

        let draw (model: 'model) =
            let frame = program.View size.Value model
            frames.Add frame
            let text, next = Render.draw mode size.Value state.Value frame
            state.Value <- next
            write text

        let syncTimers (model: 'model) =
            timers.Value <- Timers.sync clock.Value (program.Subscribe model) timers.Value

        // act on what an update (or Init) asked for, then draw
        let settle (model: 'model) (asked: Cmd<'msg> list) =
            for cmd in asked do
                cmds.Add cmd

                if not quit.Value then
                    match cmd with
                    | Cmd.Quit -> quit.Value <- true
                    | Cmd.After(delay, msg) -> schedule delay msg
                    | Cmd.Run work -> schedule TimeSpan.Zero (work CancellationToken.None)
                    | Cmd.Print text ->
                        let written, next = Render.print mode state.Value text
                        state.Value <- next
                        write written
                    | Cmd.Batch _ -> ()

            syncTimers model
            draw model

        let first, startCmds = Program.init program size.Value
        let model = ref first
        settle first startCmds

        let deliver (input: Input<'msg>) =
            deliveries.Value <- deliveries.Value + 1

            if deliveries.Value > maxDeliveries then
                failwith "Scripted.run: the program keeps asking for more input (an endless chain of Cmd.After?)"

            match input with
            | Input.Event(Event.Resize s) -> size.Value <- s
            | _ -> ()

            let next, asked = Program.step program input model.Value
            model.Value <- next
            settle next asked

        // deliver everything that falls due up to `target`, earliest first (a loop, not recursion: a long chain
        // of deliveries must not grow the stack)
        let advanceTo (target: TimeSpan) =
            let moving = ref true

            while moving.Value && not quit.Value do
                match Timers.take target timers.Value with
                | Some(due, input, rest) ->
                    timers.Value <- rest
                    clock.Value <- due
                    deliver input
                | None ->
                    clock.Value <- target
                    moving.Value <- false

        advanceTo clock.Value

        let rec go (rest: Cue<'msg> list) =
            match rest with
            | [] -> ()
            | _ when quit.Value -> ()
            | Cue.Send input :: tail ->
                deliver input
                advanceTo clock.Value
                go tail
            | Cue.Advance span :: tail ->
                advanceTo (clock.Value + (if span > TimeSpan.Zero then span else TimeSpan.Zero))
                go tail

        go cues

        { Model = model.Value
          Frames = List.ofSeq frames
          Output = List.ofSeq output
          Leave = Render.leave mode state.Value
          Cmds = List.ofSeq cmds
          Quit = quit.Value }
