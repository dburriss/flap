/// Hit-testing: turning a screen position into the region it falls in and a position inside it, with `Region.place`
/// and `MouseEvent.within`, for nested rows and columns, gaps, and a resize.
module Flap.Tui.Tests.MouseHitTests

open Xunit
open Flap.Console
open Flap.Tui

let private at (column: int) (row: int) = MouseEvent.press MouseButton.Left column row

let private layout =
    let leaf name size = Region.leafIn name size (fun _ _ -> "")

    Region.column
        0
        [ leaf "tabs" (RegionSize.Fixed 1)
          Region.row 2 [ leaf "side" (RegionSize.Fixed 10); Region.column 1 [ leaf "top" (RegionSize.Fixed 3); leaf "main" RegionSize.Fill ] ]
          leaf "foot" (RegionSize.Fixed 1) ]

let private hit (width: int) (height: int) (column: int) (row: int) : (string * int * int) option =
    let boxes = Region.place layout width height

    boxes
    |> List.tryPick (fun (name, box) ->
        MouseEvent.within box (at column row) |> Option.map (fun m -> name, m.Column, m.Row))

[<Fact>]
let ``a position is the region it falls in, relative to that region`` () =
    Assert.Equal(Some("tabs", 0, 0), hit 40 12 0 0)
    Assert.Equal(Some("tabs", 39, 0), hit 40 12 39 0)
    Assert.Equal(Some("side", 0, 0), hit 40 12 0 1)
    Assert.Equal(Some("side", 9, 9), hit 40 12 9 10)
    // nested: the column starts at 10 + gap 2 = 12; "top" is 3 rows, then a gap of 1, then "main"
    Assert.Equal(Some("top", 0, 0), hit 40 12 12 1)
    Assert.Equal(Some("top", 27, 2), hit 40 12 39 3)
    Assert.Equal(Some("main", 0, 0), hit 40 12 12 5)
    Assert.Equal(Some("main", 5, 4), hit 40 12 17 9)
    Assert.Equal(Some("foot", 3, 0), hit 40 12 3 11)

[<Fact>]
let ``a gap or a position off the layout is no region`` () =
    Assert.Equal(None, hit 40 12 10 5) // the row's gap
    Assert.Equal(None, hit 40 12 11 5)
    Assert.Equal(None, hit 40 12 20 4) // the column's gap
    Assert.Equal(None, hit 40 12 40 0) // past the right edge
    Assert.Equal(None, hit 40 12 0 12) // past the bottom
    Assert.Equal(None, hit 40 12 -1 0)
    Assert.Equal(None, hit 40 12 0 -1)

[<Fact>]
let ``a resize moves the regions: the same click lands somewhere else`` () =
    Assert.Equal(Some("main", 5, 4), hit 40 12 17 9)
    Assert.Equal(Some("main", 5, 14), hit 40 22 17 19) // taller: the same column, a different row
    Assert.Equal(Some("main", 5, 4), hit 60 12 17 9)
    // narrower than the side column: only what is left is drawn
    Assert.Equal(Some("side", 4, 0), hit 5 12 4 1)
    Assert.Equal(None, hit 5 12 6 1)

[<Fact>]
let ``hit finds a box by name`` () =
    let boxes = Region.place layout 40 12
    Assert.Equal(Some(MouseEvent.press MouseButton.Left 5 4), MouseEvent.hit "main" boxes (at 17 9))
    Assert.Equal(None, MouseEvent.hit "main" boxes (at 0 0))
    Assert.Equal(None, MouseEvent.hit "nothing" boxes (at 17 9))

[<Fact>]
let ``within keeps the action and the modifiers`` () =
    let m = { MouseEvent.wheel MouseAction.WheelUp 17 9 with Ctrl = true }
    let box = { Column = 12; Row = 5; Width = 28; Height = 7 }
    Assert.Equal(Some { m with Column = 5; Row = 4 }, MouseEvent.within box m)
