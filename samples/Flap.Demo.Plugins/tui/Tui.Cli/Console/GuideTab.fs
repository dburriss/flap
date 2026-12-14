/// Tab 5: a short guide to using the console, written in Markdown and shown highlighted by `MarkdownHighlight` in
/// a `DocView`, the way the Manifest tab shows YAML and JSON. Its text, layout, keys, mouse and hints, in one place.
module Tui.Cli.Console.GuideTab

open Flap.Console
open Flap.Tui
open Tui.Cli.Console.Model

/// The file name shown over the page, so it reads as the Markdown file it is.
let fileName = "fleet-console.md"

/// The guide, as Markdown source. The page shows the source with its markers, coloured: that is what a highlighter
/// does, and what a `DocView` of Markdown looks like.
let text: string =
    [ "# The fleet console"
      ""
      "You are reading Markdown, coloured by `MarkdownHighlight` and shown in a `DocView`: the same view the Manifest tab uses for YAML and JSON."
      "Scroll with Up and Down (or `j` and `k`), PgUp and PgDn, Home and End, or the mouse wheel."
      ""
      "## Moving around"
      ""
      "- **Tabs.** `1` to `5`, or Alt plus `O`, `T`, `D`, `M`, `G`, or click a tab. The focus lands on the tab's content."
      "- **Panes.** `Tab` and `Shift+Tab` move between the panes of a tab. A click focuses the pane under it."
      "- **Menu.** `F10`, or Alt plus `F`, `V`, `H`, or click the bar. The arrows choose, `Enter` runs, `Esc` closes."
      "- **Back out.** `Esc` goes up one level: a dialog, a menu, a field."
      "- **Quit.** `q` quits, except while you type in a field. `Ctrl+C` always does."
      ""
      "## The tabs"
      ""
      "1. **Overview** lists the services, and the detail follows the cursor. `Enter` goes to the detail."
      "2. **Table** sorts with `<` and `>`, reverses with `r`, filters with `/` and chooses rows with `Space`."
      "3. **Deploy** is a form. The domain checks the request, and `Enter` on Deploy shows the plan."
      "4. **Manifest** shows a service as YAML or JSON. `f` switches the format, Left and Right change the service."
      "5. **Guide** is this page."
      ""
      "## Shortcuts that work anywhere"
      ""
      "> `d` deploys the selected service, `m` shows its manifest, `/` filters the table and `?` opens the key help."
      ""
      "A text field turns them off, so `q` and `d` are just letters while you type."
      ""
      "## The status line"
      ""
      "The bottom line starts with `q quit` and `? help`, then says what the focused pane's keys do, so it changes as the focus moves. Its left side says what the last action did."
      ""
      "## How it is built"
      ""
      "Each tab is a module with its region, keys, mouse and hints. The program is pure, so a test drives it with a script of keys:"
      ""
      "```fsharp"
      "let r = Scripted.run options (Ui.program env start) [ Cue.Send(key \"5\") ]"
      "```"
      ""
      "The components are described in the [Flap.Tui reference](https://github.com/dburriss/flap/blob/main/docs/reference/tui.md)."
      ""
      "---"
      ""
      "*The colours are the theme saved by `flap-demo theme`.*" ]
    |> String.concat "\n"

/// The guide's lines, highlighted with the look's theme and colour level (plain with no colour).
let lines (look: Look) : string list =
    (MarkdownHighlight.renderThemed look.Theme look.Level text).Split('\n') |> List.ofArray

// The bar over the page: `Guide  fleet-console.md`.
let private bar (look: Look) (width: int) : string =
    Width.truncate width (styled look ThemeElement.Header "Guide" + "  " + styled look ThemeElement.Muted fileName)

/// The tab's content: the file bar, then the page.
let region (env: Env) (m: Model) (_: int) (_: int) : Region =
    let look = env.Look
    let focused = m.Focus = Pane.Guide

    Region.column
        0
        [ Region.leaf "guide-bar" (RegionSize.Fixed 1) (bar look)
          Region.leafIn "guide" RegionSize.Fill (fun w h -> frameText (DocView.view docOptions look focused w h (lines look) m.Guide)) ]

/// The keys scroll the page.
let onKey (env: Env) (boxes: (string * RegionBox) list) (p: KeyPress) (m: Model) : Model =
    let box = boxOf "guide" boxes
    let u = DocView.update docOptions box.Width box.Height (lines env.Look) p m.Guide

    match u.Outcome with
    | KeyOutcome.Cancelled -> { m with Note = "nothing to close (q quits)" }
    | _ -> { m with Guide = u.State }

/// A click focuses the page; the wheel scrolls it.
let onMouse (env: Env) (boxes: (string * RegionBox) list) (e: MouseEvent) (m: Model) : Model =
    let m = if isPress e then { m with Focus = Pane.Guide } else m

    match MouseEvent.hit "guide" boxes e with
    | Some local ->
        let box = boxOf "guide" boxes
        let u = DocView.updateMouse docOptions box.Width box.Height (lines env.Look) local m.Guide
        { m with Guide = u.State }
    | None -> m

/// What the keys do now, for the status line.
let hints (env: Env) (_: Model) : string list = DocView.hints docOptions env.Look
