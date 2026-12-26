namespace Flap.Tui

/// What the decoder is given: bytes that were read, or word that the escape timeout elapsed with nothing new.
[<RequireQualifiedAccess>]
type DecoderInput =
    | Bytes of byte[]
    /// The escape timeout passed with no further bytes: a buffered lone Escape is a key press, not the start of a
    /// sequence.
    | Timeout

/// The decoder's state: the bytes of an unfinished key or sequence, and the text of a paste in progress.
/// Opaque; start from `Decoder.initial`.
type Decoder =
    private
        { Buffer: byte[]
          /// Chunks of the paste so far, newest first. `None` when not inside a paste.
          Paste: byte[] list option }

/// Decodes terminal input bytes into events. Pure: no I/O and no clock, so it compiles under Fable and a lone Escape
/// is tested by passing `DecoderInput.Timeout` instead of waiting.
///
/// Rules:
/// - Any number of keys may arrive in one read, and a key or sequence (including a UTF-8 character) may be split
///   across reads: feeding the bytes one at a time gives the same events as feeding them all at once.
/// - ESC alone is ambiguous, so it is held until more bytes arrive or `Timeout` is passed (`isPending` says when a
///   timeout is worth scheduling). ESC followed by a key is Alt with that key.
/// - CSI (`ESC [`) and SS3 (`ESC O`) sequences give arrows, Home, End, Insert, Delete, PageUp, PageDown, F1 to F12
///   and Shift+Tab, with the xterm modifier parameter (`ESC [ 1 ; 5 C` is Ctrl+Right).
/// - Control bytes are Ctrl with a letter, except Tab (9), Enter (13) and Backspace (8 and 127). A line feed (10)
///   is Ctrl+J, because a terminal in raw mode sends 13 for Enter.
/// - Bracketed paste is one `Event.Paste`; an unterminated paste is held until its end marker.
/// - A sequence that is well formed but not known is dropped whole. A malformed one is dropped up to the byte that
///   broke it, which is then read as the next key. Invalid UTF-8 bytes are dropped (a `U+FFFD` in a paste).
/// - SGR mouse reports (`ESC [ < b ; x ; y M` or `m`) are `Event.Mouse`: press and release of the left, middle and
///   right buttons, the wheel up, down, left and right, with Shift, Alt and Ctrl, at zero-based cells. Motion and
///   malformed reports are dropped whole. The terminal sends them only when asked (`Options.Mouse`).
/// - Not decoded, and dropped: the legacy X10 mouse form, focus events, device replies and the Kitty keyboard protocol.
[<RequireQualifiedAccess>]
module Decoder =

    /// The decoder before any input.
    let initial: Decoder = { Buffer = [||]; Paste = None }

    /// True when `DecoderInput.Timeout` would change the result: a lone ESC, or the start of a sequence or a
    /// character, is buffered. Schedule the escape timeout only then; it is not needed inside a paste.
    let isPending (decoder: Decoder) : bool =
        decoder.Paste.IsNone && decoder.Buffer.Length > 0

    // ---- bytes to text ---------------------------------------------------------------------------------

    let private esc = 0x1Buy

    /// The UTF-16 text of a Unicode scalar.
    let private scalarText (cp: int) : string =
        if cp < 0x10000 then
            string (char cp)
        else
            let v = cp - 0x10000
            string (char (0xD800 + (v >>> 10))) + string (char (0xDC00 + (v &&& 0x3FF)))

    [<RequireQualifiedAccess>]
    type private Utf8 =
        /// A scalar value and the bytes it took.
        | Scalar of int * int
        /// The byte at the start is not valid UTF-8; skip one byte.
        | Invalid
        /// A valid start, cut short: more bytes are needed.
        | Incomplete

    /// Read one UTF-8 scalar at `i`. Rejects overlong forms, surrogates and values above U+10FFFF.
    let private utf8At (b: byte[]) (i: int) : Utf8 =
        let lead = int b.[i]

        let len =
            if lead >= 0xC2 && lead <= 0xDF then 2
            elif lead >= 0xE0 && lead <= 0xEF then 3
            elif lead >= 0xF0 && lead <= 0xF4 then 4
            else 0

        if len = 0 then
            Utf8.Invalid
        else
            let available = b.Length - i
            let have = min len available
            let mutable ok = true
            let mutable k = 1

            while ok && k < have do
                let c = int b.[i + k]
                let lo, hi =
                    if k = 1 then
                        match lead with
                        | 0xE0 -> 0xA0, 0xBF
                        | 0xED -> 0x80, 0x9F
                        | 0xF0 -> 0x90, 0xBF
                        | 0xF4 -> 0x80, 0x8F
                        | _ -> 0x80, 0xBF
                    else
                        0x80, 0xBF

                if c < lo || c > hi then ok <- false
                k <- k + 1

            if not ok then Utf8.Invalid
            elif available < len then Utf8.Incomplete
            else
                let cont n = int b.[i + n] &&& 0x3F

                let cp =
                    match len with
                    | 2 -> ((lead &&& 0x1F) <<< 6) ||| cont 1
                    | 3 -> ((lead &&& 0x0F) <<< 12) ||| (cont 1 <<< 6) ||| cont 2
                    | _ -> ((lead &&& 0x07) <<< 18) ||| (cont 1 <<< 12) ||| (cont 2 <<< 6) ||| cont 3

                Utf8.Scalar(cp, len)

    /// Paste text: UTF-8 with each invalid byte (and a cut-off character at the end) read as U+FFFD.
    let private pasteText (b: byte[]) : string =
        let sb = System.Text.StringBuilder()
        let mutable i = 0

        while i < b.Length do
            if b.[i] < 0x80uy then
                sb.Append(char b.[i]) |> ignore
                i <- i + 1
            else
                match utf8At b i with
                | Utf8.Scalar(cp, n) ->
                    sb.Append(scalarText cp) |> ignore
                    i <- i + n
                | Utf8.Invalid | Utf8.Incomplete ->
                    sb.Append('�') |> ignore
                    i <- i + 1

        sb.ToString()

    // ---- one token --------------------------------------------------------------------------------------

    [<RequireQualifiedAccess>]
    type private Token =
        /// An event and the bytes it took.
        | Emit of Event * int
        /// Bytes dropped.
        | Skip of int
        /// A bracketed paste starts; the bytes taken include the start marker.
        | StartPaste of int
        /// Not enough bytes to tell yet.
        | More

    let private key (code: KeyCode) = Event.Key(KeyPress.plain code)

    /// The modifiers in an xterm modifier parameter: 1 + (Shift 1, Alt 2, Ctrl 4, Meta 8).
    let private withModifiers (m: int) (press: KeyPress) : KeyPress =
        if m <= 1 then
            press
        else
            let v = m - 1

            { press with
                Shift = press.Shift || v &&& 1 <> 0
                Alt = press.Alt || v &&& 2 <> 0 || v &&& 8 <> 0
                Ctrl = press.Ctrl || v &&& 4 <> 0 }

    /// A key that is not ESC and not the start of a sequence, at `i`.
    let private plainAt (b: byte[]) (i: int) : Token =
        let c = int b.[i]

        let emit press = Token.Emit(Event.Key press, 1)

        if c = 0 then emit (KeyPress.withCtrl (KeyPress.ofChar " "))
        elif c = 8 || c = 127 then emit (KeyPress.plain KeyCode.Backspace)
        elif c = 9 then emit (KeyPress.plain KeyCode.Tab)
        elif c = 13 then emit (KeyPress.plain KeyCode.Enter)
        elif c >= 1 && c <= 26 then emit (KeyPress.withCtrl (KeyPress.ofChar (string (char (c + 96)))))
        elif c >= 28 && c <= 31 then emit (KeyPress.withCtrl (KeyPress.ofChar (string (char (c + 64)))))
        elif c >= 32 && c < 127 then emit (KeyPress.ofChar (string (char c)))
        elif c >= 128 then
            match utf8At b i with
            | Utf8.Scalar(cp, n) -> Token.Emit(Event.Key(KeyPress.ofChar (scalarText cp)), n)
            | Utf8.Invalid -> Token.Skip 1
            | Utf8.Incomplete -> Token.More
        else
            Token.Skip 1

    /// The numbers in a CSI parameter string (`1;5`), empty fields as 0. `None` if it holds anything but digits and
    /// semicolons.
    let private numbers (b: byte[]) (start: int) (stop: int) : int list option =
        let mutable result = []
        let mutable current = 0
        let mutable ok = true

        for k in start .. stop - 1 do
            let c = int b.[k]

            if c >= 48 && c <= 57 then current <- min 100000 (current * 10 + (c - 48))
            elif c = 59 then
                result <- current :: result
                current <- 0
            else ok <- false

        if ok then Some(List.rev (current :: result)) else None

    let private nth (n: int) (xs: int list) : int =
        match List.tryItem n xs with
        | Some v -> v
        | None -> 0

    let private fKey (n: int) = KeyPress.plain (KeyCode.F n)

    /// The key a `CSI n ~` sequence names.
    let private tildeKey (n: int) : KeyPress option =
        match n with
        | 1 | 7 -> Some(KeyPress.plain KeyCode.Home)
        | 2 -> Some(KeyPress.plain KeyCode.Insert)
        | 3 -> Some(KeyPress.plain KeyCode.Delete)
        | 4 | 8 -> Some(KeyPress.plain KeyCode.End)
        | 5 -> Some(KeyPress.plain KeyCode.PageUp)
        | 6 -> Some(KeyPress.plain KeyCode.PageDown)
        | 11 | 12 | 13 | 14 | 15 -> Some(fKey (n - 10))
        | 17 | 18 | 19 | 20 | 21 -> Some(fKey (n - 11))
        | 23 | 24 -> Some(fKey (n - 12))
        | _ -> None

    /// The key a letter-final CSI or SS3 sequence names (`A` is Up, `P` is F1, ...).
    let private finalKey (final: char) : KeyPress option =
        match final with
        | 'A' -> Some(KeyPress.plain KeyCode.Up)
        | 'B' -> Some(KeyPress.plain KeyCode.Down)
        | 'C' -> Some(KeyPress.plain KeyCode.Right)
        | 'D' -> Some(KeyPress.plain KeyCode.Left)
        | 'H' -> Some(KeyPress.plain KeyCode.Home)
        | 'F' -> Some(KeyPress.plain KeyCode.End)
        | 'P' -> Some(fKey 1)
        | 'Q' -> Some(fKey 2)
        | 'R' -> Some(fKey 3)
        | 'S' -> Some(fKey 4)
        | _ -> None

    /// The mouse event of an SGR report's three numbers (`b ; x ; y`) and its final byte (`M` press or motion, `m`
    /// release), or `None` for what is not reported: motion, "no button", a wheel release, an
    /// unknown bit, and a position that is not a positive number below the clamp of `numbers`.
    let private sgrMouse (final: char) (ps: int list) : Event option =
        match ps with
        | [ code; x; y ] when x >= 1 && x < 100000 && y >= 1 && y < 100000 && code >= 0 && code < 128 ->
            let wheel = code &&& 64 <> 0
            let motion = code &&& 32 <> 0
            let low = code &&& 3

            let action =
                if motion then None
                elif wheel then
                    match low, final with
                    | 0, 'M' -> Some MouseAction.WheelUp
                    | 1, 'M' -> Some MouseAction.WheelDown
                    | 2, 'M' -> Some MouseAction.WheelLeft
                    | 3, 'M' -> Some MouseAction.WheelRight
                    | _ -> None
                else
                    let button =
                        match low with
                        | 0 -> Some MouseButton.Left
                        | 1 -> Some MouseButton.Middle
                        | 2 -> Some MouseButton.Right
                        | _ -> None

                    button
                    |> Option.map (fun bt -> if final = 'M' then MouseAction.Press bt else MouseAction.Release bt)

            action
            |> Option.map (fun a ->
                Event.Mouse
                    { Action = a
                      Column = x - 1
                      Row = y - 1
                      Shift = code &&& 4 <> 0
                      Alt = code &&& 8 <> 0
                      Ctrl = code &&& 16 <> 0 })
        | _ -> None

    /// `ESC [` at `i`.
    let private csiAt (b: byte[]) (i: int) : Token =
        let j = i + 2

        if j >= b.Length then
            Token.More
        elif b.[j] = byte '[' then
            // Linux console: ESC [ [ A to E are F1 to F5
            if j + 1 >= b.Length then Token.More
            else
                let c = int b.[j + 1]

                if c >= int 'A' && c <= int 'E' then Token.Emit(Event.Key(fKey (c - int 'A' + 1)), 4)
                else Token.Skip 3
        else
            // parameter bytes 0x30-0x3F, intermediate bytes 0x20-0x2F, then a final byte 0x40-0x7E
            let mutable k = j
            while k < b.Length && b.[k] >= 0x30uy && b.[k] <= 0x3Fuy do k <- k + 1
            let paramsEnd = k
            while k < b.Length && b.[k] >= 0x20uy && b.[k] <= 0x2Fuy do k <- k + 1

            if k >= b.Length then
                Token.More
            elif b.[k] < 0x40uy || b.[k] > 0x7Euy then
                Token.Skip(k - i) // malformed: drop what was read, not the byte that broke it
            else
                let consumed = k + 1 - i
                let final = char b.[k]

                if b.[j] = byte '<' && k = paramsEnd && (final = 'M' || final = 'm') then
                    // SGR mouse report: `<` then `b ; x ; y`
                    match numbers b (j + 1) paramsEnd |> Option.bind (sgrMouse final) with
                    | Some e -> Token.Emit(e, consumed)
                    | None -> Token.Skip consumed
                else

                match (if k = paramsEnd then numbers b j paramsEnd else None) with
                | None -> Token.Skip consumed // private markers (`?`, `<`), intermediates, sub-parameters: not keys
                | Some ps ->
                    let m = nth 1 ps

                    match final with
                    | '~' ->
                        match nth 0 ps with
                        | 200 -> Token.StartPaste consumed
                        | n ->
                            match tildeKey n with
                            | Some press -> Token.Emit(Event.Key(withModifiers m press), consumed)
                            | None -> Token.Skip consumed
                    | 'Z' -> Token.Emit(Event.Key(withModifiers m (KeyPress.withShift (KeyPress.plain KeyCode.Tab))), consumed)
                    | _ ->
                        match finalKey final with
                        | Some press -> Token.Emit(Event.Key(withModifiers m press), consumed)
                        | None -> Token.Skip consumed

    /// The key for `ESC O <final>` besides the letter keys: the numeric keypad in application mode.
    let private keypadKey (final: char) : KeyPress option =
        match final with
        | 'M' -> Some(KeyPress.plain KeyCode.Enter)
        | 'X' -> Some(KeyPress.ofChar "=")
        | 'j' -> Some(KeyPress.ofChar "*")
        | 'k' -> Some(KeyPress.ofChar "+")
        | 'l' -> Some(KeyPress.ofChar ",")
        | 'm' -> Some(KeyPress.ofChar "-")
        | 'n' -> Some(KeyPress.ofChar ".")
        | 'o' -> Some(KeyPress.ofChar "/")
        | c when c >= 'p' && c <= 'y' -> Some(KeyPress.ofChar (string (char (int '0' + int c - int 'p'))))
        | _ -> None

    /// `ESC O` at `i`: SS3, with an optional modifier digit some terminals put before the final byte.
    let private ss3At (b: byte[]) (i: int) : Token =
        let mutable k = i + 2
        while k < b.Length && b.[k] >= byte '0' && b.[k] <= byte '9' do k <- k + 1

        if k >= b.Length then
            Token.More
        else
            let final = char b.[k]
            let m = numbers b (i + 2) k |> Option.map (nth 0) |> Option.defaultValue 0

            let press =
                match finalKey final with
                | Some p -> Some p
                | None -> keypadKey final

            match press with
            | Some p -> Token.Emit(Event.Key(withModifiers m p), k + 1 - i)
            | None -> if b.[k] >= 0x20uy && b.[k] <= 0x7Euy then Token.Skip(k + 1 - i) else Token.Skip(k - i)

    /// The token at `i`.
    let private tokenAt (b: byte[]) (i: int) : Token =
        if b.[i] <> esc then
            plainAt b i
        elif i + 1 >= b.Length then
            Token.More
        else
            match b.[i + 1] with
            | 0x5Buy -> csiAt b i // [
            | 0x4Fuy -> ss3At b i // O
            | 0x1Buy -> Token.Emit(key KeyCode.Escape, 1) // ESC ESC: the first is a key press; the second starts over
            | _ ->
                // ESC and a key: Alt with that key
                match plainAt b (i + 1) with
                | Token.Emit(Event.Key press, n) -> Token.Emit(Event.Key(KeyPress.withAlt press), n + 1)
                | Token.Skip n -> Token.Skip(n + 1)
                | other -> other

    /// What an unfinished token means when no more bytes are coming, from the byte at `i`: (event, bytes taken).
    let private flushAt (b: byte[]) (i: int) : Event option * int =
        if b.[i] = esc && i + 1 >= b.Length then
            Some(key KeyCode.Escape), 1
        elif b.[i] = esc && i + 2 >= b.Length && (b.[i + 1] = 0x5Buy || b.[i + 1] = 0x4Fuy) then
            // ESC [ and ESC O are also Alt+[ and Alt+O
            Some(Event.Key(KeyPress.withAlt (KeyPress.ofChar (string (char b.[i + 1]))))), 2
        else
            None, b.Length - i // a cut-off sequence or character: drop it

    // ---- the state machine ------------------------------------------------------------------------------

    /// The end marker of a bracketed paste, `ESC [ 201 ~`.
    let private pasteEnd = [| 0x1Buy; byte '['; byte '2'; byte '0'; byte '1'; byte '~' |]

    let private indexOfPasteEnd (b: byte[]) (start: int) : int =
        let mutable found = -1
        let mutable i = start

        while found < 0 && i + pasteEnd.Length <= b.Length do
            let mutable same = true
            let mutable k = 0

            while same && k < pasteEnd.Length do
                if b.[i + k] <> pasteEnd.[k] then same <- false
                k <- k + 1

            if same then found <- i else i <- i + 1

        found

    let private run (flush: bool) (buffer: byte[]) (paste: byte[] list option) : Decoder * Event list =
        let events = System.Collections.Generic.List<Event>()
        let mutable paste = paste
        let mutable i = 0
        let mutable stop = false

        while not stop && i < buffer.Length do
            match paste with
            | Some chunks ->
                let at = indexOfPasteEnd buffer i

                if at >= 0 then
                    let all = Array.concat (List.rev (Array.sub buffer i (at - i) :: chunks))
                    events.Add(Event.Paste(pasteText all))
                    paste <- None
                    i <- at + pasteEnd.Length
                else
                    // keep the last bytes: they may be the start of the end marker
                    let keep = min (pasteEnd.Length - 1) (buffer.Length - i)
                    let take = buffer.Length - i - keep
                    if take > 0 then paste <- Some(Array.sub buffer i take :: chunks)
                    i <- i + take
                    stop <- true
            | None ->
                match tokenAt buffer i with
                | Token.Emit(e, n) ->
                    events.Add e
                    i <- i + n
                | Token.Skip n -> i <- i + n
                | Token.StartPaste n ->
                    paste <- Some []
                    i <- i + n
                | Token.More ->
                    if flush then
                        let e, n = flushAt buffer i
                        Option.iter events.Add e
                        i <- i + n
                    else
                        stop <- true

        { Buffer = Array.sub buffer i (buffer.Length - i)
          Paste = paste },
        List.ofSeq events

    /// Feed input to the decoder: the new state and the events it completed, in order. `Bytes` may hold any
    /// number of keys and may end in the middle of one; `Timeout` settles a lone Escape (and drops a cut-off
    /// sequence).
    let step (input: DecoderInput) (decoder: Decoder) : Decoder * Event list =
        match input with
        | DecoderInput.Bytes bytes -> run false (Array.append decoder.Buffer bytes) decoder.Paste
        | DecoderInput.Timeout -> run true decoder.Buffer decoder.Paste
