module Flap.Tui.Tests.TimersTests

open System
open Xunit
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

let private s = seconds

let private drain (limit: TimeSpan) (timers: Timers<string>) : string list =
    let rec go (t: Timers<string>) acc =
        match Timers.take limit t with
        | Some(_, Input.Msg m, rest) -> go rest (m :: acc)
        | Some(_, Input.Event(Event.Tick i), rest) -> go rest (("tick " + string i.TotalSeconds) :: acc)
        | Some(_, _, rest) -> go rest acc
        | None -> List.rev acc

    go timers []

[<Fact>]
let ``nothing is due when there are no timers`` () =
    Assert.Equal(None, Timers.nextDue Timers.empty<string>)
    Assert.True((Timers.take (s 10.0) Timers.empty<string>).IsNone)

[<Fact>]
let ``messages fall due in time order, and in the order asked for at the same time`` () =
    let t =
        Timers.empty
        |> Timers.after (s 0.0) (s 3.0) "late"
        |> Timers.after (s 0.0) (s 1.0) "first"
        |> Timers.after (s 0.0) (s 1.0) "second"

    Assert.Equal<string list>([ "first"; "second" ], drain (s 2.0) t)
    Assert.Equal<string list>([ "first"; "second"; "late" ], drain (s 3.0) t)
    Assert.Equal(Some(s 1.0), Timers.nextDue t)

[<Fact>]
let ``a delay of zero or less is due now`` () =
    let t = Timers.empty |> Timers.after (s 5.0) (s -2.0) "now"
    Assert.Equal(Some(s 5.0), Timers.nextDue t)

[<Fact>]
let ``a message goes before a tick that falls due at the same time`` () =
    let t = Timers.empty |> Timers.sync (s 0.0) [ Sub.Tick(s 1.0) ] |> Timers.after (s 0.0) (s 1.0) "msg"
    Assert.Equal<string list>([ "msg"; "tick 1" ], drain (s 1.0) t)

[<Fact>]
let ``a tick fires each interval from when it fell due`` () =
    let t = Timers.empty |> Timers.sync (s 0.0) [ Sub.Tick(s 1.0) ]
    Assert.Equal<string list>([ "tick 1"; "tick 1"; "tick 1" ], drain (s 3.5) t)

[<Fact>]
let ``sync starts new ticks, keeps running ones, stops unlisted ones and ignores zero`` () =
    let t = Timers.empty |> Timers.sync (s 0.0) [ Sub.Tick(s 2.0) ]
    let _, _, fired = (Timers.take (s 2.0) t).Value
    // the 2s tick keeps its schedule; a 3s one starts at 2s; a zero one is ignored
    let t2 = Timers.sync (s 2.0) [ Sub.Tick(s 2.0); Sub.Tick(s 3.0); Sub.Tick TimeSpan.Zero; Sub.Tick(s 3.0) ] fired
    Assert.Equal(2, t2.Ticks.Length)
    Assert.Equal(Some(s 4.0), Timers.nextDue t2)
    let t3 = Timers.sync (s 2.0) [] t2
    Assert.Equal(None, Timers.nextDue t3)

[<Fact>]
let ``skipMissed carries a late tick on from the latest interval instead of firing them back to back`` () =
    let t = Timers.empty |> Timers.sync (s 0.0) [ Sub.Tick(s 1.0) ]
    // the clock jumped to 10.5 s: without skipping, ten ticks would fire at once
    let _, _, fired = (Timers.take (s 10.5) t).Value
    let caught = Timers.skipMissed (s 10.5) fired
    Assert.Equal<string list>([ "tick 1" ], drain (s 10.5) caught)

[<Fact>]
let ``skipMissed leaves a tick that is on time`` () =
    let t = Timers.empty |> Timers.sync (s 0.0) [ Sub.Tick(s 1.0) ]
    Assert.Equal(t, Timers.skipMissed (s 0.5) t)
