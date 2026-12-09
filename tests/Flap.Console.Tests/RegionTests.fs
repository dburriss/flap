module Flap.Console.Tests.RegionTests

open Xunit
open Flap.Console

let private red = Paint.red
let private split (s: string) = s.Split('\n') |> List.ofArray
let private plain (s: string) = Width.stripAnsi s

let private fits (w: int) (s: string) =
    for l in split s do
        Assert.True(Width.display l <= w, sprintf "line '%s' is wider than %d" l w)

let private text (s: string) = fun (_: int) -> s
let private fill (c: string) = fun (w: int) -> String.replicate w c
let private widths (r: Region) (w: int) = Region.measure r w None |> List.map (fun (_, w, _) -> w)

[<Fact>]
let ``fixed and fill share a row`` () =
    let r = Region.row 1 [ Region.leaf "side" (RegionSize.Fixed 20) (fill "s"); Region.leaf "main" RegionSize.Fill (fill "m") ]
    Assert.Equal<int list>([ 20; 59 ], widths r 80)
    Assert.Equal(String.replicate 20 "s" + " " + String.replicate 59 "m", Region.render r 80)

[<Fact>]
let ``ratios share what is left`` () =
    let leaf n s = Region.leaf n s (fill "x")
    let r = Region.row 2 [ leaf "a" (RegionSize.Ratio 1); leaf "b" (RegionSize.Ratio 3); leaf "c" (RegionSize.Fixed 10) ]
    // 60 - 2*2 gaps - 10 fixed = 46 shared 1:3 = 11.5 + 34.5
    Assert.Equal<int list>([ 12; 34; 10 ], widths r 60)
    Assert.Equal<int list>([ 8; 24; 10 ], widths r 46)

[<Fact>]
let ``fill is ratio 1`` () =
    let leaf n s = Region.leaf n s (fill "x")
    let a = Region.row 0 [ leaf "a" RegionSize.Fill; leaf "b" (RegionSize.Ratio 2) ]
    let b = Region.row 0 [ leaf "a" (RegionSize.Ratio 1); leaf "b" (RegionSize.Ratio 2) ]
    Assert.Equal<int list>(widths b 100, widths a 100)
    Assert.Equal<int list>([ 33; 67 ], widths a 100)

[<Fact>]
let ``ratios that do not divide evenly never lose or add a column`` () =
    let leaf n s = Region.leaf n s (fill "x")
    for total in 0 .. 120 do
        for gap in [ 0; 1; 3 ] do
            let rs = [ leaf "a" (RegionSize.Ratio 1); leaf "b" (RegionSize.Ratio 1); leaf "c" (RegionSize.Ratio 1); leaf "d" (RegionSize.Ratio 5) ]
            let ws = widths (Region.row gap rs) total
            if not ws.IsEmpty then
                Assert.Equal(total, List.sum ws + gap * (ws.Length - 1))
            // equal weights: the shares differ by at most one and the extra columns go to the earliest
            let three = widths (Region.row 0 [ leaf "a" RegionSize.Fill; leaf "b" RegionSize.Fill; leaf "c" RegionSize.Fill ]) total
            if total > 0 then Assert.Equal(total, List.sum three)
            Assert.Equal<int list>(List.sortDescending three, three)
            if three.Length = 3 then Assert.True(List.max three - List.min three <= 1)

[<Fact>]
let ``ten columns in three equal parts`` () =
    let leaf n = Region.leaf n RegionSize.Fill (fill "x")
    Assert.Equal<int list>([ 4; 3; 3 ], widths (Region.row 0 [ leaf "a"; leaf "b"; leaf "c" ]) 10)
    Assert.Equal<int list>([ 3; 3; 3 ], widths (Region.row 0 [ leaf "a"; leaf "b"; leaf "c" ]) 9)

[<Fact>]
let ``fixed regions larger than the width are cut to it`` () =
    let leaf n s = Region.leaf n s (fill "x")
    let r = Region.row 1 [ leaf "a" (RegionSize.Fixed 30); leaf "b" (RegionSize.Fixed 30); leaf "c" RegionSize.Fill ]
    Assert.Equal<int list>([ 30; 9 ], widths r 40)
    fits 40 (Region.render r 40)
    Assert.Equal<int list>([ 10 ], widths (Region.row 0 [ leaf "a" (RegionSize.Fixed 30) ]) 10)

