module Flap.Demo.Tests.ViewTests

open Xunit
open Flap.Console
open Flap.Testing
open Demo.Domain
open Flap.Demo.Tests.Fakes

let private json = """{"name": "flap", "n": [1, 2.5], "ok": true, "none": null}"""
let private yaml = "# config\nname: flap\nlist: [a, b]\nok: true\n"
let private markdown = "# Title\n\nSome **bold** text, `code` and a [link](https://x.y).\n\n- one\n- two\n"

let private world () =
    let w = World()
    w.Files.["a.json"] <- json
    w.Files.["b.yml"] <- yaml
    w.Files.["c.md"] <- markdown
    w

[<Fact>]
let ``view highlights JSON in the theme when stdout is coloured, and the text is unchanged`` () =
    let r = Cli.run (Cli.defaults |> Cli.withColour TrueColour) [ "view"; "a.json" ] (world().App)
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("\u001b[", r.Stdout)
    Assert.Equal(json + "\n", Width.stripAnsi r.Stdout)

[<Fact>]
let ``view highlights YAML too`` () =
    let r = Cli.run (Cli.defaults |> Cli.withColour TrueColour) [ "view"; "b.yml" ] (world().App)
    Assert.Contains("\u001b[", r.Stdout)
    Assert.Equal(yaml, Width.stripAnsi r.Stdout)

[<Fact>]
let ``view highlights Markdown, and the text is unchanged`` () =
    let r = Cli.run (Cli.defaults |> Cli.withColour TrueColour) [ "view"; "c.md" ] (world().App)
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("\u001b[", r.Stdout)
    Assert.Equal(markdown, Width.stripAnsi r.Stdout)

[<Fact>]
let ``stdin is Markdown when --format says so`` () =
    let w = world ()
    w.Stdin <- markdown
    let colour = Cli.defaults |> Cli.withColour TrueColour
    let asMarkdown = Cli.run colour [ "view"; "-"; "--format"; "markdown" ] w.App
    let guessed = Cli.run colour [ "view"; "-" ] w.App
    Assert.Equal(markdown, Width.stripAnsi asMarkdown.Stdout)
    // without it the text is read as YAML, which colours it differently
    Assert.NotEqual<string>(asMarkdown.Stdout, guessed.Stdout)

[<Fact>]
let ``view is plain text when stdout is not coloured`` () =
    let r = Cli.run Cli.defaults [ "view"; "b.yml" ] (world().App)
    Assert.Equal(yaml, r.Stdout)

[<Fact>]
let ``the colours follow the saved theme`` () =
    let run theme =
        let w = world ()
        w.Saved <- { Theme = Some theme }
        (Cli.run (Cli.defaults |> Cli.withColour TrueColour) [ "view"; "a.json" ] w.App).Stdout
    Assert.NotEqual<string>(run "winter", run "sand")

[<Fact>]
let ``--format wins over the extension`` () =
    let w = world ()
    w.Files.["data.txt"] <- json
    let r = Cli.run Cli.defaults [ "view"; "data.txt"; "--format"; "json"; "--pretty" ] w.App
    Assert.Equal(0, r.ExitCode)
    Assert.StartsWith("{\n  \"name\": \"flap\",", r.Stdout)

[<Fact>]
let ``the render dispatch picks the highlighter by format`` () =
    let doc format text : ViewDocument.Document = { Format = format; Text = text }
    let theme = Theme.winter
    Assert.Equal(JsonHighlight.renderThemed theme TrueColour json, Demo.Cli.ViewCli.render theme TrueColour false (doc Json json))
    Assert.Equal(YamlHighlight.renderThemed theme TrueColour yaml, Demo.Cli.ViewCli.render theme TrueColour false (doc Yaml yaml))
    Assert.Equal(MarkdownHighlight.renderThemed theme TrueColour markdown, Demo.Cli.ViewCli.render theme TrueColour false (doc Markdown markdown))
