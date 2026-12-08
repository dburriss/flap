/// The spike's Screen: alternate screen, hidden cursor, raw mode, restore guard, line-level diff.
namespace Flap.TuiSpike

open System
open System.Text

type Screen(write: string -> unit, restoreTerminal: RawMode.Restore) =
    let mutable previous: string[] = [||]
    let mutable active = true
    let gate = obj ()

    /// Counters for the report.
    member val FramesDrawn = 0 with get, set
    member val LinesWritten = 0 with get, set
    member val BytesWritten = 0L with get, set

    member _.Enter() =
        write "\u001b[?1049h\u001b[?25l\u001b[2J"

    /// Undo everything. Idempotent; safe from a finally, a signal handler or an unhandled-exception handler.
    member _.Leave() =
        lock gate (fun () ->
            if active then
                active <- false
                // reset attributes, show cursor, leave the alternate screen, then give the tty back
                write "\u001b[0m\u001b[?25h\u001b[?1049l"
                restoreTerminal ())

    /// Forget the previous frame, so the next draw writes every line (after a resize).
    member _.Invalidate() =
        lock gate (fun () ->
            previous <- [||]
            write "\u001b[2J")

    /// Draw `lines` (one per terminal row), writing only the rows that differ from the last frame.
    member this.Draw(lines: string[]) =
        lock gate (fun () ->
            if active then
                let sb = StringBuilder()
                let mutable changed = 0

                for i in 0 .. lines.Length - 1 do
                    if i >= previous.Length || previous[i] <> lines[i] then
                        changed <- changed + 1
                        // absolute move to row i+1, col 1; write the line; erase to the end of the row
                        sb.Append("\u001b[").Append(i + 1).Append(";1H").Append(lines[i]).Append("\u001b[0m\u001b[K")
                        |> ignore

                // rows the new frame no longer has (the terminal got shorter): blank them
                for i in lines.Length .. previous.Length - 1 do
                    changed <- changed + 1
                    sb.Append("\u001b[").Append(i + 1).Append(";1H\u001b[K") |> ignore

                previous <- lines

                if sb.Length > 0 then
                    let text = sb.ToString()
                    write text
                    this.BytesWritten <- this.BytesWritten + int64 (Encoding.UTF8.GetByteCount text)

                this.FramesDrawn <- this.FramesDrawn + 1
                this.LinesWritten <- this.LinesWritten + changed)
