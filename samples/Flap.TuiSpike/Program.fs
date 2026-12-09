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
    | Event.Mouse _ -> "mouse" // only the tabs screen asks for it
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

let look = Ask.defaultLook ColourLevel.Colour16

let listOptions = { Picker.options id with ShowPosition = true; Multi = false }

let view (width: int) (height: int) (picker: Picker) (focused: bool) (query: string) (stats: string) (filter: Frame) : string list =
    let header = StatusLine.view look ThemeElement.Header width "Flap TUI spike" [ width.ToString() + "x" + height.ToString() ]

    let list (w: int) (h: int) =
        String.concat "\n" (Picker.view listOptions look focused w h items query picker).Lines

    let footer w =
        StatusLine.view look ThemeElement.Info w stats [ "Ctrl+C quit"; "Enter select"; "Esc clear"; "Tab focus"; "arrows, PgUp/PgDn, Home/End move" ]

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
      List: Picker
      Last: string
      Size: Size
      Ticks: int }

let program: Program<Model, Msg> =
    // the list is the three rows of chrome (header, filter, footer) short of the screen
    let listHeight (size: Size) = max 1 (size.Height - 3)
    let withPage (size: Size) (l: Picker) = Picker.withPage (Picker.pageOf listOptions (listHeight size)) l
    let query (m: Model) = TextInput.text m.Filter
    // j and k move the list only when the filter box does not have the keys
    let optionsFor (m: Model) = { listOptions with ViKeys = not m.FilterFocused }
    let updateList (m: Model) (p: KeyPress) = Picker.update (optionsFor m) items (query m) p m.List

    { Init = fun size -> { Filter = TextInput.empty; FilterFocused = true; List = withPage size Picker.empty; Last = "-"; Size = size; Ticks = 0 }, Cmd.none
      Update =
        fun input m ->
            match input with
            | Input.Msg Done -> m, Cmd.none
            | Input.Event(Event.Resize s) -> { m with Size = s; List = withPage s m.List }, Cmd.none
            | Input.Event(Event.Tick _) -> { m with Ticks = m.Ticks + 1 }, Cmd.none
            | Input.Event(Event.Paste _ as e) when m.FilterFocused ->
                let text = match e with Event.Paste t -> t | _ -> ""
                let u = TextInput.updatePaste filterOptions text m.Filter
                { m with Filter = TextInput.reveal filterOptions look m.Size.Width u.State; List = Picker.reset m.List; Last = describe e }, Cmd.none
            | Input.Event(Event.Key p as e) when m.FilterFocused ->
                let m = { m with Last = describe e }
                let u = TextInput.update filterOptions p m.Filter

                match u.Outcome with
                | KeyOutcome.Edited -> { m with Filter = TextInput.reveal filterOptions look m.Size.Width u.State; List = Picker.reset m.List }, Cmd.none
                | KeyOutcome.Moved -> { m with Filter = TextInput.reveal filterOptions look m.Size.Width u.State }, Cmd.none
                | KeyOutcome.Cancelled -> { m with Filter = TextInput.clear m.Filter; List = Picker.reset m.List }, Cmd.none
                | KeyOutcome.Submitted -> { m with FilterFocused = false }, Cmd.none
                | KeyOutcome.Ignored ->
                    if p = KeyPress.plain KeyCode.Tab then { m with FilterFocused = false }, Cmd.none else { m with List = (updateList m p).State }, Cmd.none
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
                        let u = updateList m p

                        match u.Outcome with
                        | KeyOutcome.Submitted ->
                            let picked = match Picker.current listOptions items (query m) u.State with Some(_, item) -> item | None -> "nothing"
                            { m with List = u.State; Last = "selected " + picked }, Cmd.none
                        | KeyOutcome.Cancelled -> { m with Filter = TextInput.clear m.Filter; List = Picker.reset u.State }, Cmd.none
                        | _ -> { m with List = u.State }, Cmd.none
                    | _ -> m, Cmd.none
      View =
        fun size m ->
            let stats = "last " + m.Last + " ticks " + m.Ticks.ToString()
            let filter = TextInput.view filterOptions look m.FilterFocused size.Width m.Filter
            let lines = view size.Width size.Height m.List (not m.FilterFocused) (TextInput.text m.Filter) stats filter
            // the filter row is the second row of the screen: the field's cursor moves down by one
            { Frame.shiftCursor 1 0 filter with Lines = lines }
      Subscribe = fun _ -> [ Sub.Tick(TimeSpan.FromSeconds 1.0) ] }

let private exitCode (outcome: Outcome<'model>) : int =
    match outcome with
    | Outcome.Quit _
    | Outcome.Printed
    | Outcome.UseCustom -> 0
    | Outcome.Failed message ->
        Console.Error.WriteLine("flap-tui-spike: " + message)
        2

[<EntryPoint>]
let main argv =
    let mode = if argv |> Array.contains "--inline" then Mode.Inline else Mode.AlternateScreen
    // --mouse asks the terminal for mouse reports (alternate screen only); the tabs screen uses them
    let mouse = if argv |> Array.contains "--mouse" then MouseMode.Buttons else MouseMode.Off
    let options = { Tui.options with Mode = mode; Mouse = mouse }

    // --table runs the table screen (TableView) instead of the list screen (Picker); --tabs both, under a Tabs bar
    if argv |> Array.contains "--tabs" then
        exitCode (Tui.run options NoTerminal.Fail TabsScreen.program)
    elif argv |> Array.contains "--table" then
        exitCode (Tui.run options NoTerminal.Fail TableScreen.program)
    else
        exitCode (Tui.run options NoTerminal.Fail program)
