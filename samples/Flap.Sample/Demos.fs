module Sample.Demos

open Flap
open Flap.Console

/// The demo table. Each status has a display string (coloured) and a raw value (plain), so `--output json`
/// gets `"done"` and not an escape sequence; the elapsed time is a number for JSON and CSV, `1.5s` on screen.
let demoTable (theme: Theme) (level: ColourLevel) : Flap.Console.Table =
    let status = Cell.text "done" |> Cell.withDisplay (Theme.paint level theme ThemeElement.Success "done")
    let elapsed (ms: int64) = Cell.int ms |> Cell.withDisplay (string (float ms / 1000.0) + "s")

    Flap.Console.Table.empty
    |> Flap.Console.Table.column "Feature"
    |> Flap.Console.Table.column "Status"
    |> Flap.Console.Table.column "Elapsed"
    |> Flap.Console.Table.key 2 "elapsed_ms"
    |> Flap.Console.Table.alignAs 2 Right
    |> Flap.Console.Table.rowOf [ Cell.text "Tables"; status; elapsed 1500L ]
    |> Flap.Console.Table.rowOf [ Cell.text "Progress bars"; status; elapsed 250L ]
    |> Flap.Console.Table.rowOf [ Cell.text "Spinners"; status; elapsed 40L ]

/// Layout pieces composed: a tree inside a titled panel next to a list in another, under a divider. Each piece is
/// drawn for the width it has; the theme styles borders, titles and marks.
let layoutDemo (theme: Theme) (level: ColourLevel) (glyphs: GlyphSet) (width: int) : string =
    let deps =
        Tree.node "Flap 0.0.2"
            [ Tree.node "Flap.Console 0.0.2" [ Tree.leaf "Width"; Tree.leaf "Table"; Tree.leaf "Panel" ]
              Tree.leaf "Flexi.Json 0.2.1"
              Tree.leaf "Flexi.Yaml 0.2.1" ]

    let steps = Bullets.ofStrings [ "restore"; "build"; "test"; "publish" ]
    let total = max 40 (min 80 width)
    let right = 18
    let left = total - right - 2

    let tree =
        Panel.contentWith (fun w -> Tree.renderThemed theme level (TreeOptions.defaults |> TreeOptions.forGlyphs glyphs) [ deps ] w)
        |> Panel.title "Dependencies"
        |> Panel.subtitle "4 packages"
        |> Panel.subtitleAlign Right
        |> Panel.border Border.rounded
        |> Panel.padding 0 1
        |> Panel.forGlyphs glyphs

    let list =
        Panel.contentWith (fun w -> Bullets.renderThemed theme level (BulletOptions.defaults |> BulletOptions.forGlyphs glyphs) steps w)
        |> Panel.title "Steps"
        |> Panel.border Border.rounded
        |> Panel.padding 0 1
        |> Panel.forGlyphs glyphs

    Block.joinV Left 1
        [ Divider.renderThemed theme level (Divider.titled "Layout" |> Divider.forGlyphs glyphs) total
          Block.joinH Top 2
              [ Panel.renderThemed theme level tree left
                Panel.renderThemed theme level list right ] ]

/// A dashboard laid out with regions: a header, a sidebar of fixed width, a main area that takes the rest and a
/// footer. The main area is a grid of status panels, as many columns as fit. Each region is drawn for the width
/// it gets.
let dashboardDemo (theme: Theme) (level: ColourLevel) (glyphs: GlyphSet) (width: int) : string =
    let total = max 50 (min 80 width)

    let panel (title: string) (body: string) (w: int) =
        Panel.create body
        |> Panel.title title
        |> Panel.border Border.rounded
        |> Panel.expand
        |> Panel.forGlyphs glyphs
        |> fun p -> Panel.renderThemed theme level p w

    let services =
        [ "api", "12 req/s"; "web", "40 req/s"; "db", "3 conns"; "cache", "98% hit"; "queue", "4 pending" ]

    let main (w: int) =
        let cells = services |> List.map (fun (name, body) -> panel name body 16)
        Block.grid GridOptions.defaults cells w

    let menu (w: int) =
        Panel.contentWith (fun i -> Bullets.renderThemed theme level (BulletOptions.defaults |> BulletOptions.forGlyphs glyphs) (Bullets.ofStrings [ "Overview"; "Builds"; "Tests" ]) i)
        |> Panel.title "Menu"
        |> Panel.border Border.rounded
        |> Panel.padding 0 1
        |> Panel.expand
        |> Panel.forGlyphs glyphs
        |> fun p -> Panel.renderThemed theme level p w

    Region.column 0
        [ Region.leaf "header" (RegionSize.Fixed 3) (panel "Flap.Console" "Dashboard")
          Region.row 1 [ Region.leaf "menu" (RegionSize.Fixed 18) menu; Region.leaf "main" RegionSize.Fill main ]
          Region.leaf "footer" (RegionSize.Fixed 1) (fun w -> Width.truncateWith (Symbols.glyph glyphs Symbol.Ellipsis) w "regions: header, menu, main, footer") ]
    |> fun r -> Region.render r total

