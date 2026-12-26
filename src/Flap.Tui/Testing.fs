namespace Flap.Tui

open System
open Flap.Console

/// Helpers for testing a program written with `Flap.Tui`: inputs to feed `Program.step` or `Scripted.run`, and a
/// frame read as text, so a test can find a word and click on it instead of counting columns. Pure (no terminal,
/// no files), so it works under Fable too. Positions are 0-based, the same as the `MouseEvent` the decoder reads.
module Testing =

    /// An input for a key press with no modifiers.
    let press (code: KeyCode) : Input<'msg> = Input.Event(Event.Key(KeyPress.plain code))

    /// An input for a key press of one character.
    let key (c: string) : Input<'msg> = Input.Event(Event.Key(KeyPress.ofChar c))

    /// An input for each character of `text`, as if typed.
    let typed (text: string) : Input<'msg> list = [ for c in text -> key (string c) ]

    /// An input for a left click at `column` and `row`.
    let click (column: int) (row: int) : Input<'msg> =
        Input.Event(Event.Mouse(MouseEvent.press MouseButton.Left column row))

    /// An input for the wheel turned down at `column` and `row`.
    let wheelDown (column: int) (row: int) : Input<'msg> =
        Input.Event(Event.Mouse(MouseEvent.wheel MouseAction.WheelDown column row))

    /// An input for the wheel turned up at `column` and `row`.
    let wheelUp (column: int) (row: int) : Input<'msg> =
        Input.Event(Event.Mouse(MouseEvent.wheel MouseAction.WheelUp column row))

    /// An input for the wheel tilted left at `column` and `row`.
    let wheelLeft (column: int) (row: int) : Input<'msg> =
        Input.Event(Event.Mouse(MouseEvent.wheel MouseAction.WheelLeft column row))

    /// An input for the wheel tilted right at `column` and `row`.
    let wheelRight (column: int) (row: int) : Input<'msg> =
        Input.Event(Event.Mouse(MouseEvent.wheel MouseAction.WheelRight column row))

    /// The lines of a frame as the screen shows them: escape sequences (styles) removed.
    let lines (frame: Frame) : string list = frame.Lines |> List.map Width.stripAnsi

    /// The frame as plain text, one line per row.
    let text (frame: Frame) : string = String.Join("\n", lines frame)

    /// The frame for a snapshot: each line between `|` bars so trailing spaces show (escape sequences kept), then
    /// the cursor as `cursor row,column`, or `no cursor`. No newline at the end.
    let frameText (frame: Frame) : string =
        let rows = frame.Lines |> List.map (fun l -> "|" + l + "|")

        let cursor =
            match frame.Cursor with
            | Some c -> [ "cursor " + string c.Row + "," + string c.Column ]
            | None -> [ "no cursor" ]

        String.Join("\n", rows @ cursor)

    /// Where `needle` first appears on screen, as `(column, row)`: the display column of its first character
    /// (wide characters count 2, escape sequences 0) and the row, scanning top to bottom. `None` when it is not
    /// there, or `needle` is empty. A click at the position lands on the text, wherever the layout puts it.
    let find (needle: string) (frame: Frame) : (int * int) option =
        if String.IsNullOrEmpty needle then
            None
        else
            lines frame
            |> List.indexed
            |> List.tryPick (fun (row, line) ->
                match line.IndexOf(needle, StringComparison.Ordinal) with
                | -1 -> None
                | i -> Some(Width.display (line.Substring(0, i)), row))

    /// A left click on the first appearance of `needle` in `frame`. Fails with the frame in the message when the
    /// text is not there, so the test says what it looked at.
    let clickOn (needle: string) (frame: Frame) : Input<'msg> =
        match find needle frame with
        | Some(column, row) -> click column row
        | None -> failwith ("no \"" + needle + "\" in the frame:\n" + text frame)
