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

// ---- windowLines ---------------------------------------------------------------------------------------

[<Fact>]
let ``with one-line rows the line window is the windowStart window`` () =
    for count in 0..12 do
        for page in 1..8 do
            for cursor in 0 .. max 0 (count - 1) do
                let expected = if count = 0 then 0, 0 else Viewport.windowStart count page cursor, min page count
                Assert.Equal(expected, Viewport.windowLines (fun _ -> 1) 100 page count cursor)

[<Fact>]
let ``the line window holds no more lines than the budget`` () =
    // rows of 3 lines: 7 lines fit two rows, the cursor's and the one above it
    Assert.Equal((4, 2), Viewport.windowLines (fun _ -> 3) 7 10 20 5)

[<Fact>]
let ``the line window fills from the other side at an end`` () =
    Assert.Equal((0, 3), Viewport.windowLines (fun _ -> 2) 6 10 20 0)
    Assert.Equal((17, 3), Viewport.windowLines (fun _ -> 2) 6 10 20 19)

[<Fact>]
let ``a row that does not fit stops its side and the other side goes on`` () =
    // row 4 (above the cursor) takes 5 lines: the window grows below instead
    let lines i = if i = 4 then 5 else 1
    Assert.Equal((5, 4), Viewport.windowLines lines 4 10 20 5)

[<Fact>]
let ``the cursor row is in the line window even when taller than the budget`` () =
    Assert.Equal((5, 1), Viewport.windowLines (fun i -> if i = 5 then 9 else 1) 4 10 20 5)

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

// ---- rank and fzf-style search ---------------------------------------------------------------------------

let private names (r: (int * string) list) = r |> List.map snd

[<Fact>]
let ``rank keeps the items a scorer accepts, best first, ties in list order`` () =
    let score (_: string) (text: string) = if text.Length > 3 then Some text.Length else None
    Assert.Equal<string list>([ "banana"; "apple"; "pear" ], names (Viewport.rank score id [ "fig"; "pear"; "banana"; "apple" ] "x"))

[<Fact>]
let ``rank keeps everything in order for a blank query`` () =
    Assert.Equal<string list>([ "b"; "a" ], names (Viewport.rank (fun _ _ -> None) id [ "b"; "a" ] "  "))

[<Fact>]
let ``a plain term matches fuzzily, characters in order with gaps`` () =
    Assert.True((Viewport.searchScore "fbr" "feature/bar").IsSome)
    Assert.True((Viewport.searchScore "rbf" "feature/bar").IsNone)

[<Fact>]
let ``consecutive characters and word starts score higher`` () =
    let items = [ "fxoxo"; "foo"; "x-foo" ]
    Assert.Equal<string list>([ "foo"; "x-foo"; "fxoxo" ], names (Viewport.search id items "foo"))

[<Fact>]
let ``every term must match`` () =
    let items = [ "src/app.fs"; "src/lib.fs"; "test/app.fs" ]
    Assert.Equal<string list>([ "src/app.fs" ], names (Viewport.search id items "src app"))

[<Fact>]
let ``a quoted term is an exact substring`` () =
    Assert.True((Viewport.searchScore "fbr" "foobar").IsSome)
    Assert.True((Viewport.searchScore "'fbr" "foobar").IsNone)
    Assert.True((Viewport.searchScore "'oba" "foobar").IsSome)

[<Fact>]
let ``caret, dollar and both anchor the term`` () =
    Assert.True((Viewport.searchScore "^foo" "foobar").IsSome)
    Assert.True((Viewport.searchScore "^bar" "foobar").IsNone)
    Assert.True((Viewport.searchScore "bar$" "foobar").IsSome)
    Assert.True((Viewport.searchScore "foo$" "foobar").IsNone)
    Assert.True((Viewport.searchScore "^foobar$" "FooBar").IsSome)
    Assert.True((Viewport.searchScore "^foo$" "foobar").IsNone)

[<Fact>]
let ``a bang excludes, exactly and with anchors`` () =
    let items = [ "main"; "feature/x"; "feature/test"; "test-main" ]
    Assert.Equal<string list>([ "feature/x" ], names (Viewport.search id items "fea !test"))
    Assert.Equal<string list>([ "main"; "feature/x"; "feature/test" ], names (Viewport.search id items "!^test"))
    Assert.Equal<string list>([ "feature/x"; "feature/test" ], names (Viewport.search id items "!main$"))

[<Fact>]
let ``search ignores case`` () =
    Assert.True((Viewport.searchScore "README" "readme.md").IsSome)
    Assert.True((Viewport.searchScore "!README" "readme.md").IsNone)

[<Fact>]
let ``a lone operator is taken literally`` () =
    Assert.True((Viewport.searchScore "!" "a!b").IsSome)
    Assert.True((Viewport.searchScore "^" "a^b").IsSome)

[<Fact>]
let ``containsScore puts a prefix ahead of a match inside`` () =
    Assert.Equal(Some 1, Viewport.containsScore "ap" "Apple")
    Assert.Equal(Some 0, Viewport.containsScore "ap" "grape")
    Assert.Equal(None, Viewport.containsScore "zz" "grape")
