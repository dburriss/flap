namespace Flap.Console

/// How a table is drawn.
type Border =
    /// `+---+` and `|`: safe everywhere, including logs.
    | Ascii
    /// Box-drawing characters: `┌───┐` and `│`.
    | Unicode
    /// No lines; columns are separated by two spaces.
    | NoBorder

/// A table column. `MinWidth` and `MaxWidth` bound the column when fitting to a width.
type Column =
    { Header: string
      Align: Align
      MinWidth: int
      MaxWidth: int option }

/// A table of single-line cells. Cells may contain ANSI-styled text.
type Table =
    { Columns: Column list
      Rows: string list list
      Border: Border
      ShowHeader: bool }

/// Pure table building and rendering. No I/O.
///
/// Cells that do not fit the available width are truncated with `…` (not wrapped). Newlines inside a cell
/// are replaced with a space, so every row is exactly one line.
module Table =

    /// A table with no columns. Rendering it gives the empty string.
    let empty =
        { Columns = []
          Rows = []
          Border = Unicode
          ShowHeader = true }

    /// Append a left-aligned column with the given header.
    let column (header: string) (t: Table) : Table =
        { t with
            Columns =
                t.Columns
                @ [ { Header = header
                      Align = Left
                      MinWidth = 1
                      MaxWidth = None } ] }

    let private mapCol (i: int) (f: Column -> Column) (t: Table) : Table =
        { t with Columns = t.Columns |> List.mapi (fun j c -> if i = j then f c else c) }

    /// Set the alignment of the column at index `col` (0-based). An out-of-range index changes nothing.
    let alignAs (col: int) (a: Align) (t: Table) : Table = mapCol col (fun c -> { c with Align = a }) t

    /// Cap the width of the column at index `col` (0-based).
    let maxWidth (col: int) (w: int) (t: Table) : Table =
        mapCol col (fun c -> { c with MaxWidth = Some w }) t

    /// Never shrink the column at index `col` (0-based) below `w` columns when fitting.
    let minWidth (col: int) (w: int) (t: Table) : Table = mapCol col (fun c -> { c with MinWidth = w }) t

    /// Append a row. Missing cells render empty; extra cells are dropped.
    let row (cells: string list) (t: Table) : Table = { t with Rows = t.Rows @ [ cells ] }

    /// Append several rows.
    let rows (rs: string list list) (t: Table) : Table = { t with Rows = t.Rows @ rs }

    /// Choose the border style.
    let border (b: Border) (t: Table) : Table = { t with Border = b }

    /// Omit the header row.
    let noHeader (t: Table) : Table = { t with ShowHeader = false }

    type private Glyphs =
        { H: string
          V: string
          TL: string
          TM: string
          TR: string
          ML: string
          MM: string
          MR: string
          BL: string
          BM: string
          BR: string }

    let private ascii =
        { H = "-"
          V = "|"
          TL = "+"
          TM = "+"
          TR = "+"
          ML = "+"
          MM = "+"
          MR = "+"
          BL = "+"
          BM = "+"
          BR = "+" }

    let private unicode =
        { H = "─"
          V = "│"
          TL = "┌"
          TM = "┬"
          TR = "┐"
          ML = "├"
          MM = "┼"
          MR = "┤"
          BL = "└"
          BM = "┴"
          BR = "┘" }

    // Shrinks the widest columns first, one column at a time, never below their floor.
    let private fit (available: int) (floors: int[]) (natural: int[]) : int[] =
        let w = Array.copy natural
        let mutable total = Array.sum w
        let mutable canShrink = true

        while total > available && canShrink do
            let mutable best = -1

            for i in 0 .. w.Length - 1 do
                if w.[i] > floors.[i] && (best < 0 || w.[i] >= w.[best]) then
                    best <- i

            if best < 0 then
                canShrink <- false
            else
                w.[best] <- w.[best] - 1
                total <- total - 1

        w

    let private oneLine (s: string) = s.Replace("\r", "").Replace("\n", " ")

    /// Render the table to fit within `width` terminal columns. Lines are joined with `\n` (no trailing
    /// newline). If even the narrowest layout does not fit, the table renders at its minimum width.
    let render (t: Table) (width: int) : string =
        match t.Columns with
        | [] -> ""
        | cols ->
            let n = cols.Length

            let normalise (r: string list) =
                List.init n (fun i ->
                    match List.tryItem i r with
                    | Some c -> oneLine c
                    | None -> "")

            let body = t.Rows |> List.map normalise
            let header = cols |> List.map (fun c -> oneLine c.Header)

            let natural =
                cols
                |> List.mapi (fun i c ->
                    let cells = body |> List.map (fun r -> Width.display r.[i])
                    let hdr = if t.ShowHeader then [ Width.display header.[i] ] else []
                    let w = max 1 (List.max (0 :: cells @ hdr))

                    match c.MaxWidth with
                    | Some m -> min w (max 1 m)
                    | None -> w)
                |> Array.ofList

            let floors =
                cols
                |> List.mapi (fun i c -> min natural.[i] (max 1 c.MinWidth))
                |> Array.ofList

            let overhead =
                match t.Border with
                | NoBorder -> 2 * (n - 1)
                | _ -> 3 * n + 1

            let widths = fit (width - overhead) floors natural
            let aligns = cols |> List.map (fun c -> c.Align) |> Array.ofList

            let cells (r: string list) =
                r |> List.mapi (fun i c -> Width.pad aligns.[i] widths.[i] (Width.truncate widths.[i] c))

            match t.Border with
            | NoBorder ->
                let line (r: string list) = (cells r |> String.concat "  ").TrimEnd(' ')

                (if t.ShowHeader then [ line header ] else []) @ (body |> List.map line)
                |> String.concat "\n"
            | b ->
                let g = if b = Unicode then unicode else ascii

                let rule (l: string) (m: string) (r: string) =
                    l
                    + (widths |> Array.toList |> List.map (fun w -> String.replicate (w + 2) g.H) |> String.concat m)
                    + r

                let line (r: string list) =
                    g.V + (cells r |> List.map (fun c -> " " + c + " ") |> String.concat g.V) + g.V

                [ rule g.TL g.TM g.TR ]
                @ (if t.ShowHeader then [ line header ] else [])
                @ (if t.ShowHeader && not body.IsEmpty then [ rule g.ML g.MM g.MR ] else [])
                @ (body |> List.map line)
                @ [ rule g.BL g.BM g.BR ]
                |> String.concat "\n"
