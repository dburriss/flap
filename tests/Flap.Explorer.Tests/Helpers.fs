module Flap.Explorer.Tests.Helpers

open System.IO
open Flap.Console
open Flap.Testing
open Flap.Tui

let snapshots = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots"))

let verify (name: string) (actual: string) : unit = Snapshot.verify snapshots name actual

let size (w: int) (h: int) : Size = { Width = w; Height = h }

let key (c: string) : Cue<unit> = Cue.Send(Input.Event(Event.Key(KeyPress.ofChar c)))
let press (code: KeyCode) : Cue<unit> = Cue.Send(Input.Event(Event.Key(KeyPress.plain code)))
let typed (text: string) : Cue<unit> list = [ for c in text -> key (string c) ]
let click (column: int) (row: int) : Cue<unit> =
    Cue.Send(Input.Event(Event.Mouse(MouseEvent.press MouseButton.Left column row)))
let wheelDown (column: int) (row: int) : Cue<unit> =
    Cue.Send(Input.Event(Event.Mouse(MouseEvent.wheel MouseAction.WheelDown column row)))

let frameText (frame: Frame) : string =
    let rows = frame.Lines |> List.map (fun l -> "|" + l + "|")
    let cursor =
        match frame.Cursor with
        | Some c -> "cursor " + string c.Row + "," + string c.Column
        | None -> "no cursor"
    String.concat "\n" (rows @ [ cursor ]) + "\n"

/// The look the tests draw with: plain, so the snapshots are text.
let plain: Look = { Ask.defaultLook ColourLevel.TrueColour with Theme = Theme.plain }
