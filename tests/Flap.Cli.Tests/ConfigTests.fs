/// Config files: `~/.config/flap/config.yaml`, then `.flap.yaml` in the current directory, then `FLAP_CONFIG`.
/// They set defaults for the global options and the prompts; the command line and the environment win. A file
/// that cannot be read stops every command with exit 2. `flap config` shows the settings and where each came from.
module Flap.Cli.Tests.ConfigTests

open Xunit
open Flap.Console
open Flap.Testing
open Flap.Cli
open Flap.Cli.Tests.TestCli

let private home = world |> withEnv [ "HOME", "/home/u" ]
let private userFile = "/home/u/.config/flap/config.yaml"

/// The `flap config` line for `key`, as its cells.
let private setting (key: string) (r: CliResult) : string list =
    r.Stdout.Split('\n')
    |> Array.map (fun l -> l.Split([| "  " |], System.StringSplitOptions.RemoveEmptyEntries) |> Array.map (fun c -> c.Trim()) |> List.ofArray)
    |> Array.find (fun cells -> List.tryHead cells = Some key)

// ---- finding the files -----------------------------------------------------------------------------------

[<Fact>]
let ``with no config file every setting is a default`` () =
    let r = run world [ "config" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal<string list>([ "theme"; "default"; "default" ], setting "theme" r)
    Assert.Equal<string list>([ "width"; "80"; "the terminal" ], setting "width" r)

[<Fact>]
let ``the user's config file is read from the XDG config directory`` () =
    let r = run (home |> withFile userFile "theme: winter\n") [ "config" ] Cli.app
    Assert.Equal<string list>([ "theme"; "winter"; userFile + ":1:8" ], setting "theme" r)

[<Fact>]
let ``XDG_CONFIG_HOME moves the user's config directory`` () =
    let w = home |> withEnv [ "XDG_CONFIG_HOME", "/cfg" ] |> withFile "/cfg/flap/config.yml" "theme: sand\n"
    Assert.Equal("sand", (setting "theme" (run w [ "config" ] Cli.app)).[1])

[<Fact>]
let ``a project file wins over the user's, key by key`` () =
    let w = home |> withFile userFile "theme: winter\nwidth: 100\n" |> withFile ".flap.yaml" "theme: coffee\n"
    let r = run w [ "config" ] Cli.app
    Assert.Equal<string list>([ "theme"; "coffee"; ".flap.yaml:1:8" ], setting "theme" r)
    Assert.Equal<string list>([ "width"; "100"; userFile + ":2:8" ], setting "width" r)

[<Fact>]
let ``a JSON file works too`` () =
    let r = run (world |> withFile ".flap.json" """{ "theme": "vampire" }""") [ "config" ] Cli.app
    Assert.Equal("vampire", (setting "theme" r).[1])

[<Fact>]
let ``FLAP_CONFIG names a file read last`` () =
    let w = world |> withFile ".flap.yaml" "theme: coffee\n" |> withFile "/tmp/ci.yaml" "theme: winter\n" |> withEnv [ "FLAP_CONFIG", "/tmp/ci.yaml" ]
    Assert.Equal<string list>([ "theme"; "winter"; "/tmp/ci.yaml:1:8" ], setting "theme" (run w [ "config" ] Cli.app))

[<Fact>]
let ``config --files lists the files looked for and which were read`` () =
    let w = home |> withFile ".flap.yml" "width: 90\n" |> withFile "/tmp/x.yaml" "" |> withEnv [ "FLAP_CONFIG", "/tmp/x.yaml" ]
    let r = run w [ "config"; "--files" ] Cli.app
    Assert.Equal(0, r.ExitCode)
    let expected =
        [ "-     /home/u/.config/flap/config.yaml"
          "-     /home/u/.config/flap/config.yml"
          "-     /home/u/.config/flap/config.json"
          "-     .flap.yaml"
          "read  .flap.yml"
          "-     .flap.json"
          "read  /tmp/x.yaml" ]
    Assert.Equal(String.concat "\n" expected + "\n", r.Stdout)

[<Fact>]
let ``unknown keys are ignored`` () =
    let r = run (world |> withFile ".flap.yaml" "future-setting: 1\ntheme: sand\n") [ "config" ] Cli.app
    Assert.Equal(0, r.ExitCode)

[<Fact>]
let ``keys are not case-sensitive`` () =
    let r = run (world |> withFile ".flap.yaml" "Theme: sand\nNON-INTERACTIVE: true\n") [ "config" ] Cli.app
    Assert.Equal("sand", (setting "theme" r).[1])
    Assert.Equal("true", (setting "non-interactive" r).[1])

// ---- precedence ------------------------------------------------------------------------------------------

[<Fact>]
let ``FLAP_THEME wins over a file, and --theme over both`` () =
    let w = world |> withFile ".flap.yaml" "theme: coffee\n" |> withEnv [ "FLAP_THEME", "winter" ]
    Assert.Equal<string list>([ "theme"; "winter"; "FLAP_THEME" ], setting "theme" (run w [ "config" ] Cli.app))
    Assert.Equal<string list>([ "theme"; "sand"; "--theme" ], setting "theme" (run w [ "--theme"; "sand"; "config" ] Cli.app))

[<Fact>]
let ``an unknown FLAP_THEME is ignored and the file's theme is used`` () =
    let w = world |> withFile ".flap.yaml" "theme: coffee\n" |> withEnv [ "FLAP_THEME", "nope" ]
    Assert.Equal("coffee", (setting "theme" (run w [ "config" ] Cli.app)).[1])

[<Fact>]
let ``--width wins over a file's width`` () =
    let w = world |> withFile ".flap.yaml" "width: 40\n"
    Assert.Equal<string list>([ "width"; "40"; ".flap.yaml:1:8" ], setting "width" (run w [ "config" ] Cli.app))
    Assert.Equal<string list>([ "width"; "30"; "--width" ], setting "width" (run w [ "--width"; "30"; "config" ] Cli.app))

// ---- what the settings do --------------------------------------------------------------------------------

[<Fact>]
let ``a file's width is the width of the drawing`` () =
    let r = run (world |> withFile ".flap.yaml" "width: 20\n") [ "rule" ] Cli.app
    Assert.Equal(20, Width.display (r.Stdout.TrimEnd('\n')))

[<Fact>]
let ``a file's theme colours the output`` () =
    let colour = world |> withTty |> withEnv [ "COLORTERM", "truecolor" ]
    let json = colour |> withStdin [ "{\"a\": 1, \"b\": true}" ]
    let themed = run (json |> withFile ".flap.yaml" "theme: winter\n") [ "json" ] Cli.app
    let byFlag = run json [ "--theme"; "winter"; "json" ] Cli.app
    let byDefault = run json [ "json" ] Cli.app
    Assert.Equal(byFlag.Stdout, themed.Stdout)
    Assert.NotEqual<string>(byDefault.Stdout, themed.Stdout)

[<Fact>]
let ``ascii: true draws with ASCII`` () =
    let r = run (world |> withFile ".flap.yaml" "ascii: true\n") [ "list"; "a" ] Cli.app
    let byFlag = run world [ "--ascii"; "list"; "a" ] Cli.app
    Assert.Equal(byFlag.Stdout, r.Stdout)

[<Fact>]
let ``color: false turns colour off, unless FORCE_COLOR says otherwise`` () =
    let colour = world |> withTty |> withEnv [ "COLORTERM", "truecolor" ]
    let off = colour |> withFile ".flap.yaml" "color: false\n"
    Assert.False(hasEscape (run off [ "style"; "--bold"; "x" ] Cli.app).Stdout)
    Assert.True(hasEscape (run (off |> withEnv [ "FORCE_COLOR", "1" ]) [ "style"; "--bold"; "x" ] Cli.app).Stdout)
    Assert.Equal<string list>([ "color"; "false"; ".flap.yaml:1:8" ], setting "color" (run off [ "config" ] Cli.app))

[<Fact>]
let ``non-interactive: true takes the default even at a terminal`` () =
    let w = world |> withTty |> withKeys [ Key.Character 'x'; Key.Enter ] |> withFile ".flap.yaml" "non-interactive: true\n"
    let r = run w [ "input"; "Name?"; "--default"; "d" ] Cli.app
    Assert.Equal("d\n", r.Stdout)

[<Fact>]
let ``clear: true erases each prompt once answered`` () =
    let w = world |> withTty |> withKeys [ Key.Enter ] |> withFile ".flap.yaml" "clear: true\n"
    let r = run w [ "confirm"; "Sure?"; "--default"; "yes" ] Cli.app
    Assert.EndsWith("\u001b[1A\r\u001b[2K", r.Stderr)

[<Fact>]
let ``log styles are read per level`` () =
    let r = run (world |> withFile ".flap.yaml" "log:\n  warn: bold yellow\n") [ "config" ] Cli.app
    Assert.Equal<string list>([ "log.warn"; "bold yellow"; ".flap.yaml:2:9" ], setting "log.warn" r)

// ---- errors ----------------------------------------------------------------------------------------------

[<Fact>]
let ``a file that does not parse stops every command with exit 2`` () =
    let w = world |> withFile ".flap.yaml" "width: [\n"
    let r = run w [ "rule" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.StartsWith("error: ", r.Stderr)
    Assert.Contains(".flap.yaml:1:8", r.Stderr)

[<Fact>]
let ``help still works with a broken file`` () =
    let r = run (world |> withFile ".flap.yaml" "width: [\n") [ "--help" ] Cli.app
    Assert.Equal(0, r.ExitCode)

[<Fact>]
let ``every bad value is reported at once, with where it was set`` () =
    let w = world |> withFile ".flap.yaml" "width: wide\nascii: maybe\n"
    let r = run w [ "rule" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Contains("width", r.Stderr)
    Assert.Contains(".flap.yaml:1:8", r.Stderr)
    Assert.Contains("ascii", r.Stderr)
    Assert.Contains(".flap.yaml:2:8", r.Stderr)

[<Fact>]
let ``an unknown theme or a width below 1 is an error`` () =
    let r = run (world |> withFile ".flap.yaml" "theme: nope\n") [ "rule" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Contains("'nope'", r.Stderr)
    Assert.Contains("winter", r.Stderr)
    let r = run (world |> withFile ".flap.yaml" "width: 0\n") [ "rule" ] Cli.app
    Assert.Equal(2, r.ExitCode)

[<Fact>]
let ``a FLAP_CONFIG file that does not exist is an error`` () =
    let r = run (world |> withEnv [ "FLAP_CONFIG", "/nope.yaml" ]) [ "rule" ] Cli.app
    Assert.Equal(2, r.ExitCode)
    Assert.Contains("/nope.yaml", r.Stderr)
