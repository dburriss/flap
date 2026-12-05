// Regenerates docs/images/themes/*.svg and prints the palette tables for docs/reference/themes.md, from the
// real Theme definitions. Build Flap.Console first, then from the repository root:
//   dotnet build src/Flap.Console -c Debug -f net10.0 && dotnet fsi scripts/gen-theme-docs.fsx
#r "../src/Flap.Console/bin/Debug/net10.0/Flap.Console.dll"

open System
open System.IO
open Flap.Console

// The background each named theme is designed for (also what the tests check contrast against).
let background (t: Theme) : string =
    match t.Name with
    | "cyberpunk" -> "1A1B26"
    | "winter" -> "2E3440"
    | "vampire" -> "282A36"
    | "coffee" -> "FBF3E8"
    | "sand" -> "FDF6E3"
    | "harvest" -> "FBF1C7"
    | _ -> "000000"

let hexOf (c: Color) : string =
    let r, g, b = Color.toRgb c
    sprintf "%02X%02X%02X" r g b

let colourOf (e: ThemeElement) (t: Theme) : Color = (Theme.styleOf e t).Fg.Value

let named = Theme.all |> List.filter (fun t -> t.Name <> "default")

let esc (s: string) = s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")

// One line is a list of (element option, text); None is the plain foreground of the theme's Header colour.
let lines : (ThemeElement option * string) list list =
    let h t = Some ThemeElement.Header, t
    let l t = Some ThemeElement.Literal, t
    let p t = Some ThemeElement.Placeholder, t
    let m t = Some ThemeElement.Muted, t
    let n t = None, t
    [ [ h "Usage:"; n " "; l "demo"; n " "; p "[OPTIONS] <FILE> [COMMAND]" ]
      []
      [ h "Commands:" ]
      [ n "  "; l "build"; n "    Build the project" ]
      []
      [ h "Options:" ]
      [ n "  "; l "-v, --verbose"; n "          Print more "; m "[default: off]" ]
      [ n "  "; l "-o, --output"; n " "; p "<PATH>"; n "   Where to write " ; m "[env: DEMO_OUT]" ]
      []
      [ Some ThemeElement.Failure, "error:"; n " unexpected argument '--bogus' found" ]
      [ n "  "; Some ThemeElement.Tip, "tip:"; n " a similar argument exists: '--bag'" ]
      []
      [ Some ThemeElement.Success, "✔"; n " built   "; Some ThemeElement.Failure, "✘"; n " failed   "; Some ThemeElement.Warning, "!"; n " careful   "; Some ThemeElement.Info, "i"; n " note" ]
      [ Some ThemeElement.Accent, "?"; n " Name "; m "(world)"; n " "; m "›"; n " "; Some ThemeElement.Accent, "Devon" ] ]

let svg (t: Theme) : string =
    let bg = background t
    let fg = hexOf (colourOf ThemeElement.Header t)
    let w, lh, top = 560, 22, 34
    let h = top + lines.Length * lh + 18

    let span (e: ThemeElement option, text: string) =
        match e with
        | None -> sprintf "<tspan>%s</tspan>" (esc text)
        | Some el ->
            let s = Theme.styleOf el t
            let extra =
                (if s.Bold then " font-weight=\"bold\"" else "")
                + (if s.Underline then " text-decoration=\"underline\"" else "")
            let extra = if el = ThemeElement.Failure && text = "error:" then extra + " font-weight=\"bold\"" else extra
            sprintf "<tspan fill=\"#%s\"%s>%s</tspan>" (hexOf (colourOf el t)) extra (esc text)

    let body =
        lines
        |> List.mapi (fun i spans ->
            sprintf "<text x=\"20\" y=\"%d\" xml:space=\"preserve\">%s</text>" (top + i * lh) (String.concat "" (spans |> List.map span)))
        |> String.concat "\n    "

    sprintf
        """<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d" role="img" aria-label="Help output in the %s theme">
  <title>%s</title>
  <rect width="%d" height="%d" rx="8" fill="#%s"/>
  <g font-family="ui-monospace, SFMono-Regular, Menlo, Consolas, monospace" font-size="14" fill="#%s">
    %s
  </g>
</svg>
"""
        w h w h t.Name t.Name w h bg fg body

