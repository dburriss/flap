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
