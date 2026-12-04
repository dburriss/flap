module Flap.Console.Tests.LineTests

open Xunit
open Flap.Console

let private view =
    { Message = "download"
      Pos = 50L
      Len = Some 100L
      Unit = Items
      ElapsedMs = 10000L
      Finished = false
      Tick = 0 }

let private render cols v w = Line.render NoColour cols v w
let private tpl (t: string) = Line.template t

// ---- the default line is Progress.render ----

[<Fact>]
let ``classic line is byte-for-byte Progress.render`` () =
    for w in [ 1; 3; 8; 10; 20; 40; 80 ] do
        for pos in [ 0L; 1L; 33L; 50L; 99L; 100L ] do
            let v = { view with Pos = pos; Message = "" }
            Assert.Equal(Progress.render Progress.bar (float pos / 100.0) w, render Line.classic v w)

            let v = { v with Message = "Build" }
            let b = Progress.bar |> Progress.withLabel "Build"
            Assert.Equal(Progress.render b (float pos / 100.0) w, render Line.classic v w)

[<Fact>]
let ``default for an unknown length is a spinner`` () =
    Assert.Equal<LineColumn list>(Line.spinner, Line.defaultFor None)
    Assert.Equal<LineColumn list>(Line.classic, Line.defaultFor(Some 10L))
    Assert.Equal("⠋ download", render Line.spinner { view with Len = None } 40)

// ---- columns ----

[<Fact>]
let ``percent, position, length and posLen`` () =
    Assert.Equal(" 50%", render [ Percent ] view 20)
    Assert.Equal("50", render [ Position ] view 20)
    Assert.Equal("100", render [ Length ] view 20)
    Assert.Equal("50/100", render [ PosLen ] view 20)

[<Fact>]
let ``unknown length`` () =
    let v = { view with Len = None }
    Assert.Equal("  -%", render [ Percent ] v 20)
    Assert.Equal("?", render [ Length ] v 20)
    Assert.Equal("50/?", render [ PosLen ] v 20)
    Assert.Equal("--:--", render [ Eta ] v 20)

[<Fact>]
let ``zero length has no percent or eta and a full bar is not drawn`` () =
    let v = { view with Len = Some 0L; Pos = 0L }
    Assert.Equal("  -%", render [ Percent ] v 20)
    Assert.Equal("--:--", render [ Eta ] v 20)
    Assert.DoesNotContain("#", render [ Bar(Progress.ascii, Some 10) ] v 20)

[<Fact>]
let ``eta, elapsed and rate`` () =
    Assert.Equal("0:10", render [ Eta ] view 20)
    Assert.Equal("0:10", render [ Elapsed ] view 20)
    Assert.Equal("5.0/s", render [ Rate ] view 20)

[<Fact>]
let ``a stalled task has no eta or rate`` () =
    let v = { view with Pos = 0L }
    Assert.Equal("--:--", render [ Eta ] v 20)
    Assert.Equal("-/s", render [ Rate ] v 20)
    let v = { view with ElapsedMs = 0L }
    Assert.Equal("--:--", render [ Eta ] v 20)
    Assert.Equal("-/s", render [ Rate ] v 20)

[<Fact>]
let ``bytes unit`` () =
    let v =
        { view with
            Unit = Bytes
            Pos = 64200000L
            Len = Some 123731968L }

    Assert.Equal("61.2 MiB/118 MiB", render [ PosLen ] v 40)
    Assert.Equal("61.2 MiB", render [ As(Bytes, Position) ] { v with Unit = Items } 40)
    Assert.Equal("64200000", render [ As(Items, Position) ] v 40)

[<Fact>]
let ``spinner frame follows the tick`` () =
    Assert.Equal("⠋", render [ Spin Spinner.dots ] { view with Tick = 0 } 5)
    Assert.Equal("⠙", render [ Spin Spinner.dots ] { view with Tick = 1 } 5)
    Assert.Equal("⠋", render [ Spin Spinner.dots ] { view with Tick = 10 } 5)

[<Fact>]
let ``fixed pads and truncates`` () =
    Assert.Equal("download  |", render [ Fixed(10, Message); Text "|" ] view 40)
    Assert.Equal("down…|", render [ Fixed(5, Message); Text "|" ] view 40)
    Assert.Equal("  50|", render [ Fixed(4, Position); Text "|" ] view 40)

[<Fact>]
let ``bar takes the remaining width`` () =
    let cols = [ Text "<"; Bar(Progress.ascii, None); Text ">" ]
    Assert.Equal("<[####----]>", render cols view 12)
    Assert.Equal("<[##--]>", render cols view 8)

[<Fact>]
let ``a long message is shortened before the bar loses its space`` () =
    let cols = [ Message; Text " "; Bar(Progress.ascii, None) ]
    let v = { view with Message = String.replicate 40 "m" }
    let line = render cols v 30
    Assert.Equal(30, Width.display line)
    Assert.Contains("…", line)
    Assert.Equal(10, (line.Substring(line.IndexOf '[')).Length)

