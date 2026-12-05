module Flap.Console.Tests.GridTests

open Xunit
open Flap.Console

let private red = Paint.red
let private split (s: string) = s.Split('\n') |> List.ofArray
let private plain (s: string) = Width.stripAnsi s
let private o = GridOptions.defaults
let private panel title body w = Panel.create body |> Panel.title title |> Panel.expand |> fun p -> Panel.render p w

let private fits (w: int) (s: string) =
    for l in split s do
        Assert.True(Width.display l <= w, sprintf "line '%s' is wider than %d" l w)

[<Fact>]
let ``columns are chosen from the width`` () =
    Assert.Equal("a   bb\nccc dd\ne", Block.grid o [ "a"; "bb"; "ccc"; "dd"; "e" ] 9)
    // widest 3 + gap 1: width 3 holds one column, 7 holds two, 11 three
    Assert.Equal(5, (Block.grid o [ "a"; "bb"; "ccc"; "dd"; "e" ] 3 |> split).Length)
    Assert.Equal(3, (Block.grid o [ "a"; "bb"; "ccc"; "dd"; "e" ] 7 |> split).Length)
    Assert.Equal(2, (Block.grid o [ "a"; "bb"; "ccc"; "dd"; "e" ] 11 |> split).Length)

[<Fact>]
let ``no more columns than there are blocks`` () =
    // two blocks in 80 columns: two columns, not forty
    Assert.Equal("a  bb", Block.grid o [ "a"; "bb" ] 80)
    // with fill the columns share the width: the second starts after the first column and the gap
    Assert.Equal(3, (Block.grid (o |> GridOptions.fill) [ "a"; "bb" ] 5).IndexOf "bb")
    Assert.Equal(41, (Block.grid (o |> GridOptions.fill) [ "a"; "bb" ] 80).IndexOf "bb")

[<Fact>]
let ``maxColumns caps and columns fixes the count`` () =
    let items = [ "a"; "b"; "c"; "d"; "e"; "f" ]
    Assert.Equal("a b\nc d\ne f", Block.grid (o |> GridOptions.maxColumns 2) items 80)
    Assert.Equal("a b c\nd e f", Block.grid (o |> GridOptions.columns 3) items 80)
    // a fixed count that does not fit is reduced rather than overflowing: 5 columns hold three of one column each
    Assert.Equal("a b c\nd e f", Block.grid (o |> GridOptions.columns 9) items 5)
    // a cap above what fits changes nothing
    Assert.Equal("a b c\nd e f", Block.grid (o |> GridOptions.maxColumns 9) items 5)

[<Fact>]
let ``equal columns share the widest width, content columns their own`` () =
    let items = [ "a"; "bbbb"; "cc"; "dddddd"; "e" ]
    Assert.Equal("a      bbbb\ncc     dddddd\ne", Block.grid (o |> GridOptions.equal |> GridOptions.columns 2) items 80)
    Assert.Equal("a  bbbb\ncc dddddd\ne", Block.grid (o |> GridOptions.content |> GridOptions.columns 2) items 80)

[<Fact>]
let ``gap and row gap`` () =
    let r = Block.grid (o |> GridOptions.gap 3 |> GridOptions.rowGap 1 |> GridOptions.columns 2) [ "a"; "b"; "c" ] 80
    Assert.Equal("a   b\n\nc", r)
    Assert.Equal("ab\ncd", Block.grid (o |> GridOptions.gap 0 |> GridOptions.columns 2) [ "a"; "b"; "c"; "d" ] 80)

[<Fact>]
let ``fill uses the whole width, remainders go to the first columns`` () =
    let r = Block.grid (o |> GridOptions.fill |> GridOptions.columns 3) [ "[a]"; "[b]"; "[c]" ] 22 |> split
    // 22 - 2 gaps = 20 = 7 + 7 + 6
    let blocks = [ Block.padTo Left 7 "[a]"; Block.padTo Left 7 "[b]"; "[c]" ]
    Assert.Equal(String.concat " " blocks, r.[0])
    // columns always add up to the width, whatever it is: the third starts after the first two and the gaps
    for w in 9 .. 40 do
        let g = Block.grid (o |> GridOptions.fill |> GridOptions.columns 3) [ "x"; "x"; "x" ] w
        let widths = [ for i in 0..2 -> (w - 2) / 3 + (if i < (w - 2) % 3 then 1 else 0) ]
        Assert.Equal(widths.[0] + widths.[1] + 2, g.LastIndexOf 'x')

