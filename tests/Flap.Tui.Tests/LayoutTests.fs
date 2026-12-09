/// `Layout.box` and `Picker.withHeight` / `TableView.withHeight`: one layout answers where a leaf is and how tall.
module Flap.Tui.Tests.LayoutTests

open Xunit
open Flap.Console
open Flap.Tui

let private region =
    Region.column 0 [ Region.leaf "top" (RegionSize.Fixed 2) (fun _ -> "")
                      Region.row 1 [ Region.leaf "side" (RegionSize.Fixed 5) (fun _ -> ""); Region.leafIn "main" RegionSize.Fill (fun _ _ -> "") ]
                      Region.leaf "bottom" (RegionSize.Fixed 1) (fun _ -> "") ]

[<Fact>]
let ``box finds a leaf's cells for a size`` () =
    let b = Layout.box region "main" { Width = 40; Height = 10 }
    Assert.Equal(Some { Column = 6; Row = 2; Width = 34; Height = 7 }, b)

[<Fact>]
let ``the height follows the size and an unknown leaf has none`` () =
    Assert.Equal(7, Layout.heightOf region "main" { Width = 40; Height = 10 })
    Assert.Equal(17, Layout.heightOf region "main" { Width = 40; Height = 20 })
    Assert.Equal(None, Layout.box region "nope" { Width = 40; Height = 10 })
    Assert.Equal(0, Layout.heightOf region "nope" { Width = 40; Height = 10 })

[<Fact>]
let ``withHeight is withPage of pageOf`` () =
    let po = Picker.options (id: string -> string)
    Assert.Equal(Picker.withPage (Picker.pageOf po 9) Picker.empty, Picker.withHeight po 9 Picker.empty)
    let table = Table.empty |> Table.column "A"
    let to' = TableView.options table (fun (s: string) -> [ s ])
    Assert.Equal(TableView.withPage (TableView.pageOf to' 12) TableView.empty, TableView.withHeight to' 12 TableView.empty)
