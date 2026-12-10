namespace Flap.Console

/// How much of a row's width (or a column's height) a region takes. Used qualified: `RegionSize.Fixed 20`.
[<RequireQualifiedAccess>]
type RegionSize =
    /// Exactly this many columns (or lines), or what is left of the space when there is less.
    | Fixed of int
    /// A share of what is left after the fixed regions and the gaps, in proportion to the weight.
    | Ratio of int
    /// A share of what is left, the same as `Ratio 1`.
    | Fill

/// Where a named region sits in a layout: its top-left cell (zero-based, from the top-left of the whole layout) and
/// its size in cells. See `Region.place`.
type RegionBox =
    { Column: int
      Row: int
      Width: int
      Height: int }

/// A tree of named regions. Build with `Region.leaf`, `Region.leafIn`, `Region.row` and `Region.column`, draw with
/// `Region.render`.
type Region =
    /// A named region drawn by a function of the width it gets.
    | RegionLeaf of name: string * size: RegionSize * draw: (int -> string)
    /// A named region drawn by a function of the width and the height it gets (see `Region.leafIn`).
    | RegionLeafIn of name: string * size: RegionSize * draw: (int -> int -> string)
    /// Regions side by side, sharing the width.
    | RegionRow of gap: int * size: RegionSize * children: Region list
    /// Regions one above the other, sharing the height when there is one.
    | RegionColumn of gap: int * size: RegionSize * children: Region list

