module Flap.Console.Tests.FormatTests

open Xunit
open Flap.Console

[<Theory>]
[<InlineData(0L, "0 B")>]
[<InlineData(-5L, "0 B")>]
[<InlineData(512L, "512 B")>]
[<InlineData(1023L, "1023 B")>]
[<InlineData(1024L, "1.0 KiB")>]
[<InlineData(1536L, "1.5 KiB")>]
[<InlineData(12897485L, "12.3 MiB")>]
[<InlineData(123731968L, "118 MiB")>]
[<InlineData(1048575L, "1.0 MiB")>]
[<InlineData(1073741824L, "1.0 GiB")>]
[<InlineData(9223372036854775807L, "8.0 EiB")>]
let ``bytes`` (n: int64, expected: string) = Assert.Equal(expected, Format.bytes n)

[<Theory>]
[<InlineData(0L, "0:00")>]
[<InlineData(-5L, "0:00")>]
[<InlineData(999L, "0:00")>]
[<InlineData(7000L, "0:07")>]
[<InlineData(65000L, "1:05")>]
[<InlineData(3599000L, "59:59")>]
[<InlineData(3723000L, "1:02:03")>]
let ``duration`` (ms: int64, expected: string) = Assert.Equal(expected, Format.duration ms)

[<Fact>]
let ``rate is unknown until something is done and time has passed`` () =
    Assert.Equal(None, Format.rate 0L 1000L)
    Assert.Equal(None, Format.rate 10L 0L)
    Assert.Equal(None, Format.rate -1L 1000L)
    Assert.Equal(Some 25.0, Format.rate 50L 2000L)

[<Fact>]
let ``eta extrapolates the average rate`` () =
    Assert.Equal(Some 30000L, Format.eta 25L 100L 10000L)

[<Fact>]
let ``eta edge cases`` () =
    Assert.Equal(None, Format.eta 0L 100L 10000L) // nothing done: stalled
    Assert.Equal(None, Format.eta 10L 100L 0L) // no time elapsed
    Assert.Equal(None, Format.eta 10L 0L 1000L) // empty length
    Assert.Equal(None, Format.eta 10L -4L 1000L)
    Assert.Equal(Some 0L, Format.eta 100L 100L 1000L)
    Assert.Equal(Some 0L, Format.eta 120L 100L 1000L) // past the end

[<Fact>]
let ``eta does not overflow on huge byte counts`` () =
    let e = Format.eta 1L 4000000000000L 100000000L
    Assert.True e.IsSome

[<Fact>]
let ``perSecond`` () =
    Assert.Equal("3.5/s", Format.perSecond false (Some 3.5))
    Assert.Equal("42/s", Format.perSecond false (Some 42.4))
    Assert.Equal("43/s", Format.perSecond false (Some 42.5))
    Assert.Equal("7.4 MiB/s", Format.perSecond true (Some 7759462.0))
    Assert.Equal("-/s", Format.perSecond false None)
    Assert.Equal("-/s", Format.perSecond true None)
