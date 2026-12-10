namespace Flap.Console

/// One item of a list and the items nested under it. The text may be several lines and may carry ANSI styling.
type BulletItem =
    { ItemText: string
      ItemChildren: BulletItem list }

/// How numbers are written.
[<RequireQualifiedAccess>]
type NumberStyle =
    /// `1.` `2.` `3.`
    | Decimal
    /// `1)` `2)` `3)`
    | Paren
    /// `a.` `b.` ... `z.` `aa.`
    | Alpha
    /// `i.` `ii.` `iii.` `iv.`
    | Roman
    /// The position within every level above: `1.` `1.1.` `1.2.1.`
    | Dotted

/// What goes in front of each item. Used qualified: `BulletMarker.Numbered [ NumberStyle.Decimal ]`.
[<RequireQualifiedAccess>]
type BulletMarker =
    /// A symbol per nesting depth, repeating when there are more levels than symbols.
    | Symbols of string list
    /// A number style per nesting depth, repeating. `[ Decimal; Alpha; Roman ]` gives `1.`, `a.`, `i.`.
    | Numbered of NumberStyle list
    /// Any text from the depth (0 for the top level) and the item's position among its siblings (from 0).
    | Custom of (int -> int -> string)

/// How a list is drawn.
type BulletOptions =
    { BulletMarkers: BulletMarker
      /// The first number of every list (for numbered lists).
      BulletStart: int
      /// Spaces between a marker and its text.
      BulletGap: int }

/// How the parts of a list are coloured by `Bullets.renderStyled`. `None` leaves a part as it is.
type BulletStyle =
    { MarkerLook: TableLook option
      /// The look of a text line, from the item's depth (0 for the top level) and its plain text.
      TextLook: int -> string -> TableLook option }

module BulletOptions =

    /// `•`, `◦`, `▪` by depth, starting numbers at 1, one space after the marker.
    let defaults : BulletOptions =
        { BulletMarkers = BulletMarker.Symbols [ "•"; "◦"; "▪" ]
          BulletStart = 1
          BulletGap = 1 }

    /// Your own symbols, one per depth (repeating).
    let symbols (s: string list) (o: BulletOptions) : BulletOptions =
        { o with BulletMarkers = BulletMarker.Symbols(if s.IsEmpty then [ "•" ] else s) }

    /// Numbered with one style for every level.
    let numbered (style: NumberStyle) (o: BulletOptions) : BulletOptions =
        { o with BulletMarkers = BulletMarker.Numbered [ style ] }

    /// Numbered with a style per depth, for example `[ NumberStyle.Decimal; NumberStyle.Alpha; NumberStyle.Roman ]`.
    let numberedBy (styles: NumberStyle list) (o: BulletOptions) : BulletOptions =
        { o with BulletMarkers = BulletMarker.Numbered(if styles.IsEmpty then [ NumberStyle.Decimal ] else styles) }

    /// A marker from the depth and the position among siblings.
    let custom (f: int -> int -> string) (o: BulletOptions) : BulletOptions =
        { o with BulletMarkers = BulletMarker.Custom f }

    /// The first number.
    let startAt (n: int) (o: BulletOptions) : BulletOptions = { o with BulletStart = n }
    let gap (n: int) (o: BulletOptions) : BulletOptions = { o with BulletGap = max 0 n }

    let private asciiFallback = [ "-"; "*"; "+" ]

    // Anything that is not ASCII becomes a plain symbol by depth: `-`, `*`, `+`.
    let private asciiText (depth: int) (s: string) : string =
        if s |> Seq.forall (fun c -> int c < 128) then s else asciiFallback.[depth % asciiFallback.Length]

    /// The same markers in ASCII only: non-ASCII symbols become `-`, `*`, `+` by depth.
    let ascii (o: BulletOptions) : BulletOptions =
        match o.BulletMarkers with
        | BulletMarker.Symbols s ->
            { o with BulletMarkers = BulletMarker.Symbols(s |> List.mapi (fun i x -> asciiText i x)) }
        | BulletMarker.Numbered _ -> o
        | BulletMarker.Custom f ->
            { o with BulletMarkers = BulletMarker.Custom(fun d i -> asciiText d (f d i)) }

    /// Draw with a glyph set: `ascii` for `GlyphSet.Ascii`, unchanged for `GlyphSet.Unicode`. Pass `term.Glyphs`.
    let forGlyphs (glyphs: GlyphSet) (o: BulletOptions) : BulletOptions =
        match glyphs with
        | GlyphSet.Unicode -> o
        | GlyphSet.Ascii -> ascii o

module BulletStyle =

    let empty : BulletStyle = { MarkerLook = None; TextLook = fun _ _ -> None }

    /// Markers in the theme's `Accent`.
    let themed : BulletStyle =
        { MarkerLook = Some(TableLook.Themed ThemeElement.Accent); TextLook = fun _ _ -> None }

    let marker (l: TableLook) (s: BulletStyle) : BulletStyle = { s with MarkerLook = Some l }
    let text (f: int -> string -> TableLook option) (s: BulletStyle) : BulletStyle = { s with TextLook = f }

