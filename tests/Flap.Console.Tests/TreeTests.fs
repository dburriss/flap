module Flap.Console.Tests.TreeTests

open Xunit
open Flap.Console

let private red = Paint.red
let private split (s: string) = s.Split('\n') |> List.ofArray
let private plain (s: string) = Width.stripAnsi s

let private sample =
    Tree.node
        "root"
        [ Tree.node "a" [ Tree.leaf "a1"; Tree.leaf "a2" ]
          Tree.leaf "b" ]

[<Fact>]
let ``guides draw branches, last corners and verticals`` () =
    Assert.Equal("root\n├── a\n│   ├── a1\n│   └── a2\n└── b", Tree.render sample 40)

[<Fact>]
let ``a single leaf and an empty label`` () =
    Assert.Equal("x", Tree.render (Tree.leaf "x") 10)
    Assert.Equal("", Tree.render (Tree.leaf "") 10)
    Assert.Equal("r\n└── ", Tree.render (Tree.node "r" [ Tree.leaf "" ]) 10)

[<Fact>]
let ``every guide preset`` () =
    let r g = Tree.renderWith (TreeOptions.defaults |> TreeOptions.guides g) sample 40
    Assert.Equal("root\n├── a\n│   ├── a1\n│   ╰── a2\n╰── b", r TreeGuides.rounded)
    Assert.Equal("root\n┣━━ a\n┃   ┣━━ a1\n┃   ┗━━ a2\n┗━━ b", r TreeGuides.heavy)
    Assert.Equal("root\n╠══ a\n║   ╠══ a1\n║   ╚══ a2\n╚══ b", r TreeGuides.double)
    Assert.Equal("root\n├ a\n│ ├ a1\n│ └ a2\n└ b", r TreeGuides.compact)
    Assert.Equal("root\n|-- a\n|   |-- a1\n|   \\-- a2\n\\-- b", r TreeGuides.ascii)

[<Fact>]
let ``ascii fallback converts any guides and leaves nothing above 127`` () =
    for g in [ TreeGuides.unicode; TreeGuides.rounded; TreeGuides.heavy; TreeGuides.double; TreeGuides.compact ] do
        let o = TreeOptions.defaults |> TreeOptions.guides g |> TreeOptions.ascii |> TreeOptions.marks true
        let r = Tree.renderWith o (Tree.node "r" [ Tree.collapsed "c" [ Tree.leaf "x" ]; Tree.leaf "l" ]) 40
        Assert.False(r |> Seq.exists (fun c -> int c > 127), r)
    Assert.Equal(TreeGuides.ascii.GuideBranch, TreeGuides.toAscii TreeGuides.unicode |> fun g -> g.GuideBranch)
    Assert.Equal(TreeGuides.ascii.GuideLast, (TreeGuides.toAscii TreeGuides.rounded).GuideLast)

[<Fact>]
let ``marks show expanded and collapsed with a hidden count`` () =
    let t = Tree.node "root" [ Tree.collapsed "pkg" [ Tree.leaf "x"; Tree.leaf "y" ]; Tree.node "open" [ Tree.leaf "z" ]; Tree.leaf "leaf" ]
    let r = Tree.renderWith (TreeOptions.defaults |> TreeOptions.marks true) t 40
    Assert.Equal<string list>(
        [ "▾ root"
          "├── ▸ pkg (2 hidden)"
          "├── ▾ open"
          "│   └──   z"
          "└──   leaf" ],
        split r)

[<Fact>]
let ``collapsed children are not drawn with or without marks`` () =
    let t = Tree.node "r" [ Tree.collapsed "c" [ Tree.leaf "secret" ] ]
    Assert.DoesNotContain("secret", Tree.render t 40)
    Assert.Equal("r\n└── c", Tree.render t 40)

[<Fact>]
let ``multi-line labels keep their indentation under the guides`` () =
    let t = Tree.node "r" [ Tree.node "first\n  second\nthird" [ Tree.leaf "kid" ]; Tree.leaf "last\nmore" ]
    Assert.Equal<string list>(
        [ "r"
          "├── first"
          "│     second"
          "│   third"
          "│   └── kid"
          "└── last"
          "    more" ],
        split (Tree.render t 40))

[<Fact>]
let ``long labels wrap at narrow widths and hang under the label`` () =
    let t = Tree.node "r" [ Tree.node "alpha beta gamma delta" [ Tree.leaf "epsilon zeta eta" ] ]
    let r = Tree.render t 16
    for l in split r do
        Assert.True(Width.display l <= 16, l)
    Assert.Equal<string list>(
        [ "r"; "└── alpha beta"; "    gamma delta"; "    └── epsilon"; "        zeta eta" ],
        split r)

[<Fact>]
let ``an indented wrapped line hangs at its own indentation`` () =
    let t = Tree.node "r" [ Tree.leaf "  alpha beta gamma delta" ]
    Assert.Equal<string list>([ "r"; "└──   alpha beta"; "      gamma delta" ] |> List.map id, split (Tree.render t 20) |> List.map id)

