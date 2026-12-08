module Flap.TuiSpike.Program

open System
open Flap.Console
open Flap.Tui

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

let view (width: int) (height: int) (cursor: int) (stats: string) : string list =
    let header = "\u001b[1;7m" + Width.pad Align.Left width (" Flap TUI spike  " + width.ToString() + "x" + height.ToString()) + "\u001b[0m"

    let list (w: int) (page: int) =
        let page = max 1 page
        let start = Viewport.windowStart items.Length page cursor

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
              Region.leafIn "list" RegionSize.Fill list
              Region.leaf "footer" (RegionSize.Fixed 1) footer ]

    (Region.renderIn region width height).Split('\n') |> List.ofArray

type Msg = Done

type Model =
    { Cursor: int
      Last: string
      Size: Size
      Ticks: int }

let program: Program<Model, Msg> =
    let page (m: Model) = max 1 (m.Size.Height - 2)

    { Init = fun size -> { Cursor = 0; Last = "-"; Size = size; Ticks = 0 }, Cmd.none
      Update =
        fun input m ->
            match input with
            | Input.Msg Done -> m, Cmd.none
            | Input.Event(Event.Resize s) -> { m with Size = s }, Cmd.none
            | Input.Event(Event.Tick _) -> { m with Ticks = m.Ticks + 1 }, Cmd.none
            | Input.Event e ->
                let m = { m with Last = describe e }

                if isChar 'q' e then
                    m, Cmd.Quit
                elif isChar 'c' e then
                    failwith "spike crash in update (the loop thread)"
                elif isChar 'e' e then
                    // an exception in a Cmd.Run function comes back to the loop thread
                    m, Cmd.Run(fun _ -> failwith "spike crash in a Run function")
                elif isChar 't' e then
                    // an exception nobody catches, on a pool thread: only the unhandled-exception hook can restore
                    m,
                    Cmd.Run(fun _ ->
                        Threading.ThreadPool.QueueUserWorkItem(fun _ -> failwith "spike crash on a pool thread") |> ignore
                        Done)
                elif isChar 'p' e then
                    m, Cmd.Print("printed above the UI at tick " + m.Ticks.ToString())
                else
                    match e with
                    | Event.Key p ->
                        let key =
                            match KeyPress.toKey p with
                            | Some(Key.Character 'j') -> Some Key.Down
                            | Some(Key.Character 'k') -> Some Key.Up
                            | other -> other

                        match key |> Option.bind (Viewport.navigate (page m) items.Length m.Cursor) with
                        | Some c -> { m with Cursor = c }, Cmd.none
                        | None -> m, Cmd.none
                    | _ -> m, Cmd.none
      View =
        fun size m ->
            let stats = "last " + m.Last + " ticks " + m.Ticks.ToString()
            Frame.ofLines (view size.Width size.Height m.Cursor stats)
      Subscribe = fun _ -> [ Sub.Tick(TimeSpan.FromSeconds 1.0) ] }

[<EntryPoint>]
let main argv =
    let mode = if argv |> Array.contains "--inline" then Mode.Inline else Mode.AlternateScreen

    match Tui.run { Tui.options with Mode = mode } program with
    | Outcome.Quit _
    | Outcome.Printed
    | Outcome.UseCustom -> 0
    | Outcome.Failed message ->
        Console.Error.WriteLine("flap-tui-spike: " + message)
        2