[<Fact>]
let ``content sizing with fill grows columns to the width`` () =
    let r = Block.grid (o |> GridOptions.content |> GridOptions.fill |> GridOptions.columns 2) [ "a"; "bb" ] 12 |> split
    Assert.Equal("a     bb", r.[0])

[<Fact>]
let ``cells of a row share a height`` () =
    let r = Block.grid (o |> GridOptions.columns 2) [ "a\nb\nc"; "x" ] 20
    Assert.Equal("a x\nb\nc", r)

[<Fact>]
let ``valign places short blocks`` () =
    Assert.Equal("a\nb x\nc", Block.grid (o |> GridOptions.columns 2 |> GridOptions.valign Middle) [ "a\nb\nc"; "x" ] 20)
    Assert.Equal("a\nb\nc x", Block.grid (o |> GridOptions.columns 2 |> GridOptions.valign Bottom) [ "a\nb\nc"; "x" ] 20)

[<Fact>]
let ``align places blocks in a wider column`` () =
    let r = Block.grid (o |> GridOptions.columns 2 |> GridOptions.align Right) [ "a"; "bbb"; "cc"; "d" ] 20
    Assert.Equal("  a bbb\n cc   d", r)
    Assert.Equal(" a  bbb\ncc   d", Block.grid (o |> GridOptions.columns 2 |> GridOptions.align Centre) [ "a"; "bbb"; "cc"; "d" ] 20)

[<Fact>]
let ``wide blocks are wrapped or cut to the column`` () =
    let items = [ "one two three four"; "x"; "z" ]
    let wrapped = Block.grid (o |> GridOptions.columns 2) items 12
    Assert.Equal("one   x\ntwo\nthree\nfour\nz", wrapped)
    let cut = Block.grid (o |> GridOptions.columns 2 |> GridOptions.noWrap) items 12
    Assert.Equal("one … x\nz", cut)
    fits 12 wrapped

[<Fact>]
let ``narrow widths never overflow`` () =
    let items = [ for i in 1..7 -> sprintf "item%d" i ]
    for w in 1 .. 30 do
        fits (max w 1) (Block.grid o items w) |> ignore
        fits (max w 1) (Block.grid (o |> GridOptions.columns 4) items w)
    // narrower than a single column: one column, wrapped hard
    let r = Block.grid o [ "abcdef"; "gh" ] 3 |> split
    Assert.True(r |> List.forall (fun l -> Width.display l <= 3))
    Assert.Contains("abc", r)
    // width zero or negative is treated as one column
    Assert.NotEmpty(Block.grid o [ "ab" ] 0)
    Assert.NotEmpty(Block.grid o [ "ab" ] -5)

[<Fact>]
let ``one column only stacks the blocks`` () =
    Assert.Equal("a\nbb\nccc", Block.grid (o |> GridOptions.columns 1) [ "a"; "bb"; "ccc" ] 80)
    Assert.Equal("a\n\nbb", Block.grid (o |> GridOptions.columns 1 |> GridOptions.rowGap 1) [ "a"; "bb" ] 80)

[<Fact>]
let ``more blocks than fit flow onto more rows`` () =
    let items = [ for i in 1..10 -> string (i % 10) ]
    let r = Block.grid (o |> GridOptions.columns 3) items 80 |> split
    Assert.Equal<string list>([ "1 2 3"; "4 5 6"; "7 8 9"; "0" ], r)

[<Fact>]
let ``an empty list is empty and empty blocks are kept`` () =
    Assert.Equal("", Block.grid o [] 40)
    Assert.Equal("a   c", Block.grid (o |> GridOptions.columns 3) [ "a"; ""; "c" ] 40)
    Assert.Equal("", Block.grid o [ "" ] 40)
    Assert.Equal("", Block.grid o [ ""; "" ] 40)

[<Fact>]
let ``wide characters and emoji line up`` () =
    let r = Block.grid (o |> GridOptions.columns 2) [ "日本語"; "x"; "🙂"; "y" ] 40
    Assert.Equal("日本語 x\n🙂     y", r)
    let ls = split r
    Assert.Equal(Width.display "日本語 x", Width.display ls.[0])
    fits 10 (Block.grid o [ "日本語日本語"; "🙂🙂🙂🙂" ] 10)

