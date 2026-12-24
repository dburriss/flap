/// The display data group: `table`, `tree`, `bar`, `sparkline` and `calendar`, and the parsers behind them.
/// Output is pinned with snapshots at a fixed width (80), plain, coloured and with `--ascii`; the parsers have
/// small targeted tests for quoting and indentation. The clock is fixed at 2026-12-24 (`TestCli.world`).
module Flap.Cli.Tests.DataTests

open System.IO
open Xunit
open Flap
open Flap.Console
open Flap.Testing
open Flap.Cli
open Flap.Cli.Display.DataInput
open Flap.Cli.Tests.TestCli

let private snapshots = Path.Combine(__SOURCE_DIRECTORY__, "snapshots")
let private plain = Snapshot.options snapshots
let private escaped = Snapshot.options snapshots |> Snapshot.withColour Escaped

let private colourTty = world |> withTty |> withEnv [ "COLORTERM", "truecolor" ]
let private colourPiped = world |> withEnv [ "COLORTERM", "truecolor" ]

let private csv = [ "name,qty,note"; "apples,3,\"red, green\""; "pears,12,\"say \"\"hi\"\"\""; "plums,7," ]
let private treeLines = [ "src"; "  Flap"; "    App.fs"; "    Types.fs"; "  Flap.Cli"; "tests"; "  Flap.Tests" ]
let private barLines = [ "apples 3"; "pears 12"; "plums 7" ]
let private sparkLines = [ for i in 1..20 -> string i ]

let private tableArgv = [ "table" ]
let private treeArgv = [ "tree" ]
let private barArgv = [ "bar"; "--title"; "Fruit" ]
let private sparkArgv = [ "sparkline" ]
let private calArgv = [ "calendar"; "--highlight"; "2026-12-25" ]

/// Each command with its stdin.
let private everyCommand =
    [ tableArgv, csv; treeArgv, treeLines; barArgv, barLines; sparkArgv, sparkLines; calArgv, [] ]

let private runWith (w: World) (argv: string list) (stdin: string list) =
    run (w |> withStdin stdin) argv Cli.app

// ---- parsers ----------------------------------------------------------------------------------------------

[<Fact>]
let ``csv fields may be quoted to hold commas and doubled quotes`` () =
    let rows = parseDelimited ',' "a,\"b,c\",\"say \"\"hi\"\"\"\n1,2,3"
    Assert.Equal<string list list>([ [ "a"; "b,c"; "say \"hi\"" ]; [ "1"; "2"; "3" ] ], Result.defaultValue [] rows)

[<Fact>]
let ``csv quoted fields may hold a newline and rows may end with CRLF`` () =
    let rows = parseDelimited ',' "a,\"x\ny\"\r\nb,c\r\n"
    Assert.Equal<string list list>([ [ "a"; "x\ny" ]; [ "b"; "c" ] ], Result.defaultValue [] rows)

[<Fact>]
let ``csv keeps empty fields and skips blank lines`` () =
    let rows = parseDelimited ',' "a,,c\n\n,\n\"\"\n"
    Assert.Equal<string list list>([ [ "a"; ""; "c" ]; [ ""; "" ]; [ "" ] ], Result.defaultValue [] rows)

[<Fact>]
let ``a quote that never closes is an error naming its line`` () =
    Assert.Equal(Error "line 2: a quoted field is never closed", parseDelimited ',' "a,b\nc,\"d,e")

[<Fact>]
let ``whitespace separators collapse runs and ignore the ends`` () =
    let rows = parseRows (delimiterOf " ") [ "-rw-r--r--   1  me   staff"; "  total   12  " ]
    Assert.Equal<string list list>([ [ "-rw-r--r--"; "1"; "me"; "staff" ]; [ "total"; "12" ] ], Result.defaultValue [] rows)

[<Fact>]
let ``a one character separator quotes like csv and a longer one does not`` () =
    Assert.Equal<string list list>([ [ "a;b"; "c" ] ], Result.defaultValue [] (parseRows (delimiterOf ";") [ "\"a;b\";c" ]))
    Assert.Equal<string list list>([ [ "a"; "b"; "c" ] ], Result.defaultValue [] (parseRows (delimiterOf "::") [ "a::b::c" ]))

let private shape (trees: Tree list) : string =
    let rec one (t: Tree) =
        if t.NodeChildren.IsEmpty then t.NodeLabel else t.NodeLabel + "(" + String.concat " " (List.map one t.NodeChildren) + ")"
    trees |> List.map one |> String.concat " "

[<Fact>]
let ``tree indentation of any width, in spaces or tabs, gives the levels`` () =
    for lines in [ treeLines; [ "src"; "\tFlap"; "\t\tApp.fs"; "\t\tTypes.fs"; "\tFlap.Cli"; "tests"; "\tFlap.Tests" ]
                   [ "src"; "    Flap"; "        App.fs"; "        Types.fs"; "    Flap.Cli"; "tests"; "    Flap.Tests" ] ] do
        Assert.Equal(
            "src(Flap(App.fs Types.fs) Flap.Cli) tests(Flap.Tests)",
            shape (Result.defaultValue [] (parseTree lines)))

