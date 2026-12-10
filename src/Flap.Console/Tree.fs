namespace Flap.Console

open System.Collections.Generic

/// A node of a tree: a label (which may be several lines, may carry ANSI styling) and its children.
type Tree =
    { NodeLabel: string
      NodeChildren: Tree list
      /// The children are not shown. With `TreeOptions.ShowMarks` the node is drawn as `▸ label (3 hidden)`.
      NodeCollapsed: bool }

/// The glyphs that draw a tree, as data. Each guide is meant to be the same width (four columns for the
/// presets), so that labels line up.
type TreeGuides =
    { /// Before a node that has a sibling after it: `├── `.
      GuideBranch: string
      /// Before the last child: `└── `.
      GuideLast: string
      /// Under a node that has a sibling after it, continuing its line: `│   `.
      GuideVertical: string
      /// Under the last child: four spaces.
      GuideBlank: string
      /// Before the label of an expanded node that has children (with `ShowMarks`): `▾ `.
      MarkExpanded: string
      /// Before the label of a collapsed node (with `ShowMarks`): `▸ `.
      MarkCollapsed: string }

/// How a tree is drawn.
type TreeOptions =
    { GuideSet: TreeGuides
      /// Show `▾` / `▸` before nodes that have children, and `(n hidden)` after collapsed ones. Leaves are
      /// indented to line up with them.
      ShowMarks: bool }

/// How the parts of a tree are coloured by `Tree.renderStyled`. `None` leaves a part as it is.
type TreeStyle =
    { GuideLook: TableLook option
      MarkLook: TableLook option
      /// The look of a label line, from the node's depth (the root is 0) and its plain text.
      LabelLook: int -> string -> TableLook option }

module TreeGuides =

    let private make (b: string) (l: string) (v: string) : TreeGuides =
        { GuideBranch = b
          GuideLast = l
          GuideVertical = v
          GuideBlank = "    "
          MarkExpanded = "▾ "
          MarkCollapsed = "▸ " }

    /// `├── `, `└── `, `│   `.
    let unicode : TreeGuides = make "├── " "└── " "│   "
    /// Like `unicode` with a rounded last corner: `╰── `.
    let rounded : TreeGuides = make "├── " "╰── " "│   "
    /// `┣━━ `, `┗━━ `, `┃   `.
    let heavy : TreeGuides = make "┣━━ " "┗━━ " "┃   "
    /// `╠══ `, `╚══ `, `║   `.
    let double : TreeGuides = make "╠══ " "╚══ " "║   "
    /// Two columns per level: `├ `, `└ `, `│ `.
    let compact : TreeGuides =
        { make "├ " "└ " "│ " with GuideBlank = "  " }
    /// `|-- `, `\-- `, `|   ` and `v` / `>` marks: safe in logs and on any terminal.
    let ascii : TreeGuides =
        { make "|-- " "\\-- " "|   " with MarkExpanded = "v "; MarkCollapsed = "> " }

    let private asciiChar (c: char) : char =
        if "─━═╴╶╸╺╌╍┄┅┈┉".IndexOf c >= 0 then '-'
        elif "│┃║╎╏┆┇┊┋├┝┞┟┠┡┢┣┤┥┦┧┨┩┪┫╞╟╠╡╢╣┌┬┐┴┼".IndexOf c >= 0 then '|'
        elif "└┗╚╰╘╙┕┖".IndexOf c >= 0 then '\\'
        elif c = '▾' || c = '▼' || c = '⌄' then 'v'
        elif c = '▸' || c = '▶' || c = '►' then '>'
        elif int c > 127 then '?'
        else c

    /// The same guides in ASCII only, whatever they were.
    let toAscii (g: TreeGuides) : TreeGuides =
        let f (s: string) = String.map asciiChar s

        { GuideBranch = f g.GuideBranch
          GuideLast = f g.GuideLast
          GuideVertical = f g.GuideVertical
          GuideBlank = f g.GuideBlank
          MarkExpanded = f g.MarkExpanded
          MarkCollapsed = f g.MarkCollapsed }

