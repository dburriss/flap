namespace Flap.Tui

open Flap.Console

/// The key of a key press, without its modifiers.
[<RequireQualifiedAccess>]
type KeyCode =
    /// A printable character, as a string holding one Unicode scalar (one or two UTF-16 chars, so an emoji fits).
    /// A shifted character arrives as the character itself: `J`, not `j` with Shift.
    | Char of string
    | Enter
    | Escape
    | Backspace
    | Tab
    | Up
    | Down
    | Left
    | Right
    | Home
    | End
    | PageUp
    | PageDown
    | Insert
    | Delete
    /// A function key, `F 1` to `F 12`.
    | F of int

/// A key press: a key and the modifiers held with it. A terminal cannot report every combination, so what the
/// decoder produces is: Ctrl with a letter (`Ctrl+C` is `Char "c"` with `Ctrl`), Alt with anything, and Shift
/// with the keys that are not characters (Shift+Tab, Shift+Right, ...).
type KeyPress =
    { Code: KeyCode
      Ctrl: bool
      Alt: bool
      Shift: bool }

/// What the terminal and the loop report to a program. The decoder produces `Key`, `Paste` and `Mouse`; the loop adds
/// `Resize` (the terminal changed size) and `Tick` (a `Sub.Tick` subscription fired).
[<RequireQualifiedAccess>]
type Event =
    | Key of KeyPress
    /// Text from a bracketed paste (`ESC [ 200 ~` ... `ESC [ 201 ~`), delivered as one event, unmodified.
    | Paste of string
    /// A mouse report (SGR, `ESC [ < b ; x ; y M` or `m`). The terminal sends these only after the program asked
    /// for them with `Options.Mouse`, and the loop drops them otherwise.
    | Mouse of MouseEvent
    /// The terminal now has this size.
    | Resize of Size
    /// A tick subscription fired; the time since the previous tick (or since the subscription started).
    | Tick of System.TimeSpan

module KeyPress =

    /// `code` with no modifiers.
    let plain (code: KeyCode) : KeyPress =
        { Code = code
          Ctrl = false
          Alt = false
          Shift = false }

    /// A printable character with no modifiers. `text` is one Unicode scalar.
    let ofChar (text: string) : KeyPress = plain (KeyCode.Char text)

    /// `key` with Ctrl held.
    let withCtrl (key: KeyPress) : KeyPress = { key with Ctrl = true }

    /// `key` with Alt held.
    let withAlt (key: KeyPress) : KeyPress = { key with Alt = true }

    /// `key` with Shift held.
    let withShift (key: KeyPress) : KeyPress = { key with Shift = true }

    /// The `KeyPress` for a `Flap.Console.Key`, so code that produces `Key`s (prompts, `TerminalInput.scripted`) can
    /// feed a TUI. Total: `toKey (ofKey k)` is `Some k`.
    let ofKey (key: Key) : KeyPress =
        match key with
        | Key.Character c -> ofChar (string c)
        | Key.Enter -> plain KeyCode.Enter
        | Key.Escape -> plain KeyCode.Escape
        | Key.Backspace -> plain KeyCode.Backspace
        | Key.Delete -> plain KeyCode.Delete
        | Key.Tab -> plain KeyCode.Tab
        | Key.Up -> plain KeyCode.Up
        | Key.Down -> plain KeyCode.Down
        | Key.Left -> plain KeyCode.Left
        | Key.Right -> plain KeyCode.Right
        | Key.Home -> plain KeyCode.Home
        | Key.End -> plain KeyCode.End
        | Key.PageUp -> plain KeyCode.PageUp
        | Key.PageDown -> plain KeyCode.PageDown
        | Key.Ctrl c -> withCtrl (ofChar (string c))

    /// The `Flap.Console.Key` for a key press, or `None` when `Key` cannot say it: any Alt or Shift, Ctrl with
    /// anything but a lower case letter, Ctrl with a key that is not a character, Insert, function keys, and a
    /// character outside the Basic Multilingual Plane.
    let toKey (press: KeyPress) : Key option =
        if press.Alt || press.Shift then
            None
        else
            match press.Code, press.Ctrl with
            | KeyCode.Char s, false when s.Length = 1 -> Some(Key.Character s.[0])
            | KeyCode.Char s, true when s.Length = 1 && s.[0] >= 'a' && s.[0] <= 'z' -> Some(Key.Ctrl s.[0])
            | _, true -> None
            | KeyCode.Enter, _ -> Some Key.Enter
            | KeyCode.Escape, _ -> Some Key.Escape
            | KeyCode.Backspace, _ -> Some Key.Backspace
            | KeyCode.Delete, _ -> Some Key.Delete
            | KeyCode.Tab, _ -> Some Key.Tab
            | KeyCode.Up, _ -> Some Key.Up
            | KeyCode.Down, _ -> Some Key.Down
            | KeyCode.Left, _ -> Some Key.Left
            | KeyCode.Right, _ -> Some Key.Right
            | KeyCode.Home, _ -> Some Key.Home
            | KeyCode.End, _ -> Some Key.End
            | KeyCode.PageUp, _ -> Some Key.PageUp
            | KeyCode.PageDown, _ -> Some Key.PageDown
            | _ -> None
