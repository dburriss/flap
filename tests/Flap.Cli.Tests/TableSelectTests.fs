/// `flap table --select`: pick a row from CSV on stdin (keys from the terminal) and print it on stdout in the
/// input's format. `--multi` picks several. With nobody to ask `--default ROW` is taken, or the run exits 3.
module Flap.Cli.Tests.TableSelectTests

open Xunit
open Flap.Console
open Flap.Testing
open Flap.Cli
open Flap.Cli.Display.DataInput
open Flap.Cli.Tests.TestCli

let private csv = [ "name,region,cpu"; "web,eu-west-1,40"; "db,\"us-east-1, b\",75"; "cache,eu-west-1,5" ]

/// A person at a terminal with the CSV piped in, pressing these keys.
let private picking (ks: Key list) = world |> withTty |> withKeys ks |> withStdin csv

// ---- formatRow ---------------------------------------------------------------------------------------------

[<Theory>]
[<InlineData("plain")>]
[<InlineData("with, comma")>]
[<InlineData("with \"quote\"")>]
[<InlineData("two\nlines")>]
let ``formatRow writes CSV that parseRows reads back`` (cell: string) =
    let row = [ "a"; cell; "" ]
    Assert.Equal(Ok [ row ], parseRows Delimiter.Csv [ formatRow Delimiter.Csv row ])

[<Fact>]
let ``formatRow quotes only what needs it`` () =
    Assert.Equal("a,\"b,c\",\"say \"\"hi\"\"\"", formatRow Delimiter.Csv [ "a"; "b,c"; "say \"hi\"" ])
    Assert.Equal("a;\"b;c\"", formatRow (Delimiter.Char ';') [ "a"; "b;c" ])
    Assert.Equal("a\tb", formatRow Delimiter.Tsv [ "a"; "b" ])
    Assert.Equal("a::b", formatRow (Delimiter.Text "::") [ "a"; "b" ])

// ---- picking -----------------------------------------------------------------------------------------------

