namespace Flap.Tui

open System

/// The clock side of a loop: the `Cmd.After` messages that have not fallen due and the tick subscriptions that
/// are running. Pure: it holds no clock, so the caller says what time it is. `Scripted.run` (virtual time) and
/// the real loop (a real clock) both use it, so they order deliveries the same way.
type Timers<'msg> =
    {
        /// Messages waiting for their time: when they fall due, the order they were asked for, the message.
        Pending: (TimeSpan * int * 'msg) list
        /// The number the next pending message gets.
        Next: int
        /// Running ticks: the interval, and when it last fired (or started).
        Ticks: (TimeSpan * TimeSpan) list
    }

[<RequireQualifiedAccess>]
module Timers =

    /// No timers.
    let empty<'msg> : Timers<'msg> = { Pending = []; Next = 0; Ticks = [] }

    /// Deliver `msg` once `delay` has passed from `now` (a delay of zero or less means now).
    let after (now: TimeSpan) (delay: TimeSpan) (msg: 'msg) (timers: Timers<'msg>) : Timers<'msg> =
        let due = now + (if delay > TimeSpan.Zero then delay else TimeSpan.Zero)

        { timers with
            Pending = timers.Pending @ [ due, timers.Next, msg ]
            Next = timers.Next + 1 }

    /// Make the running ticks match what the model subscribes to: a tick that is already running keeps its
    /// schedule, a new one starts at `now`, one that is no longer listed stops. An interval of zero or less is
    /// ignored, and an interval listed twice runs once.
    let sync (now: TimeSpan) (subs: Sub<'msg> list) (timers: Timers<'msg>) : Timers<'msg> =
        let wanted =
            subs
            |> List.choose (fun s ->
                match s with
                | Sub.Tick interval when interval > TimeSpan.Zero -> Some interval
                | Sub.Tick _ -> None)
            |> List.distinct

        { timers with
            Ticks =
                wanted
                |> List.map (fun interval ->
                    match timers.Ticks |> List.tryFind (fun (i, _) -> i = interval) with
                    | Some running -> running
                    | None -> interval, now) }

    let private nextAfter (timers: Timers<'msg>) : (TimeSpan * int * 'msg) option =
        match timers.Pending with
        | [] -> None
        | first :: rest ->
            Some(rest |> List.fold (fun (bd, bs, bm) (d, s, m) -> if d < bd || (d = bd && s < bs) then (d, s, m) else (bd, bs, bm)) first)

    let private nextTick (timers: Timers<'msg>) : (TimeSpan * TimeSpan) option =
        match timers.Ticks with
        | [] -> None
        | ts -> Some(ts |> List.map (fun (interval, last) -> last + interval, interval) |> List.min)

    /// When the next delivery falls due, if there is one.
    let nextDue (timers: Timers<'msg>) : TimeSpan option =
        match nextAfter timers, nextTick timers with
        | Some(d, _, _), Some(t, _) -> Some(min d t)
        | Some(d, _, _), None -> Some d
        | None, Some(t, _) -> Some t
        | None, None -> None

    /// The earliest delivery that falls due at or before `limit`: when it fell due, the input to deliver, and the
    /// timers without it. A message goes before a tick that falls due at the same time (messages in the order
    /// asked for, ticks shortest interval first); a tick that fires is rescheduled from when it fell due.
    let take (limit: TimeSpan) (timers: Timers<'msg>) : (TimeSpan * Input<'msg> * Timers<'msg>) option =
        match nextAfter timers, nextTick timers with
        | Some(due, seq, msg), Some(tickDue, _) when due <= limit && due <= tickDue ->
            Some(due, Input.Msg msg, { timers with Pending = timers.Pending |> List.filter (fun (_, s, _) -> s <> seq) })
        | Some(due, seq, msg), None when due <= limit ->
            Some(due, Input.Msg msg, { timers with Pending = timers.Pending |> List.filter (fun (_, s, _) -> s <> seq) })
        | _, Some(tickDue, interval) when tickDue <= limit ->
            Some(
                tickDue,
                Input.Event(Event.Tick interval),
                { timers with Ticks = timers.Ticks |> List.map (fun (i, last) -> if i = interval then i, tickDue else i, last) }
            )
        | _ -> None

    /// For a real clock that fell behind: a tick that missed whole intervals does not fire them back to back,
    /// it carries on from the latest one that has passed by `now`.
    let skipMissed (now: TimeSpan) (timers: Timers<'msg>) : Timers<'msg> =
        { timers with
            Ticks =
                timers.Ticks
                |> List.map (fun (interval, last) ->
                    let missed = int64 ((now - last).Ticks / interval.Ticks)
                    if missed > 1L then interval, last + TimeSpan(interval.Ticks * (missed - 1L)) else interval, last) }
