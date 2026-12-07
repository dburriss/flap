module Flap.Console.Tests.ViewportTests

open Xunit
open Flap.Console

// ---- clamp ---------------------------------------------------------------------------------------------

[<Theory>]
[<InlineData(-5, 0)>]
[<InlineData(0, 0)>]
[<InlineData(3, 3)>]
[<InlineData(9, 9)>]
[<InlineData(20, 9)>]
let ``clamp keeps a value within the range`` (v: int, expected: int) =
    Assert.Equal(expected, Viewport.clamp 0 9 v)

// ---- windowStart ---------------------------------------------------------------------------------------

[<Fact>]
let ``the window starts at row 0 when the cursor is at the start`` () =
    Assert.Equal(0, Viewport.windowStart 20 5 0)
    Assert.Equal(0, Viewport.windowStart 20 5 2)

[<Fact>]
let ``the window centres the cursor in the middle of a long list`` () =
    Assert.Equal(8, Viewport.windowStart 20 5 10)

[<Fact>]
let ``the window stops at the end so the last page is full`` () =
    Assert.Equal(15, Viewport.windowStart 20 5 19)
    Assert.Equal(15, Viewport.windowStart 20 5 18)

[<Theory>]
[<InlineData(3, 5, 2)>]
[<InlineData(5, 5, 4)>]
[<InlineData(1, 5, 0)>]
let ``the window is 0 when everything fits in a page`` (count: int, page: int, cursor: int) =
    Assert.Equal(0, Viewport.windowStart count page cursor)

[<Fact>]
let ``the window of an empty list is 0`` () = Assert.Equal(0, Viewport.windowStart 0 5 0)

// ---- navigate ------------------------------------------------------------------------------------------

let nav cursor key = Viewport.navigate 5 20 cursor key

[<Fact>]
let ``Down and Up move one row`` () =
    Assert.Equal(Some 4, nav 3 Key.Down)
    Assert.Equal(Some 2, nav 3 Key.Up)

[<Fact>]
let ``Down wraps from the last row to the first`` () = Assert.Equal(Some 0, nav 19 Key.Down)

[<Fact>]
let ``Up wraps from the first row to the last`` () = Assert.Equal(Some 19, nav 0 Key.Up)

[<Fact>]
let ``PageDown moves a page and clamps at the last row`` () =
    Assert.Equal(Some 8, nav 3 Key.PageDown)
    Assert.Equal(Some 19, nav 17 Key.PageDown)
    Assert.Equal(Some 19, nav 19 Key.PageDown)

[<Fact>]
let ``PageUp moves a page and clamps at the first row`` () =
    Assert.Equal(Some 5, nav 10 Key.PageUp)
    Assert.Equal(Some 0, nav 2 Key.PageUp)
    Assert.Equal(Some 0, nav 0 Key.PageUp)

[<Fact>]
let ``Home and End go to the first and last row`` () =
    Assert.Equal(Some 0, nav 12 Key.Home)
    Assert.Equal(Some 19, nav 12 Key.End)

[<Fact>]
let ``a key that is not navigation gives None`` () =
    Assert.Equal(None, nav 3 Key.Enter)
    Assert.Equal(None, nav 3 (Key.Character 'x'))
    Assert.Equal(None, nav 3 (Key.Ctrl 'c'))

[<Fact>]
let ``no key moves the cursor over an empty list`` () =
    for key in [ Key.Up; Key.Down; Key.PageUp; Key.PageDown; Key.Home; Key.End ] do
        Assert.Equal(None, Viewport.navigate 5 0 0 key)

[<Fact>]
let ``Up and Down stay on the only row of a one-row list`` () =
    Assert.Equal(Some 0, Viewport.navigate 5 1 0 Key.Up)
    Assert.Equal(Some 0, Viewport.navigate 5 1 0 Key.Down)

// ---- filter --------------------------------------------------------------------------------------------

let fruit = [ "apple"; "Pineapple"; "grape"; "Apricot" ]

[<Fact>]
let ``an empty query keeps every item with its position`` () =
    Assert.Equal<(int * string) list>([ 0, "apple"; 1, "Pineapple"; 2, "grape"; 3, "Apricot" ], Viewport.filter id fruit "")

[<Fact>]
let ``filter matches case-insensitively and puts labels starting with the query first`` () =
    Assert.Equal<(int * string) list>([ 0, "apple"; 3, "Apricot"; 1, "Pineapple"; 2, "grape" ], Viewport.filter id fruit "ap")

[<Fact>]
let ``filter drops items that do not contain the query`` () =
    Assert.Equal<(int * string) list>([ 2, "grape" ], Viewport.filter id fruit "gra")
    Assert.Empty(Viewport.filter id fruit "zzz")

[<Fact>]
let ``filter uses the label function`` () =
    let items = [ 1; 22; 3 ]
    Assert.Equal<(int * int) list>([ 1, 22 ], Viewport.filter string items "2")
