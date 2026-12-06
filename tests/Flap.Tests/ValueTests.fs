module Flap.Tests.ValueTests

open System
open System.Globalization
open Xunit
open Flap

/// Run `f` with the current culture set to `name`, restoring it afterwards.
let withCulture (name: string) (f: unit -> unit) =
    let old = CultureInfo.CurrentCulture
    try
        CultureInfo.CurrentCulture <- CultureInfo(name)
        f ()
    finally
        CultureInfo.CurrentCulture <- old

let cultures = [ "nl-NL"; "de-DE"; "sv-SE"; "fr-FR" ]

let ok (r: Result<'a, string>) : 'a =
    match r with
    | Ok v -> v
    | Error e -> failwith ("expected Ok, got Error: " + e)

let err (r: Result<'a, string>) : string =
    match r with
    | Error e -> e
    | Ok v -> failwith ("expected Error, got Ok: " + string v)

// --- int / int64 / float / bool ---

[<Fact>]
let ``int and int64 are culture invariant`` () =
    for c in cultures do
        withCulture c (fun () ->
            Assert.Equal(-5, ok (Value.int "-5"))
            Assert.Equal(-5L, ok (Value.int64 "-5"))
            Assert.Equal(1.5, ok (Value.float "1.5"))
            Assert.True(Result.isError (Value.float "1,5")))

[<Fact>]
let ``int rejects text and overflow`` () =
    Assert.Equal("not a valid integer", err (Value.int "x"))
    Assert.Equal("not a valid integer", err (Value.int "2147483648"))

// --- combinators ---

[<Fact>]
let ``map converts the parsed value`` () =
    Assert.Equal(5000, ok ((Value.int |> Value.map (fun n -> n * 1000)) "5"))
    Assert.Equal("not a valid integer", err ((Value.int |> Value.map (fun n -> n * 1000)) "x"))

[<Fact>]
let ``andThen and bind chain a parser that can fail`` () =
    let half n = if n % 2 = 0 then Ok(n / 2) else Error "must be even"
    Assert.Equal(2, ok ((Value.int |> Value.andThen half) "4"))
    Assert.Equal("must be even", err ((Value.int |> Value.andThen half) "3"))
    Assert.Equal("must be even", err ((Value.int |> Value.bind half) "3"))
    Assert.Equal("not a valid integer", err ((Value.int |> Value.andThen half) "x"))

[<Fact>]
let ``filter adds a check with a message`` () =
    let p = Value.int |> Value.filter (fun n -> n > 0) "must be positive"
    Assert.Equal(3, ok (p "3"))
    Assert.Equal("must be positive", err (p "0"))
    Assert.Equal("not a valid integer", err (p "x"))

[<Fact>]
let ``mapError rewrites the reason`` () =
    let p = Value.int |> Value.mapError (fun _ -> "expected a whole number")
    Assert.Equal("expected a whole number", err (p "x"))
    Assert.Equal(1, ok (p "1"))

[<Fact>]
let ``combinators keep the usage error style through Arg.typed`` () =
    let port = Arg.create "port" |> Arg.long "port" |> Arg.typed (Value.int |> Value.filter (fun n -> n > 0) "must be positive")
    let cmd = Command.create "app" |> Command.argKey port
    match Command.tryParse [ "--port"; "0" ] cmd with
    | Error e -> Assert.Contains("invalid value '0' for '--port': must be positive", ParseError.render e)
    | Ok _ -> failwith "expected an error"
    match Command.tryParse [ "--port"; "8" ] cmd with
    | Ok m -> Assert.Equal(8, Matches.get port m)
    | Error e -> failwith (ParseError.render e)

// --- numbers ---

[<Fact>]
let ``uint and uint64 accept digits and check the bounds`` () =
    Assert.Equal(0u, ok (Value.uint "0"))
    Assert.Equal(4294967295u, ok (Value.uint "4294967295"))
    Assert.Equal(18446744073709551615UL, ok (Value.uint64 "18446744073709551615"))
    for bad in [ "4294967296"; "-1"; "+1"; " 1"; "1 "; "1.0"; ""; "x"; "١٢" ] do
        Assert.Equal("not a valid unsigned integer", err (Value.uint bad))
    Assert.Equal("not a valid unsigned integer", err (Value.uint64 "18446744073709551616"))

[<Fact>]
let ``decimal needs a dot and no grouping or exponent`` () =
    Assert.Equal(1.5M, ok (Value.decimal "1.5"))
    Assert.Equal(-0.25M, ok (Value.decimal "-0.25"))
    Assert.Equal(7M, ok (Value.decimal "+7"))
    for bad in [ "1,5"; "1."; ".5"; "1e3"; "1 000"; ""; "-"; "x"; "1.2.3" ] do
        Assert.Equal("not a valid decimal number", err (Value.decimal bad))

[<Fact>]
let ``range is inclusive and works with any numeric parser`` () =
    let port = Value.int |> Value.range 1 65535
    Assert.Equal(1, ok (port "1"))
    Assert.Equal(65535, ok (port "65535"))
    Assert.Equal("must be between 1 and 65535", err (port "0"))
    Assert.Equal("must be between 1 and 65535", err (port "65536"))
    Assert.Equal("not a valid integer", err (port "x"))
    Assert.Equal("must be between 0.5 and 1.5", err ((Value.decimal |> Value.range 0.5M 1.5M) "2"))
    Assert.Equal("must be between 0.5 and 1.5", err ((Value.float |> Value.range 0.5 1.5) "0.4"))
    Assert.Equal(200u, ok ((Value.uint |> Value.range 100u 200u) "200"))

[<Fact>]
let ``atLeast and atMost`` () =
    Assert.Equal("must be at least 3", err ((Value.int |> Value.atLeast 3) "2"))
    Assert.Equal(3, ok ((Value.int |> Value.atLeast 3) "3"))
    Assert.Equal("must be at most 3", err ((Value.int |> Value.atMost 3) "4"))
    Assert.Equal(3, ok ((Value.int |> Value.atMost 3) "3"))

[<Fact>]
let ``number parsers are culture invariant`` () =
    for c in cultures do
        withCulture c (fun () ->
            Assert.Equal(1234567890u, ok (Value.uint "1234567890"))
            Assert.Equal(12.5M, ok (Value.decimal "12.5"))
            Assert.Equal("must be between 0.5 and 1.5", err ((Value.decimal |> Value.range 0.5M 1.5M) "3"))
            Assert.True(Result.isError (Value.decimal "12,5")))

// --- ipv4 ---

[<Fact>]
let ``ipv4 accepts dotted quads as four bytes`` () =
    Assert.Equal<byte[]>([| 192uy; 168uy; 0uy; 1uy |], ok (Value.ipv4 "192.168.0.1"))
    Assert.Equal<byte[]>([| 0uy; 0uy; 0uy; 0uy |], ok (Value.ipv4 "0.0.0.0"))
    Assert.Equal<byte[]>([| 255uy; 255uy; 255uy; 255uy |], ok (Value.ipv4 "255.255.255.255"))
    Assert.Equal("10.0.0.7", Value.formatIpv4 (ok (Value.ipv4 "10.0.0.7")))

[<Fact>]
let ``ipv4 rejects everything that is not a strict dotted quad`` () =
    for bad in
        [ ""; "1"; "127.1"; "1.2.3"; "1.2.3.4.5"; "256.0.0.1"; "1.2.3.999"; "01.2.3.4"; "1.2.3.04"; "1.2.3."; ".1.2.3"
          "1..2.3"; " 1.2.3.4"; "1.2.3.4 "; "+1.2.3.4"; "-1.2.3.4"; "0x7f.0.0.1"; "a.b.c.d"; "1.2.3.٤"; "::1"; "1,2,3,4"
          "1.2.3.4/24" ] do
        Assert.StartsWith("not a valid IPv4 address", err (Value.ipv4 bad))

[<Fact>]
let ``ipv4 is culture invariant`` () =
    for c in cultures do
        withCulture c (fun () ->
            Assert.Equal<byte[]>([| 192uy; 168uy; 10uy; 200uy |], ok (Value.ipv4 "192.168.10.200"))
            Assert.True(Result.isError (Value.ipv4 "192,168,10,200")))

[<Fact>]
let ``ipv4 composes with filter`` () =
    let private' = Value.ipv4 |> Value.filter (fun b -> b.[0] = 10uy) "must be in 10.0.0.0/8"
    Assert.Equal("must be in 10.0.0.0/8", err (private' "192.168.0.1"))
    Assert.Equal(10uy, (ok (private' "10.1.2.3")).[0])

// --- guid and uri ---

[<Fact>]
let ``guid accepts the canonical form only`` () =
    let g = "0f8fad5b-d9cb-469f-a165-70867728950e"
    Assert.Equal(Guid.Parse g, ok (Value.guid g))
    Assert.Equal(Guid.Parse g, ok (Value.guid (g.ToUpperInvariant())))
    for bad in [ ""; "x"; g.Replace("-", ""); "{" + g + "}"; g.Substring 1; g.Replace('f', 'g') ] do
        Assert.StartsWith("not a valid GUID", err (Value.guid bad))

[<Fact>]
let ``uri is absolute and a path is not a uri`` () =
    Assert.Equal("example.com", (ok (Value.uri "https://example.com/x?y=1")).Host)
    Assert.Equal("mailto", (ok (Value.uri "mailto:a@b.c")).Scheme)
    for bad in [ ""; "example.com"; "/usr/bin"; "C:\\temp"; "c:/temp"; "http"; "://x"; "1http://x" ] do
        Assert.StartsWith("not a valid absolute URI", err (Value.uri bad))

[<Fact>]
let ``uriWithSchemes restricts the scheme`` () =
    let p = Value.uri |> Value.uriWithSchemes [ "http"; "https" ]
    Assert.Equal("https", (ok (p "HTTPS://example.com")).Scheme)
    Assert.Equal("scheme 'ftp' not allowed (expected one of: http, https)", err (p "ftp://example.com"))
    Assert.StartsWith("not a valid absolute URI", err (p "nope"))

// --- duration ---

let ms (n: float) = TimeSpan.FromMilliseconds n

[<Fact>]
let ``duration accepts units from largest to smallest`` () =
    Assert.Equal(TimeSpan.FromSeconds 5.0, ok (Value.duration "5s"))
    Assert.Equal(ms 250.0, ok (Value.duration "250ms"))
    Assert.Equal(TimeSpan(1, 30, 0), ok (Value.duration "1h30m"))
    Assert.Equal(TimeSpan.FromDays 2.0, ok (Value.duration "2d"))
    Assert.Equal(TimeSpan(1, 2, 3, 4, 5), ok (Value.duration "1d2h3m4s5ms"))
    Assert.Equal(TimeSpan(1, 30, 0), ok (Value.duration "1.5h"))
    Assert.Equal(ms 500.0, ok (Value.duration "0.5s"))
    Assert.Equal(TimeSpan.Zero, ok (Value.duration "0s"))

[<Fact>]
let ``duration rejects the rest with a reason`` () =
    Assert.Equal("missing unit (use d, h, m, s or ms, e.g. 5s)", err (Value.duration "5"))
    Assert.Equal("missing unit (use d, h, m, s or ms, e.g. 5s)", err (Value.duration "1h30"))
    Assert.Equal("unit 'h' given twice", err (Value.duration "1h2h"))
    Assert.Equal("units must go from largest to smallest (e.g. 1h30m)", err (Value.duration "30m1h"))
    Assert.Equal("unknown unit 'x' (use d, h, m, s or ms)", err (Value.duration "5x"))
    Assert.Equal("unknown unit 'S' (use d, h, m, s or ms)", err (Value.duration "5S"))
    Assert.Equal("duration is too large", err (Value.duration "99999999999999999999d"))
    Assert.Equal("duration is too large", err (Value.duration "9999999999d"))
    Assert.StartsWith("expected a duration", err (Value.duration ""))
    for bad in [ "s"; "-5s"; "1.s"; "1..5s"; "1h 30m"; "1h,30m" ] do
        Assert.StartsWith("not a valid duration (expected a duration", err (Value.duration bad))
    for bad in [ "5 s"; "1:30" ] do
        Assert.StartsWith("missing unit", err (Value.duration bad))

[<Fact>]
let ``durationOrSeconds takes a bare number as seconds`` () =
    Assert.Equal(TimeSpan.FromSeconds 90.0, ok (Value.durationOrSeconds "90"))
    Assert.Equal(ms 1500.0, ok (Value.durationOrSeconds "1.5"))
    Assert.Equal(TimeSpan(0, 5, 0), ok (Value.durationOrSeconds "5m"))
    Assert.Equal("unknown unit 'x' (use d, h, m, s or ms)", err (Value.durationOrSeconds "5x"))

[<Fact>]
let ``timeSpan reads a clock time`` () =
    Assert.Equal(TimeSpan(1, 30, 0), ok (Value.timeSpan "01:30:00"))
    Assert.Equal(TimeSpan(2, 0, 0, 0), ok (Value.timeSpan "2.00:00:00"))
    Assert.Equal(TimeSpan(0, 23, 59, 59, 500), ok (Value.timeSpan "23:59:59.5"))
    Assert.Equal("hours must be 0-23, minutes and seconds 0-59", err (Value.timeSpan "24:00:00"))
    Assert.Equal("hours must be 0-23, minutes and seconds 0-59", err (Value.timeSpan "00:60:00"))
    for bad in [ ""; "1:30"; "1:2:3"; "aa:bb:cc"; "01:30:00:00"; "01:30:00."; "-01:00:00"; "1.2.3:00:00" ] do
        Assert.StartsWith("not a valid time span", err (Value.timeSpan bad))

[<Fact>]
let ``duration is culture invariant`` () =
    for c in cultures do
        withCulture c (fun () ->
            Assert.Equal(TimeSpan(1, 30, 0), ok (Value.duration "1.5h"))
            Assert.Equal(ms 500.0, ok (Value.durationOrSeconds "0.5"))
            Assert.True(Result.isError (Value.duration "1,5h")))

// --- date and time ---

[<Fact>]
let ``date is yyyy-MM-dd and checks the calendar`` () =
    Assert.Equal(DateTime(2026, 12, 4), ok (Value.date "2026-12-04"))
    Assert.Equal(DateTime(2024, 2, 29), ok (Value.date "2024-02-29"))
    Assert.Equal(DateTime(1, 1, 1), ok (Value.date "0001-01-01"))
    Assert.Equal(DateTime(9999, 12, 31), ok (Value.date "9999-12-31"))
    Assert.Equal("not a valid date (that day does not exist)", err (Value.date "2026-02-30"))
    Assert.Equal("not a valid date (that day does not exist)", err (Value.date "2025-02-29"))
    Assert.Equal("not a valid date (that day does not exist)", err (Value.date "2026-13-01"))
    Assert.Equal("not a valid date (that day does not exist)", err (Value.date "0000-01-01"))
    for bad in [ ""; "2026-1-4"; "26-12-04"; "2026/12/04"; "20261204"; "2026-12-04T10:00"; "2026-12-0x" ] do
        Assert.Equal("not a valid date (expected yyyy-MM-dd)", err (Value.date bad))

[<Fact>]
let ``dateTime reads ISO 8601 with an optional Z`` () =
    let d = ok (Value.dateTime "2026-12-04T09:30")
    Assert.Equal(DateTime(2026, 12, 4, 9, 30, 0), d)
    Assert.Equal(DateTimeKind.Unspecified, d.Kind)
    Assert.Equal(DateTime(2026, 12, 4, 9, 30, 15), ok (Value.dateTime "2026-12-04T09:30:15"))
    Assert.Equal(DateTime(2026, 12, 4, 9, 30, 15).AddTicks 1234567L, ok (Value.dateTime "2026-12-04T09:30:15.1234567"))
    let z = ok (Value.dateTime "2026-12-04T23:59:59Z")
    Assert.Equal(DateTimeKind.Utc, z.Kind)
    Assert.Equal(DateTime(2026, 12, 4, 23, 59, 59), z)
    Assert.StartsWith("has an offset", err (Value.dateTime "2026-12-04T09:30+01:00"))
    Assert.StartsWith("not a valid time", err (Value.dateTime "2026-12-04T24:00"))
    Assert.StartsWith("not a valid time", err (Value.dateTime "2026-12-04T09:60"))
    Assert.StartsWith("not a valid date", err (Value.dateTime "2026-02-30T09:30"))
    for bad in [ "2026-12-04"; "2026-12-04 09:30"; "2026-12-04T9:30"; "2026-12-04T09:30:1"; "2026-12-04T09:30:15.";
                 "2026-12-04T09:30:15.12345678"; "2026-12-04T09:30z"; "2026-12-04T09:30Zx"; "x" ] do
        Assert.True(Result.isError (Value.dateTime bad), bad)

[<Fact>]
let ``dateTimeOffset needs an explicit offset`` () =
    Assert.Equal(DateTimeOffset(2026, 12, 4, 9, 30, 0, TimeSpan.Zero), ok (Value.dateTimeOffset "2026-12-04T09:30Z"))
    Assert.Equal(DateTimeOffset(2026, 12, 4, 9, 30, 15, TimeSpan(1, 0, 0)), ok (Value.dateTimeOffset "2026-12-04T09:30:15+01:00"))
    Assert.Equal(DateTimeOffset(2026, 12, 4, 9, 30, 0, TimeSpan(-5, -30, 0)), ok (Value.dateTimeOffset "2026-12-04T09:30-05:30"))
    Assert.Equal(TimeSpan(14, 0, 0), (ok (Value.dateTimeOffset "2026-12-04T09:30+14:00")).Offset)
    Assert.Equal("missing offset (add Z or +hh:mm)", err (Value.dateTimeOffset "2026-12-04T09:30"))
    for bad in [ "2026-12-04T09:30+15:00"; "2026-12-04T09:30+01:60"; "2026-12-04T09:30+0100"; "2026-12-04T09:30+1:00"; "2026-12-04" ] do
        Assert.True(Result.isError (Value.dateTimeOffset bad), bad)

[<Fact>]
let ``date and time parsers are culture invariant`` () =
    for c in cultures do
        withCulture c (fun () ->
            Assert.Equal(DateTime(2026, 12, 4), ok (Value.date "2026-12-04"))
            Assert.Equal(DateTime(2026, 12, 4, 9, 30, 15, 500), ok (Value.dateTime "2026-12-04T09:30:15.5"))
            Assert.Equal(DateTimeOffset(2026, 12, 4, 9, 30, 0, TimeSpan.Zero), ok (Value.dateTimeOffset "2026-12-04T09:30Z")))

// --- byte sizes ---

[<Fact>]
let ``size reads SI, binary and single letter units`` () =
    Assert.Equal(512L, ok (Value.size "512"))
    Assert.Equal(512L, ok (Value.size "512B"))
    Assert.Equal(512L, ok (Value.size "512b"))
    Assert.Equal(10_000_000L, ok (Value.size "10MB"))
    Assert.Equal(10_000_000L, ok (Value.size "10mb"))
    Assert.Equal(1000L, ok (Value.size "1kB"))
    Assert.Equal(1000L, ok (Value.size "1KB"))
    Assert.Equal(1024L, ok (Value.size "1KiB"))
    Assert.Equal(1024L, ok (Value.size "1kib"))
    Assert.Equal(524288L, ok (Value.size "512k"))
    Assert.Equal(524288L, ok (Value.size "512K"))
    Assert.Equal(1610612736L, ok (Value.size "1.5GiB"))
    Assert.Equal(1500000000L, ok (Value.size "1.5GB"))
    Assert.Equal(1099511627776L, ok (Value.size "1TiB"))
    Assert.Equal(1125899906842624L, ok (Value.size "1p"))
    Assert.Equal(0L, ok (Value.size "0"))

[<Fact>]
let ``sizeWith decides what the single letters mean`` () =
    Assert.Equal(512000L, ok (Value.sizeWith SizeBase.Si "512k"))
    Assert.Equal(524288L, ok (Value.sizeWith SizeBase.Binary "512k"))
    Assert.Equal(512000L, ok (Value.sizeWith SizeBase.Si "512KB"))
    Assert.Equal(524288L, ok (Value.sizeWith SizeBase.Si "512KiB"))

[<Fact>]
let ``size rejects what is not a whole number of bytes`` () =
    Assert.Equal(9223372036854775807L, ok (Value.size "9223372036854775807"))
    Assert.Equal("size is too large", err (Value.size "9223372036854775808"))
    Assert.Equal("size is too large", err (Value.size "9000PiB"))
    Assert.Equal("size is too large", err (Value.size "99999999999999999999"))
    Assert.Equal("not a whole number of bytes", err (Value.size "1.5B"))
    Assert.Equal("not a whole number of bytes", err (Value.size "1.0001KB"))
    Assert.Equal("too many decimal places (at most 9)", err (Value.size "1.0000000001GB"))
    Assert.StartsWith("unknown size unit 'XB'", err (Value.size "10XB"))
    Assert.StartsWith("unknown size unit 'Mi'", err (Value.size "10Mi"))
    for bad in [ ""; "MB"; "-1MB"; "1.MB"; "1 MB"; ".5MB"; "1MB!" ] do
        Assert.StartsWith("not a valid size", err (Value.size bad))

[<Fact>]
let ``size is culture invariant`` () =
    for c in cultures do
        withCulture c (fun () ->
            Assert.Equal(1610612736L, ok (Value.size "1.5GiB"))
            Assert.True(Result.isError (Value.size "1,5GiB")))

// --- value names and hints ---

[<Fact>]
let ``typedWith sets the value name and hint unless the arg has its own`` () =
    let plain = Arg.create "t" |> Arg.long "timeout" |> Arg.typedWith Value.Described.duration
    Assert.Equal(Some "DURATION", plain.Arg.ValueName)
    let named = Arg.create "t" |> Arg.long "timeout" |> Arg.valueName "WAIT" |> Arg.typedWith Value.Described.duration
    Assert.Equal(Some "WAIT", named.Arg.ValueName)
    let hinted = Value.describe "F" (Some FilePath) Value.string
    let a = Arg.create "f" |> Arg.long "f" |> Arg.parserWith hinted
    Assert.Equal(Some FilePath, a.ValueHint)
    let b = Arg.create "f" |> Arg.long "f" |> Arg.valueHint DirPath |> Arg.parserWith hinted
    Assert.Equal(Some DirPath, b.ValueHint)
    let existing = Arg.create "n" |> Arg.long "n"
    Assert.Equal(None, existing.ValueName)

[<Fact>]
let ``new parsers work through Command and show their name in help`` () =
    let timeout = Arg.create "timeout" |> Arg.long "timeout" |> Arg.typedWith Value.Described.duration
    let size = Arg.create "size" |> Arg.long "max-size" |> Arg.typedWith Value.Described.size
    let cmd = Command.create "app" |> Command.argKey timeout |> Command.argKey size
    match Command.tryParse [ "--timeout"; "1h30m"; "--max-size"; "1.5GiB" ] cmd with
    | Ok m ->
        Assert.Equal(TimeSpan(1, 30, 0), Matches.get timeout m)
        Assert.Equal(1610612736L, Matches.get size m)
    | Error e -> failwith (ParseError.render e)
    match Command.tryParse [ "--timeout"; "5" ] cmd with
    | Error e ->
        Assert.Contains("invalid value '5' for '--timeout': missing unit (use d, h, m, s or ms, e.g. 5s)", ParseError.render e)
    | Ok _ -> failwith "expected an error"
    match Command.tryParse [ "--help" ] cmd with
    | Error(DisplayHelpText t) ->
        Assert.Contains("--timeout <DURATION>", t)
        Assert.Contains("--max-size <SIZE>", t)
    | _ -> failwith "expected help"