[<Fact>]
let ``no room gives no regions`` () =
    let leaf n s = Region.leaf n s (fill "x")
    let r = Region.row 5 [ leaf "a" RegionSize.Fill; leaf "b" RegionSize.Fill ]
    Assert.Equal<int list>([], widths r 4)
    Assert.Equal("", Region.render r 4)
    Assert.Equal("", Region.render r 0)
    Assert.Equal("", Region.render r -3)
    Assert.Equal("", Region.render (Region.row 1 []) 20)
    Assert.Equal("", Region.render (Region.column 1 []) 20)
    // a zero ratio or zero fixed gets nothing
    // a region of nothing costs no gap
    Assert.Equal<int list>([ 10 ], widths (Region.row 1 [ leaf "a" (RegionSize.Ratio 0); leaf "b" RegionSize.Fill ]) 10)
    Assert.Equal<int list>([ 10 ], widths (Region.row 1 [ leaf "a" (RegionSize.Fixed 0); leaf "b" RegionSize.Fill ]) 10)

[<Fact>]
let ``only fixed regions leave the rest empty`` () =
    let leaf n s = Region.leaf n s (fill "x")
    let r = Region.row 1 [ leaf "a" (RegionSize.Fixed 3); leaf "b" (RegionSize.Fixed 4) ]
    Assert.Equal("xxx xxxx", Region.render r 40)

[<Fact>]
let ``a header, sidebar, main and footer`` () =
    let header w = Panel.create "Flap dashboard" |> Panel.expand |> Panel.border Border.rounded |> fun p -> Panel.render p w
    let box title body w = Panel.create body |> Panel.title title |> Panel.expand |> fun p -> Panel.render p w
    let r =
        Region.column 0 [
            Region.leaf "header" (RegionSize.Fixed 3) header
            Region.row 1 [
                Region.leaf "side" (RegionSize.Fixed 14) (box "Menu" "Overview\nBuilds\nTests")
                Region.leaf "main" RegionSize.Fill (box "Main" "Build 42 passed\n3 warnings\nDeployed to staging") ]
            Region.leaf "footer" (RegionSize.Fixed 1) (text "v1.4.0  ·  last run 12:04") ]
    let expected =
        [ "╭──────────────────────────────────────────╮"
          "│ Flap dashboard                           │"
          "╰──────────────────────────────────────────╯"
          "┌─ Menu ─────┐ ┌─ Main ────────────────────┐"
          "│ Overview   │ │ Build 42 passed           │"
          "│ Builds     │ │ 3 warnings                │"
          "│ Tests      │ │ Deployed to staging       │"
          "└────────────┘ └───────────────────────────┘"
          "v1.4.0  ·  last run 12:04" ]
        |> String.concat "\n"
    Assert.Equal(expected, Region.render r 44)
    Assert.Equal<(string * int * int option) list>(
        [ "header", 44, Some 3; "side", 14, None; "main", 29, None; "footer", 44, Some 1 ],
        Region.measure r 44 None)

[<Fact>]
let ``a height is shared by the regions that are not fixed`` () =
    let l n s = Region.leaf n s (fun w -> String.replicate w "x")
    let r = Region.column 0 [ l "top" (RegionSize.Fixed 2); l "mid" (RegionSize.Ratio 1); l "low" (RegionSize.Ratio 2); l "end" (RegionSize.Fixed 1) ]
    // 10 - 3 fixed = 7 shared 1:2 = 2.33 and 4.67
    Assert.Equal<(string * int * int option) list>(
        [ "top", 5, Some 2; "mid", 5, Some 2; "low", 5, Some 5; "end", 5, Some 1 ],
        Region.measure r 5 (Some 10))
    let drawn = Region.renderIn r 5 10 |> split
    Assert.Equal(10, drawn.Length)
    // every region fills its lines, a taller block is cut, a shorter one padded with empty lines
    let cut = Region.renderIn (Region.column 0 [ Region.leaf "a" RegionSize.Fill (text "1\n2\n3\n4"); Region.leaf "b" RegionSize.Fill (text "z") ]) 5 4 |> split
    Assert.Equal<string list>([ "1"; "2"; "z"; "" ], cut)

