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
