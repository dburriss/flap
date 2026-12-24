/// The display highlight group: `json`, `yaml` and `markdown`. Each reads a document from stdin and prints it with
/// Flap.Console's highlighter, on stdout with the colour `Env` gives stdout, so piped output is the document
/// unchanged. Nothing on stdin from a terminal is a usage error rather than a wait for typing. The highlighters
/// are lenient, so invalid JSON or YAML is shown as it is, not rejected.
module Flap.Cli.Tests.HighlightTests

open System.IO
open Xunit
open Flap
open Flap.Testing
open Flap.Cli
open Flap.Cli.Tests.TestCli

let private snapshots = Path.Combine(__SOURCE_DIRECTORY__, "snapshots")
let private plain = Snapshot.options snapshots
let private escaped = Snapshot.options snapshots |> Snapshot.withColour Escaped

/// A coloured terminal on stdout and stderr.
let private colourTty = world |> withTty |> withEnv [ "COLORTERM", "truecolor" ]

/// Coloured capability, but stdout is piped (the case of `flap json < file > out`).
let private colourPiped = world |> withEnv [ "COLORTERM", "truecolor" ]

let private json = """{"name":"flap","n":[1,2.5],"ok":true,"none":null}"""
let private jsonLines = [ json ]
let private yaml = [ "name: flap"; "count: 3"; "# a comment"; "tags: [cli, \"fast\"]"; "ok: true" ]
let private markdown = [ "# Title"; ""; "Some *emphasis* and **strong** text, `code`."; ""; "- one"; "- two" ]

let private jsonArgv = [ "json" ]
let private yamlArgv = [ "yaml" ]
let private markdownArgv = [ "markdown" ]

let private documents : (string list * string list) list =
    [ jsonArgv, jsonLines; yamlArgv, yaml; markdownArgv, markdown ]

// ---- plain output and the snapshots ----------------------------------------------------------------------

[<Fact>]
let ``json with no colour prints the document and matches the snapshot`` () =
    let r = run (world |> withStdin jsonLines) jsonArgv Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(json + "\n", r.Stdout)
    Snapshot.verify plain "highlight-json-plain.txt" r.Stdout

[<Fact>]
let ``json --pretty lays the document out with two spaces and matches the snapshot`` () =
    let r = run (world |> withStdin jsonLines) (jsonArgv @ [ "--pretty" ]) Cli.app
    Assert.Equal(0, r.ExitCode)
    Snapshot.verify plain "highlight-json-pretty-plain.txt" r.Stdout

[<Fact>]
let ``yaml with no colour prints the document and matches the snapshot`` () =
    let r = run (world |> withStdin yaml) yamlArgv Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(String.concat "\n" yaml + "\n", r.Stdout)
    Snapshot.verify plain "highlight-yaml-plain.txt" r.Stdout

[<Fact>]
let ``markdown with no colour prints the document and matches the snapshot`` () =
    let r = run (world |> withStdin markdown) markdownArgv Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(String.concat "\n" markdown + "\n", r.Stdout)
    Snapshot.verify plain "highlight-markdown-plain.txt" r.Stdout

// ---- coloured output (a terminal with truecolor) ----------------------------------------------------------

[<Fact>]
let ``json on a coloured terminal matches the snapshot with colour shown`` () =
    let r = run (colourTty |> withStdin jsonLines) jsonArgv Cli.app
    Assert.True(hasEscape r.Stdout)
    Snapshot.verify escaped "highlight-json-colour.txt" r.Stdout

[<Fact>]
let ``yaml on a coloured terminal matches the snapshot with colour shown`` () =
    let r = run (colourTty |> withStdin yaml) yamlArgv Cli.app
    Assert.True(hasEscape r.Stdout)
    Snapshot.verify escaped "highlight-yaml-colour.txt" r.Stdout

[<Fact>]
let ``markdown on a coloured terminal matches the snapshot with colour shown`` () =
    let r = run (colourTty |> withStdin markdown) markdownArgv Cli.app
    Assert.True(hasEscape r.Stdout)
    Snapshot.verify escaped "highlight-markdown-colour.txt" r.Stdout

// ---- piped output and the colour switches -----------------------------------------------------------------

[<Fact>]
let ``piped output of every highlight command has no escape sequences`` () =
    for argv, lines in documents do
        let r = run (colourPiped |> withStdin lines) argv Cli.app
        Assert.Equal(0, r.ExitCode)
        Assert.False(hasEscape r.Stdout, String.concat " " argv)

[<Fact>]
let ``NO_COLOR and --no-color turn the colour off on a terminal`` () =
    for argv, lines in documents do
        let noEnv = colourTty |> withEnv [ "NO_COLOR", "1" ] |> withStdin lines
        let noFlag = colourTty |> withStdin lines
        Assert.False(hasEscape (run noEnv argv Cli.app).Stdout, String.concat " " argv)
        Assert.False(hasEscape (run noFlag ("--no-color" :: argv) Cli.app).Stdout, String.concat " " argv)

// ---- empty and invalid input -----------------------------------------------------------------------------

[<Fact>]
let ``empty stdin prints nothing and is exit 0`` () =
    for argv, _ in documents do
        let r = run (world |> withStdin []) argv Cli.app
        Assert.Equal(0, r.ExitCode)
        Assert.Equal("", r.Stdout)

[<Fact>]
let ``invalid JSON and YAML are shown as they are, not rejected`` () =
    let badJson = [ "{\"a\": [1, 2"; "}}" ]
    let r = run (world |> withStdin badJson) jsonArgv Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal(String.concat "\n" badJson + "\n", r.Stdout)

    let badYaml = [ "key: [unclosed"; "  - \"open quote" ]
    let y = run (world |> withStdin badYaml) yamlArgv Cli.app
    Assert.Equal(0, y.ExitCode)
    Assert.Equal(String.concat "\n" badYaml + "\n", y.Stdout)

[<Fact>]
let ``json --pretty on invalid JSON still prints and is exit 0`` () =
    let r = run (world |> withStdin [ "[1,{\"a\":" ]) (jsonArgv @ [ "--pretty" ]) Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.False(System.String.IsNullOrEmpty r.Stdout)

// ---- errors -----------------------------------------------------------------------------------------------

let private errorText (r: CliResult) : string = "exit " + string r.ExitCode + "\n" + r.Stderr

[<Fact>]
let ``with no input and a terminal on stdin, each highlight command is a usage error`` () =
    let cases =
        [ "json-no-input", jsonArgv
          "yaml-no-input", yamlArgv
          "markdown-no-input", markdownArgv ]
    for name, argv in cases do
        let r = run (world |> withTty) argv Cli.app
        Assert.Equal("", r.Stdout)
        Snapshot.verify plain ("highlight-errors/" + name + ".txt") (errorText r)

[<Fact>]
let ``an option the command does not have is exit 2`` () =
    let r = run (world |> withStdin jsonLines) (jsonArgv @ [ "--indent"; "4" ]) Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Equal("", r.Stdout)
