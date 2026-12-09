module Flap.Explorer.Tests.Helpers

open System.IO
open Flap.Console
open Flap.Testing
open Flap.Tui

let snapshots = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots"))

let verify (name: string) (actual: string) : unit = Snapshot.verify snapshots name actual

let size (w: int) (h: int) : Size = { Width = w; Height = h }

/// A frame for a snapshot, with the newline the snapshot files end in.
let frameText (frame: Frame) : string = Testing.frameText frame + "\n"

/// The look the tests draw with: plain, so the snapshots are text.
let plain: Look = { Ask.defaultLook ColourLevel.TrueColour with Theme = Theme.plain }