[<Fact>]
let ``heights add up whatever the height`` () =
    let l n s = Region.leaf n s (text "x")
    for h in 0 .. 60 do
        let r = Region.column 1 [ l "a" RegionSize.Fill; l "b" (RegionSize.Ratio 2); l "c" (RegionSize.Ratio 3) ]
        let hs = Region.measure r 5 (Some h) |> List.map (fun (_, _, h) -> h.Value)
        if not hs.IsEmpty then Assert.Equal(h, List.sum hs + (hs.Length - 1))

[<Fact>]
let ``regions nest in regions`` () =
    let l n s = Region.leaf n s (fill "x")
    let r =
        Region.row 1 [
            l "left" (RegionSize.Fixed 10)
            Region.column 1 [ l "top" RegionSize.Fill; Region.row 0 [ l "a" RegionSize.Fill; l "b" RegionSize.Fill ] |> Region.sized (RegionSize.Fixed 2) ]
            |> Region.sized (RegionSize.Ratio 2)
            l "right" (RegionSize.Ratio 1) ]
    // 40 - 2 gaps - 10 = 28 shared 2:1 = 18.67 + 9.33 -> 19 and 9 (the larger remainder gets the column)
    // the column's 9 lines: top and the 2-line row share 9 - 1 gap - 2 = 6
    Assert.Equal<(string * int * int option) list>(
        [ "left", 10, Some 9; "top", 19, Some 6; "a", 10, Some 2; "b", 9, Some 2; "right", 9, Some 9 ],
        Region.measure r 40 (Some 9))
    fits 40 (Region.renderIn r 40 9)
    Assert.Equal(9, (Region.renderIn r 40 9 |> split).Length)

[<Fact>]
let ``nested to any depth`` () =
    let l n s = Region.leaf n s (fill "x")
    let rec deep n =
        if n = 0 then l "core" RegionSize.Fill
        else Region.row 1 [ l (sprintf "l%d" n) (RegionSize.Fixed 3); Region.column 0 [ deep (n - 1) ] ]
    let r = deep 12
    let ws = widths r 200
    Assert.Equal(13, ws.Length)
    // each level takes 3 columns and a gap; the core gets the rest
    Assert.Equal(200, List.sum ws + 12)
    Assert.Equal(200 - 12 * 4, List.last ws)
    fits 200 (Region.render r 200)
    // too narrow for every level: the levels that do not fit are left out
    fits 30 (Region.render r 30)

[<Fact>]
let ``a renderer wider than its region is wrapped`` () =
    let r = Region.row 1 [ Region.leaf "a" (RegionSize.Fixed 10) (text "this text is far too wide for it"); Region.leaf "b" RegionSize.Fill (text "ok") ]
    let out = Region.render r 30
    fits 30 out
    Assert.Equal("this text  ok\nis far too\nwide for\nit", out)

[<Fact>]
let ``renderers get the width of their region`` () =
    let mutable seen = []
    let spy name = Region.leaf name RegionSize.Fill (fun w -> seen <- (name, w) :: seen; "x")
    Region.render (Region.row 2 [ spy "a"; spy "b"; spy "c" ]) 20 |> ignore
    Assert.Equal<(string * int) list>([ "c", 5; "b", 5; "a", 6 ], seen)

