module Flap.Console.Tests.ProgressTests

open Xunit
open Flap.Console

let private plain = Progress.bar |> Progress.withStyle Progress.ascii |> Progress.withPercent false

[<Theory>]
[<InlineData(0.0, 0.0)>]
[<InlineData(0.5, 0.5)>]
[<InlineData(1.0, 1.0)>]
[<InlineData(-0.5, 0.0)>]
[<InlineData(1.5, 1.0)>]
[<InlineData(System.Double.NegativeInfinity, 0.0)>]
[<InlineData(System.Double.PositiveInfinity, 1.0)>]
[<InlineData(System.Double.NaN, 0.0)>]
let ``clamp`` (input: float, expected: float) = Assert.Equal(expected, Progress.clamp input)

[<Theory>]
[<InlineData(0.0, 0)>]
[<InlineData(0.424, 42)>]
[<InlineData(0.425, 43)>]
[<InlineData(1.0, 100)>]
[<InlineData(2.0, 100)>]
[<InlineData(-1.0, 0)>]
let ``percent rounds and clamps`` (input: float, expected: int) = Assert.Equal(expected, Progress.percent input)

[<Fact>]
let ``renders empty half and full bars`` () =
    Assert.Equal("[----------]", Progress.render plain 0.0 12)
    Assert.Equal("[#####-----]", Progress.render plain 0.5 12)
    Assert.Equal("[##########]", Progress.render plain 1.0 12)

[<Fact>]
let ``out of range progress is clamped when rendering`` () =
    Assert.Equal(Progress.render plain 0.0 12, Progress.render plain -3.0 12)
    Assert.Equal(Progress.render plain 1.0 12, Progress.render plain 7.0 12)
    Assert.Equal(Progress.render plain 0.0 12, Progress.render plain nan 12)

[<Fact>]
let ``a bar is only full at 1.0`` () =
    Assert.Equal("[#########-]", Progress.render plain 0.999 12)

[<Fact>]
let ``percentage is right-aligned after the bar`` () =
    let b = Progress.bar |> Progress.withStyle Progress.ascii
    Assert.Equal("[#####-----]  50%", Progress.render b 0.5 17)
    Assert.Equal("[----------]   0%", Progress.render b 0.0 17)
    Assert.Equal("[##########] 100%", Progress.render b 1.0 17)

[<Fact>]
let ``label comes before the bar`` () =
    let b = Progress.bar |> Progress.withStyle Progress.ascii |> Progress.withLabel "Build"
    Assert.Equal("Build [#####-----]  50%", Progress.render b 0.5 23)

[<Fact>]
let ``default style uses block characters`` () =
    let b = Progress.bar |> Progress.withPercent false
    Assert.Equal("[██████░░░░]", Progress.render b 0.6 12)

[<Fact>]
let ``a long label is shortened to keep the bar visible`` () =
    let b =
        Progress.bar
        |> Progress.withStyle Progress.ascii
        |> Progress.withLabel "A very long label indeed"

    let s = Progress.render b 0.5 24
    Assert.Equal(24, Width.display s)
    Assert.Contains("…", s)
    Assert.Contains("#", s)

[<Fact>]
let ``label is dropped before the percentage and brackets`` () =
    let b = Progress.bar |> Progress.withStyle Progress.ascii |> Progress.withLabel "Build"
    Assert.Equal("[##--]  50%", Progress.render b 0.5 11)

[<Fact>]
let ``percentage is dropped when there is no room`` () =
    let b = Progress.bar |> Progress.withStyle Progress.ascii
    Assert.Equal("[##--]", Progress.render b 0.5 6)

[<Fact>]
let ``brackets are dropped on a tiny width`` () =
    let b = Progress.bar |> Progress.withStyle Progress.ascii
    Assert.Equal("#-", Progress.render b 0.5 2)
    Assert.Equal("", Progress.render b 0.5 0)
    Assert.Equal("", Progress.render b 0.5 -5)

[<Theory>]
[<InlineData(0)>]
[<InlineData(1)>]
[<InlineData(5)>]
[<InlineData(12)>]
[<InlineData(30)>]
[<InlineData(80)>]
let ``output never exceeds the width`` (width: int) =
    let b = Progress.bar |> Progress.withLabel "Downloading"

    for p in [ 0.0; 0.33; 0.5; 1.0 ] do
        Assert.True(Width.display (Progress.render b p width) <= max 0 width)

// ---- pulse ----

[<Theory>]
[<InlineData(0, "[##--------]")>]
[<InlineData(1, "[-##-------]")>]
[<InlineData(8, "[--------##]")>]
[<InlineData(9, "[-------##-]")>]
[<InlineData(15, "[-##-------]")>]
[<InlineData(16, "[##--------]")>]
[<InlineData(-1, "[-##-------]")>]
let ``pulse bounces a block`` (tick: int, expected: string) =
    Assert.Equal(expected, Progress.pulse Progress.ascii tick 12)

[<Fact>]
let ``pulse is always exactly as wide as asked`` () =
    for w in [ 0; 1; 2; 3; 4; 5; 8; 20; 60 ] do
        for tick in [ -7; 0; 1; 5; 33; 1000 ] do
            Assert.Equal(w, Width.display (Progress.pulse Progress.blocks tick w))

[<Fact>]
let ``pulse in a bar with no room for the block`` () =
    Assert.Equal("", Progress.pulse Progress.ascii 3 0)
    Assert.Equal("#", Progress.pulse Progress.ascii 3 1)
    Assert.Equal("[#]", Progress.pulse Progress.ascii 3 3)
