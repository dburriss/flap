namespace Flap.Console

/// Pure formatting of sizes, durations and rates for progress lines. No I/O, no culture: numbers are built
/// from integers, so the output is the same on .NET and under Fable.
module Format =

    let private tenths (x: float) : int64 = int64 (System.Math.Floor(x * 10.0 + 0.5))

    // `12.3`, or `118` from 100 up.
    let private compact (x: float) : string =
        let t = tenths x

        if t >= 1000L then
            string (t / 10L)
        else
            string (t / 10L) + "." + string (t % 10L)

    let private byteUnits = [| "KiB"; "MiB"; "GiB"; "TiB"; "PiB"; "EiB" |]

    /// A byte count in binary units: `0 B`, `512 B`, `1.5 KiB`, `12.3 MiB`, `118 MiB`. Negative counts are 0.
    let bytes (n: int64) : string =
        let n = max 0L n

        if n < 1024L then
            string n + " B"
        else
            let mutable x = float n / 1024.0
            let mutable i = 0

            while x >= 1024.0 && i < byteUnits.Length - 1 do
                x <- x / 1024.0
                i <- i + 1

            // 1023.97 KiB rounds to 1024.0: show it as 1.0 MiB instead.
            if tenths x >= 10240L && i < byteUnits.Length - 1 then
                x <- x / 1024.0
                i <- i + 1

            compact x + " " + byteUnits.[i]

    /// A duration given in milliseconds as `m:ss`, or `h:mm:ss` from one hour. Negative durations are 0.
    let duration (ms: int64) : string =
        let s = max 0L ms / 1000L
        let h = s / 3600L
        let m = (s % 3600L) / 60L
        let sec = s % 60L
        let two (n: int64) = if n < 10L then "0" + string n else string n

        if h > 0L then
            string h + ":" + two m + ":" + two sec
        else
            string m + ":" + two sec

    /// The average rate since the start, in units per second. `None` while it cannot be known: nothing done
    /// yet or no time elapsed (a stalled or just-started task).
    let rate (pos: int64) (elapsedMs: int64) : float option =
        if pos <= 0L || elapsedMs <= 0L then
            None
        else
            Some(float pos * 1000.0 / float elapsedMs)

    /// Time left in milliseconds, assuming the average rate so far continues. `None` while unknown (nothing
    /// done yet, no time elapsed, or an empty or negative `len`); `Some 0L` once `pos >= len`.
    let eta (pos: int64) (len: int64) (elapsedMs: int64) : int64 option =
        if len <= 0L || pos <= 0L || elapsedMs <= 0L then None
        elif pos >= len then Some 0L
        else Some(int64 (float (len - pos) * float elapsedMs / float pos))

    /// A count of items: the plain number.
    let items (n: int64) : string = string (max 0L n)

    /// A rate as text: `42/s`, `3.5/s`, or `7.4 MiB/s` for bytes. `-/s` when the rate is unknown.
    let perSecond (asBytes: bool) (r: float option) : string =
        match r with
        | None -> "-/s"
        | Some r when asBytes -> bytes (int64 (System.Math.Floor r)) + "/s"
        | Some r -> (if r >= 10.0 then string (int64 (System.Math.Floor(r + 0.5))) else compact r) + "/s"
