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

let filterOptions = { TextInput.options with Prompt = "/ "; Placeholder = "type to filter, Tab for the list" }

let view (width: int) (height: int) (cursor: int) (stats: string) (rows: string list) (filter: Frame) : string list =
    let header = "\u001b[1;7m" + Width.pad Align.Left width (" Flap TUI spike  " + width.ToString() + "x" + height.ToString()) + "\u001b[0m"

    let list (w: int) (page: int) =
        let page = max 1 page
        let start = Viewport.windowStart rows.Length page cursor

        rows
        |> List.skip start
        |> List.truncate page
        |> List.mapi (fun i text ->
            let row = start + i
            let line = Width.pad Align.Left w (Width.truncate w ((if row = cursor then "> " else "  ") + text))
            if row = cursor then "\u001b[7m" + line + "\u001b[0m" else line)
        |> String.concat "\n"

    let footer w =
        "\u001b[2m" + Width.pad Align.Left w (Width.truncate w (" Tab list/filter, arrows PgUp/PgDn Home/End, Esc clears, Ctrl+C quits. " + stats)) + "\u001b[0m"

    let region =
        Region.column
            0
            [ Region.leaf "header" (RegionSize.Fixed 1) (fun _ -> header)
              Region.leaf "filter" (RegionSize.Fixed 1) (fun _ -> filter.Lines.Head)
              Region.leafIn "list" RegionSize.Fill list
              Region.leaf "footer" (RegionSize.Fixed 1) footer ]

    (Region.renderIn region width height).Split('\n') |> List.ofArray

type Msg = Done

type Model =
    { Filter: TextInput
      FilterFocused: bool
      Cursor: int
      Last: string
      Size: Size
      Ticks: int }

let look = Ask.defaultLook ColourLevel.Colour16

let program: Program<Model, Msg> =
    let page (m: Model) = max 1 (m.Size.Height - 3)
    let rows (m: Model) = Viewport.filter id items (TextInput.text m.Filter) |> List.map snd

    // keys the list uses: arrows, PageUp/PageDown, Home/End
    let navigate (m: Model) (p: KeyPress) =
        match KeyPress.toKey p |> Option.bind (Viewport.navigate (page m) (List.length (rows m)) m.Cursor) with
        | Some c -> { m with Cursor = c }
        | None -> m

    { Init = fun size -> { Filter = TextInput.empty; FilterFocused = true; Cursor = 0; Last = "-"; Size = size; Ticks = 0 }, Cmd.none
      Update =
        fun input m ->
            match input with
            | Input.Msg Done -> m, Cmd.none
            | Input.Event(Event.Resize s) -> { m with Size = s }, Cmd.none
            | Input.Event(Event.Tick _) -> { m with Ticks = m.Ticks + 1 }, Cmd.none
            | Input.Event(Event.Paste _ as e) when m.FilterFocused ->
                let text = match e with Event.Paste t -> t | _ -> ""
                let u = TextInput.updatePaste filterOptions text m.Filter
                { m with Filter = TextInput.reveal filterOptions look m.Size.Width u.State; Cursor = 0; Last = describe e }, Cmd.none
            | Input.Event(Event.Key p as e) when m.FilterFocused ->
                let m = { m with Last = describe e }
                let u = TextInput.update filterOptions p m.Filter

                match u.Outcome with
                | KeyOutcome.Edited -> { m with Filter = TextInput.reveal filterOptions look m.Size.Width u.State; Cursor = 0 }, Cmd.none
                | KeyOutcome.Moved -> { m with Filter = TextInput.reveal filterOptions look m.Size.Width u.State }, Cmd.none
                | KeyOutcome.Cancelled -> { m with Filter = TextInput.clear m.Filter; Cursor = 0 }, Cmd.none
                | KeyOutcome.Submitted -> { m with FilterFocused = false }, Cmd.none
                | KeyOutcome.Ignored ->
                    if p = KeyPress.plain KeyCode.Tab then { m with FilterFocused = false }, Cmd.none else navigate m p, Cmd.none
            | Input.Event e ->
                let m = { m with Last = describe e }

                if isChar '/' e || (match e with Event.Key p -> p = KeyPress.plain KeyCode.Tab | _ -> false) then
                    { m with FilterFocused = true }, Cmd.none
                elif isChar 'q' e then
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
                        let p = if p = KeyPress.ofChar "j" then KeyPress.plain KeyCode.Down elif p = KeyPress.ofChar "k" then KeyPress.plain KeyCode.Up else p
                        navigate m p, Cmd.none
                    | _ -> m, Cmd.none
      View =
        fun size m ->
            let stats = "last " + m.Last + " ticks " + m.Ticks.ToString()
            let filter = TextInput.view filterOptions look m.FilterFocused size.Width m.Filter
            let lines = view size.Width size.Height m.Cursor stats (rows m) filter
            // the filter row is the second row of the screen: the field's cursor moves down by one
            { Frame.shiftCursor 1 0 filter with Lines = lines }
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
