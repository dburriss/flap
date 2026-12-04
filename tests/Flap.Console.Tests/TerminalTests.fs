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

let private fake (level: ColourLevel) =
    let log = System.Collections.Generic.List<string>()

    let term =
        { Write = log.Add
          Width = fun () -> 80
          IsTty = true
          SupportsColour = (level <> NoColour)
          ColourLevel = level }

    term, (fun () -> String.Join("", log))

let private warn = Style.empty |> Style.bold |> Style.fg (Rgb(255uy, 136uy, 0uy))

[<Fact>]
let ``print writes plain text when colour is not supported`` () =
    let term, out = fake NoColour
    Terminal.print term warn "careful"
    Assert.Equal("careful", out ())

[<Fact>]
let ``print writes styled text at true colour`` () =
    let term, out = fake TrueColour
    Terminal.print term warn "careful"
    Assert.Equal(Style.render warn "careful", out ())

[<Fact>]
let ``print downgrades to the terminal's colour level`` () =
    let term, out = fake Colour256
    Terminal.print term warn "careful"
    Assert.Equal("\u001b[1;38;5;208mcareful\u001b[0m", out ())
    let term16, out16 = fake Colour16
    Terminal.print term16 warn "careful"
    Assert.Equal("\u001b[1;33mcareful\u001b[0m", out16 ())

[<Fact>]
let ``println appends a newline, also when plain`` () =
    let term, out = fake NoColour
    Terminal.println term warn "a"
    Terminal.println term Style.empty "b"
    Assert.Equal("a\nb\n", out ())
    let termC, outC = fake Colour16
    Terminal.println termC (Style.empty |> Style.fg Red) "x"
    Assert.Equal("\u001b[31mx\u001b[0m\n", outC ())

[<Fact>]
let ``printMarkup writes plain text when colour is off`` () =
    let term, out = fake NoColour
    Terminal.printMarkup term "[bold red]Error:[/] file [underline]x[/] not found"
    Assert.Equal("Error: file x not found", out ())

[<Fact>]
let ``printMarkup renders at the terminal's colour level`` () =
    let term, out = fake Colour16
    Terminal.printMarkup term "[#ff8800]warm[/]"
    Assert.Equal("\u001b[33mwarm\u001b[0m", out ())
    let termT, outT = fake TrueColour
    Terminal.printMarkup termT "[#ff8800]warm[/]"
    Assert.Equal("\u001b[38;2;255;136;0mwarm\u001b[0m", outT ())

[<Fact>]
let ``printlnMarkup appends a newline`` () =
    let term, out = fake NoColour
    Terminal.printlnMarkup term "[bold]a[/]"
    Terminal.printlnMarkup term "b"
    Assert.Equal("a\nb\n", out ())

[<Fact>]
let ``printMarkup keeps invalid markup as literal text`` () =
    let term, out = fake TrueColour
    Terminal.printMarkup term "a [foo] b"
    Assert.Equal("a [foo] b", out ())

[<Fact>]
let ``printMarkup with an escaped name cannot inject styling`` () =
    let term, out = fake TrueColour
    Terminal.printMarkup term ("file " + Markup.escape "[red]x[/]")
    Assert.Equal("file [red]x[/]", out ())
