module Flap.Console.Tests.SpinnerTests

open Xunit
open Flap.Console

let private take (n: int) (spinner: Spinner) =
    let rec go (state: SpinnerState) i acc =
        if i = 0 then
            List.rev acc
        else
            let next, frame = Spinner.tick state
            go next (i - 1) (frame :: acc)

    go (Spinner.start spinner) n []

[<Fact>]
let ``first tick draws the first frame`` () =
    let _, frame = Spinner.tick (Spinner.start Spinner.line)
    Assert.Equal("|", frame)

[<Fact>]
let ``frames cycle and wrap`` () =
    Assert.Equal<string list>([ "|"; "/"; "-"; "\\"; "|"; "/" ], take 6 Spinner.line)

[<Fact>]
let ``tick advances the index and wraps to zero`` () =
    let s0 = Spinner.start Spinner.line
    let s1, _ = Spinner.tick s0
    Assert.Equal(1, s1.Index)
    let s4 = { s0 with Index = 3 } |> Spinner.tick |> fst
    Assert.Equal(0, s4.Index)

[<Fact>]
let ``tick is pure`` () =
    let s = Spinner.start Spinner.dots
    Assert.Equal(Spinner.tick s, Spinner.tick s)

[<Fact>]
let ``built in spinners have frames and ascii is plain`` () =
    for sp in [ Spinner.dots; Spinner.line; Spinner.arrow; Spinner.ascii ] do
        Assert.NotEmpty sp.Frames

    Assert.Equal(10, Spinner.dots.Frames.Length)
    Assert.Equal(8, Spinner.arrow.Frames.Length)
    Assert.All(Spinner.ascii.Frames, fun f -> Assert.True(f |> Seq.forall (fun c -> int c < 128)))

[<Fact>]
let ``an empty spinner falls back to a blank frame`` () =
    Assert.Equal<string list>([ " "; " " ], take 2 (Spinner.ofFrames []))

[<Fact>]
let ``a negative index is normalised`` () =
    let _, frame = Spinner.tick { Spinner = Spinner.line; Index = -1 }
    Assert.Equal("\\", frame)

[<Fact>]
let ``custom frames`` () =
    Assert.Equal<string list>([ "a"; "b"; "a" ], take 3 (Spinner.ofFrames [ "a"; "b" ]))

[<Fact>]
let ``every built-in spinner has frames of one width and a name`` () =
    for name, s in Spinner.all do
        Assert.NotEmpty s.Frames
        let widths = s.Frames |> List.map Width.display |> List.distinct
        Assert.True(widths.Length = 1, name + " has frames of different widths")
        Assert.Equal(Some s, Spinner.tryName name)

[<Fact>]
let ``spinner names are unique and unknown names are None`` () =
    let names = Spinner.all |> List.map fst
    Assert.Equal(names.Length, (List.distinct names).Length)
    Assert.Equal(None, Spinner.tryName "nope")

[<Fact>]
let ``ASCII spinners have only ASCII frames`` () =
    for s in [ Spinner.line; Spinner.simpleDots; Spinner.balloon ] do
        for f in s.Frames do
            Assert.True(f |> Seq.forall (fun c -> int c < 128))