[<Fact>]
let ``a panel, a tree and a table drawn for their regions`` () =
    let t = Table.empty |> Table.column "Name" |> Table.column "Qty" |> Table.row [ "alpha"; "3" ] |> Table.row [ "beta"; "12" ]
    let tree = Tree.node "Flap" [ Tree.node "Console" [ Tree.leaf "Width" ]; Tree.leaf "Json" ]
    let r =
        Region.row 2 [
            Region.leaf "tree" (RegionSize.Ratio 1) (fun w -> Panel.contentWith (fun i -> Tree.render tree i) |> Panel.title "Tree" |> Panel.expand |> fun p -> Panel.render p w)
            Region.leaf "table" (RegionSize.Ratio 1) (fun w -> Panel.contentWith (fun i -> Table.render t i) |> Panel.title "Stock" |> Panel.expand |> Panel.border Border.rounded |> fun p -> Panel.render p w) ]
    let out = Region.render r 50
    fits 50 out
    Assert.Contains("├── Console", out)
    Assert.Contains("│ alpha", out)
    Assert.Contains("╭─ Stock", out)
    // the same layout narrower still fits
    for w in 12 .. 49 do fits w (Region.render r w)

[<Fact>]
let ``wide characters and emoji stay aligned`` () =
    let r = Region.row 1 [ Region.leaf "a" (RegionSize.Fixed 6) (text "日本語\n🙂🙂"); Region.leaf "b" RegionSize.Fill (text "x\ny") ]
    Assert.Equal("日本語 x\n🙂🙂   y", Region.render r 20)

[<Fact>]
let ``styled content keeps its colour and the layout`` () =
    let r = Region.row 1 [ Region.leaf "a" (RegionSize.Fixed 5) (text (red "ab\ncd")); Region.leaf "b" RegionSize.Fill (text (red "xyz")) ]
    let out = Region.render r 20
    Assert.Contains("\u001b[", out)
    Assert.Equal("ab    xyz\ncd", plain out)

[<Fact>]
let ``colour on and off give the same layout`` () =
    let panel level w =
        Panel.create "body\nlines" |> Panel.title "T" |> Panel.expand |> fun p -> Panel.renderThemed Theme.winter level p w
    let build level =
        Region.column 0 [ Region.leaf "h" (RegionSize.Fixed 4) (panel level); Region.row 1 [ Region.leaf "a" (RegionSize.Fixed 10) (panel level); Region.leaf "b" RegionSize.Fill (panel level) ] ]
        |> fun r -> Region.render r 40
    let off = build NoColour
    Assert.DoesNotContain("\u001b[", off)
    for level in [ Colour16; Colour256; TrueColour ] do
        let on = build level
        Assert.Contains("\u001b[", on)
        Assert.Equal(off, plain on)

[<Fact>]
let ``ASCII panels in regions are ASCII`` () =
    let p w = Panel.create "hi" |> Panel.ascii |> Panel.expand |> fun p -> Panel.render p w
    let out = Region.render (Region.row 1 [ Region.leaf "a" RegionSize.Fill p; Region.leaf "b" RegionSize.Fill p ]) 21
    Assert.True(out |> Seq.forall (fun c -> int c < 128))
    fits 21 out

[<Fact>]
let ``a region of nothing`` () =
    let r = Region.row 1 [ Region.leaf "a" (RegionSize.Fixed 3) (text ""); Region.leaf "b" RegionSize.Fill (text "") ]
    Assert.Equal("", Region.render r 20)
    Assert.Equal(3, (Region.renderIn (Region.column 0 [ Region.leaf "a" RegionSize.Fill (text "") ]) 5 3 |> split).Length)

[<Fact>]
let ``no trailing spaces`` () =
    let r = Region.row 2 [ Region.leaf "a" (RegionSize.Fixed 8) (text "ab\ncd"); Region.leaf "b" RegionSize.Fill (text "x") ]
    Assert.True(Region.render r 30 |> split |> List.forall (fun l -> l = l.TrimEnd(' ')))

// ---- Height-aware leaves (`Region.leafIn`) ----

// A leaf that records the (width, height) it is drawn with.
let private spy (seen: ResizeArray<string * int * int>) (name: string) (size: RegionSize) =
    Region.leafIn name size (fun w h ->
        seen.Add((name, w, h))
        "x")

let private told (seen: ResizeArray<string * int * int>) = seen |> List.ofSeq

let private measured (r: Region) (w: int) (h: int) =
    Region.measure r w (Some h) |> List.map (fun (n, w, h) -> n, w, Option.get h)

