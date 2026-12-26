/// `flap image`: which way it draws in which terminal, when it asks the terminal, the frame, and its errors.
module Flap.Cli.Tests.ImageTests

open System
open System.IO
open Xunit
open Flap.Testing
open Flap.Cli
open Flap.Cli.Image
open Flap.Cli.Tests.TestCli

let private snapshots = Path.Combine(__SOURCE_DIRECTORY__, "snapshots")
let private plain = Snapshot.options snapshots
let private escaped = Snapshot.options snapshots |> Snapshot.withColour Escaped

/// 32 by 32 pixels: red and green above blue and nothing. That is 4 by 2 cells of 8 by 16.
let private quad =
    Convert.FromBase64String
        "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAANklEQVR42u3OwQ0AMAgCQPZf2sYZaOLnJH7hMsk0/yEAAAAAAAAAx4ByfwvaAwAAAAAAALgFPLIZ+kyxoBW2AAAAAElFTkSuQmCC"

let private da1 = "\u001b[?62c"
let private kittyAnswer = "\u001b_Gi=31;OK\u001b\\\u001b[6;16;8t" + da1

let private withImage (w: World) : World = { w with Binary = Map.ofList [ "pics/quad.png", quad ] }
let private answering (answer: string) (w: World) : World = { w with Answer = fun _ -> Some answer }

let private piped = withImage world
let private tty = world |> withTty |> withEnv [ "COLORTERM", "truecolor"; "TERM", "xterm-256color" ] |> withImage
let private kitty = answering kittyAnswer tty
let private other = answering da1 tty

let private image (w: World) (args: string list) : CliResult = run w ("image" :: "pics/quad.png" :: args) Cli.app

let private drawsKitty (r: CliResult) = r.Stdout.Contains "\u001b_G"
let private drawsBlocks (r: CliResult) = r.Stdout.Contains "▀" && not (drawsKitty r)

// ---- the drawings ------------------------------------------------------------------------------------------

[<Fact>]
let ``half-blocks where the terminal has no Kitty graphics`` () =
    Snapshot.verify escaped "image-blocks.txt" (image other []).Stdout

[<Fact>]
let ``half-blocks in a frame`` () =
    Snapshot.verify escaped "image-blocks-frame.txt" (image other [ "--border"; "rounded"; "--padding"; "2" ]).Stdout

[<Fact>]
let ``Kitty graphics where the terminal has them`` () =
    let r = image kitty []
    let blank = "    \n    \n"
    Assert.Equal(blank + "\u001b[2A" + Kitty.draw 4 2 quad + "\u001b[2B\r", r.Stdout)

[<Fact>]
let ``Kitty graphics go inside the frame`` () =
    let r = image kitty [ "--no-color"; "--protocol"; "kitty"; "--border"; "rounded"; "--padding"; "2" ]
    let box = "╭────────╮\n│        │\n│        │\n╰────────╯\n"
    Assert.Equal(box + "\u001b[3A\u001b[3C" + Kitty.draw 4 2 quad + "\u001b[3B\r", r.Stdout)

[<Fact>]
let ``a frame with no sides takes no columns`` () =
    let r = image kitty [ "--no-color"; "--protocol"; "kitty"; "--border"; "horizontal" ]
    Assert.Contains("\u001b[3A\u001b_G", r.Stdout)

[<Fact>]
let ``padding without a frame`` () =
    let r = image kitty [ "--padding"; "3" ]
    Assert.Contains("\u001b[2A\u001b[3C\u001b_G", r.Stdout)

// ---- the size ----------------------------------------------------------------------------------------------

[<Fact>]
let ``the terminal's cell size counts`` () =
    let r = image (answering ("\u001b_Gi=31;OK\u001b\\\u001b[6;8;4t" + da1) tty) []
    Assert.Contains("c=8,r=4,", r.Stdout)

[<Fact>]
let ``--width, --height and the screen keep it smaller`` () =
    let tiny = answering ("\u001b_Gi=31;OK\u001b\\\u001b[6;2;1t" + da1) // 32 by 16 cells
    Assert.Contains("c=32,r=16,", (image (tiny tty) []).Stdout)
    Assert.Contains("c=10,r=5,", (image (tiny tty) [ "--width"; "10" ]).Stdout)
    Assert.Contains("c=6,r=3,", (image (tiny tty) [ "--width"; "10"; "--border"; "rounded"; "--padding"; "1" ]).Stdout)
    Assert.Contains("c=8,r=4,", (image (tiny tty) [ "--height"; "4" ]).Stdout)
    // 9 rows: one for the line below, two for the frame
    Assert.Contains("c=16,r=8,", (image (tiny { tty with Height = 9 }) [ "--height"; "12" ]).Stdout)
    Assert.Contains("c=12,r=6,", (image (tiny { tty with Height = 9 }) [ "--border"; "rounded" ]).Stdout)

// ---- no colour ---------------------------------------------------------------------------------------------

