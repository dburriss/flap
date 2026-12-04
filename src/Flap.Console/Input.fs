namespace Flap.Console

/// A key press, decoded from the terminal. Cases are accessed qualified (`Key.Enter`) so they never clash
/// with other names such as `Left` and `Right` (table alignment).
[<RequireQualifiedAccess>]
type Key =
    /// A printable character (including space).
    | Character of char
    | Enter
    | Escape
    | Backspace
    | Delete
    | Tab
    | Up
    | Down
    | Left
    | Right
    | Home
    | End
    | PageUp
    | PageDown
    /// Ctrl plus a letter, lower case: Ctrl+C is `Ctrl 'c'`.
    | Ctrl of char

/// Everything the prompts need from the input side of a terminal. Like `Terminal`, a plain record of
/// functions, so it can be faked in tests or implemented for another platform (it compiles under Fable).
/// The field names differ from `Terminal`'s on purpose, so record literals of either infer without help.
type TerminalInput =
    {
        /// Whether stdin is an interactive terminal that can deliver single key presses. False for pipes,
        /// redirects and `TERM=dumb`.
        IsInputTty: bool
        /// Block until the next key. `None` at the end of the input.
        ReadKey: unit -> Key option
        /// Block until a whole line has been typed. `None` at the end of the input.
        ReadLine: unit -> string option
    }

/// Fakes and the real input.
module TerminalInput =

    /// A scripted input: `ReadKey` hands out `keys` in order and `ReadLine` hands out `lines` in order,
    /// both ending with `None`. For tests, and for driving a prompt from a script. Pure.
    let scripted (isTty: bool) (keys: Key list) (lines: string list) : TerminalInput =
        let keys = ref keys
        let lines = ref lines

        { IsInputTty = isTty
          ReadKey =
            fun () ->
                match keys.Value with
                | k :: rest ->
                    keys.Value <- rest
                    Some k
                | [] -> None
          ReadLine =
            fun () ->
                match lines.Value with
                | l :: rest ->
                    lines.Value <- rest
                    Some l
                | [] -> None }

    /// The keys that type `text`, one `Key.Character` per character.
    let typeText (text: string) : Key list = text |> Seq.map Key.Character |> List.ofSeq

#if !FABLE_COMPILER
    open System

    let private toKey (info: ConsoleKeyInfo) : Key option =
        let ctrl = info.Modifiers.HasFlag ConsoleModifiers.Control

        if ctrl && info.Key >= ConsoleKey.A && info.Key <= ConsoleKey.Z then
            Some(Key.Ctrl(char (int 'a' + int info.Key - int ConsoleKey.A)))
        else
            match info.Key with
            | ConsoleKey.Enter -> Some Key.Enter
            | ConsoleKey.Escape -> Some Key.Escape
            | ConsoleKey.Backspace -> Some Key.Backspace
            | ConsoleKey.Delete -> Some Key.Delete
            | ConsoleKey.Tab -> Some Key.Tab
            | ConsoleKey.UpArrow -> Some Key.Up
            | ConsoleKey.DownArrow -> Some Key.Down
            | ConsoleKey.LeftArrow -> Some Key.Left
            | ConsoleKey.RightArrow -> Some Key.Right
            | ConsoleKey.Home -> Some Key.Home
            | ConsoleKey.End -> Some Key.End
            | ConsoleKey.PageUp -> Some Key.PageUp
            | ConsoleKey.PageDown -> Some Key.PageDown
            | _ when info.KeyChar >= ' ' && info.KeyChar <> '\127' -> Some(Key.Character info.KeyChar)
            | _ -> None

    // Without this, Ctrl+C ends the process before a prompt can clean up. It is set only while a key is
    // awaited and always put back, so the rest of the program keeps the normal Ctrl+C behaviour.
    let private readKey () : Key option =
        let previous =
            try
                Some Console.TreatControlCAsInput
            with _ ->
                None

        try
            try
                Console.TreatControlCAsInput <- true
            with _ ->
                ()

            let rec next () =
                match toKey (Console.ReadKey true) with
                | Some k -> Some k
                | None -> next ()

            next ()
        finally
            match previous with
            | Some p ->
                try
                    Console.TreatControlCAsInput <- p
                with _ ->
                    ()
            | None -> ()

    /// The real stdin. `IsInputTty` is true only when stdin is a terminal and `TERM` is not `dumb`. `ReadKey`
    /// reads one key without echoing it (and sees Ctrl+C as `Ctrl 'c'` instead of ending the process), so it
    /// must only be used when `IsInputTty` is true; `ReadLine` reads a line from stdin and works for pipes.
    /// .NET only.
    let system () : TerminalInput =
        let term =
            match Environment.GetEnvironmentVariable "TERM" with
            | null -> None
            | v -> Some v

        { IsInputTty = Capability.supportsAnimation (Terminal.isInputTty ()) term
          ReadKey = readKey
          ReadLine =
            fun () ->
                match Console.In.ReadLine() with
                | null -> None
                | l -> Some l }
#endif