[<Fact>]
let ``a very narrow width never loops or throws`` () =
    let r = Tree.render sample 3
    Assert.True((split r).Length >= 5)
    Assert.Equal("", Tree.render (Tree.leaf "") 0)

[<Fact>]
let ``wide characters and emoji labels`` () =
    let t = Tree.node "根" [ Tree.leaf "日本語"; Tree.node "🙂 ok" [ Tree.leaf "子" ] ]
    Assert.Equal<string list>([ "根"; "├── 日本語"; "└── 🙂 ok"; "    └── 子" ], split (Tree.render t 40))
    for l in split (Tree.render (Tree.node "r" [ Tree.leaf "日本語日本語日本語" ]) 10) do
        Assert.True(Width.display l <= 10, l)

[<Fact>]
let ``styled labels keep their colour and the layout`` () =
    let t = Tree.node (red "root") [ Tree.leaf (red "a b c d e f g") ; Tree.leaf "b" ]
    let r = Tree.render t 8
    Assert.Contains("\u001b[", r)
    for l in split r do
        Assert.True(Width.display l <= 8, plain l)
    Assert.Equal(Tree.render (Tree.node "root" [ Tree.leaf "a b c d e f g"; Tree.leaf "b" ]) 8, plain r)

[<Fact>]
let ``renderStyled equals plain at NoColour and keeps widths at every level`` () =
    let o = TreeOptions.defaults |> TreeOptions.marks true
    let plainText = Tree.renderAll o [ sample ] 30
    Assert.Equal(plainText, Tree.renderThemed Theme.defaultTheme NoColour o [ sample ] 30)
    for level in [ Colour16; Colour256; TrueColour ] do
        let s = Tree.renderThemed Theme.winter level o [ sample ] 30
        Assert.Contains("\u001b[", s)
        Assert.Equal(plainText, plain s)

[<Fact>]
let ``label look is chosen by depth and guides are painted without their spaces`` () =
    let style = TreeStyle.empty |> TreeStyle.label (fun d _ -> if d = 1 then Some(TableLook.Fixed(Style.empty |> Style.bold)) else None) |> TreeStyle.guide (TableLook.Fixed(Style.empty |> Style.dim))
    let r = Tree.renderStyled style Theme.defaultTheme Colour16 TreeOptions.defaults [ sample ] 40
    Assert.Contains("\u001b[1ma\u001b[0m", r)
    Assert.DoesNotContain("\u001b[1ma1", r)
    Assert.Contains("\u001b[2m├──\u001b[0m ", r)

[<Fact>]
let ``ofRecursive builds from any recursive structure`` () =
    let t = Tree.ofRecursive (fun (n: string, _: string list) -> n) (fun (_, kids) -> kids |> List.map (fun k -> (k, []))) ("p", [ "x"; "y" ])
    Assert.Equal("p\n├── x\n└── y", Tree.render t 20)
    Assert.Equal(3, Tree.size t)

type private Item = { Id: int; Parent: int option; Name: string }

let private build items =
    Tree.ofFlat (fun i -> i.Id) (fun i -> i.Parent) (fun i -> i.Name) items

[<Fact>]
let ``ofFlat builds a forest in order from a parent function`` () =
    let items =
        [ { Id = 1; Parent = None; Name = "root" }
          { Id = 2; Parent = Some 1; Name = "a" }
          { Id = 3; Parent = Some 2; Name = "a1" }
          { Id = 4; Parent = Some 1; Name = "b" }
          { Id = 5; Parent = None; Name = "other" } ]

    Assert.Equal("root\n├── a\n│   └── a1\n└── b\nother", Tree.renderAll TreeOptions.defaults (build items) 30)

[<Fact>]
let ``ofFlat children may come before their parents`` () =
    let items = [ { Id = 2; Parent = Some 1; Name = "child" }; { Id = 1; Parent = None; Name = "parent" } ]
    Assert.Equal("parent\n└── child", Tree.renderAll TreeOptions.defaults (build items) 30)

[<Fact>]
let ``ofFlat makes orphans roots and shows a cycle once`` () =
    let items =
        [ { Id = 1; Parent = Some 99; Name = "orphan" }
          { Id = 2; Parent = Some 3; Name = "c2" }
          { Id = 3; Parent = Some 2; Name = "c3" } ]

    Assert.Equal("orphan\nc2\n└── c3", Tree.renderAll TreeOptions.defaults (build items) 30)

[<Fact>]
let ``ofFlat of nothing and of one item that is its own parent`` () =
    Assert.Empty(build [])
    Assert.Equal("self", Tree.renderAll TreeOptions.defaults (build [ { Id = 1; Parent = Some 1; Name = "self" } ]) 30)

[<Fact>]
let ``withRoot draws a forest as one tree`` () =
    let f = [ Tree.leaf "a"; Tree.leaf "b" ]
    Assert.Equal("deps\n├── a\n└── b", Tree.render (Tree.withRoot "deps" f) 20)
