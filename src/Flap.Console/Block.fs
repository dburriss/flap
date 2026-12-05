namespace Flap.Console

/// Vertical alignment of a shorter block next to a taller one.
type VAlign =
    | Top
    | Middle
    | Bottom

/// Helpers for blocks: multi-line strings that are laid out as a unit (a rendered table, panel or tree).
/// Widths are display columns (ANSI-aware, wide-character aware, see `Width`). Everything here is pure, so it
/// is Native AOT and Fable friendly.
///
/// A block is a plain string with `\n` (or `\r\n`) between lines; the empty string is a block of one empty
/// line. A style should be closed at the end of each line, which `Width.wrap` and every renderer in this
/// package guarantee, because the padding added here is plain spaces.
module Block =

    let private spaces (n: int) : string = String.replicate (max 0 n) " "

    /// The lines of a block, split on `\n` or `\r\n`. The empty string is one empty line.
    let lines (block: string) : string list =
        block.Replace("\r\n", "\n").Split('\n') |> List.ofArray

    /// Lines back into a block.
    let unlines (ls: string list) : string = String.concat "\n" ls

    /// The width of the widest line, in columns.
    let width (block: string) : int =
        lines block |> List.fold (fun m l -> max m (Width.display l)) 0

    /// The number of lines.
    let height (block: string) : int = (lines block).Length

    /// Pad every line with spaces to `w` columns, aligned `Left`, `Right` or `Centre`. A line that is already
    /// at least `w` wide is left as it is.
    let padTo (align: Align) (w: int) (block: string) : string =
        lines block |> List.map (Width.pad align w) |> unlines

    /// Pad every line to the width of the widest one, so the block is a rectangle.
    let rectangle (align: Align) (block: string) : string = padTo align (width block) block

    /// Indent each non-empty line by `n` spaces.
    let indent (n: int) (block: string) : string =
        let pre = spaces n
        lines block |> List.map (fun l -> if l = "" then l else pre + l) |> unlines

    /// Space around a block: `top` and `bottom` empty lines, `left` spaces before each non-empty line and,
    /// with a `right` margin, spaces after each line padded to the block's width.
    let margin (top: int) (right: int) (bottom: int) (left: int) (block: string) : string =
        let w = width block
        let pre = spaces left
        let post = spaces right

        let body =
            lines block
            |> List.map (fun l ->
                let padded = if right > 0 then Width.pad Left w l + post else l
                if padded = "" then padded else pre + padded)

        List.replicate (max 0 top) "" @ body @ List.replicate (max 0 bottom) "" |> unlines

    // Place blocks side by side. `widths` gives a column width per block (missing entries and narrower
    // widths fall back to the block's own width); every column but the last is padded so the next one
    // lines up, and trailing spaces are trimmed.
    let private joinColumns (valign: VAlign) (gap: int) (widths: int list) (blocks: string list) : string =
        match blocks with
        | [] -> ""
        | _ ->
            let cols = blocks |> List.map lines
            let height = cols |> List.map List.length |> List.max

            let colWidth (i: int) (ls: string list) =
                let own = ls |> List.fold (fun m l -> max m (Width.display l)) 0

                match List.tryItem i widths with
                | Some w -> max w own
                | None -> own

            let sizes = cols |> List.mapi colWidth

            let placed =
                cols
                |> List.map (fun ls ->
                    let missing = height - ls.Length

                    let above =
                        match valign with
                        | Top -> 0
                        | Middle -> missing / 2
                        | Bottom -> missing

                    List.replicate above "" @ ls @ List.replicate (missing - above) "" |> Array.ofList)

            let last = cols.Length - 1
            let sep = spaces gap

            [ for row in 0 .. height - 1 ->
                  placed
                  |> List.mapi (fun i col -> if i = last then col.[row] else Width.pad Left sizes.[i] col.[row])
                  |> String.concat sep
                  |> fun line -> line.TrimEnd(' ') ]
            |> unlines

    /// Put blocks side by side with `gap` spaces between them. A block shorter than the tallest is padded
    /// with empty lines according to `valign`. Lines have no trailing spaces.
    let joinH (valign: VAlign) (gap: int) (blocks: string list) : string = joinColumns valign gap [] blocks

    /// Stack blocks with `gap` empty lines between them. With `Right` or `Centre` every line is padded to the
    /// widest block's width so they line up; with `Left` lines are left as they are.
    let joinV (align: Align) (gap: int) (blocks: string list) : string =
        match blocks with
        | [] -> ""
        | _ ->
            let w = blocks |> List.map width |> List.max

            let aligned (b: string) =
                match align with
                | Left -> b
                | _ -> padTo align w b

            blocks |> List.map aligned |> String.concat (String.replicate (max 0 gap + 1) "\n")

    /// Columns of fixed `widths`: each block is word-wrapped to its column (ANSI-aware) and the columns are
    /// put side by side with `gap` spaces between them, tops aligned. Blocks beyond the list of widths keep
    /// their own width, unwrapped.
    let columns (widths: int list) (gap: int) (blocks: string list) : string =
        let wrapped =
            blocks
            |> List.mapi (fun i b ->
                match List.tryItem i widths with
                | Some w ->
                    match Width.wrap (max 1 w) b with
                    | [] -> ""
                    | ls -> unlines ls
                | None -> b)

        joinColumns Top gap widths wrapped

    /// A horizontal rule with a title set into it, for example `╭─ Title ───────╮`: `Start`, then fill, the
    /// title with a space on each side, more fill, and `End`, exactly `width` columns wide. `line` paints the
    /// rule's glyphs and `title` paints the title text (the spaces around it are painted as part of the rule).
    /// The title is aligned with `align` and shortened with `…` so at least one fill glyph is left on each
    /// side; with no room for any title, or an empty one, the rule is drawn without it. A fill glyph that is
    /// not one column wide is repeated as often as fits.
    let titledRuleWith
        (line: string -> string)
        (title: string -> string)
        (rule: Rule)
        (align: Align)
        (text: string)
        (w: int)
        : string =
        let edges = Width.display rule.Start + Width.display rule.End
        let inner = max 0 (w - edges)
        let fw = max 1 (Width.display rule.Fill)
        let fill (n: int) = if n <= 0 then "" else line (String.replicate (n / fw) rule.Fill)
        let one = text.Replace("\r", "").Replace("\n", " ")
        let room = inner - 4 * fw
        let label = if one = "" || room <= 0 then "" else Width.truncate room one

        let body =
            if label = "" then
                fill inner
            else
                let tw = Width.display label + 2
                let total = inner - tw
                let leftFill, rightFill =
                    match align with
                    | Left -> fw, total - fw
                    | Right -> total - fw, fw
                    | Centre -> total / 2, total - total / 2

                fill leftFill + line " " + title label + line " " + fill rightFill

        line rule.Start + body + line rule.End

    /// `titledRuleWith id id`: no painting.
    let titledRule (rule: Rule) (align: Align) (text: string) (w: int) : string =
        titledRuleWith id id rule align text w

/// Painting shared by the layout components.
module internal Looks =

    /// A painter for a `TableLook` at a colour level: themes are converted to the level, the empty string is
    /// never painted, and no look leaves text as it is.
    let paint (theme: Theme) (level: ColourLevel) (look: TableLook option) : string -> string =
        let d = Theme.downgrade level theme

        let apply (s: Style) (text: string) = if text = "" then text else Style.renderAt level s text

        match look with
        | None -> id
        | Some(TableLook.Fixed s) -> apply s
        | Some(TableLook.Themed e) -> apply (Theme.styleOf e d)