/// Splits a width (and optionally a height) into named regions, side by side or stacked, nested to any depth,
/// and draws each with a function of the width it gets, so panels, trees and tables are drawn to fit. Pure.
///
///     Region.column 0 [
///         Region.leaf "header" (RegionSize.Fixed 3) header
///         Region.row 1 [ Region.leaf "side" (RegionSize.Fixed 20) side; Region.leaf "main" RegionSize.Fill main ]
///         Region.leaf "footer" (RegionSize.Fixed 1) footer ]
///     |> fun r -> Region.render r 80
module Region =

    /// A region named `name`, of `size`, drawn by `draw` for the width it gets. A block wider than that
    /// is wrapped, so a region never overflows.
    let leaf (name: string) (size: RegionSize) (draw: int -> string) : Region = RegionLeaf(name, size, draw)

    /// The height a `leafIn` is told when its region has no height (`render`, or a `Fill` or `Ratio` region of a
    /// column that has none): `Int32.MaxValue`, so a list draws every row and a region takes what its content
    /// needs. `measure` reports such a height as `None`.
    let unboundedHeight: int = System.Int32.MaxValue

    /// A region named `name`, of `size`, drawn by `draw` for the width and then the height it gets, so a list,
    /// a viewport or a table can page, keep its cursor in view or fill the last row. With no height the leaf is
    /// told `unboundedHeight`. A block with more lines than the height is still cut, and a wider one wrapped.
    /// `leaf` is the same for a region that ignores the height.
    let leafIn (name: string) (size: RegionSize) (draw: int -> int -> string) : Region = RegionLeafIn(name, size, draw)

    /// Regions side by side with `gap` spaces between them. A row is itself a region that shares its
    /// parent's space as `Fill` (see `sized`).
    let row (gap: int) (children: Region list) : Region = RegionRow(max 0 gap, RegionSize.Fill, children)

    /// Regions stacked with `gap` empty lines between them.
    let column (gap: int) (children: Region list) : Region = RegionColumn(max 0 gap, RegionSize.Fill, children)

    /// The size of a region within its parent.
    let sized (size: RegionSize) (region: Region) : Region =
        match region with
        | RegionLeaf(n, _, d) -> RegionLeaf(n, size, d)
        | RegionLeafIn(n, _, d) -> RegionLeafIn(n, size, d)
        | RegionRow(g, _, cs) -> RegionRow(g, size, cs)
        | RegionColumn(g, _, cs) -> RegionColumn(g, size, cs)

    let private sizeOf (region: Region) : RegionSize =
        match region with
        | RegionLeaf(_, s, _)
        | RegionLeafIn(_, s, _)
        | RegionRow(_, s, _)
        | RegionColumn(_, s, _) -> s

    /// Share `total` over `weights` in proportion: each gets the floor of its exact share and the columns left
    /// over go to the largest remainders, earliest first on a tie, so the shares add up to exactly `total`
    /// whenever any weight is positive (and are all 0 otherwise). Negative weights count as 0. Shared by
    /// `Region` and the charts.
    let internal largestRemainder (total: int) (weights: int64 list) : int list =
        let weights = weights |> List.map (fun w -> max 0L w)
        let sum = List.sum weights
        let total = max 0 total

        if sum = 0L then
            weights |> List.map (fun _ -> 0)
        else
            let t = int64 total
            let floors = weights |> List.map (fun w -> int (t * w / sum))
            let rems = weights |> List.map (fun w -> t * w % sum)
            let extra = total - List.sum floors

            // The shares with the largest remainders get the leftover columns, earliest first on a tie.
            let winners =
                rems
                |> List.mapi (fun i r -> i, r)
                |> List.sortBy (fun (i, r) -> -r, i)
                |> List.truncate extra
                |> List.map fst
                |> Set.ofList

            List.mapi (fun i floor -> floor + (if winners.Contains i then 1 else 0)) floors

    /// Share `total` over regions of `sizes` with `gap` between them. Fixed regions come first, in order, and
    /// never take more than is left; what remains after the gaps is shared by weight with the largest
    /// remainder method (ties to the earliest region), so the shares add up to exactly the space available
    /// whenever any region can grow. Without room for the gaps every region gets nothing. (Drawing takes
    /// regions with no room out and shares again; see `shares`.)
    let internal allocate (total: int) (gap: int) (sizes: RegionSize list) : int list =
        match sizes with
        | [] -> []
        | _ ->
            let avail = max 0 (total - max 0 gap * (sizes.Length - 1))

            // a plain loop: Fable's TypeScript library types `List.mapFold` with the arguments swapped
            let fixedShares, left =
                let mutable left = avail
                let shares =
                    [ for size in sizes do
                          match size with
                          | RegionSize.Fixed k ->
                              let w = min (max 0 k) left
                              left <- left - w
                              Some w
                          | _ -> None ]
                shares, left

            let weight size =
                match size with
                | RegionSize.Ratio w -> max 0 w
                | RegionSize.Fill -> 1
                | RegionSize.Fixed _ -> 0

            let weights = sizes |> List.map weight
            let sum = List.sum weights

            if sum = 0 then
                fixedShares |> List.map (Option.defaultValue 0)
            else
                let shares = largestRemainder left (weights |> List.map int64)

                List.map2
                    (fun fixedShare share ->
                        match fixedShare with
                        | Some w -> w
                        | None -> share)
                    fixedShares
                    shares

    // The shares for `sizes`, `0` for a region that gets no room. Regions with no room are taken out and the
    // space shared again, so a left-out region never costs a gap and the rest add up to the whole space.
    let private shares (total: int) (gap: int) (sizes: RegionSize list) : int list =
        let rec go (items: (int * RegionSize) list) : (int * int) list =
            let given = allocate total gap (List.map snd items)
            let kept = List.zip items given |> List.filter (fun (_, w) -> w > 0)

            if kept.Length = items.Length then kept |> List.map (fun ((i, _), w) -> i, w)
            else go (kept |> List.map fst)

        let kept = go (sizes |> List.mapi (fun i s -> i, s)) |> Map.ofList
        sizes |> List.mapi (fun i _ -> Map.tryFind i kept |> Option.defaultValue 0)

    // The children of a row that get room, with their widths.
    let private rowSlots (width: int) (gap: int) (children: Region list) : (Region * int) list =
        List.zip children (shares width gap (children |> List.map sizeOf))
        |> List.filter (fun (_, w) -> w > 0)

    // The children of a column with their heights: shared out when the column has a height, otherwise only
    // fixed regions have one.
    let private columnSlots (height: int option) (gap: int) (children: Region list) : (Region * int option) list =
        match height with
        | Some h ->
            List.zip children (shares h gap (children |> List.map sizeOf))
            |> List.filter (fun (_, x) -> x > 0)
            |> List.map (fun (c, x) -> c, Some x)
        | None ->
            children
            |> List.choose (fun c ->
                match sizeOf c with
                | RegionSize.Fixed k -> if k > 0 then Some(c, Some k) else None
                | _ -> Some(c, None))

    // A block of exactly `h` lines: shorter ones get empty lines, longer ones are cut.
    let private heightOf (h: int) (block: string) : string =
        let ls = Block.lines block
        let n = List.length ls

        if h <= 0 then ""
        elif n >= h then ls |> List.truncate h |> Block.unlines
        else ls @ List.replicate (h - n) "" |> Block.unlines

    let private fitLeaf (width: int) (height: int option) (text: string) : string =
        let block = Block.fit true width text
        match height with
        | Some h -> heightOf h block
        | None -> block

    let rec private draw (region: Region) (width: int) (height: int option) : string =
        if width <= 0 then
            ""
        else
            match region with
            | RegionLeaf(_, _, f) -> fitLeaf width height (f width)
            | RegionLeafIn(_, _, f) -> fitLeaf width height (f width (Option.defaultValue unboundedHeight height))
            | RegionRow(gap, _, children) ->
                rowSlots width gap children
                |> List.map (fun (c, w) -> draw c w height |> Block.padTo Left w)
                |> Block.joinH Top gap
            | RegionColumn(gap, _, children) ->
                columnSlots height gap children
                |> List.map (fun (c, h) -> draw c width h)
                |> Block.joinV Left gap

    /// Draw the regions in `width` columns. A column's fixed regions have exactly their height; the others
    /// take the height their content needs. A region with no room is left out.
    let render (region: Region) (width: int) : string = draw region width None

    /// Draw the regions in `width` columns and exactly `height` lines. Fixed regions are served first and the
    /// others share the rest of the height; content that is taller than its region is cut.
    let renderIn (region: Region) (width: int) (height: int) : string =
        draw region width (Some(max 0 height))

    /// The named regions with the width and (when known) height they get, in drawing order. Useful to check
    /// a layout without drawing it.
    let measure (region: Region) (width: int) (height: int option) : (string * int * int option) list =
        let rec go (r: Region) (w: int) (h: int option) =
            match r with
            | RegionLeaf(n, _, _)
            | RegionLeafIn(n, _, _) -> [ n, w, h ]
            | RegionRow(gap, _, cs) -> rowSlots w gap cs |> List.collect (fun (c, cw) -> go c cw h)
            | RegionColumn(gap, _, cs) -> columnSlots h gap cs |> List.collect (fun (c, ch) -> go c w ch)

        if width <= 0 then [] else go region width height

    /// The named regions with where they are and what size they get when drawn by `renderIn` in `width` columns
    /// and `height` lines, in drawing order: the top-left cell is zero-based from the layout's own top-left corner,
    /// and gaps are counted. Like `measure` but with positions, so a position (a mouse click) can be turned into
    /// the region it falls in. A region with no room is left out, as in `measure`. Pure.
    let place (region: Region) (width: int) (height: int) : (string * RegionBox) list =
        let rec go (r: Region) (col: int) (row: int) (w: int) (h: int) : (string * RegionBox) list =
            match r with
            | RegionLeaf(n, _, _)
            | RegionLeafIn(n, _, _) ->
                [ n, { Column = col; Row = row; Width = w; Height = h } ]
            | RegionRow(gap, _, cs) ->
                let mutable at = col
                [ for c, cw in rowSlots w gap cs do
                      yield! go c at row cw h
                      at <- at + cw + gap ]
            | RegionColumn(gap, _, cs) ->
                let mutable at = row
                [ for c, ch in columnSlots (Some h) gap cs do
                      let chv = Option.defaultValue 0 ch
                      yield! go c col at w chv
                      at <- at + chv + gap ]

        if width <= 0 || height <= 0 then [] else go region 0 0 width height
