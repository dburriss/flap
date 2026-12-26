/// `flap pager`: the full-screen program (driven with `Scripted.run`: scrolling, sideways, search, line numbers,
/// the mouse) and the command around it (text from arguments or stdin, printed as it is when stdout is not a
/// terminal or there is no controlling terminal to read keys from, the exit codes).
module Flap.Cli.Tests.PagerTests

open System.IO
open Xunit
open Flap.Console
open Flap.Testing
open Flap.Tui
open Flap.Tui.Testing
open Flap.Cli
open Flap.Cli.Display
open Flap.Cli.Tests.TestCli

let private snapshots = Path.Combine(__SOURCE_DIRECTORY__, "snapshots")
let private plainSnap = Snapshot.options snapshots

let private plain = Ask.defaultLook ColourLevel.NoColour
let private colour = Ask.defaultLook ColourLevel.Colour16

let private settings: Pager.PagerSettings =
    { Wrap = false
      LineNumbers = false
      Search = None
      Look = plain }

// 30 lines, each 70 columns wide; "needle" on lines 5, 15 and 25 (1-based), the last one far to the right.
let private doc =
    [ for i in 1..30 ->
          let n = (string i).PadLeft 2
          match i with
          | 5 -> "line " + n + " has a needle near the start, then a long tail of words to scroll"
          | 15 -> "line " + n + " is long and the Needle is in the middle of it all, more words"
          | 25 -> "line " + n + " is long, long, long, and only at the very end is the needle"
          | _ -> "line " + n + " is a line of text long enough to scroll sideways at forty" ]

let private screen = { Width = 40; Height = 8 }

let private run (s: Pager.PagerSettings) (lines: string list) (inputs: Input<unit> list) =
    Scripted.run { ScreenSize = screen; Mode = Mode.AlternateScreen } (Pager.program s lines) (inputs |> List.map Cue.Send)

let private framesText (frames: Frame list) : string =
    frames |> List.mapi (fun i f -> "frame " + string i + "\n" + frameText f) |> String.concat "\n"

let private status (frame: Frame) : string = (lines frame |> List.last).Trim()

let private run' (w: World) (argv: string list) = TestCli.run w argv Cli.app

// ---- the program ----------------------------------------------------------------------------------------

[<Fact>]
let ``it scrolls down and sideways and q quits`` () =
    let r = run settings doc [ press KeyCode.Down; press KeyCode.Right; key "l"; press KeyCode.End; key "q" ]
    Assert.True r.Quit
    Snapshot.verify plainSnap "pager/scroll.txt" (framesText r.Frames)

[<Fact>]
let ``the status line says where the view is, and the column when scrolled sideways`` () =
    let r = run settings doc [ press KeyCode.Right ]
    Assert.StartsWith("1-7/30 0%", status r.Frames.Head)
    Assert.Contains("col 20", status (List.last r.Frames))

[<Fact>]
let ``space and f page down, b pages up`` () =
    let r = run settings doc [ key " "; key "f"; key "b" ]
    let first frame = (lines frame).Head.Substring(0, 7)
    Assert.Equal<string list>([ "line  1"; "line  7"; "line 13"; "line  7" ], r.Frames |> List.map first)

[<Fact>]
let ``slash searches, n and N move between the matches, ignoring case for a lower-case pattern`` () =
    let r = run settings doc ([ key "/" ] @ typed "needle" @ [ press KeyCode.Enter; key "n"; key "n"; key "N" ])
    let statuses = r.Frames |> List.map status
    // the prompt while typing
    Assert.Equal("/needle", statuses.[7])
    Assert.Contains("needle 1/3", statuses.[8])
    Assert.Contains("needle 2/3", statuses.[9])
    Assert.Contains("needle 3/3", statuses.[10])
    Assert.Contains("needle 2/3", statuses.[11])
    // the third match is far to the right: the view scrolled to it
    Assert.Contains("needle", text (r.Frames.[10]))
    Snapshot.verify plainSnap "pager/search.txt" (framesText [ r.Frames.[8]; r.Frames.[9]; r.Frames.[10] ])

[<Fact>]
let ``a pattern with a capital matches case`` () =
    let r = run settings doc ([ key "/" ] @ typed "Needle" @ [ press KeyCode.Enter ])
    Assert.Contains("Needle 1/1", status (List.last r.Frames))

