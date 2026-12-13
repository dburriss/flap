/// Tab 4: the selected service's manifest, highlighted in the theme, as YAML or JSON. Its layout, keys, mouse and
/// hints, in one place.
module Tui.Cli.Console.ManifestTab

open Flap.Console
open Flap.Tui
open Tui.Domain
open Tui.Cli.Console.Model

/// The manifest's lines, highlighted with the look's theme and colour level (plain with no colour).
let lines (look: Look) (format: ManifestFormat) (s: Service) : string list =
    let text = Manifest.text format s

    let shown =
        match format with
        | Yaml -> YamlHighlight.renderThemed look.Theme look.Level text
        | Json -> JsonHighlight.renderThemed look.Theme look.Level text

    shown.Split('\n') |> List.ofArray

let private marks (look: Look) = if isAscii look then "<", ">" else "‹", "›"

// The bar over the document: `‹ web ›  web.yaml`, the marks step through the services.
let private serviceBar (look: Look) (format: ManifestFormat) (s: Service) (width: int) : string =
    let left, right = marks look

    let text =
        styled look ThemeElement.Accent left + " " + styled look ThemeElement.Header s.Name + " " + styled look ThemeElement.Accent right
        + "  " + styled look ThemeElement.Muted (Manifest.fileName format s)

    Width.truncate width text

let private formatState (format: ManifestFormat) : Tabs =
    Tabs.select (if format = Yaml then 0 else 1) Tabs.empty

let private formatWidth = 14

/// The tab's content: the service and format bar, then the document.
let region (env: Env) (m: Model) (_: int) (_: int) : Region =
    let look = env.Look
    let s = selected env m
    let focused = m.Focus = Pane.Doc

    Region.column
        0
        [ Region.row
              1
              [ Region.leaf "service" RegionSize.Fill (serviceBar look m.Format s)
                Region.leaf "format" (RegionSize.Fixed formatWidth) (fun w -> frameText (Tabs.view formatOptions look focused w formats (formatState m.Format))) ]
          |> Region.sized (RegionSize.Fixed 1)
          Region.leafIn "doc" RegionSize.Fill (fun w h -> frameText (DocView.view docOptions look focused w h (lines look m.Format s) m.Doc)) ]

let private showFormat (format: ManifestFormat) (m: Model) : Model =
    { m with Format = format; Doc = DocView.empty; Note = "manifest as " + Manifest.formatName format }

/// Step to the previous (-1) or next (+1) service, stopping at the ends.
let private step (env: Env) (delta: int) (m: Model) : Model =
    let count = List.length env.Fleet
    let next = max 0 (min (count - 1) (m.Services.Cursor + delta))
    let m = select next m
    { m with Note = "manifest of " + (selected env m).Name }

/// `f` switches the format, Left and Right step through the services, the rest scroll.
let onKey (env: Env) (boxes: (string * RegionBox) list) (p: KeyPress) (m: Model) : Model =
    if p = KeyPress.ofChar "f" then
        showFormat (Manifest.toggle m.Format) m
    elif p = KeyPress.plain KeyCode.Left then
        step env -1 m
    elif p = KeyPress.plain KeyCode.Right then
        step env 1 m
    else
        let box = boxOf "doc" boxes
        let u = DocView.update docOptions box.Width box.Height (lines env.Look m.Format (selected env m)) p m.Doc

        match u.Outcome with
        | KeyOutcome.Cancelled -> { m with Note = "nothing to close (q quits)" }
        | _ -> { m with Doc = u.State }

/// A click on YAML or JSON switches to it, on `‹` or `›` steps through the services; the wheel scrolls.
let onMouse (env: Env) (boxes: (string * RegionBox) list) (e: MouseEvent) (m: Model) : Model =
    let look = env.Look
    let m = if isPress e then { m with Focus = Pane.Doc } else m

    match MouseEvent.hit "format" boxes e with
    | Some local ->
        let u = Tabs.updateMouse formatOptions look formats (boxOf "format" boxes).Width local (formatState m.Format)

        if u.Outcome = KeyOutcome.Edited then showFormat (List.item u.State.Active formats) m else m
    | None ->
        match MouseEvent.hit "service" boxes e with
        | Some local when isPress e ->
            let left, _ = marks look
            let name = (selected env m).Name
            let rightAt = Width.display left + 1 + Width.display name + 1

            if local.Column < Width.display left then step env -1 m
            elif local.Column >= rightAt && local.Column < rightAt + 1 then step env 1 m
            else m
        | Some _ -> m
        | None ->
            match MouseEvent.hit "doc" boxes e with
            | Some local ->
                let box = boxOf "doc" boxes
                let u = DocView.updateMouse docOptions box.Width box.Height (lines look m.Format (selected env m)) local m.Doc
                { m with Doc = u.State }
            | None -> m

/// What the keys do now, for the status line.
let hints (env: Env) (m: Model) : string list =
    [ "f " + Manifest.formatName (Manifest.toggle m.Format); leftRight env.Look + " service" ]
    @ DocView.hints docOptions env.Look