[<Fact>]
let ``--select prints the row under the cursor as CSV, without the header`` () =
    let r = run (picking [ Key.Down; Key.Enter ]) [ "table"; "--select" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("db,\"us-east-1, b\",75\n", r.Stdout)

[<Fact>]
let ``--select draws the table on stderr, header and rows`` () =
    let r = run (picking [ Key.Enter ]) [ "table"; "--select"; "--title"; "Which host?" ] Cli.app
    let drawn = Width.stripAnsi r.Stderr
    Assert.Contains("Which host?", drawn)
    Assert.Contains("region", drawn)
    Assert.Contains("cache", drawn)
    Assert.Equal("web,eu-west-1,40\n", r.Stdout)

[<Fact>]
let ``--select keeps the input's separator`` () =
    let w = world |> withTty |> withKeys [ Key.Enter ] |> withStdin [ "a\tb"; "1\t2" ]
    let r = run w [ "table"; "--tsv"; "--select" ] Cli.app
    Assert.Equal("1\t2\n", r.Stdout)

[<Fact>]
let ``--select --no-header can pick the first line`` () =
    let r = run (picking [ Key.Enter ]) [ "table"; "--select"; "--no-header" ] Cli.app
    Assert.Equal("name,region,cpu\n", r.Stdout)

[<Fact>]
let ``--select sorts with the keys and prints the row picked from the sorted table`` () =
    // > sorts by the first column (cache, db, web); the cursor stays on its row (web), Home goes to the top
    let r = run (picking [ Key.Character '>'; Key.Enter ]) [ "table"; "--select" ] Cli.app
    Assert.Equal("web,eu-west-1,40\n", r.Stdout)
    let r = run (picking [ Key.Character '>'; Key.Home; Key.Enter ]) [ "table"; "--select" ] Cli.app
    Assert.Equal("cache,eu-west-1,5\n", r.Stdout)

[<Fact>]
let ``--select --multi prints each chosen row in list order`` () =
    let ks = [ Key.Down; Key.Down; Key.Character ' '; Key.Up; Key.Up; Key.Character ' '; Key.Enter ]
    let r = run (picking ks) [ "table"; "--select"; "--multi" ] Cli.app
    Assert.Equal("web,eu-west-1,40\ncache,eu-west-1,5\n", r.Stdout)

[<Fact>]
let ``--select --multi with none chosen prints the row under the cursor`` () =
    let r = run (picking [ Key.Down; Key.Enter ]) [ "table"; "--select"; "--multi" ] Cli.app
    Assert.Equal("db,\"us-east-1, b\",75\n", r.Stdout)

[<Fact>]
let ``--default starts the cursor on that row`` () =
    let r = run (picking [ Key.Enter ]) [ "table"; "--select"; "--default"; "3" ] Cli.app
    Assert.Equal("cache,eu-west-1,5\n", r.Stdout)

[<Fact>]
let ``Escape and Ctrl+C cancel with exit 130`` () =
    Assert.Equal(130, (run (picking [ Key.Escape ]) [ "table"; "--select" ] Cli.app).ExitCode)
    let r = run (picking [ Key.Ctrl 'c' ]) [ "table"; "--select" ] Cli.app
    Assert.Equal(130, r.ExitCode)
    Assert.Equal("", r.Stdout)

[<Fact>]
let ``--clear erases the answered line`` () =
    let r = run (picking [ Key.Enter ]) [ "table"; "--select"; "--clear" ] Cli.app
    Assert.EndsWith("\u001b[1A\r\u001b[2K", r.Stderr)

// ---- nobody to ask -----------------------------------------------------------------------------------------

[<Fact>]
let ``with nobody to ask --default is printed, or the run exits 3`` () =
    let nobody = world |> withStdin csv
    let r = run nobody [ "table"; "--select"; "--default"; "2" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("db,\"us-east-1, b\",75\n", r.Stdout)
    let r = run nobody [ "table"; "--select" ] Cli.app
    Assert.Equal(3, r.ExitCode)
    Assert.Equal("", r.Stdout)
    let r = run nobody [ "table"; "--select"; "--default"; "2"; "--fail-if-no-tty" ] Cli.app
    Assert.Equal(3, r.ExitCode)

[<Fact>]
let ``--multi with nobody to ask prints every --default row`` () =
    let r = run (world |> withStdin csv) [ "table"; "--select"; "--multi"; "--default"; "3"; "--default"; "1" ] Cli.app
    Assert.Equal("web,eu-west-1,40\ncache,eu-west-1,5\n", r.Stdout)

// ---- usage -------------------------------------------------------------------------------------------------

[<Fact>]
let ``the select options need --select`` () =
    for argv in [ [ "--multi" ]; [ "--height"; "3" ]; [ "--default"; "1" ]; [ "--title"; "x" ]; [ "--clear" ] ] do
        let r = run (world |> withStdin csv) ([ "table" ] @ argv) Cli.app
        Assert.Equal(2, r.ExitCode)

[<Fact>]
let ``a --default past the last row is a usage error`` () =
    let r = run (world |> withStdin csv) [ "table"; "--select"; "--default"; "9" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Contains("past the last row", r.Stderr)

[<Fact>]
let ``only a header is no rows to choose from`` () =
    let r = run (world |> withStdin [ "name,cpu" ]) [ "table"; "--select" ] Cli.app
    Assert.Equal(1, r.ExitCode)

[<Fact>]
let ``table without --select still draws the table on stdout`` () =
    let r = run (world |> withStdin csv) [ "table" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("cache", r.Stdout)


// ---- a terminal shorter than the table -----------------------------------------------------------------

[<Fact>]
let ``--select on a short terminal pages by the rows that fit, not by --height`` () =
    let long = "n" :: [ for i in 1..40 -> string i ]
    let pick (height: int) =
        let w = { world with Height = height } |> withTty |> withKeys [ Key.PageDown; Key.Enter ] |> withStdin long
        (run w [ "table"; "--select"; "--height"; "30" ] Cli.app).Stdout.Trim() |> int
    let short, tall = pick 8, pick 60
    Assert.True(short < tall, $"PageDown on 8 rows went to {short}, on 60 rows to {tall}")
    Assert.True(short <= 8, $"PageDown on 8 rows went to {short}")