/// Charts: the app name as a FIGlet banner, build durations as a bar chart and package sizes as a breakdown side by side in panels, and the demo
/// table's JSON output highlighted next to a calendar of the month of `today`, with a deadline marked. Each is drawn
/// for the width it has; at `NoColour` (a pipe) the colour is simply absent. The library never reads the clock, so
/// `today` is passed in from the edge of the program.
let chartsDemo (theme: Theme) (level: ColourLevel) (glyphs: GlyphSet) (width: int) (today: CalendarDate) (table: Flap.Console.Table) : string =
    let total = max 50 (min 80 width)

    let durations =
        BarChart.create [ "Restore", 1.2; "Build", 8.4; "Test", 5.1; "Pack", 0.35; "Publish", 3.0 ]
        |> BarChart.format (fun v -> string v + "s")
        |> fun c -> if glyphs = GlyphSet.Ascii then BarChart.ascii c else c

    let sizes =
        Breakdown.create [ "Flap", 412.0; "Flap.Console", 268.0; "Flexi.Json", 96.0; "Flexi.Yaml", 71.0; "Other", 12.0 ]
        |> Breakdown.format (fun v -> string v + " KiB")
        |> fun b -> if glyphs = GlyphSet.Ascii then Breakdown.ascii b else b

    let boxed (title: string) (draw: int -> string) (w: int) =
        Panel.contentWith draw
        |> Panel.title title
        |> Panel.border Border.rounded
        |> Panel.padding 0 1
        |> Panel.width w
        |> Panel.forGlyphs glyphs
        |> fun p -> Panel.renderThemed theme level p w

    let left = (total - 2) / 2
    let right = total - 2 - left

    // The table as JSON, laid out and highlighted. `Output.render` is in Flap; `JsonHighlight` knows nothing of it.
    let json = Output.render OutputFormat.Json total table |> JsonHighlight.pretty 2

    // The app name as a banner, in the theme's own font and colours; plain text on a pipe.
    Block.joinV Left 1
        [ Figlet.renderThemedIn theme level total "Flap"
          Divider.renderThemed theme level (Divider.titled "Charts" |> Divider.forGlyphs glyphs) total
          Block.joinH Top 2
              [ boxed "Build durations" (fun w -> BarChart.renderThemed theme level durations w) left
                boxed "Package sizes" (fun w -> Breakdown.renderThemed theme level sizes w) right ]
          (let calendar =
              let deadline = CalendarDate.addDays 10 today |> Option.filter (fun d -> d.DayMonth = today.DayMonth)

              Calendar.month today.DayYear today.DayMonth
              |> Calendar.today today
              |> Calendar.markDates (Option.toList deadline)
              |> fun c -> if glyphs = GlyphSet.Ascii then Calendar.ascii c else c

           let drawJson w = JsonHighlight.renderWrapped JsonStyle.themed theme level w json
           let drawCalendar w = Calendar.renderThemed theme level calendar w

           // A month needs 22 columns with a marked day, and its panel four more.
           if total >= 70 then
               Block.joinH Top 2
                   [ boxed "Table as JSON" drawJson (total - 28)
                     boxed "Calendar" drawCalendar 26 ]
           else
               Block.joinV Left 0 [ boxed "Table as JSON" drawJson total; boxed "Calendar" drawCalendar (min total 26) ]) ]

/// Links and symbols. `[link=...]` is a hyperlink where the terminal supports them (otherwise `text (url)`), and
/// `[icon=...]` and the symbol list use the terminal's glyphs: Unicode, or ASCII with `--ascii` or on a terminal
/// that cannot show them. `--hyperlinks always|never` overrides the detection.
let linksAndSymbols (term: Terminal) =
    let glyphs =
        Symbols.all
        |> List.map (fun s -> Symbols.name s + " " + Symbols.glyph term.Glyphs s)
        |> String.concat "  "

    [ Terminal.markup term "[bold]Links and symbols[/]"
      Terminal.markup term "[icon=success] built  [icon=failure] failed  [icon=warning] slow  [icon=info] note  [icon=arrow] next"
      Terminal.markup term (
          "Docs: "
          + Markup.link "https://github.com/dburriss/flap" "github.com/dburriss/flap"
          + " and [link]https://www.nuget.org/packages/Flap[/]"
      )
      "Symbols: " + glyphs ]
    |> String.concat "\n"

/// How the demos are drawn: what the global options `--theme`, `--ascii`, `--hyperlinks` and `--output` asked for.
/// `None` leaves the choice to the terminal (its glyphs, whether it shows links).
type Look =
    { Theme: Theme
      Glyphs: GlyphSet option
      Links: bool option
      Format: OutputFormat }

/// The demos `sample demo` can show, in the order `all` shows them.
let names = [ "table"; "links"; "layout"; "dashboard"; "charts"; "progress"; "spinners"; "all" ]