/// Bulleted and numbered lists with nesting, custom markers (with an ASCII fallback) and wrapped items
/// aligned under their first line. Pure: data in, string out, the width passed in.
module Bullets =

    /// An item with nested items.
    let item (text: string) (children: BulletItem list) : BulletItem =
        { ItemText = text; ItemChildren = children }

    /// An item without nested items.
    let leaf (text: string) : BulletItem = item text []

    /// A flat list of items from strings.
    let ofStrings (texts: string list) : BulletItem list = texts |> List.map leaf

    /// `1` to `i`, `2` to `ii`, `4` to `iv`; anything below 1 is written as a decimal.
    let private roman (n: int) : string =
        if n < 1 || n >= 4000 then
            string n
        else
            let table =
                [ 1000, "m"; 900, "cm"; 500, "d"; 400, "cd"; 100, "c"; 90, "xc"; 50, "l"; 40, "xl"; 10, "x"; 9, "ix"; 5, "v"; 4, "iv"; 1, "i" ]

            let sb = System.Text.StringBuilder()
            let mutable rest = n

            for (v, s) in table do
                while rest >= v do
                    sb.Append s |> ignore
                    rest <- rest - v

            sb.ToString()

    /// `1` to `a`, `26` to `z`, `27` to `aa`; anything below 1 is written as a decimal.
    let private alpha (n: int) : string =
        if n < 1 then
            string n
        else
            // not StringBuilder.Insert: Fable's TypeScript library does not have it
            let mutable letters = ""
            let mutable rest = n

            while rest > 0 do
                let r = (rest - 1) % 26
                letters <- string (char (int 'a' + r)) + letters
                rest <- (rest - 1) / 26

            letters

    let private numberText (style: NumberStyle) (path: int list) : string =
        let n = List.last path

        match style with
        | NumberStyle.Decimal -> string n + "."
        | NumberStyle.Paren -> string n + ")"
        | NumberStyle.Alpha -> alpha n + "."
        | NumberStyle.Roman -> roman n + "."
        | NumberStyle.Dotted -> (path |> List.map string |> String.concat ".") + "."

    let private markerText (o: BulletOptions) (depth: int) (index: int) (path: int list) : string =
        match o.BulletMarkers with
        | BulletMarker.Symbols s -> if s.IsEmpty then "•" else s.[depth % s.Length]
        | BulletMarker.Numbered styles ->
            let st = if styles.IsEmpty then NumberStyle.Decimal else styles.[depth % styles.Length]
            numberText st path
        | BulletMarker.Custom f -> f depth index

    let private renderCore
        (paintMarker: string -> string)
        (paintText: int -> string -> string)
        (o: BulletOptions)
        (items: BulletItem list)
        (width: int)
        : string =
        let out = ResizeArray<string>()
        let gap = String.replicate (max 0 o.BulletGap) " "

        let rec go (siblings: BulletItem list) (depth: int) (indent: int) (parentPath: int list) : unit =
            let numbered =
                siblings |> List.mapi (fun i it -> it, i, parentPath @ [ o.BulletStart + i ])

            let markers = numbered |> List.map (fun (_, i, path) -> markerText o depth i path)
            // markers are right-aligned in a column, so `9.` and `10.` end together
            let mw = markers |> List.fold (fun m s -> max m (Width.display s)) 0
            let textCol = indent + mw + Width.display gap
            let avail = max 1 (width - textCol)
            let pre = String.replicate indent " "
            let hang = String.replicate (mw + Width.display gap) " "

            List.zip numbered markers
            |> List.iter (fun ((it, _, path), marker) ->
                // each line of the text wraps on its own and hangs under its own indentation
                let ls =
                    Block.lines it.ItemText
                    |> List.collect (fun line ->
                        let ind = String.replicate (line.Length - line.TrimStart(' ').Length) " "

                        match Width.wrapIndented "" ind avail line with
                        | [] -> [ "" ]
                        | l -> l)

                let first = pre + String.replicate (mw - Width.display marker) " " + paintMarker marker + gap

                ls
                |> List.iteri (fun i l ->
                    let painted = paintText depth l
                    out.Add(((if i = 0 then first else pre + hang) + painted).TrimEnd(' ')))

                go it.ItemChildren (depth + 1) textCol path)

        go items 0 0 []
        String.concat "\n" out

    /// Draw the list in `width` columns with `BulletOptions.defaults`. Nested items start under their parent's
    /// text; wrapped lines and the lines of a multi-line item hang under the first line's text.
    let render (items: BulletItem list) (width: int) : string =
        renderCore id (fun _ s -> s) BulletOptions.defaults items width

    /// `render` with options.
    let renderWith (o: BulletOptions) (items: BulletItem list) (width: int) : string =
        renderCore id (fun _ s -> s) o items width

    /// Like `renderWith`, with markers and text styled by `style` for a terminal at `level` (themes are
    /// converted to it). At `NoColour` the result equals the plain one and widths never change.
    let renderStyled (style: BulletStyle) (theme: Theme) (level: ColourLevel) (o: BulletOptions) (items: BulletItem list) (width: int) : string =
        let paintText depth (s: string) =
            Looks.paint theme level (style.TextLook depth (Width.stripAnsi s)) s

        renderCore (Looks.paint theme level style.MarkerLook) paintText o items width

    /// `renderStyled BulletStyle.themed`.
    let renderThemed (theme: Theme) (level: ColourLevel) (o: BulletOptions) (items: BulletItem list) (width: int) : string =
        renderStyled BulletStyle.themed theme level o items width
