module Flap.Console.Tests.TerminalTests

open System
open System.IO
open Xunit
open Flap.Console

/// These tests swap the global `Console.Out`/`Console.Error`, so they must not run alongside others.
[<CollectionDefinition("Console", DisableParallelization = true)>]
type ConsoleCollection() = class end

/// Runs `f` with stdout and stderr captured, and returns what each received.
let private capture (f: unit -> unit) : string * string =
    let out, err = Console.Out, Console.Error
    use o = new StringWriter()
    use e = new StringWriter()

    try
        Console.SetOut o
        Console.SetError e
        f ()
    finally
        Console.SetOut out
        Console.SetError err

    o.ToString(), e.ToString()

[<Collection("Console")>]
type TerminalTests() =

    [<Fact>]
    member _.``stderr terminal writes to stderr, not stdout``() =
        let stdout, stderr = capture (fun () -> (Terminal.stderr ()).Write "spinning")
        Assert.Equal("", stdout)
        Assert.Equal("spinning", stderr)

    [<Fact>]
    member _.``system terminal writes to stdout, not stderr``() =
        let stdout, stderr = capture (fun () -> (Terminal.system ()).Write "data")
        Assert.Equal("data", stdout)
        Assert.Equal("", stderr)

    [<Fact>]
    member _.``stderr terminal decides animation from stderr``() =
        let term =
            match Environment.GetEnvironmentVariable "TERM" with
            | null -> None
            | v -> Some v

        let expected = Capability.supportsAnimation (Terminal.isErrorTty ()) term
        Assert.Equal(expected, (Terminal.stderr ()).IsTty)
