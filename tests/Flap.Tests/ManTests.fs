module Flap.Tests.ManTests

open Xunit
open Flap
open Flap.Tests.DocsFixture

let opts = ManOptions.create "2026-12-04"
let pages o = Docs.manPages o (App.ofCommand app) |> dict

[<Fact>]
let ``one page per visible command`` () =
    Assert.Equal<string list>([ "greet.1"; "greet-send.1" ], Docs.manPages opts (App.ofCommand app) |> List.map fst)

[<Fact>]
let ``hidden commands get a page with includeHidden`` () =
    Assert.Equal<string list>(
        [ "greet.1"; "greet-send.1"; "greet-debug.1" ],
        Docs.manPages (opts |> ManOptions.includeHidden) (App.ofCommand app) |> List.map fst)

[<Fact>]
let ``root page snapshot`` () = checkSnapshot "greet.1" (pages opts).["greet.1"]

[<Fact>]
let ``subcommand page snapshot`` () = checkSnapshot "greet-send.1" (pages opts).["greet-send.1"]

[<Fact>]
let ``root page with hidden items snapshot`` () =
    checkSnapshot "greet-hidden.1" (pages (opts |> ManOptions.includeHidden)).["greet.1"]

[<Fact>]
let ``single page snapshot`` () = checkSnapshot "greet-all.1" (Docs.man opts (App.ofCommand app))

[<Fact>]
let ``hidden args, commands and values are left out by default`` () =
    let p = (pages opts).["greet.1"]
    Assert.DoesNotContain("trace", p)
    Assert.DoesNotContain("secret", p)
    Assert.DoesNotContain("greet\\-debug", p)
    Assert.DoesNotContain("greet-debug", Docs.man opts (App.ofCommand app))

[<Fact>]
let ``header takes section, date, manual and source from the options`` () =
    let o = ManOptions.create "1999-01-02" |> ManOptions.section 8 |> ManOptions.manual "Admin" |> ManOptions.source "Acme 9"
    let p = Docs.man o (App.ofCommand app)
    Assert.StartsWith(".TH \"GREET\" 8 \"1999-01-02\" \"Acme 9\" \"Admin\"\n", p)
    Assert.Contains("\\fBgreet\\-send\\fR(8)", (Docs.manPages o (App.ofCommand app) |> dict).["greet.8"])
    Assert.Equal("greet-send.8", Docs.manPages o (App.ofCommand app) |> List.map fst |> List.item 1)

[<Fact>]
let ``the synopsis is the usage line, required options included`` () =
    Assert.Contains(
        "\\fBgreet\\fR \\fB\\-\\-name\\fR <\\fINAME\\fR> [\\fIOPTIONS\\fR] [<\\fIFILE\\fR>]... [COMMAND]\n",
        (pages opts).["greet.1"])
    Assert.Contains("<\\fB\\-\\-by\\-post\\fR|\\fB\\-\\-by\\-mail\\fR>", (pages opts).["greet-send.1"])

[<Fact>]
let ``sections follow the man page order`` () =
    let p = (pages opts).["greet.1"]
    let order =
        [ "NAME"; "SYNOPSIS"; "DESCRIPTION"; "ARGUMENTS"; "OPTIONS"; "SUBCOMMANDS"; "EXAMPLES"; "ENVIRONMENT"
          "EXIT STATUS"; "VERSION"; "AUTHOR"; "SEE ALSO" ]
        |> List.map (fun s -> p.IndexOf(".SH " + s + "\n"))
    Assert.DoesNotContain(-1, order)
    Assert.Equal<int list>(List.sort order, order)

[<Fact>]
let ``see also links the parent and the subcommands`` () =
    Assert.Contains(".SH SEE ALSO\n\\fBgreet\\-send\\fR(1)", (pages opts).["greet.1"])
    Assert.Contains(".SH SEE ALSO\n\\fBgreet\\fR(1)", (pages opts).["greet-send.1"])

[<Fact>]
let ``the exit statuses are 0 and 2`` () =
    let p = (pages opts).["greet.1"]
    Assert.Contains(".TP\n\\fB0\\fR\n", p)
    Assert.Contains(".TP\n\\fB2\\fR\n", p)

// ---- escaping

let tricky =
    Command.create "my-tool"
    |> Command.about ".starts with a dot"
    |> Command.longAbout "'starts with a quote\n.macro\nback\\slash and \"quotes\""
    |> Command.arg (Arg.create "x" |> Arg.long "dry-run" |> Arg.flag |> Arg.help ".dot first\n'tick first\n\\fBnot bold\\fR")
    |> Command.example ".hidden-dot --flag" "'desc"

[<Fact>]
let ``a line that starts with a dot or an apostrophe is guarded`` () =
    let p = Docs.man opts (App.ofCommand tricky)
    Assert.Contains("\n\\&.macro\n", p)
    Assert.Contains("\n\\&'starts with a quote\n", p)
    Assert.Contains("\n\\&.dot first\n\\&'tick first\n", p)
    Assert.Contains("\n\\&'desc\n", p)
    Assert.Contains("\n\\&.hidden\\-dot \\-\\-flag\n", p)

[<Fact>]
let ``backslashes are escaped and cannot start an escape sequence`` () =
    let p = Docs.man opts (App.ofCommand tricky)
    Assert.Contains("back\\eslash", p)
    Assert.Contains("\\e" + "fBnot bold\\e" + "fR", p)

[<Fact>]
let ``hyphens in names are minus signs`` () =
    let p = Docs.man opts (App.ofCommand tricky)
    Assert.Contains("\\fB\\-\\-dry\\-run\\fR", p)
    Assert.Contains(".SH NAME\nmy\\-tool \\- ", p)
    Assert.StartsWith(".TH \"MY\\-TOOL\" 1", p)

[<Fact>]
let ``quotes in header values are escaped`` () =
    let p = Docs.man (ManOptions.create "a \"b\"") (App.ofCommand tricky)
    Assert.Contains("\"a \\(dqb\\(dq\"", p)

[<Fact>]
let ``output is deterministic`` () = Assert.Equal(Docs.man opts (App.ofCommand app), Docs.man opts (App.ofCommand app))