[<Fact>]
let ``styled blocks keep their width and colour`` () =
    let items = [ red "ab"; "c"; red "def"; "g" ]
    let r = Block.grid (o |> GridOptions.columns 2) items 40
    Assert.Contains("\u001b[", r)
    Assert.Equal("ab  c\ndef g", plain r)
    // a styled block that wraps keeps every line closed and fits
    let w = Block.grid (o |> GridOptions.columns 2) [ red "one two three four"; "x" ] 12
    Assert.Equal("one   x\ntwo\nthree\nfour", plain w)
    fits 12 (plain w)

[<Fact>]
let ``panels at every colour level give the same layout`` () =
    let cell level (t: string) =
        Panel.create "x" |> Panel.title t |> Panel.border Border.rounded |> Panel.expand
        |> fun p -> Panel.renderThemed Theme.winter level p 10

    let build level = Block.grid (o |> GridOptions.columns 3 |> GridOptions.fill) [ for t in [ "a"; "b"; "c"; "d" ] -> cell level t ] 32
    let off = build NoColour
    Assert.DoesNotContain("\u001b[", off)
    for level in [ Colour16; Colour256; TrueColour ] do
        let on = build level
        Assert.Contains("\u001b[", on)
        Assert.Equal(off, plain on)

[<Fact>]
let ``a grid of panels`` () =
    let ps = [ "api", "12 req/s"; "web", "40 req/s"; "db", "3 conns"; "cache", "98% hit"; "queue", "4 pending" ]
    let cells = ps |> List.map (fun (t, b) -> panel t b 13)
    let expected =
        [ "┌─ api ─────┐ ┌─ web ─────┐ ┌─ db ──────┐"
          "│ 12 req/s  │ │ 40 req/s  │ │ 3 conns   │"
          "└───────────┘ └───────────┘ └───────────┘"
          "┌─ cache ───┐ ┌─ queue ───┐"
          "│ 98% hit   │ │ 4 pending │"
          "└───────────┘ └───────────┘" ]
        |> String.concat "\n"
    Assert.Equal(expected, Block.grid (o |> GridOptions.fill) cells 41)

[<Fact>]
let ``ASCII panels in a grid are plain ASCII`` () =
    let cell t = Panel.create "ok" |> Panel.title t |> Panel.ascii |> Panel.expand |> fun p -> Panel.render p 9
    let r = Block.grid (o |> GridOptions.columns 2) [ cell "a"; cell "b"; cell "c" ] 30
    Assert.True(r |> Seq.forall (fun c -> int c < 128))
    Assert.Equal("+- a ---+ +- b ---+\n| ok    | | ok    |\n+-------+ +-------+\n+- c ---+\n| ok    |\n+-------+", r)

[<Fact>]
let ``a table and a tree in a grid`` () =
    let t = Table.empty |> Table.column "Name" |> Table.column "Qty" |> Table.row [ "alpha"; "3" ]
    let tree = Tree.node "root" [ Tree.leaf "a"; Tree.leaf "b" ]
    let r = Block.grid (o |> GridOptions.columns 2) [ Table.render t 20; Tree.render tree 20 ] 60
    Assert.Contains("alpha", r)
    Assert.Contains("├── a", r)
    fits 60 r

[<Fact>]
let ``no trailing spaces`` () =
    let r = Block.grid (o |> GridOptions.columns 3) [ "a"; "bb"; "c"; "d" ] 40
    Assert.True(split r |> List.forall (fun l -> l = l.TrimEnd(' ')))

// ---- spans ----

let private c3 = o |> GridOptions.columns 3

[<Fact>]
let ``a header spans every column`` () =
    let r = Block.gridCells c3 [ Block.fullRow "Services"; Block.cell "api"; Block.cell "web"; Block.cell "db"; Block.cell "log" ] 40
    Assert.Equal("Services\napi web db\nlog", r)

