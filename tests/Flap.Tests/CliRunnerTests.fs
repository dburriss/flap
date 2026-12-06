module Flap.Tests.CliRunnerTests

open Xunit
open Flap
open Flap.Console
open Flap.Testing
open Flap.Tests.DocsFixture

let private hello =
    Command.create "hello"
    |> Command.arg (Arg.create "name" |> Arg.long "name" |> Arg.env "HELLO_NAME" |> Arg.defaultValue "world")
    |> Command.handler (fun ctx ->
        ctx.Out("Hello, " + (Matches.tryString "name" ctx.Leaf |> Option.defaultValue "?") + "!\n")
        ctx.Err "a note\n"
        3)

[<Fact>]
let ``run gives exit code and the two streams apart`` () =
    let r = Cli.run Cli.defaults [ "--name"; "Ada" ] (App.ofCommand hello)
    Assert.Equal(3, r.ExitCode)
    Assert.Equal("Hello, Ada!\n", r.Stdout)
    Assert.Equal("a note\n", r.Stderr)

[<Fact>]
let ``parsed holds the matches the handler saw`` () =
    let r = Cli.run Cli.defaults [ "--name"; "Ada" ] (App.ofCommand hello)
    match r.Parsed with
    | Ok m -> Assert.Equal(Some "Ada", Matches.tryString "name" m)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``the environment is an input and the process environment is ignored`` () =
    System.Environment.SetEnvironmentVariable("HELLO_NAME", "FromProcess")
    try
        Assert.Equal("Hello, world!\n", (Cli.run Cli.defaults [] (App.ofCommand hello)).Stdout)
        let r = Cli.run (Cli.defaults |> Cli.withEnv [ "HELLO_NAME", "Grace" ]) [] (App.ofCommand hello)
        Assert.Equal("Hello, Grace!\n", r.Stdout)
    finally
        System.Environment.SetEnvironmentVariable("HELLO_NAME", null)

[<Fact>]
let ``a usage error goes to stderr with exit code 2`` () =
    let r = Cli.run Cli.defaults [ "--bogus" ] (App.ofCommand hello)
    Assert.Equal(2, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.StartsWith("error: unexpected argument '--bogus' found", r.Stderr)

[<Fact>]
let ``help and version go to stdout with exit code 0`` () =
    let c = hello |> Command.version "1.0.0"
    let h = Cli.run Cli.defaults [ "--help" ] (App.ofCommand c)
    Assert.Equal(0, h.ExitCode)
    Assert.StartsWith("Usage: hello", h.Stdout.TrimStart())
    Assert.Equal("hello 1.0.0\n", (Cli.run Cli.defaults [ "--version" ] (App.ofCommand c)).Stdout)

[<Fact>]
let ``the width is fixed and wraps help`` () =
    let c = hello |> Command.about "one two three four five six seven eight nine ten eleven twelve"
    let lines (w: int) = (Cli.run (Cli.defaults |> Cli.withWidth w) [ "--help" ] (App.ofCommand c)).Stdout.Split('\n')
    Assert.True(lines 30 |> Array.forall (fun l -> l.Length <= 30))
    Assert.True((lines 30).Length > (lines 200).Length)

[<Fact>]
let ``colour is off by default and fixed when asked for`` () =
    let plain = (Cli.run Cli.defaults [ "--bogus" ] (App.ofCommand hello)).Stderr
    Assert.False(plain.Contains "\u001b")
    for level in [ Colour16; Colour256; TrueColour ] do
        let r = Cli.run (Cli.defaults |> Cli.withColour level) [ "--bogus" ] (App.ofCommand hello)
        Assert.True(r.Stderr.Contains "\u001b[")
    // the same level whatever the process environment says
    let a = (Cli.run (Cli.defaults |> Cli.withColour TrueColour) [ "--bogus" ] (App.ofCommand hello)).Stderr
    let b = (Cli.run (Cli.defaults |> Cli.withColour TrueColour |> Cli.withEnv [ "TERM", "dumb" ]) [ "--bogus" ] (App.ofCommand hello)).Stderr
    Assert.Equal(a, b)

[<Fact>]
let ``colour levels differ in the codes they use`` () =
    let at level =
        (Cli.run (Cli.defaults |> Cli.withColour level |> Cli.withTheme Theme.cyberpunk) [ "--bogus" ] (App.ofCommand hello)).Stderr
    Assert.True((at TrueColour).Contains "38;2;")
    Assert.False((at Colour256).Contains "38;2;")

[<Fact>]
let ``the theme is an input`` () =
    let at t = (Cli.run (Cli.defaults |> Cli.withColour TrueColour |> Cli.withTheme t) [ "--bogus" ] (App.ofCommand hello)).Stderr
    Assert.NotEqual<string>(at Theme.cyberpunk, at Theme.coffee)

[<Fact>]
let ``same input gives the same output`` () =
    let go () = Cli.run (Cli.defaults |> Cli.withColour Colour256) [ "send"; "--bogus" ] (App.ofCommand app)
    Assert.Equal(go (), go ())

[<Fact>]
let ``a handler that throws is an error, not an exception`` () =
    let c = Command.create "boom" |> Command.handler (fun _ -> failwith "kaput")
    let r = Cli.run Cli.defaults [] (App.ofCommand c)
    Assert.Equal(1, r.ExitCode)
    Assert.Contains("kaput", r.Stderr)

[<Fact>]
let ``a task handler runs`` () =
    let c =
        Command.create "t"
        |> Command.handlerTask (fun ctx -> task {
            ctx.Out "async\n"
            return 7 })
    let r = Cli.run Cli.defaults [] (App.ofCommand c)
    Assert.Equal(7, r.ExitCode)
    Assert.Equal("async\n", r.Stdout)

[<Fact>]
let ``parse runs no handler and takes config`` () =
    let c = hello |> Command.handler (fun _ -> failwith "must not run")
    let cfg = Config.ofList "test" [ "name", [ "FromConfig" ] ]
    match Cli.parseWith cfg Cli.defaults [] (App.ofCommand c) with
    | Ok m -> Assert.Equal(Some "FromConfig", Matches.tryString "name" m)
    | Error e -> failwith (ParseError.render e)
    match Cli.parse Cli.defaults [ "--bogus" ] (App.ofCommand c) with
    | Error(UnknownArgument _) -> ()
    | _ -> failwith "expected UnknownArgument"
