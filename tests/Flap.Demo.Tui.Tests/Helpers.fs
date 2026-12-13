module Flap.Demo.Tui.Tests.Helpers

open System.IO
open Flap.Console
open Flap.Testing
open Flap.Tui
open Tui.Domain
open Tui.Cli
open Tui.Cli.Console

let snapshots = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots"))

let verify (name: string) (actual: string) : unit = Snapshot.verify snapshots name actual

let size (w: int) (h: int) : Size = { Width = w; Height = h }

/// A frame for a snapshot, with the newline the snapshot files end in.
let frameText (frame: Frame) : string = Testing.frameText frame + "\n"

/// A styled frame for a snapshot: escapes made visible.
let styledText (frame: Frame) : string = (frameText frame).Replace("\u001b", "\\e")

/// The look the tests draw with: plain, so the snapshots are text.
let plain: Look = { Ask.defaultLook ColourLevel.TrueColour with Theme = Theme.plain }

let envWith (look: Look) : Env = { Look = look; Fleet = SampleFleet.services }

let env = envWith plain

/// Run the console from `start` at a size through the inputs.
let runFrom (e: Env) (start: Start) (w: int) (h: int) (inputs: Input<unit> list) =
    Scripted.run { ScreenSize = size w h; Mode = Mode.AlternateScreen } (Ui.program e start) (List.map Cue.Send inputs)

let run (w: int) (h: int) (inputs: Input<unit> list) = runFrom env { Tab = OverviewTab } w h inputs

let last (r: ScriptResult<Model, unit>) : Frame = List.last r.Frames

let screen (r: ScriptResult<Model, unit>) : string = Testing.text (last r)

/// Key inputs with modifiers, which `Testing` has no helper for.
let shiftTab: Input<unit> = Input.Event(Event.Key(KeyPress.withShift (KeyPress.plain KeyCode.Tab)))
let alt (c: string) : Input<unit> = Input.Event(Event.Key(KeyPress.withAlt (KeyPress.ofChar c)))
let ctrl (c: string) : Input<unit> = Input.Event(Event.Key(KeyPress.withCtrl (KeyPress.ofChar c)))
let resize (w: int) (h: int) : Input<unit> = Input.Event(Event.Resize(size w h))

/// `Deps` on the sample fleet with a fixed width.
let deps: Deps = { Fleet = SampleFleet.fleet; Width = fun () -> 80 }