[<Fact>]
let ``n after the last match goes back to the first`` () =
    let r = run settings doc ([ key "/" ] @ typed "needle" @ [ press KeyCode.Enter; key "n"; key "n"; key "n" ])
    Assert.Contains("needle 1/3", status (List.last r.Frames))

[<Fact>]
let ``a search with no match says so until the next key`` () =
    let r = run settings doc ([ key "/" ] @ typed "zebra" @ [ press KeyCode.Enter; press KeyCode.Down ])
    let statuses = r.Frames |> List.map status
    Assert.StartsWith("no match for zebra", statuses.[statuses.Length - 2])
    Assert.StartsWith("2-8/30", List.last statuses)

[<Fact>]
let ``n with nothing searched says how to search`` () =
    let r = run settings doc [ key "n" ]
    Assert.StartsWith("press / to search", status (List.last r.Frames))

[<Fact>]
let ``Escape closes the search prompt; a second Escape quits`` () =
    let r = run settings doc [ key "/"; key "x"; press KeyCode.Escape ]
    Assert.False r.Quit
    Assert.StartsWith("1-7/30", status (List.last r.Frames))
    Assert.True (run settings doc [ key "/"; press KeyCode.Escape; press KeyCode.Escape ]).Quit

[<Fact>]
let ``Enter on an empty prompt searches again for the last pattern`` () =
    let r = run settings doc ([ key "/" ] @ typed "needle" @ [ press KeyCode.Enter; key "/"; press KeyCode.Enter ])
    Assert.Contains("needle 2/3", status (List.last r.Frames))

[<Fact>]
let ``the search option starts at the first match`` () =
    let r = run { settings with Search = Some "needle" } doc []
    Assert.Contains("needle 1/3", status r.Frames.Head)
    Assert.StartsWith("line  5", (lines r.Frames.Head).Head)

[<Fact>]
let ``matches other than the current one are marked in inverse, keeping the line's colour`` () =
    let red = Style.renderAt ColourLevel.Colour16 (Style.fg Color.Red Style.empty)
    let lines = [ "the first needle"; red "a needle here" ]
    let r = run { settings with Look = colour } lines ([ key "/" ] @ typed "needle" @ [ press KeyCode.Enter ])
    let second = (List.last r.Frames).Lines.[1]
    Assert.Contains("\u001b[7mneedle\u001b[27m", second)
    Assert.StartsWith("\u001b[31ma ", second)

// The accent colour, inverse and bold: how the current match is drawn.
let private currentMark (text: string) =
    Style.renderAt ColourLevel.Colour16 (Theme.styleOf ThemeElement.Accent colour.Theme |> Style.inverse |> Style.bold) text

[<Fact>]
let ``the current match stands out from the others, and moves with n`` () =
    let lines = [ "needle one"; "needle two" ]
    let r = run { settings with Look = colour } lines ([ key "/" ] @ typed "needle" @ [ press KeyCode.Enter; key "n" ])
    let found = r.Frames.[r.Frames.Length - 2]
    let after = List.last r.Frames
    Assert.StartsWith(currentMark "needle", found.Lines.[0])
    Assert.StartsWith("\u001b[7mneedle\u001b[27m", found.Lines.[1])
    Assert.StartsWith("\u001b[7mneedle\u001b[27m", after.Lines.[0])
    Assert.StartsWith(currentMark "needle", after.Lines.[1])

[<Fact>]
let ``the line's colour comes back after the current match`` () =
    let red = Style.renderAt ColourLevel.Colour16 (Style.fg Color.Red Style.empty)
    let r = run { settings with Look = colour } [ red "a needle here" ] ([ key "/" ] @ typed "needle" @ [ press KeyCode.Enter ])
    let line = (List.last r.Frames).Lines.Head
    Assert.Contains(currentMark "needle" + "\u001b[31m here", line)

