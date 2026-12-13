/// Tab 1: the services on the left, the one under the cursor in detail on the right (stacked on a narrow
/// terminal). Its layout, keys, mouse and hints, in one place.
module Tui.Cli.Console.Overview

open Flap.Console
open Flap.Tui
open Tui.Domain
open Tui.Cli.Console.Model

let private dot (look: Look) = if isAscii look then " - " else " · "

// A ten-cell bar of the latency against half a second.
let private latencyBar (look: Look) (s: Service) : string =
    let filled = if s.Status = Down then 0 else max 1 (min 10 (s.LatencyMs * 10 / 500))
    let full, empty = if isAscii look then "#", "-" else "▇", "░"

    let element =
        match Browse.speed s with
        | Fast -> ThemeElement.Success
        | Fair -> ThemeElement.Warning
        | _ -> ThemeElement.Failure

    styled look element (String.replicate filled full) + styled look ThemeElement.Muted (String.replicate (10 - filled) empty)

/// The detail of a service: its name and status, the facts the domain lists, and what to do about it.
let detailLines (look: Look) (s: Service) : string list =
    let fact (label: string, value: string) =
        let shown =
            match label with
            | "Status" -> styled look (statusElement s.Status) (statusGlyph look s.Status + " " + value)
            | "Latency" -> value + "  " + latencyBar look s
            | _ -> value

        styled look ThemeElement.Muted (label.PadRight 9) + " " + shown

    let advice =
        match s.Status with
        | Healthy -> ThemeElement.Tip
        | Degraded -> ThemeElement.Warning
        | Down -> ThemeElement.Failure

    [ styled look ThemeElement.Header s.Name ]
    @ [ "" ]
    @ (Browse.facts s |> List.map fact)
    @ [ ""; styled look advice (Browse.advice s); ""; styled look ThemeElement.Muted ("m manifest" + dot look + "d deploy") ]

/// The tab's content for a box `width` by `height`: side by side from 60 columns, stacked below that; pane titles
/// only when there is height to spare.
let region (env: Env) (m: Model) (width: int) (height: int) : Region =
    let look = env.Look
    let current = selected env m
    let titled = height >= 8
    let listFocused = m.Focus = Pane.Services
    let detailFocused = m.Focus = Pane.Detail

    let list size =
        pane look "services" "Services" listFocused titled size (fun w h ->
            frameText (Picker.view (serviceOptions look) look listFocused w h env.Fleet "" m.Services))

    let detail size =
        pane look "detail" "Detail" detailFocused titled size (fun w h ->
            frameText (DocView.view detailOptions look detailFocused w h (detailLines look current) m.Detail))

    if width >= 60 then
        Region.row 1 [ list (RegionSize.Fixed(max 26 (min 34 (width / 3)))); detail RegionSize.Fill ]
    else
        Region.column 0 [ list (RegionSize.Ratio 1); detail (RegionSize.Ratio 1) ]

/// The list's page follows its box.
let sized (env: Env) (boxes: (string * RegionBox) list) (m: Model) : Model =
    { m with Services = Picker.withHeight (serviceOptions env.Look) (boxOf "services" boxes).Height m.Services }

let private summary (s: Service) : string =
    s.Name + ": " + Status.name s.Status + ", " + (if s.Status = Down then "no answer" else string s.LatencyMs + " ms") + ", " + s.Version

/// The keys of the focused pane (the program's own keys were tried first).
let onKey (env: Env) (boxes: (string * RegionBox) list) (p: KeyPress) (m: Model) : Model =
    match m.Focus with
    | Pane.Detail ->
        let box = boxOf "detail" boxes
        let u = DocView.update detailOptions box.Width box.Height (detailLines env.Look (selected env m)) p m.Detail

        match u.Outcome with
        | KeyOutcome.Cancelled -> { m with Focus = Pane.Services; Note = "back to the list" }
        | KeyOutcome.Ignored when p.Code = KeyCode.Enter -> { m with Note = "m shows the manifest, d deploys " + (selected env m).Name }
        | _ -> { m with Detail = u.State }
    | _ ->
        let before = m.Services.Cursor
        let u = Picker.update (serviceOptions env.Look) env.Fleet "" p m.Services
        let m = { m with Services = u.State }
        let m = if u.State.Cursor <> before then { m with Detail = DocView.empty; Doc = DocView.empty } else m

        match u.Outcome with
        | KeyOutcome.Submitted -> { m with Focus = Pane.Detail; Note = summary (selected env m) }
        | KeyOutcome.Cancelled -> { m with Note = "nothing to close (q quits)" }
        | _ -> m

/// A click focuses the pane it lands in and does what the component does with it; the wheel scrolls what is under
/// it without moving the focus.
let onMouse (env: Env) (boxes: (string * RegionBox) list) (e: MouseEvent) (m: Model) : Model =
    let look = env.Look
    let focusIf pane (m: Model) = if isPress e then { m with Focus = pane } else m

    if hitsPane "services" boxes e then
        let box = boxOf "services" boxes
        let m = focusIf Pane.Services m

        match MouseEvent.within box e with
        | Some local ->
            let before = m.Services.Cursor
            let u = Picker.updateMouse (serviceOptions look) look box.Width box.Height env.Fleet "" local m.Services
            let m = { m with Services = u.State }
            if u.State.Cursor <> before then { m with Detail = DocView.empty; Doc = DocView.empty; Note = summary (selected env m) } else m
        | None -> m
    elif hitsPane "detail" boxes e then
        let box = boxOf "detail" boxes
        let m = focusIf Pane.Detail m

        match MouseEvent.within box e with
        | Some local ->
            let u = DocView.updateMouse detailOptions box.Width box.Height (detailLines look (selected env m)) local m.Detail
            { m with Detail = u.State }
        | None -> m
    else
        m

/// What the keys do now, for the status line.
let hints (env: Env) (m: Model) : string list =
    match m.Focus with
    | Pane.Detail -> DocView.hints detailOptions env.Look @ [ "Esc back" ]
    | _ -> [ upDown env.Look + " choose"; "Enter detail"; "m manifest"; "d deploy" ]