[<Fact>]
let ``a leafIn in a column gets the width and height measure reports, with Fixed, Ratio and Fill`` () =
    let seen = ResizeArray()
    let r =
        Region.column 1 [ spy seen "a" (RegionSize.Fixed 3); spy seen "b" (RegionSize.Ratio 1); spy seen "c" (RegionSize.Ratio 2); spy seen "d" RegionSize.Fill ]
    Region.renderIn r 20 24 |> ignore
    Assert.Equal<(string * int * int) list>(measured r 20 24, told seen)
    Assert.Equal<(string * int * int) list>([ "a", 20, 3; "b", 20, 5; "c", 20, 9; "d", 20, 4 ] |> List.sortBy (fun (n, _, _) -> n), told seen |> List.sortBy (fun (n, _, _) -> n))

[<Fact>]
let ``a leafIn in a row gets the row's height`` () =
    let seen = ResizeArray()
    let r = Region.row 1 [ spy seen "a" (RegionSize.Fixed 10); spy seen "b" RegionSize.Fill ]
    Region.renderIn r 31 7 |> ignore
    Assert.Equal<(string * int * int) list>([ "a", 10, 7; "b", 20, 7 ], told seen)
    Assert.Equal<(string * int * int) list>(measured r 31 7, told seen)

[<Fact>]
let ``a leafIn nested in a row in a column gets the row's slot`` () =
    let seen = ResizeArray()
    let inner = Region.row 0 [ spy seen "l" (RegionSize.Fixed 4); spy seen "r" RegionSize.Fill ]
    let r = Region.column 0 [ Region.leaf "top" (RegionSize.Fixed 2) (fun _ -> "t"); inner |> Region.sized (RegionSize.Ratio 1); Region.leaf "bot" (RegionSize.Fixed 1) (fun _ -> "b") ]
    Region.renderIn r 10 10 |> ignore
    Assert.Equal<(string * int * int) list>([ "l", 4, 7; "r", 6, 7 ], told seen)
    Assert.Equal<(string * int * int) list>([ "top", 10, 2; "l", 4, 7; "r", 6, 7; "bot", 10, 1 ], measured r 10 10)

[<Fact>]
let ``a leafIn with no height is told unboundedHeight, and measure reports None`` () =
    let seen = ResizeArray()
    let r = Region.column 0 [ spy seen "fixed" (RegionSize.Fixed 2); spy seen "fill" RegionSize.Fill ]
    Region.render r 10 |> ignore
    Assert.Equal<(string * int * int) list>([ "fixed", 10, 2; "fill", 10, Region.unboundedHeight ], told seen)
    Assert.Equal<(string * int * int option) list>([ "fixed", 10, Some 2; "fill", 10, None ], Region.measure r 10 None)
    // arithmetic on the unbounded height does not overflow
    let list = Region.leafIn "l" RegionSize.Fill (fun _ h -> [ 1..5 ] |> List.truncate (max 1 (h - 2)) |> List.map string |> String.concat "\n")
    Assert.Equal("1\n2\n3\n4\n5", Region.render list 10)

[<Fact>]
let ``a leafIn that draws more lines than it has is cut`` () =
    let r = Region.column 0 [ Region.leafIn "a" (RegionSize.Fixed 2) (fun _ _ -> "1\n2\n3\n4"); Region.leaf "b" RegionSize.Fill (fun _ -> "z") ]
    Assert.Equal("1\n2\nz", Region.renderIn r 5 3)

[<Fact>]
let ``leaf behaves the same as a leafIn that ignores the height`` () =
    let build mk =
        Region.column 1 [ mk "a" (RegionSize.Fixed 2); mk "b" RegionSize.Fill; Region.row 1 [ mk "c" RegionSize.Fill; mk "d" (RegionSize.Ratio 2) ] ]
    let old = build (fun n s -> Region.leaf n s (fun w -> String.replicate w n))
    let nu = build (fun n s -> Region.leafIn n s (fun w _ -> String.replicate w n))
    for (w, h) in [ 20, 12; 7, 3; 1, 1 ] do
        Assert.Equal(Region.renderIn old w h, Region.renderIn nu w h)
    Assert.Equal(Region.render old 20, Region.render nu 20)