[<Fact>]
let ``without colour or Unicode it is one line of text`` () =
    let text = "[image: quad.png 32x32]\n"
    Assert.Equal(text, (image piped []).Stdout)
    Assert.Equal(text, (image kitty [ "--no-color" ]).Stdout)
    Assert.Equal(text, (image (withEnv [ "NO_COLOR", "1" ] kitty) []).Stdout)
    Assert.Equal(text, (image kitty [ "--ascii" ]).Stdout)
    Assert.Equal(text, (image piped [ "--protocol"; "blocks"; "--border"; "rounded" ]).Stdout)

[<Fact>]
let ``from stdin it has no name`` () =
    Assert.Equal("[image: 32x32]\n", (run { world with StdinBytes = quad } [ "image" ] Cli.app).Stdout)

[<Fact>]
let ``control characters in the name are not printed`` () =
    let w = { world with Binary = Map.ofList [ "a\u001b[2Jb.png", quad ] }
    Assert.False(hasEscape (run w [ "image"; "a\u001b[2Jb.png" ] Cli.app).Stdout)
    Assert.False(hasEscape (run world [ "image"; "a\u001b[2Jb.png" ] Cli.app).Stderr)

// ---- choosing, and asking ----------------------------------------------------------------------------------

[<Fact>]
let ``a terminal that does not answer is known by its environment`` () =
    for silent in [ tty; answering "" tty ] do
        Assert.True(drawsBlocks (image silent []))
        for name, value in [ "KITTY_WINDOW_ID", "1"; "TERM_PROGRAM", "ghostty"; "TERM_PROGRAM", "WezTerm" ] do
            Assert.True(drawsKitty (image (withEnv [ name, value ] silent) []))

[<Fact>]
let ``the answer wins over the environment`` () =
    Assert.True(drawsBlocks (image (withEnv [ "TERM_PROGRAM", "ghostty" ] other) []))

[<Fact>]
let ``--protocol overrides the answer`` () =
    Assert.True(drawsBlocks (image kitty [ "--protocol"; "blocks" ]))
    Assert.True(drawsKitty (image other [ "--protocol"; "kitty" ]))
    Assert.True(drawsKitty (image piped [ "--protocol"; "kitty" ]))

[<Fact>]
let ``the terminal is asked once, and only when it is there and the answer matters`` () =
    let questions (w: World) (args: string list) =
        let mutable n = 0
        let count query =
            n <- n + 1
            Assert.Equal(Graphics.query, query)
            Some kittyAnswer
        let r = image { w with Answer = count } args
        Assert.Equal(0, r.ExitCode)
        n, drawsKitty r

    Assert.Equal((1, true), questions tty [])
    Assert.Equal((1, true), questions tty [ "--protocol"; "kitty" ])
    Assert.Equal((0, false), questions tty [ "--protocol"; "blocks" ])
    Assert.Equal((0, false), questions tty [ "--no-color" ])
    Assert.Equal((0, false), questions piped [])
    Assert.Equal((0, false), questions (withEnv [ "FORCE_COLOR", "1" ] piped) [])
    Assert.Equal((0, true), questions piped [ "--protocol"; "kitty" ])
    Assert.Equal((0, false), questions (withEnv [ "CI", "1" ] tty) [])
    // tmux keeps the variables of the terminal it runs in
    Assert.Equal((0, false), questions (withEnv [ "TMUX", "/tmp/x"; "TERM_PROGRAM", "ghostty" ] tty) [])
    Assert.Equal((0, false), questions (withEnv [ "ZELLIJ", "0"; "KITTY_WINDOW_ID", "1" ] tty) [])

// ---- errors ------------------------------------------------------------------------------------------------

let private errorOf (w: World) (args: string list) : int * string * string =
    let r = run w ("image" :: args) Cli.app
    r.ExitCode, r.Stdout, r.Stderr

[<Fact>]
let ``an image that cannot be read or drawn is exit 1`` () =
    let w = { other with Binary = Map.ofList [ "a.jpg", [| 0xFFuy; 0xD8uy |]; "cut.png", Array.sub quad 0 60 ] }
    Assert.Equal((1, "", "error: no.png: not found\n"), errorOf w [ "no.png" ])
    Assert.Equal((1, "", "error: a.jpg: not a PNG image (no other format can be drawn)\n"), errorOf w [ "a.jpg" ])
    Assert.Equal((1, "", "error: cut.png: the PNG is damaged or incomplete\n"), errorOf w [ "cut.png" ])
    Assert.Equal((1, "", "error: stdin: not a PNG image (no other format can be drawn)\n"), errorOf world [])

[<Fact>]
let ``no FILE and a terminal on stdin, or a bad --height, is exit 2`` () =
    let code (c, _, _) = c
    Assert.Equal((2, "", "error: no image: give FILE or pipe a PNG on stdin\n"), errorOf tty [])
    Assert.Equal(2, code (errorOf tty [ "pics/quad.png"; "--height"; "0" ]))