[<Fact>]
let ``tree skips blank lines and keeps several roots`` () =
    Assert.Equal("a b(c)", shape (Result.defaultValue [] (parseTree [ "a"; ""; "b"; " c"; "  " ])))

[<Fact>]
let ``tree indentation that matches no line above is an error`` () =
    Assert.Equal(Error "line 4: indentation does not match any line above it", parseTree [ "a"; "    b"; "        c"; "      d" ])
    Assert.Equal(Error "line 2: indented less than the first line", parseTree [ "  a"; "b" ])

[<Fact>]
let ``bar lines split at the last tab, comma or run of spaces`` () =
    Assert.Equal(Ok("red apples", 3.0), parseLabelled 1 "red apples 3")
    Assert.Equal(Ok("red, apples", 3.5), parseLabelled 1 "red, apples,3.5")
    Assert.Equal(Ok("red apples", 3.0), parseLabelled 1 "red apples\t3")
    Assert.Equal(Error "line 2: 'x' is not a number", parseLabelled 2 "a x")
    Assert.Equal(Error "line 3: expected a label and a value, such as 'apples 3'", parseLabelled 3 "lonely")

[<Fact>]
let ``numbers are separated by whitespace or commas and use a dot for decimals`` () =
    Assert.Equal(Ok [ 1.0; 2.5; 3.0; -4.0 ], parseNumbers "1 2.5,3\n-4")
    Assert.Equal(Error "'x' is not a number", parseNumbers "1 x")

[<Fact>]
let ``months and dates are checked`` () =
    Assert.Equal(Ok(2026, 2), parseMonth "2026-02")
    Assert.True((parseMonth "2026-13").IsError)
    Assert.True((parseMonth "26-1").IsError)
    Assert.True((parseDate "2026-02-30").IsError)
    Assert.Equal(Ok { DayYear = 2024; DayMonth = 2; DayOfMonth = 29 }, parseDate "2024-02-29")

// ---- plain output and the snapshots -----------------------------------------------------------------------

[<Fact>]
let ``table with no colour matches the snapshot`` () =
    Snapshot.verify plain "data-table-plain.txt" (runWith world tableArgv csv).Stdout

[<Fact>]
let ``table pads short rows and right-aligns numbers`` () =
    let r = runWith world [ "table"; "--border"; "none" ] [ "n,qty"; "a,3"; "bb,12"; "c" ]
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("a     3", r.Stdout)
    Assert.Contains("bb   12", r.Stdout)

[<Fact>]
let ``table --no-header treats the first row as data`` () =
    let r = runWith world [ "table"; "--no-header" ] [ "a,b"; "c,d" ]
    Snapshot.verify plain "data-table-no-header.txt" r.Stdout

[<Fact>]
let ``table reads tsv and custom separators`` () =
    let fromCsv = runWith world [ "table" ] [ "a,b"; "1,2" ]
    Assert.Equal(fromCsv.Stdout, (runWith world [ "table"; "--tsv" ] [ "a\tb"; "1\t2" ]).Stdout)
    Assert.Equal(fromCsv.Stdout, (runWith world [ "table"; "--sep"; ";" ] [ "a;b"; "1;2" ]).Stdout)
    Assert.Equal(fromCsv.Stdout, (runWith world [ "table"; "--sep"; " " ] [ "a    b"; "1 2  " ]).Stdout)

[<Fact>]
let ``tree with no colour matches the snapshot`` () =
    Snapshot.verify plain "data-tree-plain.txt" (runWith world treeArgv treeLines).Stdout

[<Fact>]
let ``bar with no colour matches the snapshot`` () =
    Snapshot.verify plain "data-bar-plain.txt" (runWith world barArgv barLines).Stdout

[<Fact>]
let ``sparkline with no colour matches the snapshot`` () =
    Snapshot.verify plain "data-sparkline-plain.txt" (runWith world sparkArgv sparkLines).Stdout

[<Fact>]
let ``sparkline takes numbers from arguments too`` () =
    let r = run world [ "sparkline"; "1 3 2 8 5" ] Cli.app
    Assert.Equal("▁▃▂█▅\n", r.Stdout)

[<Fact>]
let ``calendar with no colour matches the snapshot`` () =
    Snapshot.verify plain "data-calendar-plain.txt" (runWith world calArgv []).Stdout

[<Fact>]
let ``calendar draws the month given and the options change it`` () =
    let r = runWith world [ "calendar"; "--month"; "2024-02"; "--week-start"; "sunday"; "--week-numbers" ] []
    Snapshot.verify plain "data-calendar-month.txt" r.Stdout

// ---- coloured output --------------------------------------------------------------------------------------

