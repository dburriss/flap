module Flap.Console.Tests.RecordingTests

open Xunit
open Flap.Console

let private sink () =
    let log = ResizeArray<string>()
    TestTerminal.make log.Add 40 true TrueColour, log

[<Fact>]
let ``tee records and still writes`` () =
    let term, log = sink ()
    let rec' = Recording.tee term
    rec'.Terminal.Write "hello "
    Terminal.println rec'.Terminal Style.empty "world"
    Assert.Equal("hello world\n", rec'.Text())
    Assert.Equal<string list>([ "hello "; "world\n" ], List.ofSeq log)

[<Fact>]
let ``capture records and writes nothing`` () =
    let term, log = sink ()
    let rec' = Recording.capture term
    rec'.Terminal.Write "quiet"
    Assert.Equal("quiet", Recording.text rec')
    Assert.Empty log

[<Fact>]
let ``the recorder keeps the terminal's settings`` () =
    let term, _ = sink ()
    let r = Recording.capture (term |> Terminal.withSize 100 30 |> Terminal.withTheme Theme.winter)
    Assert.Equal((100, 30), Terminal.size r.Terminal)
    Assert.Equal(TrueColour, r.Terminal.ColourLevel)
    Assert.Equal("winter", r.Terminal.Theme.Name)

[<Fact>]
let ``styled output is recorded with its escapes and exported plain`` () =
    let term, _ = sink ()
    let r = Recording.capture term
    Terminal.println r.Terminal (Style.empty |> Style.bold |> Style.fg Red) "failed"
    Terminal.print r.Terminal Style.empty "ok"
    Assert.Contains("\u001b[", r.Text())
    Assert.Equal("failed\nok", Recording.plain r)

[<Fact>]
let ``markup written to the terminal is exported as html`` () =
    let term, _ = sink ()
    let r = Recording.capture term
    Terminal.printlnMarkup r.Terminal "[bold red]error:[/] <file> not found"
    let html = Recording.html r
    Assert.Contains("<span", html)
    Assert.Contains("error:", html)
    Assert.Contains("&lt;file&gt; not found", html)
    Assert.False(html.Contains "\u001b")
    Assert.Equal("error: <file> not found\n", Recording.plain r)

[<Fact>]
let ``a link written to the terminal is an anchor in the html and its text in plain`` () =
    let term, _ = sink ()
    let r = Recording.capture (term |> Terminal.withLinks true)
    Terminal.printLink r.Terminal "https://example.com" "docs"
    Assert.Contains("<a href=\"https://example.com\">", Recording.html r)
    Assert.Equal("docs\n", Recording.plain r)

[<Fact>]
let ``the export uses the terminal's theme palette`` () =
    let term, _ = sink ()
    let r = Recording.capture (term |> Terminal.withTheme Theme.cyberpunk)
    Terminal.print r.Terminal (Style.empty |> Style.fg Red) "x"
    let html = Recording.html r
    Assert.Contains("background:#1a1b26", html)
    Assert.Contains("color:#f7768e", html)
    // or choose your own
    let own = Recording.htmlWith (Ansi.defaultOptions |> Ansi.withClasses) r
    Assert.Contains("class=\"fg1\"", own)

[<Fact>]
let ``htmlPage is a standalone page`` () =
    let term, _ = sink ()
    let r = Recording.capture term
    Terminal.println r.Terminal Style.empty "hi"
    let page = Recording.htmlPage r
    Assert.StartsWith("<!doctype html>", page)
    Assert.Contains("hi", page)
    Assert.Contains("<title>Terminal output</title>", Recording.htmlPageWith Ansi.defaultOptions r)
    Assert.Contains("<title>Mine</title>", Recording.htmlPageWith (Ansi.defaultOptions |> Ansi.withTitle "Mine") r)

[<Fact>]
let ``a redrawn line settles to its last frame in the exports`` () =
    let term, _ = sink ()
    let r = Recording.capture term
    r.Terminal.Write "\r\u001b[2K| Working"
    r.Terminal.Write "\r\u001b[2K/ Working"
    r.Terminal.Write "\r\u001b[2K✔ Done\n"
    Assert.Equal("✔ Done\n", Recording.plain r)
    Assert.Contains("✔ Done", Recording.html r)
    Assert.DoesNotContain("Working", Recording.html r)
    // the raw text keeps every frame
    Assert.Contains("| Working", r.Text())

[<Fact>]
let ``clear forgets what was recorded`` () =
    let term, _ = sink ()
    let r = Recording.capture term
    r.Terminal.Write "a"
    r.Clear()
    Assert.Equal("", r.Text())
    r.Terminal.Write "b"
    Assert.Equal("b", r.Text())

[<Fact>]
let ``concurrent writes are all recorded`` () =
    let term, _ = sink ()
    let r = Recording.capture term
    System.Threading.Tasks.Parallel.For(0, 200, fun _ -> r.Terminal.Write "x") |> ignore
    Assert.Equal(200, r.Text().Length)

[<Fact>]
let ``a recorded driver run exports like a snapshot`` () =
    let term, _ = sink ()
    let r = Recording.capture (term |> Terminal.withSize 30 24)
    let report = Driver.progressWith (fun () -> 0L) 0 r.Terminal (Progress.bar |> Progress.withStyle Progress.ascii)
    report 0.5
    report 1.0
    let text = Recording.plain r
    Assert.Contains("100%", text)
    Assert.DoesNotContain("50%", text)