[<Fact>]
let ``line never exceeds the width`` () =
    let cols = tpl "{spinner} {msg} {bar} {pos}/{len} {eta} {rate} {elapsed} {percent}"

    for w in [ 1; 5; 12; 30; 60; 120 ] do
        Assert.True(Width.display (render cols view w) <= w)

// ---- styles ----

[<Fact>]
let ``styled column uses Style, plain at NoColour`` () =
    let dim = Style.empty |> Style.dim
    let cols = [ Styled(dim, Eta); Text " x" ]
    Assert.Equal("\u001b[2m0:10\u001b[0m x", Line.render Colour16 cols view 20)
    Assert.Equal("0:10 x", Line.render NoColour cols view 20)

// ---- templates ----

[<Fact>]
let ``template parses to columns`` () =
    let expected =
        [ Message
          Text " "
          Bar(Progress.blocks, Some 10)
          Text " "
          Position
          Text "/"
          Length
          Text " "
          Eta ]

    Assert.Equal<LineColumn list>(expected, tpl "{msg} {bar:10} {pos}/{len} {eta}")

[<Fact>]
let ``template renders`` () =
    let cols = tpl "{msg:10} {bar:ascii,10} {pos}/{len} {eta} {rate}"
    Assert.Equal("download   [####----] 50/100 0:10 5.0/s", render cols view 80)

[<Fact>]
let ``template arguments`` () =
    Assert.Equal<LineColumn list>([ As(Bytes, Position) ], tpl "{pos:bytes}")
    Assert.Equal<LineColumn list>([ Fixed(6, As(Bytes, Rate)) ], tpl "{rate:bytes,6}")
    Assert.Equal<LineColumn list>([ Spin Spinner.line ], tpl "{spinner:line}")
    Assert.Equal<LineColumn list>([ Bar(Progress.ascii, None) ], tpl "{bar:ascii}")
    Assert.Equal<LineColumn list>([ Message ], tpl "{message}")

[<Fact>]
let ``template with bytes`` () =
    let v =
        { view with
            Pos = 64200000L
            Len = Some 123731968L }

    Assert.Equal("61.2 MiB/118 MiB", render (tpl "{pos:bytes}/{len:bytes}") v 40)

[<Fact>]
let ``template markup spans fields and text`` () =
    let cols = tpl "[dim]{rate} eta {eta}[/]!"
    let dim = Style.empty |> Style.dim

    Assert.Equal<LineColumn list>(
        [ Styled(dim, Rate); Styled(dim, Text " eta "); Styled(dim, Eta); Text "!" ],
        cols
    )

    Assert.Equal("5.0/s eta 0:10!", render cols view 40)

[<Fact>]
let ``template braces are escaped by doubling`` () =
    Assert.Equal<LineColumn list>([ Text "{x}" ], tpl "{{x}}")

[<Fact>]
let ``template errors`` () =
    Assert.Equal(Error(UnknownField("nope", 0)), Line.ofTemplate "{nope}")
    Assert.Equal(Error(BadArgument("bar", "wide", 3)), Line.ofTemplate "ab {bar:wide}")
    Assert.Equal(Error(UnclosedField 4), Line.ofTemplate "abc {msg")
    Assert.Equal(Error(StrayBrace 1), Line.ofTemplate "a}")
    Assert.Equal(Error(BadArgument("msg", "bytes", 0)), Line.ofTemplate "{msg:bytes}")
    Assert.Equal(Error(BadArgument("spinner", "x", 0)), Line.ofTemplate "{spinner:x}")

    match Line.ofTemplate "[bold]{msg}" with
    | Error(BadMarkup m) -> Assert.Contains("never closed", m)
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``template throws on a bad template`` () =
    let ex = Assert.Throws<System.ArgumentException>(fun () -> Line.template "{nope}" |> ignore)
    Assert.Contains("unknown field 'nope'", ex.Message)

[<Fact>]
let ``describe`` () =
    Assert.Equal("unknown field 'x' at 2", Line.describe (UnknownField("x", 2)))

[<Fact>]
let ``the documented example`` () =
    let cols = Line.template "{msg:10} {bar} {pos:bytes}/{len:bytes} [dim]{rate} eta {eta}[/]"

    let v =
        { Message = "download"
          Pos = 64_200_000L
          Len = Some 123_731_968L
          Unit = Bytes
          ElapsedMs = 8_700L
          Finished = false
          Tick = 0 }

    Assert.Equal("download   [███████████████░░░░░░░░░░░░░░] 61.2 MiB/118 MiB 7.0 MiB/s eta 0:08", render cols v 78)

[<Fact>]
let ``a bar pulses while the length is unknown`` () =
    let cols = [ Bar(Progress.ascii, Some 12) ]
    let v = { view with Len = None; Pos = 0L }
    Assert.Equal("[##--------]", render cols { v with Tick = 0 } 12)
    Assert.Equal("[-##-------]", render cols { v with Tick = 1 } 12)
    // a known length is a normal bar, whatever the tick
    Assert.Equal("[#####-----]", render cols { view with Tick = 1 } 12)

[<Fact>]
let ``spinner template argument takes any built-in name`` () =
    Assert.Equal<LineColumn list>([ Spin Spinner.moon ], tpl "{spinner:moon}")