module TreeOptions =

    /// Unicode guides, no marks.
    let defaults : TreeOptions = { GuideSet = TreeGuides.unicode; ShowMarks = false }
    let guides (g: TreeGuides) (o: TreeOptions) : TreeOptions = { o with GuideSet = g }
    /// Draw with ASCII guides only.
    let ascii (o: TreeOptions) : TreeOptions = { o with GuideSet = TreeGuides.toAscii o.GuideSet }
    /// Draw with a glyph set: `ascii` for `GlyphSet.Ascii`, unchanged for `GlyphSet.Unicode`. Pass `term.Glyphs`.
    let forGlyphs (glyphs: GlyphSet) (o: TreeOptions) : TreeOptions =
        match glyphs with
        | GlyphSet.Unicode -> o
        | GlyphSet.Ascii -> ascii o
    /// Show expanded / collapsed marks and `(n hidden)` hints.
    let marks (on: bool) (o: TreeOptions) : TreeOptions = { o with ShowMarks = on }

module TreeStyle =

    let empty : TreeStyle =
        { GuideLook = None; MarkLook = None; LabelLook = fun _ _ -> None }

    /// Guides in the theme's `Muted`, marks in `Accent`, the root label in `Header`.
    let themed : TreeStyle =
        { GuideLook = Some(TableLook.Themed ThemeElement.Muted)
          MarkLook = Some(TableLook.Themed ThemeElement.Accent)
          LabelLook = fun depth _ -> if depth = 0 then Some(TableLook.Themed ThemeElement.Header) else None }

    let guide (l: TableLook) (s: TreeStyle) : TreeStyle = { s with GuideLook = Some l }
    let mark (l: TableLook) (s: TreeStyle) : TreeStyle = { s with MarkLook = Some l }
    let label (f: int -> string -> TableLook option) (s: TreeStyle) : TreeStyle = { s with LabelLook = f }