let dir = Path.Combine("docs", "images", "themes")
Directory.CreateDirectory dir |> ignore

for t in named do
    File.WriteAllText(Path.Combine(dir, t.Name + ".svg"), svg t)

// Markdown tables.
let elements = Theme.elements
let name (e: ThemeElement) = sprintf "%A" e

for t in named do
    let bg = background t
    let bgc = (Color.tryHex bg).Value
    printfn "### %s (%A, background #%s)\n" t.Name t.Background bg
    printfn "| Element | Colour | Contrast |"
    printfn "|---|---|---|"
    for e in elements do
        let c = colourOf e t
        printfn "| `%s` | `#%s` | %.1f:1 |" (name e) (hexOf c) (Color.contrastRatio c bgc)
    printfn ""

// FIGlet previews: the theme's own font in the theme's own colours (Header), as docs/images/themes/<name>-figlet.svg,
// and the markdown for the "FIGlet banners" section of docs/reference/themes.md.
let figletSvg (t: Theme) : string =
    let font = Figlet.forTheme t
    let rows = (Figlet.render font "Flap").Split('\n') |> Array.map (fun r -> r.TrimEnd()) |> List.ofArray
    let rows = rows |> List.rev |> List.skipWhile (fun r -> r = "") |> List.rev
    let cols = rows |> List.fold (fun m r -> max m r.Length) 0
    let lh = 17
    let w = max 200 (cols * 9 + 40)
    let h = rows.Length * lh + 40
    let bg = background t
    let fg = hexOf (colourOf ThemeElement.Header t)
    let weight = if t.Header.Bold then " font-weight=\"bold\"" else ""

    let body =
        rows
        |> List.mapi (fun i r -> sprintf "<text x=\"20\" y=\"%d\" xml:space=\"preserve\">%s</text>" (30 + i * lh) (esc r))
        |> String.concat "\n    "

    sprintf
        """<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d" role="img" aria-label="FIGlet banner in the %s theme">
  <title>%s banner, font %s</title>
  <rect width="%d" height="%d" rx="8" fill="#%s"/>
  <g font-family="ui-monospace, SFMono-Regular, Menlo, Consolas, monospace" font-size="14" fill="#%s"%s>
    %s
  </g>
</svg>
"""
        w h w h t.Name t.Name font.FontName w h bg fg weight body

for t in named do
    File.WriteAllText(Path.Combine(dir, t.Name + "-figlet.svg"), figletSvg t)

printfn "---- FIGlet banners ----\n"
for t in Theme.all do
    let font = Figlet.forTheme t
    printfn "### %s: `%s`\n" t.Name font.FontName
    if t.Name = "default" then
        printfn "```"
        printfn "%s" ((Figlet.render font "Flap").Split('\n') |> Array.map (fun r -> r.TrimEnd()) |> String.concat "\n" |> fun s -> s.TrimEnd())
        printfn "```\n"
        printfn "Bold, in the terminal's own colours.\n"
    else
        let bgc = (Color.tryHex (background t)).Value
        let h = colourOf ThemeElement.Header t
        let a = colourOf ThemeElement.Accent t
        printfn "![FIGlet banner in the %s theme](../images/themes/%s-figlet.svg)\n" t.Name t.Name
        printfn "Letters `#%s` (`Header`, %.1f:1), gradient end `#%s` (`Accent`, %.1f:1), against `#%s`. At 16 colours: %s.\n"
            (hexOf h) (Color.contrastRatio h bgc) (hexOf a) (Color.contrastRatio a bgc) (background t)
            (match t.Basic |> Option.bind (fun b -> b.Header.Fg) with
             | Some c -> sprintf "`%A`" c
             | None -> "the terminal's own colour, bold")
