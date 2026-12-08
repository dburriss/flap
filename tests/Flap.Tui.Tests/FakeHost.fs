/// A `Host` for the loop tests: a fake clock that only moves when the loop waits, scripted signals, and a log of
/// everything the loop does to the terminal. No threads and no sleeping.
module Flap.Tui.Tests.FakeHost

open System
open System.Collections.Generic
open Flap.Tui
open Flap.Tui.Tests.ProgramHelpers

/// A signal for a key press of one character.
let key (c: string) : Signal = Signal.Event(Event.Key(KeyPress.ofChar c))

/// Ctrl+C as the decoder reads it in raw mode.
let ctrlC: Signal = Signal.Event(Event.Key(KeyPress.withCtrl (KeyPress.ofChar "c")))

type Fake(environment: Environment, screen: Size) =
    let mutable now = TimeSpan.Zero
    let mutable sequence = 0
    let signals = List<TimeSpan * int * Signal>()
    let log = List<string>()
    let deferred = Queue<unit -> unit>()
    let mutable emergency: unit -> unit = ignore

    /// A terminal that is fine to run on.
    new(screen: Size) =
        Fake(
            { StdinIsTerminal = true
              OutputIsTerminal = true
              Ci = false
              Term = Some "xterm-256color" },
            screen
        )

    /// Run `Cmd.Run` functions later, by `RunDeferred`, instead of at once.
    member val Deferred = false with get, set
    /// Make `Start` fail with this message.
    member val StartError: string option = None with get, set
    member val Size: Size = screen with get, set

    /// Deliver `signal` once the clock reaches `at` (signals due at the same time arrive in the order added).
    member _.At(at: TimeSpan, signal: Signal) =
        sequence <- sequence + 1
        signals.Add((at, sequence, signal))

    member this.Now(signal: Signal) = this.At(TimeSpan.Zero, signal)

    /// What the loop did, in order: `raw on`, `raw off`, and each write as `> text` with the escapes visible.
    member _.Log: string list = List.ofSeq log

    /// The loop's idempotent hand-back, as the host would call it from an unhandled exception.
    member _.Emergency() = emergency ()

    /// Run the `Cmd.Run` functions held back by `Deferred`.
    member _.RunDeferred() =
        while deferred.Count > 0 do
            deferred.Dequeue () ()

    member _.Clock = now

    member this.Host: Host =
        { Environment = environment
          Write = fun text -> log.Add("> " + visible text)
          Size = fun () -> this.Size
          Now = fun () -> now
          Await =
            fun timeout ->
                let earliest = signals |> Seq.sortBy (fun (at, s, _) -> at, s) |> Seq.tryHead

                match earliest, timeout with
                | Some(at, s, signal), _ when (match timeout with
                                              | None -> true
                                              | Some t -> at <= now + t) ->
                    signals.RemoveAll(fun (_, n, _) -> n = s) |> ignore
                    now <- max now at
                    Some signal
                | _, Some t ->
                    now <- now + t
                    None
                // nothing will ever arrive: end rather than hang
                | None, None -> Some Signal.InputEnded
          Post =
            fun signal ->
                sequence <- sequence + 1
                signals.Add((now, sequence, signal))
          Spawn = fun work -> if this.Deferred then deferred.Enqueue work else work ()
          Start =
            fun _ leave ->
                match this.StartError with
                | Some message -> Error message
                | None ->
                    emergency <- leave
                    log.Add "raw on"
                    Ok(fun () -> log.Add "raw off") }

/// The log as text for a snapshot.
let logText (fake: Fake) : string = String.concat "\n" fake.Log + "\n"
