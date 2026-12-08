namespace Flap.Tui

/// The result of reading from an input source.
[<RequireQualifiedAccess>]
type ReadResult =
    /// Bytes that arrived (never empty).
    | Data of byte[]
    /// Nothing arrived within the timeout.
    | TimedOut
    /// The input is closed; there will be no more.
    | EndOfInput

/// Where input bytes come from, as a record of functions like `Flap.Console.Terminal`, so it can be faked.
type InputSource =
    {
        /// Wait up to `timeoutMs` milliseconds for bytes; a negative value waits for as long as it takes.
        Read: int -> ReadResult
    }

/// One step of a scripted input.
[<RequireQualifiedAccess>]
type ScriptStep =
    /// These bytes arrive in one read.
    | Bytes of byte[]
    /// Nothing arrives for a while: a read with a timeout gives `TimedOut`. A read that waits without a timeout
    /// skips it, as a real source would just keep waiting.
    | Pause

[<RequireQualifiedAccess>]
module InputSource =

    /// A source that plays `steps` in order and then ends. Pure: no terminal and no clock, so a test can say
    /// exactly which bytes arrive together and where the pauses are.
    let scripted (steps: ScriptStep list) : InputSource =
        let remaining = ref steps

        let rec read (timeoutMs: int) : ReadResult =
            match remaining.Value with
            | [] -> ReadResult.EndOfInput
            | ScriptStep.Bytes b :: rest ->
                remaining.Value <- rest
                if b.Length = 0 then read timeoutMs else ReadResult.Data b
            | ScriptStep.Pause :: rest ->
                remaining.Value <- rest
                if timeoutMs >= 0 then ReadResult.TimedOut else read timeoutMs

        { Read = read }

/// Turns an `InputSource` into events by running the bytes through a `Decoder`.
[<RequireQualifiedAccess>]
module EventReader =

    /// How long to wait after a lone ESC before taking it as the Escape key. Long enough for the rest of a
    /// sequence to arrive over a slow link, short enough that Escape does not feel laggy.
    let defaultEscapeTimeoutMs = 50

    /// A reader over `source`. Each call of the result blocks until the next event and returns it, or `None` at
    /// the end of the input (after any key still buffered, such as a final Escape, has been returned). While the
    /// decoder holds an unfinished key it waits only `escapeTimeoutMs` for more bytes before settling it, so a
    /// lone Escape arrives after that delay and everything else immediately. Not thread-safe: call it from one
    /// thread.
    let create (escapeTimeoutMs: int) (source: InputSource) : unit -> Event option =
        let decoder = ref Decoder.initial
        let queue = System.Collections.Generic.Queue<Event>()
        let finished = ref false

        let feed (input: DecoderInput) =
            let next, events = Decoder.step input decoder.Value
            decoder.Value <- next
            for e in events do
                queue.Enqueue e

        let rec next () : Event option =
            if queue.Count > 0 then
                Some(queue.Dequeue())
            elif finished.Value then
                None
            else
                let timeout = if Decoder.isPending decoder.Value then escapeTimeoutMs else -1

                match source.Read timeout with
                | ReadResult.Data bytes -> feed (DecoderInput.Bytes bytes)
                | ReadResult.TimedOut -> feed DecoderInput.Timeout
                | ReadResult.EndOfInput ->
                    finished.Value <- true
                    feed DecoderInput.Timeout

                next ()

        next
