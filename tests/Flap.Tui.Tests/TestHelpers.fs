module Flap.Tui.Tests.TestHelpers

open System.Text
open Flap.Tui

/// The bytes of `text` as UTF-8.
let bytes (text: string) : byte[] = Encoding.UTF8.GetBytes text

/// Arbitrary bytes, for input that is not valid UTF-8.
let raw (values: int list) : byte[] = values |> List.map byte |> Array.ofList

let private codeName (code: KeyCode) : string =
    match code with
    | KeyCode.Char " " -> "Space"
    | KeyCode.Char s -> s
    | KeyCode.Enter -> "Enter"
    | KeyCode.Escape -> "Escape"
    | KeyCode.Backspace -> "Backspace"
    | KeyCode.Tab -> "Tab"
    | KeyCode.Up -> "Up"
    | KeyCode.Down -> "Down"
    | KeyCode.Left -> "Left"
    | KeyCode.Right -> "Right"
    | KeyCode.Home -> "Home"
    | KeyCode.End -> "End"
    | KeyCode.PageUp -> "PageUp"
    | KeyCode.PageDown -> "PageDown"
    | KeyCode.Insert -> "Insert"
    | KeyCode.Delete -> "Delete"
    | KeyCode.F n -> "F" + string n

/// A key press as text: modifiers in the order Ctrl, Alt, Shift, then the key (`Ctrl+Right`, `Alt+x`, `F5`).
let showPress (p: KeyPress) : string =
    (if p.Ctrl then "Ctrl+" else "")
    + (if p.Alt then "Alt+" else "")
    + (if p.Shift then "Shift+" else "")
    + codeName p.Code

/// A mouse event as text: modifiers, the action, then `@column,row` (`Ctrl+press-left@4,2`, `wheel-up@0,0`).
let showMouse (m: MouseEvent) : string =
    let button b =
        match b with
        | MouseButton.Left -> "left"
        | MouseButton.Middle -> "middle"
        | MouseButton.Right -> "right"

    let action =
        match m.Action with
        | MouseAction.Press b -> "press-" + button b
        | MouseAction.Release b -> "release-" + button b
        | MouseAction.WheelUp -> "wheel-up"
        | MouseAction.WheelDown -> "wheel-down"
        | MouseAction.WheelLeft -> "wheel-left"
        | MouseAction.WheelRight -> "wheel-right"

    (if m.Ctrl then "Ctrl+" else "")
    + (if m.Alt then "Alt+" else "")
    + (if m.Shift then "Shift+" else "")
    + action
    + "@"
    + string m.Column
    + ","
    + string m.Row

/// An event as text; a paste is `paste[text]`.
let show (e: Event) : string =
    match e with
    | Event.Key p -> showPress p
    | Event.Paste text -> "paste[" + text + "]"
    | Event.Mouse m -> showMouse m
    | Event.Resize size -> "resize[" + string size.Width + "x" + string size.Height + "]"
    | Event.Tick elapsed -> "tick[" + string elapsed.TotalMilliseconds + "ms]"

/// Events as one line, separated by spaces.
let showAll (events: Event list) : string = events |> List.map show |> String.concat " "

/// Feed each chunk in turn; the events they produced and the decoder after the last one.
let feedChunks (chunks: byte[] list) : Event list * Decoder =
    let mutable decoder = Decoder.initial
    let events = ResizeArray<Event>()

    for chunk in chunks do
        let next, produced = Decoder.step (DecoderInput.Bytes chunk) decoder
        decoder <- next
        events.AddRange produced

    List.ofSeq events, decoder

/// The events for `bytes` fed in one read.
let decode (input: byte[]) : Event list = feedChunks [ input ] |> fst

/// The events for `text` (UTF-8) fed in one read, as text.
let decodeText (text: string) : string = decode (bytes text) |> showAll

/// What the escape timeout settles for `decoder`.
let timeout (decoder: Decoder) : Event list * Decoder =
    let next, events = Decoder.step DecoderInput.Timeout decoder
    events, next

/// `input` cut into single bytes.
let byByte (input: byte[]) : byte[] list = input |> Array.map (fun b -> [| b |]) |> List.ofArray
