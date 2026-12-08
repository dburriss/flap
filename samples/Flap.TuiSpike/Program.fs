module Flap.TuiSpike.Program

open System
open System.Collections.Concurrent
open System.Text
open Flap.Console
open Flap.Tui

type Ev =
    | Input of Event
    | Resized of int * int
    | Quit
    | Crash

let items =
    [ for i in 1..200 ->
          "item " + i.ToString("000") + (if i % 7 = 0 then "  日本語 wide text" elif i % 11 = 0 then "  ✔ glyphs" else "  plain row") ]

let describe (e: Event) : string =
    match e with
    | Event.Paste t -> "paste " + t.Length.ToString() + " chars"
    | Event.Resize _
    | Event.Tick _ -> "loop event" // the spike's reader never produces these
    | Event.Key p ->
        (if p.Ctrl then "Ctrl+" else "")
        + (if p.Alt then "Alt+" else "")
        + (if p.Shift then "Shift+" else "")
        + (match p.Code with
           | KeyCode.Char s -> s
           | KeyCode.F n -> "F" + n.ToString()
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
           | KeyCode.Delete -> "Delete")

let isChar (c: char) (e: Event) =
    match e with
    | Event.Key p -> p = KeyPress.ofChar (string c)
    | _ -> false

let isCtrlC (e: Event) =
    match e with
    | Event.Key p -> p = KeyPress.withCtrl (KeyPress.ofChar "c")
    | _ -> false

let view (width: int) (height: int) (cursor: int) (stats: string) : string[] =
    let page = max 1 (height - 2)
    let start = Viewport.windowStart items.Length page cursor

    let header = "\u001b[1;7m" + Width.pad Align.Left width (" Flap TUI spike  " + width.ToString() + "x" + height.ToString()) + "\u001b[0m"

    let list (w: int) =
        items
        |> List.skip start
        |> List.truncate page
        |> List.mapi (fun i text ->
            let row = start + i
            let line = Width.pad Align.Left w (Width.truncate w ((if row = cursor then "> " else "  ") + text))
            if row = cursor then "\u001b[7m" + line + "\u001b[0m" else line)
        |> String.concat "\n"

    let footer w =
        "\u001b[2m" + Width.pad Align.Left w (Width.truncate w (" j/k arrows PgUp/PgDn Home/End, q quit. " + stats)) + "\u001b[0m"

    let region =
        Region.column
            0
            [ Region.leaf "header" (RegionSize.Fixed 1) (fun _ -> header)
              Region.leaf "list" RegionSize.Fill list
              Region.leaf "footer" (RegionSize.Fixed 1) footer ]

    (Region.renderIn region width height).Split('\n')

[<EntryPoint>]
let main argv =
    let useStty = argv |> Array.contains "--stty"
    let term = Terminal.system ()

    if not term.IsTty || Console.IsInputRedirected then
        Console.Error.WriteLine "flap-tui-spike: needs an interactive terminal"
        2
    else
        let enter = if useStty then RawMode.enterStty else Flap.Tui.RawMode.enter

        match enter () with
        | Error e ->
            Console.Error.WriteLine("raw mode failed: " + e)
            1
        | Ok restore ->
            let screen = Screen((fun s -> term.Write s), restore)
            let events = new BlockingCollection<Ev>()

            // every way out goes through screen.Leave
            AppDomain.CurrentDomain.UnhandledException.Add(fun e ->
                screen.Leave()
                Console.Error.WriteLine("unhandled: " + (e.ExceptionObject.ToString())))

            Console.CancelKeyPress.Add(fun e ->
                // SIGINT from outside (kill -INT); raw mode has ISIG off, so a typed Ctrl+C is byte 3 below
                e.Cancel <- true
                events.Add Quit)

            use _term =
                System.Runtime.InteropServices.PosixSignalRegistration.Create(
                    System.Runtime.InteropServices.PosixSignal.SIGTERM,
                    fun ctx ->
                        ctx.Cancel <- true
                        events.Add Quit
                )

            let unsubscribe = term.OnResize(fun (w, h) -> events.Add(Resized(w, h)))

            let reader =
                Threading.Thread(
                    (fun () ->
                        // Flap.Tui reads fd 0 itself (never Console.In) and decodes keys, with an escape timeout
                        let next = EventReader.create EventReader.defaultEscapeTimeoutMs (Stdin.source ())

                        try
                            let mutable go = true

                            while go do
                                match next () with
                                | Some e -> events.Add(Input e)
                                | None ->
                                    go <- false
                                    events.Add Quit
                        with _ ->
                            events.Add Quit),
                    IsBackground = true
                )

            try
                screen.Enter()
                reader.Start()
                let mutable cursor = 0
                let mutable width = term.Width()
                let mutable height = term.Height()
                let mutable running = true

                let mutable last = "-"

                let stats () =
                    "last " + last + " frames " + screen.FramesDrawn.ToString() + " lines " + screen.LinesWritten.ToString() + " bytes " + screen.BytesWritten.ToString()

                let draw () = screen.Draw(view width height cursor (stats ()))
                draw ()

                while running do
                    match events.Take() with
                    | Quit -> running <- false
                    | Crash -> failwith "spike crash on the loop thread"
                    | Resized(w, h) ->
                        width <- w
                        height <- h
                        screen.Invalidate()
                        draw ()
                    | Input e ->
                        last <- describe e

                        if isCtrlC e || isChar 'q' e then
                            running <- false // Ctrl+C (byte 3 in raw mode) or q
                        elif isChar 'c' e then
                            events.Add Crash // c: crash on the loop thread
                        elif isChar 't' e then
                            // t: crash on a thread-pool thread (never reaches the loop's try/finally)
                            Threading.ThreadPool.QueueUserWorkItem(fun _ -> failwith "spike crash on a pool thread")
                            |> ignore
                        else
                            match e with
                            | Event.Key p ->
                                let key =
                                    match KeyPress.toKey p with
                                    | Some(Key.Character 'j') -> Some Key.Down
                                    | Some(Key.Character 'k') -> Some Key.Up
                                    | other -> other

                                match key |> Option.bind (Viewport.navigate (max 1 (height - 2)) items.Length cursor) with
                                | Some c -> cursor <- c
                                | None -> ()
                            | Event.Paste _
                            | Event.Resize _
                            | Event.Tick _ -> ()

                        draw ()

                0
            finally
                unsubscribe ()
                screen.Leave()