[<Fact>]
let ``span n covers n columns and the gaps between them`` () =
    // columns are 2 wide, so a span of 2 is 2 + 1 + 2 = 5 wide
    let r = Block.gridCells c3 [ Block.span 2 "hello"; Block.cell "xx"; Block.cell "aa"; Block.span 2 "bb"; Block.cell "yy" ] 40
    Assert.Equal("hello xx\naa bb\nyy", r)
    // a cell after the span on the same row sits at the right offset
    let r2 = Block.gridCells (o |> GridOptions.columns 4) [ Block.cell "aa"; Block.span 2 "bbbbb"; Block.cell "cc"; Block.cell "dd" ] 40
    Assert.Equal("aa bbbbb cc\ndd", r2)

[<Fact>]
let ``a span that does not fit the rest of the row starts a new row`` () =
    let r = Block.gridCells c3 [ Block.cell "a"; Block.cell "b"; Block.span 2 "cc"; Block.cell "d" ] 40
    // "cc" fills the two columns it spans: 1 + 1 + 1 = 3 wide
    Assert.Equal("a b\ncc  d", r)

[<Fact>]
let ``a span wider than the grid is cut to the columns`` () =
    let r = Block.gridCells (o |> GridOptions.columns 2) [ Block.span 9 "top"; Block.cell "a"; Block.cell "b" ] 40
    Assert.Equal("top\na b", r)
    let one = Block.gridCells (o |> GridOptions.columns 1) [ Block.span 3 "x"; Block.cell "y" ] 40
    Assert.Equal("x\ny", one)

[<Fact>]
let ``a spanning block is wrapped to the columns it covers`` () =
    // the columns are 2 wide, so the header covers 2 + 1 + 2 = 5 and is wrapped to it
    let cells = [ Block.span 2 "one two three four five"; Block.cell "ab"; Block.cell "cd" ]
    let r = Block.gridCells (o |> GridOptions.columns 2 |> GridOptions.content) cells 11
    fits 11 r
    Assert.Equal("one\ntwo\nthree\nfour\nfive\nab cd", r)

[<Fact>]
let ``spans never widen the columns`` () =
    let narrow = Block.gridCells c3 [ Block.cell "a"; Block.cell "b"; Block.cell "c" ] 80
    let withHeader = Block.gridCells c3 [ Block.fullRow "a very long header indeed"; Block.cell "a"; Block.cell "b"; Block.cell "c" ] 80
    Assert.EndsWith("\n" + narrow, withHeader)

[<Fact>]
let ``a full-width panel header over a grid of panels`` () =
    let header = Divider.titled "Services" |> Divider.titleAlign Centre |> fun d -> Divider.render d 29
    let cell t b = panel t b 9
    let cells =
        [ Block.fullRow header
          Block.cell (cell "api" "up"); Block.cell (cell "web" "up"); Block.cell (cell "db" "down"); Block.cell (cell "log" "ok") ]
    let expected =
        [ "═════════ Services ══════════"
          "┌─ api ─┐ ┌─ web ─┐ ┌─ db ──┐"
          "│ up    │ │ up    │ │ down  │"
          "└───────┘ └───────┘ └───────┘"
          "┌─ log ─┐"
          "│ ok    │"
          "└───────┘" ]
        |> String.concat "\n"
    let divider = Divider.titled "Services" |> Divider.titleAlign Centre |> Divider.border Border.double |> fun d -> Divider.render d 29
    let cells = Block.fullRow divider :: List.tail cells
    Assert.Equal(expected, Block.gridCells (c3 |> GridOptions.fill) cells 29)

[<Fact>]
let ``only spans and empty input`` () =
    Assert.Equal("", Block.gridCells o [] 40)
    Assert.Equal("ab\ncd", Block.gridCells o [ Block.fullRow "ab"; Block.fullRow "cd" ] 40)
    Assert.Equal("a", Block.gridCells o [ Block.span 0 "a" ] 40)
    Assert.Equal("", Block.gridCells o [ Block.fullRow "" ] 40)

[<Fact>]
let ``styled and wide spans`` () =
    let r = Block.gridCells (o |> GridOptions.columns 2) [ Block.fullRow (red "日本"); Block.cell "🙂"; Block.cell "x" ] 20
    Assert.Equal("日本\n🙂 x", plain r)
    Assert.Contains("\u001b[", r)

[<Fact>]
let ``spans in a narrow width fit`` () =
    for w in 1 .. 15 do
        fits w (Block.gridCells (o |> GridOptions.columns 3) [ Block.fullRow "header text"; Block.span 2 "abcd"; Block.cell "ef"; Block.cell "g" ] w)