[<Fact>]
let ``every data command on a coloured terminal matches its snapshot with colour shown`` () =
    let named =
        [ "table", tableArgv, csv
          "tree", treeArgv, treeLines
          "bar", barArgv, barLines
          "sparkline", sparkArgv, sparkLines
          "calendar", calArgv, [] ]
    for name, argv, stdin in named do
        let r = run ({ colourTty with Stdin = stdin; StdinTty = false }) argv Cli.app
        Assert.Equal(0, r.ExitCode)
        Assert.True(hasEscape r.Stdout, name)
        Snapshot.verify escaped ("data-" + name + "-colour.txt") r.Stdout

// ---- ASCII (--ascii) --------------------------------------------------------------------------------------

[<Fact>]
let ``every data command with --ascii draws ASCII only and matches its snapshot`` () =
    let named =
        [ "table", tableArgv, csv
          "tree", treeArgv, treeLines
          "bar", barArgv, barLines
          "sparkline", sparkArgv, sparkLines
          "calendar", calArgv, [] ]
    for name, argv, stdin in named do
        let r = runWith world ("--ascii" :: argv) stdin
        Assert.Equal(0, r.ExitCode)
        Assert.True(r.Stdout |> Seq.forall (fun c -> int c < 128), name)
        Snapshot.verify plain ("data-" + name + "-ascii.txt") r.Stdout

// ---- piped output and the colour switches -----------------------------------------------------------------

[<Fact>]
let ``piped output of every data command has no escape sequences`` () =
    for argv, stdin in everyCommand do
        let r = runWith colourPiped argv stdin
        Assert.Equal(0, r.ExitCode)
        Assert.False(hasEscape r.Stdout, String.concat " " argv)

[<Fact>]
let ``NO_COLOR turns the colour off on a terminal`` () =
    let noColour = colourTty |> withEnv [ "NO_COLOR", "1" ]
    for argv, stdin in everyCommand do
        let r = run ({ noColour with Stdin = stdin; StdinTty = false }) argv Cli.app
        Assert.False(hasEscape r.Stdout, String.concat " " argv)

// ---- stdin and positional data ----------------------------------------------------------------------------

[<Fact>]
let ``tree bar and sparkline take the same data from arguments as from stdin`` () =
    for argv, lines in [ treeArgv, treeLines; barArgv, barLines; sparkArgv, sparkLines ] do
        let fromStdin = runWith world argv lines
        let fromArgs = run world (argv @ lines) Cli.app
        Assert.Equal(0, fromArgs.ExitCode)
        Assert.Equal(fromArgs.Stdout, fromStdin.Stdout)

[<Fact>]
let ``with nothing piped in and a terminal on stdin, a data command is a usage error`` () =
    for argv in [ tableArgv; treeArgv; [ "bar" ]; sparkArgv ] do
        let r = run (world |> withTty) argv Cli.app
        Assert.Equal(2, r.ExitCode)
        Assert.Equal("", r.Stdout)
        Assert.Contains("pipe", r.Stderr)

[<Fact>]
let ``empty input draws nothing and succeeds`` () =
    for argv in [ tableArgv; treeArgv; [ "bar" ]; sparkArgv ] do
        let r = runWith world argv []
        Assert.Equal(0, r.ExitCode)
        Assert.Equal("", r.Stdout)

// ---- errors -----------------------------------------------------------------------------------------------

let private errorText (r: CliResult) : string = "exit " + string r.ExitCode + "\n" + r.Stderr

[<Fact>]
let ``data command errors match the snapshot`` () =
    let cases =
        [ "table-unclosed-quote", [ "table" ], [ "a,b"; "\"c,d" ]
          "tree-bad-indent", [ "tree" ], [ "a"; "    b"; "  c" ]
          "bar-not-a-number", [ "bar" ], [ "apples 3"; "pears many" ]
          "bar-no-value", [ "bar" ], [ "apples" ]
          "sparkline-not-a-number", [ "sparkline" ], [ "1 2 x" ]
          "calendar-bad-month", [ "calendar"; "--month"; "2026-13" ], []
          "calendar-bad-highlight", [ "calendar"; "--highlight"; "2026-02-30" ], []
          "bar-bad-max", [ "bar"; "--max"; "lots"; "a 1" ], [] ]
    for name, argv, stdin in cases do
        let r = runWith world argv stdin
        Assert.NotEqual(0, r.ExitCode)
        Assert.Equal("", r.Stdout)
        Snapshot.verify plain ("data-errors/" + name + ".txt") (errorText r)

[<Fact>]
let ``bad input is exit 1 and bad options are exit 2`` () =
    Assert.Equal(1, (runWith world [ "bar" ] [ "a x" ]).ExitCode)
    Assert.Equal(1, (runWith world [ "sparkline" ] [ "x" ]).ExitCode)
    Assert.Equal(2, (runWith world [ "calendar"; "--month"; "nope" ] []).ExitCode)