/// What each demo shows, for the menu and help.
let describe (name: string) : string =
    match name with
    | "table" -> "A themed table, or the same rows as JSON, YAML, CSV, TSV or Markdown (--output)"
    | "links" -> "Hyperlinks and symbols (--hyperlinks, --ascii)"
    | "layout" -> "A tree and a list in panels, under a divider"
    | "dashboard" -> "Regions: a header, a sidebar, a grid of panels and a footer"
    | "charts" -> "A FIGlet banner, a bar chart, a breakdown, highlighted JSON and a calendar"
    | "progress" -> "A progress bar (on stderr)"
    | "spinners" -> "Each built-in spinner (on stderr)"
    | _ -> "Everything above, one after the other"

/// The table demo in `look.Format`: the terminal table (rounded, with a title, caption and footer), highlighted JSON,
/// or plain YAML, CSV, TSV or Markdown. Only the terminal table and JSON are coloured, and only on a terminal.
let private tableDemo (look: Look) (term: Terminal) : string =
    let table = demoTable look.Theme term.ColourLevel

    match look.Format with
    | OutputFormat.Table ->
        let pretty =
            table
            |> Flap.Console.Table.border Border.rounded
            |> Flap.Console.Table.title "Flap.Console"
            |> Flap.Console.Table.caption "three features"
            |> Flap.Console.Table.footer [ "Total"; ""; "1.79s" ]
            |> Flap.Console.Table.alignAs 1 Centre
            |> Flap.Console.Table.forGlyphs term.Glyphs

        // The theme styles the header and borders; the footer is bold and the elapsed column is dim.
        let style =
            TableStyle.themed
            |> TableStyle.footer (TableLook.Fixed(Style.empty |> Style.bold))
            |> TableStyle.column 2 (TableLook.Themed ThemeElement.Muted)

        Flap.Console.Table.renderStyled style look.Theme term.ColourLevel pretty (term.Width())
    // Highlighted on a terminal; on a pipe the level is NoColour and the text is exactly the JSON.
    | OutputFormat.Json -> JsonHighlight.renderThemed look.Theme term.ColourLevel (Output.render OutputFormat.Json (term.Width()) table)
    | other -> Output.renderFor term.Glyphs other (term.Width()) table

/// A progress bar on stderr, so `sample demo all | cat` pipes only the drawings.
let private progressDemo (status: Terminal) =
    let report = Flap.Console.Driver.progress status (Flap.Console.Progress.bar |> Flap.Console.Progress.withLabel "Copy")
    for i in 0..10 do
        report (float i / 10.0)
        System.Threading.Thread.Sleep 40

/// One run of each built-in spinner, one after the other, on stderr. Their `✔` and `✘` use the theme.
let private spinnersDemo (status: Terminal) =
    for name, spinner in [ "dots", Flap.Console.Spinner.dots; "line", Flap.Console.Spinner.line; "arrow", Flap.Console.Spinner.arrow; "ascii", Flap.Console.Spinner.ascii ] do
        Flap.Console.Driver.run status spinner ("Spinner: " + name) (fun () -> System.Threading.Thread.Sleep 1200)

/// Shows the demo `name` (one of `names`) in `look`. On a pipe it prints plain static lines. With `html`, the drawings
/// are made at a fixed size in true colour on a recording terminal and saved as a standalone page in the theme's
/// palette instead of printed (the progress bar and spinners still run, on stderr).
let run (look: Look) (name: string) (html: string option) : unit =
    // The clock is read here, at the edge of the sample, and passed in.
    let today =
        let t = System.DateTime.Today
        (CalendarDate.tryCreate t.Year t.Month t.Day).Value

    let styled (t: Terminal) =
        t
        |> Terminal.withTheme look.Theme
        |> fun t -> match look.Glyphs with Some g -> Terminal.withGlyphs g t | None -> t

    let term = Terminal.system () |> styled |> fun t -> match look.Links with Some l -> Terminal.withLinks l t | None -> t

    let recorder =
        html
        |> Option.map (fun _ ->
            Recording.capture ({ term with ColourLevel = TrueColour; SupportsColour = true; Links = true } |> Terminal.withSize 100 40))

    let term = match recorder with Some r -> r.Terminal | None -> term
    let status = Terminal.stderr () |> styled
    let all = name = "all"

    let draw (demo: string) (text: unit -> string) =
        if all || name = demo then term.Write(text () + "\n\n")

    draw "table" (fun () -> tableDemo look term)
    draw "links" (fun () -> linksAndSymbols term)
    draw "layout" (fun () -> layoutDemo look.Theme term.ColourLevel term.Glyphs (term.Width()))
    draw "dashboard" (fun () -> dashboardDemo look.Theme term.ColourLevel term.Glyphs (term.Width()))
    draw "charts" (fun () -> chartsDemo look.Theme term.ColourLevel term.Glyphs (term.Width()) today (demoTable look.Theme term.ColourLevel))

    match recorder, html with
    | Some r, Some path ->
        System.IO.File.WriteAllText(path, Recording.htmlPageWith (Ansi.defaultOptions |> Ansi.withTheme look.Theme |> Ansi.withTitle "Flap.Console demo") r)
        System.Console.Error.WriteLine("wrote " + path)
    | _ -> ()

    if all || name = "progress" then progressDemo status
    if all || name = "spinners" then spinnersDemo status