[<Fact>]
let ``sized changes the size of a leafIn`` () =
    let seen = ResizeArray()
    let r = Region.column 0 [ spy seen "a" RegionSize.Fill |> Region.sized (RegionSize.Fixed 2); spy seen "b" RegionSize.Fill ]
    Region.renderIn r 5 6 |> ignore
    Assert.Equal<(string * int * int) list>([ "a", 5, 2; "b", 5, 4 ], told seen)

[<Fact>]
let ``a Viewport-driven list leaf shows the cursor row when its height changes`` () =
    let items = [ 0..29 ] |> List.map (fun i -> "item" + string i)
    let list cursor =
        Region.leafIn "list" RegionSize.Fill (fun w h ->
            let start = Viewport.windowStart items.Length h cursor
            items |> List.skip start |> List.truncate h |> List.mapi (fun i t -> (if start + i = cursor then "> " else "  ") + t) |> String.concat "\n")
    for h in [ 3; 5; 10; 40 ] do
        for cursor in [ 0; 12; 29 ] do
            let lines = Region.renderIn (Region.column 0 [ list cursor; Region.leaf "f" (RegionSize.Fixed 1) (fun _ -> "foot") ]) 20 (h + 1) |> fun s -> s.Split('\n')
            Assert.Equal(h + 1, lines.Length)
            Assert.Equal(1, lines |> Array.filter (fun l -> l = "> item" + string cursor) |> Array.length)
            Assert.Equal("foot", lines[h])

let private box c r w h : RegionBox = { Column = c; Row = r; Width = w; Height = h }

[<Fact>]
let ``place gives each leaf its cell, counting gaps`` () =
    let leaf n s = Region.leaf n s (fill "x")
    let r =
        Region.column 1 [ leaf "head" (RegionSize.Fixed 2)
                          Region.row 2 [ leaf "side" (RegionSize.Fixed 10); leaf "main" RegionSize.Fill ]
                          leaf "foot" (RegionSize.Fixed 1) ]
    let placed = Region.place r 40 20 |> Map.ofList
    Assert.Equal(box 0 0 40 2, placed.["head"])
    Assert.Equal(box 0 3 10 15, placed.["side"])
    Assert.Equal(box 12 3 28 15, placed.["main"])
    Assert.Equal(box 0 19 40 1, placed.["foot"]) // 2 + gap 1 + 15 + gap 1

[<Fact>]
let ``place nests rows in columns in rows`` () =
    let leaf n s = Region.leafIn n s (fun _ _ -> "x")
    let r =
        Region.row 0 [ leaf "a" (RegionSize.Fixed 5)
                       Region.column 0 [ leaf "b" (RegionSize.Fixed 3); Region.row 1 [ leaf "c" RegionSize.Fill; leaf "d" RegionSize.Fill ] ] ]
    let placed = Region.place r 25 10 |> Map.ofList
    Assert.Equal(box 0 0 5 10, placed.["a"])
    Assert.Equal(box 5 0 20 3, placed.["b"])
    Assert.Equal(box 5 3 10 7, placed.["c"])
    Assert.Equal(box 16 3 9 7, placed.["d"])

[<Fact>]
let ``place leaves out regions with no room and agrees with measure`` () =
    let leaf n s = Region.leaf n s (fill "x")
    let r = Region.column 0 [ leaf "a" (RegionSize.Fixed 4); leaf "b" (RegionSize.Fixed 4); leaf "c" RegionSize.Fill ]
    let placed = Region.place r 10 6
    Assert.Equal<string list>([ "a"; "b" ], placed |> List.map fst)
    let measured = Region.measure r 10 (Some 6) |> List.map (fun (n, w, h) -> n, w, h.Value)
    Assert.Equal<(string * int * int) list>(measured, placed |> List.map (fun (n, b) -> n, b.Width, b.Height))
    Assert.Empty(Region.place r 0 6)
    Assert.Empty(Region.place r 10 0)