[<Fact>]
let ``two matches on one line: only the current one is in the accent colour`` () =
    let r = run { settings with Look = colour } [ "ab ab" ] ([ key "/" ] @ typed "ab" @ [ press KeyCode.Enter; key "n" ])
    let found = r.Frames.[r.Frames.Length - 2]
    Assert.Equal(currentMark "ab" + " \u001b[7mab\u001b[27m", found.Lines.Head.TrimEnd())
    Assert.Equal("\u001b[7mab\u001b[27m " + currentMark "ab", (List.last r.Frames).Lines.Head.TrimEnd())

[<Fact>]
let ``line numbers stay put while scrolling sideways`` () =
    let r = run { settings with LineNumbers = true } doc [ press KeyCode.Right ]
    let shown = lines (List.last r.Frames)
    Assert.StartsWith(" 1 …", shown.Head)
    Assert.StartsWith(" 7 …", shown.[6])

[<Fact>]
let ``wrapping shows whole lines and Right does nothing`` () =
    let r = run { settings with Wrap = true } doc [ press KeyCode.Right ]
    Assert.Equal(frameText r.Frames.Head, frameText (List.last r.Frames))
    Assert.DoesNotContain("…", text r.Frames.Head)

[<Fact>]
let ``tabs are expanded to tab stops`` () =
    let r = run settings [ "a\tb"; "\tc" ] []
    Assert.Equal<string list>([ "a       b"; "        c" ], lines r.Frames.Head |> List.take 2 |> List.map (fun l -> l.TrimEnd()))

[<Fact>]
let ``the wheel scrolls, the sideways wheel and Shift with the wheel scroll sideways`` () =
    let shiftDown = Input.Event(Event.Mouse { MouseEvent.wheel MouseAction.WheelDown 3 3 with Shift = true })
    let r = run settings doc [ wheelDown 3 3; wheelRight 3 3; shiftDown ]
    let statuses = r.Frames |> List.map status
    Assert.StartsWith("4-10/30", statuses.[1])
    Assert.Contains("col 7", statuses.[2])
    Assert.Contains("col 13", statuses.[3])

[<Fact>]
let ``a resize fits the view to the new size`` () =
    let r = run settings doc [ Input.Event(Event.Resize { Width = 30; Height = 5 }) ]
    let last = List.last r.Frames
    Assert.Equal(5, last.Lines.Length)
    Assert.StartsWith("1-4/30", status last)

[<Fact>]
let ``an empty text shows an empty view`` () =
    let r = run settings [] [ press KeyCode.Down; key "q" ]
    Assert.True r.Quit
    Assert.StartsWith("empty", status r.Frames.Head)

// ---- the command ----------------------------------------------------------------------------------------

[<Fact>]
let ``with stdout not a terminal it prints the text as it is`` () =
    let lines = [ "one\ttab"; "two"; "\u001b[31mred\u001b[0m" ]
    let r = run' (world |> withStdin lines) [ "pager" ]
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("one\ttab\ntwo\n\u001b[31mred\u001b[0m\n", r.Stdout)

[<Fact>]
let ``text from arguments is one argument a line`` () =
    let r = run' world [ "pager"; "one"; "two" ]
    Assert.Equal("one\ntwo\n", r.Stdout)

[<Fact>]
let ``no text and stdin a terminal is a usage error`` () =
    let r = run' (world |> withTty) [ "pager" ]
    Assert.Equal(ExitCode.usage, r.ExitCode)
    Assert.Contains("no text", r.Stderr)

[<Fact>]
let ``at a terminal with no controlling terminal to read keys from it prints the text`` () =
    let r = run' ({ (world |> withTty) with StdinTty = false; Stdin = [ "one"; "two" ] }) [ "pager" ]
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("one\ntwo\n", r.Stdout)

[<Fact>]
let ``at a terminal it runs full screen and q quits with 0`` () =
    let w = { (world |> withTty |> withScreenKeys "jq") with StdinTty = false; Stdin = doc }
    let r = run' w [ "pager"; "--line-numbers" ]
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("\u001b[?1049h", r.Stdout)
    Assert.Contains("\u001b[?1049l", r.Stdout)
    Assert.Contains("line  2", r.Stdout)

[<Fact>]
let ``Ctrl+C at the terminal quits with 130`` () =
    let w = { (world |> withTty |> withScreenKeys "\u0003") with StdinTty = false; Stdin = doc }
    Assert.Equal(ExitCode.cancelled, (run' w [ "pager" ]).ExitCode)