/// Trees for list and dependency output: guide characters, wrapped and multi-line labels that keep their
/// place, expanded / collapsed marks, and builders from a recursive structure or a flat list with a parent
/// function. Pure: data in, string out, the width passed in.
module Tree =

    /// A node with children.
    let node (label: string) (children: Tree list) : Tree =
        { NodeLabel = label; NodeChildren = children; NodeCollapsed = false }

    /// A node without children.
    let leaf (label: string) : Tree = node label []

    /// A node whose children are not shown (`TreeOptions.marks true` hints at them).
    let collapsed (label: string) (children: Tree list) : Tree =
        { NodeLabel = label; NodeChildren = children; NodeCollapsed = true }

    /// Build a tree from any recursive structure: `Tree.ofRecursive (fun d -> d.Name) (fun d -> d.Deps) root`.
    /// The structure must not contain cycles.
    let rec ofRecursive (label: 'a -> string) (children: 'a -> 'a list) (root: 'a) : Tree =
        node (label root) (children root |> List.map (ofRecursive label children))

    /// Build a forest from a flat list and a parent function: `Tree.ofFlat id parent label items`. Items keep
    /// their order. An item whose parent is `None`, or is not in the list, is a root. Items that form a cycle
    /// are shown once, starting at the first of them; an id used twice shows the first item only.
    let ofFlat (id: 'a -> 'k) (parent: 'a -> 'k option) (label: 'a -> string) (items: 'a list) : Tree list =
        let known = HashSet<'k>()
        for i in items do
            known.Add(id i) |> ignore

        let kids = Dictionary<'k, ResizeArray<'a>>()
        let roots = ResizeArray<'a>()

        for i in items do
            match parent i with
            | Some p when known.Contains p ->
                if not (kids.ContainsKey p) then
                    kids.[p] <- ResizeArray<'a>()

                kids.[p].Add i
            | _ -> roots.Add i

        let seen = HashSet<'k>()

        let rec build (x: 'a) : Tree =
            seen.Add(id x) |> ignore

            let below =
                match kids.TryGetValue(id x) with
                | true, cs ->
                    [ for c in cs do
                          if not (seen.Contains(id c)) then
                              yield build c ]
                | _ -> []

            node (label x) below

        // anything not reached from a root sits in a cycle: it starts a tree of its own, at the first of them
        [ for r in roots do
              if not (seen.Contains(id r)) then
                  yield build r
          for i in items do
              if not (seen.Contains(id i)) then
                  yield build i ]

    /// A tree with one root labelled `label` and `children` below it, to draw a forest as one tree.
    let withRoot (label: string) (forest: Tree list) : Tree = node label forest

    let rec private count (t: Tree) : int = 1 + (t.NodeChildren |> List.sumBy count)

    /// The number of nodes.
    let size (t: Tree) : int = count t

    let private renderOne
        (paintGuide: string -> string)
        (paintMark: string -> string)
        (paintLabel: int -> string -> string)
        (o: TreeOptions)
        (root: Tree)
        (width: int)
        : string list =
        let g = o.GuideSet
        let markWidth = if o.ShowMarks then max (Width.display g.MarkExpanded) (Width.display g.MarkCollapsed) else 0
        let out = ResizeArray<string>()

        // A guide is painted without its trailing spaces.
        let guide (s: string) =
            let t = s.TrimEnd(' ')
            paintGuide t + s.Substring(t.Length)

        let rec go (n: Tree) (depth: int) (first: string) (rest: string) : unit =
            let hasKids = not n.NodeChildren.IsEmpty
            let mark =
                if not o.ShowMarks then ""
                elif not hasKids then String.replicate markWidth " "
                else
                    let m = if n.NodeCollapsed then g.MarkCollapsed else g.MarkExpanded
                    paintMark m + String.replicate (markWidth - Width.display m) " "

            let hint =
                if o.ShowMarks && n.NodeCollapsed && hasKids then
                    " (" + string n.NodeChildren.Length + " hidden)"
                else
                    ""

            let avail = max 1 (width - Width.display first - markWidth)
            let text = n.NodeLabel + hint
            // each line of the label wraps on its own and hangs under its own indentation
            let ls =
                Block.lines text
                |> List.collect (fun line ->
                    let indent = String.replicate (line.Length - line.TrimStart(' ').Length) " "
                    match Width.wrapIndented "" indent avail line with
                    | [] -> [ "" ]
                    | l -> l)
            let pad = String.replicate markWidth " "

            ls
            |> List.iteri (fun i l ->
                let painted = paintLabel depth l
                if i = 0 then out.Add(first + mark + painted) else out.Add(rest + pad + painted))

            if not n.NodeCollapsed then
                let last = n.NodeChildren.Length - 1

                n.NodeChildren
                |> List.iteri (fun i c ->
                    let isLast = i = last
                    let branch = if isLast then g.GuideLast else g.GuideBranch
                    let cont = if isLast then g.GuideBlank else g.GuideVertical
                    go c (depth + 1) (rest + guide branch) (rest + guide cont))

        go root 0 "" ""
        List.ofSeq out

    let private renderCore
        (paintGuide: string -> string)
        (paintMark: string -> string)
        (paintLabel: int -> string -> string)
        (o: TreeOptions)
        (trees: Tree list)
        (width: int)
        : string =
        trees
        |> List.collect (fun t -> renderOne paintGuide paintMark paintLabel o t width)
        |> String.concat "\n"

    /// Draw the tree in `width` columns with `TreeOptions.defaults`: unicode guides, no marks. Labels are
    /// word-wrapped to what is left after the guides; continuation lines of a label stay under it.
    let render (t: Tree) (width: int) : string =
        renderCore id id (fun _ s -> s) TreeOptions.defaults [ t ] width

    /// `render` with options.
    let renderWith (o: TreeOptions) (t: Tree) (width: int) : string =
        renderCore id id (fun _ s -> s) o [ t ] width

    /// Several roots, one after the other, without a joining root (from `ofFlat`).
    let renderAll (o: TreeOptions) (trees: Tree list) (width: int) : string =
        renderCore id id (fun _ s -> s) o trees width

    /// Like `renderAll`, with guides, marks and labels styled by `style` for a terminal at `level` (themes are
    /// converted to it). At `NoColour` the result equals the plain one and widths never change.
    let renderStyled (style: TreeStyle) (theme: Theme) (level: ColourLevel) (o: TreeOptions) (trees: Tree list) (width: int) : string =
        let paintLabel depth (s: string) =
            Looks.paint theme level (style.LabelLook depth (Width.stripAnsi s)) s

        renderCore
            (Looks.paint theme level style.GuideLook)
            (Looks.paint theme level style.MarkLook)
            paintLabel
            o
            trees
            width

    /// `renderStyled TreeStyle.themed`.
    let renderThemed (theme: Theme) (level: ColourLevel) (o: TreeOptions) (trees: Tree list) (width: int) : string =
        renderStyled TreeStyle.themed theme level o trees width
