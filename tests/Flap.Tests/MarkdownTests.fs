module Flap.Tests.MarkdownTests

open Xunit
open Flap
open Flap.Tests.DocsFixture

let opts = MarkdownOptions.create
let files o = Docs.markdownFiles o (App.ofCommand app) |> dict

[<Fact>]
let ``one document snapshot`` () = checkSnapshot "greet.md" (Docs.markdown opts (App.ofCommand app))

[<Fact>]
let ``one document with hidden items snapshot`` () =
    checkSnapshot "greet-hidden.md" (Docs.markdown (opts |> MarkdownOptions.includeHidden) (App.ofCommand app))

[<Fact>]
let ``files snapshot`` () =
    let f = files opts
    checkSnapshot "greet-file.md" f.["greet.md"]
    checkSnapshot "greet-send-file.md" f.["greet-send.md"]

[<Fact>]
let ``one file per visible command`` () =
    Assert.Equal<string list>([ "greet.md"; "greet-send.md" ], Docs.markdownFiles opts (App.ofCommand app) |> List.map fst)
    Assert.Equal<string list>(
        [ "greet.md"; "greet-send.md"; "greet-debug.md" ],
        Docs.markdownFiles (opts |> MarkdownOptions.includeHidden) (App.ofCommand app) |> List.map fst)

[<Fact>]
let ``the index links every command to its heading anchor`` () =
    let d = Docs.markdown opts (App.ofCommand app)
    Assert.Contains("| [`greet send`](#greet-send) | Send a greeting |", d)
    Assert.Contains("\n## greet send\n", d)
    // the title must not share the root command's anchor
    Assert.StartsWith("# greet reference\n", d)

[<Fact>]
let ``the title can be set`` () =
    Assert.StartsWith("# Greet CLI\n", Docs.markdown (opts |> MarkdownOptions.title "Greet CLI") (App.ofCommand app))

[<Fact>]
let ``files link to the parent and to the subcommands`` () =
    Assert.Contains("[`send`](greet-send.md) (alias `s`)", (files opts).["greet.md"])
    Assert.Contains("Parent: [`greet`](greet.md)", (files opts).["greet-send.md"])

[<Fact>]
let ``options are a list with notes and described values nested`` () =
    let d = Docs.markdown opts (App.ofCommand app)
    Assert.Contains("- `-n, --name <NAME>` — Who to greet. *Required.* Env: `GREET_NAME`.", d)
    Assert.Contains("- `--style <STYLE>` — Output style. Default: `plain`.\n  - `plain`: Plain text (aliases: `p`)\n  - `fancy`: Boxed output", d)
    Assert.Contains("- `--[no-]colour, --[no-]color` — Colour the output", d)

[<Fact>]
let ``hidden items are marked when included and absent otherwise`` () =
    let plain = Docs.markdown opts (App.ofCommand app)
    let all = Docs.markdown (opts |> MarkdownOptions.includeHidden) (App.ofCommand app)
    Assert.DoesNotContain("--trace", plain)
    Assert.DoesNotContain("greet debug", plain)
    Assert.DoesNotContain("`secret`", plain)
    Assert.Contains("`--trace` — Trace everything. *Hidden.*", all)
    Assert.Contains("## greet debug", all)
    Assert.Contains("`secret`: Not for you *(hidden)*", all)

// ---- escaping

let tricky =
    Command.create "t"
    |> Command.about "# not a heading | pipe"
    |> Command.longAbout "- not a list\n\n1. not numbered\n\n+ plus <b>html</b> and * star and _under_ and [link](x) and \\ back"
    |> Command.arg (Arg.create "x" |> Arg.long "x" |> Arg.defaultValue "has `tick` and | pipe" |> Arg.help "a|b")
    |> Command.example "t `cmd` ```fence```" "uses ``` backticks"
    |> Command.subcommand (Command.create "s" |> Command.about "has | pipe")

[<Fact>]
let ``prose punctuation is escaped`` () =
    let d = Docs.markdown opts (App.ofCommand tricky)
    Assert.Contains("\n\\- not a list\n", d)
    Assert.Contains("\n\\1. not numbered\n", d)
    Assert.Contains("\n\\+ plus \\<b\\>html\\</b\\> and \\* star and \\_under\\_ and \\[link\\](x) and \\\\ back\n", d)
    Assert.StartsWith("# tricky".Substring(0, 0) + "# t reference\n\n\\# not a heading \\| pipe\n", d)

[<Fact>]
let ``a pipe in a table cell is escaped`` () =
    let d = Docs.markdown opts (App.ofCommand tricky)
    Assert.Contains("| [`t s`](#t-s) | has \\| pipe |", d)

[<Fact>]
let ``code spans use a longer fence than the backticks inside`` () =
    let d = Docs.markdown opts (App.ofCommand tricky)
    Assert.Contains("Default: ``has `tick` and | pipe``.", d)

[<Fact>]
let ``code blocks use a longer fence than the backticks inside`` () =
    let d = Docs.markdown opts (App.ofCommand tricky)
    Assert.Contains("\n````\n# uses ``` backticks\nt `cmd` ```fence```\n````\n", d)

// ---- replaceBetween

let s = "<!-- docs:start -->"
let e = "<!-- docs:end -->"

[<Fact>]
let ``replaceBetween swaps the marked section and keeps the markers`` () =
    let text = "intro\n" + s + "\nold\nold2\n" + e + "\noutro\n"
    Assert.Equal(Ok("intro\n" + s + "\nnew\n" + e + "\noutro\n"), Docs.replaceBetween s e "new\n" text)

[<Fact>]
let ``replaceBetween is idempotent`` () =
    let once = Docs.replaceBetween s e "a\n\nb" ("x\n" + s + "\n" + e + "\ny\n") |> Result.defaultValue ""
    Assert.Equal(Ok once, Docs.replaceBetween s e "a\n\nb" once)

[<Fact>]
let ``replaceBetween fills an empty section`` () =
    Assert.Equal(Ok(s + "\nx\n" + e), Docs.replaceBetween s e "x" (s + e))

[<Fact>]
let ``replaceBetween reports bad markers`` () =
    let isError r = match r with Error _ -> true | Ok _ -> false
    Assert.True(isError (Docs.replaceBetween s e "x" "no markers"))
    Assert.True(isError (Docs.replaceBetween s e "x" (s + " only start")))
    Assert.True(isError (Docs.replaceBetween s e "x" (e + " then " + s)))
    Assert.True(isError (Docs.replaceBetween s e "x" (s + e + s + e)))
    Assert.True(isError (Docs.replaceBetween "" e "x" e))
