module Flap.TuiSpike.Program

open System
open System.Collections.Concurrent
open System.Text
open Flap.Console

type Ev =
    | Bytes of int[]
    | Resized of int * int
    | Quit
    | Crash

let items =
    [ for i in 1..200 ->
          "item " + i.ToString("000") + (if i % 7 = 0 then "  日本語 wide text" elif i % 11 = 0 then "  ✔ glyphs" else "  plain row") ]

// Decode the few keys the spike needs from raw bytes (no lone-Escape timeout yet: that is build step 2).
let decode (b: int[]) : Key option =
    match b with
    | [| 27; 91; 65 |] -> Some Key.Up
    | [| 27; 91; 66 |] -> Some Key.Down
    | [| 27; 91; 53; 126 |] -> Some Key.PageUp
    | [| 27; 91; 54; 126 |] -> Some Key.PageDown
    | [| 27; 91; 72 |] -> Some Key.Home
    | [| 27; 91; 70 |] -> Some Key.End
    | [| 107 |] -> Some Key.Up // k
    | [| 106 |] -> Some Key.Down // j
    | _ -> None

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
        let enter = if useStty then RawMode.enterStty else RawMode.enterPInvoke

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
                        // NOT Console.OpenStandardInput(): on a terminal that is a line reader (reads complete on Enter).
                        // Read fd 0 directly instead.
                        use stdin = new IO.FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle(nativeint 0, false), IO.FileAccess.Read, 1, false)
                        let buf: byte[] = Array.zeroCreate 64

                        try
                            let mutable go = true

                            while go do
                                let n = stdin.Read(buf, 0, buf.Length)

                                if n <= 0 then
                                    go <- false
                                    events.Add Quit
                                else
                                    events.Add(Bytes(Array.init n (fun i -> int buf[i])))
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

                let stats () =
                    "frames " + screen.FramesDrawn.ToString() + " lines " + screen.LinesWritten.ToString() + " bytes " + screen.BytesWritten.ToString()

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
                    | Bytes b ->
                        if Array.contains 3 b || b = [| 113 |] then
                            running <- false // Ctrl+C (byte 3 in raw mode) or q
                        elif b = [| 99 |] then
                            events.Add Crash // c: crash on the loop thread
                        elif b = [| 116 |] then
                            // t: crash on a thread-pool thread (never reaches the loop's try/finally)
                            Threading.ThreadPool.QueueUserWorkItem(fun _ -> failwith "spike crash on a pool thread")
                            |> ignore
                        else
                            match decode b with
                            | Some key ->
                                match Viewport.navigate (max 1 (height - 2)) items.Length cursor key with
                                | Some c ->
                                    cursor <- c
                                    draw ()
                                | None -> ()
                            | None -> ()

                0
            finally
                unsubscribe ()
                screen.Leave()
