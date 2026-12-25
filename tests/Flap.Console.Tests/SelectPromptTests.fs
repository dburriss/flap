module Flap.Console.Tests.SelectPromptTests

open Xunit
open Flap.Console
open Flap.Console.Tests.PromptTests

let regions = [ "eu-west-1"; "us-east-1"; "us-west-2" ]
let region = Ask.Select.config "Region" id regions
let hide = "\u001b[?25l"
let show = "\u001b[?25h"

let numbers = [ 1..10 ] |> List.map (fun i -> $"item{i}")

// ---- select --------------------------------------------------------------------------------------------

[<Fact>]
let ``select returns the item under the cursor and collapses to one line`` () =
    let env, out = keysEnv [ Key.Down; Key.Down; Key.Enter ]
    Assert.Equal(Ok "us-west-2", Ask.select env region)
    Assert.EndsWith(collapse + "✔ Region › us-west-2\n" + show, out ())

[<Fact>]
let ``select starts on the first item and shows the cursor on it`` () =
    let env, out = keysEnv [ Key.Enter ]
    Assert.Equal(Ok "eu-west-1", Ask.select env region)
    Assert.Contains("? Region (use the arrow keys) › \n❯ eu-west-1\n  us-east-1\n  us-west-2", out ())

[<Fact>]
let ``the cursor wraps at both ends`` () =
    let env, _ = keysEnv [ Key.Up; Key.Enter ]
    Assert.Equal(Ok "us-west-2", Ask.select env region)
    let env2, _ = keysEnv [ Key.Down; Key.Down; Key.Down; Key.Enter ]
    Assert.Equal(Ok "eu-west-1", Ask.select env2 region)

[<Fact>]
let ``select can start on a default item`` () =
    let env, _ = keysEnv [ Key.Enter ]
    Assert.Equal(Ok "us-east-1", Ask.select env (region |> Ask.Select.withDefault 1))

[<Fact>]
let ``home and end jump`` () =
    let env, _ = keysEnv [ Key.End; Key.Home; Key.End; Key.Enter ]
    Assert.Equal(Ok "us-west-2", Ask.select env region)

[<Fact>]
let ``page down and page up move by a page and stop at the ends`` () =
    let cfg = Ask.Select.config "N" id numbers |> Ask.Select.withPageSize 3
    let env, _ = keysEnv [ Key.PageDown; Key.Enter ]
    Assert.Equal(Ok "item4", Ask.select env cfg)
    let env2, _ = keysEnv [ Key.PageDown; Key.PageDown; Key.PageDown; Key.PageDown; Key.PageDown; Key.Enter ]
    Assert.Equal(Ok "item10", Ask.select env2 cfg)
    let env3, _ = keysEnv [ Key.End; Key.PageUp; Key.Enter ]
    Assert.Equal(Ok "item7", Ask.select env3 cfg)
    let env4, _ = keysEnv [ Key.PageUp; Key.Enter ]
    Assert.Equal(Ok "item1", Ask.select env4 cfg)

[<Fact>]
let ``a long list shows one page with a position footer and scrolls with the cursor`` () =
    let cfg = Ask.Select.config "N" id numbers |> Ask.Select.withPageSize 3
    let lines = Ask.Select.view cfg NoColour 40 (Ask.Select.init cfg)
    Assert.Equal<string list>([ "? N (use the arrow keys) › "; "❯ item1"; "  item2"; "  item3"; "  (1/10)" ], lines)

    let moved = { Ask.Select.init cfg with Cursor = 6 }
    let lines2 = Ask.Select.view cfg NoColour 40 moved
    Assert.Equal<string list>([ "? N (use the arrow keys) › "; "  item6"; "❯ item7"; "  item8"; "  (7/10)" ], lines2)

[<Fact>]
let ``a short list has no footer`` () =
    let lines = Ask.Select.view region NoColour 40 (Ask.Select.init region)
    Assert.Equal(4, lines.Length)

[<Fact>]
let ``the label can differ from the item`` () =
    let cfg = Ask.Select.config "Pick" (fun (n: int, _) -> $"#{n}") [ 1, "a"; 2, "b" ]
    let env, out = keysEnv [ Key.Down; Key.Enter ]
    Assert.Equal(Ok(2, "b"), Ask.select env cfg)
    Assert.EndsWith("✔ Pick › #2\n" + show, out ())

[<Fact>]
let ``typing filters, Enter takes the first match`` () =
    let env, out = keysEnv (typed "west" @ [ Key.Enter ])
    Assert.Equal(Ok "eu-west-1", Ask.select env (region |> Ask.Select.withFilter))
    Assert.Contains("? Region › west\n❯ eu-west-1\n  us-west-2", out ())

[<Fact>]
let ``the filter hint shows until something is typed`` () =
    let cfg = region |> Ask.Select.withFilter
    Assert.Contains("(type to filter)", (Ask.Select.view cfg NoColour 60 (Ask.Select.init cfg)).Head)

[<Fact>]
let ``the filter is case-insensitive`` () =
    let env, _ = keysEnv (typed "US-W" @ [ Key.Enter ])
    Assert.Equal(Ok "us-west-2", Ask.select env (region |> Ask.Select.withFilter))

[<Fact>]
let ``withMatcher Viewport.searchScore filters fuzzily, best match first`` () =
    let cfg =
        Ask.Select.config "X" id [ "feature/login"; "fix/logging"; "main" ]
        |> Ask.Select.withFilter
        |> Ask.Select.withMatcher Viewport.searchScore
    let env, _ = keysEnv (typed "flog !fix" @ [ Key.Enter ])
    Assert.Equal(Ok "feature/login", Ask.select env cfg)

[<Fact>]
let ``MultiSelect.withMatcher filters with the scorer too`` () =
    let cfg =
        Ask.MultiSelect.config "X" id [ "alpha"; "beta"; "gamma" ]
        |> Ask.MultiSelect.withFilter
        |> Ask.MultiSelect.withMatcher Viewport.searchScore
    let env, _ = keysEnv (typed "^g" @ [ Key.Character ' '; Key.Enter ])
    Assert.Equal(Ok [ "gamma" ], Ask.multiSelect env cfg)

[<Fact>]
let ``a label too wide is cut with an ellipsis`` () =
    let cfg = Ask.Select.config "X" id [ "one two three four five six"; "b" ]
    let lines = Ask.Select.view cfg NoColour 20 (Ask.Select.init cfg)
    Assert.Equal(3, lines.Length)
    Assert.EndsWith("…", lines.[1])

[<Fact>]
let ``withWrap continues a wide label on more lines, under its text`` () =
    let cfg = Ask.Select.config "X" id [ "one two three four five six"; "b" ] |> Ask.Select.withWrap
    let lines = Ask.Select.view cfg NoColour 20 (Ask.Select.init cfg)
    Assert.Equal<string list>([ "❯ one two three"; "  four five six"; "  b" ], lines.Tail)

[<Fact>]
let ``MultiSelect.withWrap hangs the continuation under the label, past the box`` () =
    let cfg = Ask.MultiSelect.config "X" id [ "one two three four five six" ] |> Ask.MultiSelect.withWrap
    let lines = Ask.MultiSelect.view cfg NoColour 20 (Ask.MultiSelect.init cfg)
    Assert.Equal<string list>([ "❯ ◯ one two three"; "    four five six" ], lines.Tail)

[<Fact>]
let ``matches at the start of a label come first`` () =
    let cfg = Ask.Select.config "X" id [ "a-west"; "west-b"; "b-west" ] |> Ask.Select.withFilter
    let env, _ = keysEnv (typed "west" @ [ Key.Enter ])
    Assert.Equal(Ok "west-b", Ask.select env cfg)

[<Fact>]
let ``backspace widens the filter again and the cursor resets`` () =
    let env, _ = keysEnv (typed "zzz" @ [ Key.Backspace; Key.Backspace; Key.Backspace; Key.Down; Key.Enter ])
    Assert.Equal(Ok "us-east-1", Ask.select env (region |> Ask.Select.withFilter))

[<Fact>]
let ``navigation moves within the filtered rows`` () =
    let env, _ = keysEnv (typed "west" @ [ Key.Down; Key.Enter ])
    Assert.Equal(Ok "us-west-2", Ask.select env (region |> Ask.Select.withFilter))

[<Fact>]
let ``with no match Enter does nothing and the view says so`` () =
    let cfg = region |> Ask.Select.withFilter
    let env, out = keysEnv (typed "zzz" @ [ Key.Enter; Key.Backspace; Key.Backspace; Key.Backspace; Key.Enter ])
    Assert.Equal(Ok "eu-west-1", Ask.select env cfg)
    Assert.Contains("no matches", out ())

[<Fact>]
let ``ctrl+u clears the filter`` () =
    let env, _ = keysEnv (typed "west" @ [ Key.Ctrl 'u'; Key.Down; Key.Enter ])
    Assert.Equal(Ok "us-east-1", Ask.select env (region |> Ask.Select.withFilter))

[<Fact>]
let ``without a filter typing does nothing`` () =
    let env, _ = keysEnv (typed "west" @ [ Key.Enter ])
    Assert.Equal(Ok "eu-west-1", Ask.select env region)

[<Fact>]
let ``select cancels on escape and ctrl+c and restores the cursor`` () =
    for k in [ Key.Escape; Key.Ctrl 'c' ] do
        let env, out = keysEnv [ k ]
        Assert.Equal(Error PromptError.Cancelled, Ask.select env region)
        Assert.StartsWith(hide, out ())
        Assert.EndsWith("✘ Region · cancelled\n" + show, out ())

[<Fact>]
let ``the cursor is restored when the input ends`` () =
    let env, out = keysEnv [ Key.Down ]
    Assert.Equal(Error PromptError.EndOfInput, Ask.select env region)
    Assert.EndsWith(show, out ())

[<Fact>]
let ``the cursor is restored when reading throws`` () =
    let term, out = fakeTerm true NoColour

    let input =
        { IsInputTty = true
          ReadKey = (fun () -> failwith "boom")
          ReadLine = (fun () -> None) }

    Assert.Throws<exn>(fun () -> Ask.select (Ask.env term input) region |> ignore) |> ignore
    Assert.EndsWith(show, out ())

[<Fact>]
let ``long labels are cut so no line wraps`` () =
    let cfg = Ask.Select.config "X" id [ System.String('y', 100) ]
    let lines = Ask.Select.view cfg NoColour 40 (Ask.Select.init cfg)
    for l in lines do
        Assert.True(Width.display l < 40, l)

[<Fact>]
let ``the cursor row is coloured and the others are not`` () =
    let lines = Ask.Select.view region Colour16 40 (Ask.Select.init region)
    Assert.Contains("\u001b[36m❯ eu-west-1", lines.[1])
    Assert.Equal("  us-east-1", lines.[2])

[<Fact>]
let ``off a terminal select takes the default item or the first`` () =
    let env, out = envWith false [] []
    Assert.Equal(Ok "eu-west-1", Ask.select env region)
    Assert.Equal(Ok "us-east-1", Ask.select env (region |> Ask.Select.withDefault 1))
    Assert.Equal("", out ())

[<Fact>]
let ``off a terminal an empty select fails and Fail always fails`` () =
    let env, _ = envWith false [] []

    match Ask.select env (Ask.Select.config "X" id []) with
    | Error(PromptError.NotInteractive m) -> Assert.Contains("X", m)
    | _ -> failwith "expected NotInteractive"

    match Ask.select (env |> Ask.withNonInteractive NonInteractive.Fail) region with
    | Error(PromptError.NotInteractive _) -> ()
    | _ -> failwith "expected NotInteractive"

[<Fact>]
let ``Ask on a pipe types the line into the filter and takes the first match`` () =
    let env, _ = envWith false [] [ "west" ]
    let env = env |> Ask.withNonInteractive NonInteractive.Ask
    Assert.Equal(Ok "eu-west-1", Ask.select env (region |> Ask.Select.withFilter))

// ---- multi-select --------------------------------------------------------------------------------------

let features = Ask.MultiSelect.config "Features" id [ "auth"; "cache"; "logs" ]

[<Fact>]
let ``space toggles and Enter returns the selection in list order`` () =
    let env, out = keysEnv [ Key.Down; Key.Down; Key.Character ' '; Key.Up; Key.Up; Key.Character ' '; Key.Enter ]
    Assert.Equal(Ok [ "auth"; "logs" ], Ask.multiSelect env features)
    Assert.EndsWith(collapse + "✔ Features › auth, logs\n" + show, out ())

[<Fact>]
let ``space again unselects`` () =
    let env, _ = keysEnv [ Key.Character ' '; Key.Character ' '; Key.Enter ]
    Assert.Equal(Ok [], Ask.multiSelect env features)

[<Fact>]
let ``nothing selected collapses to none`` () =
    let env, out = keysEnv [ Key.Enter ]
    Assert.Equal(Ok [], Ask.multiSelect env features)
    Assert.EndsWith("✔ Features › none\n" + show, out ())

[<Fact>]
let ``the view marks selected and unselected rows`` () =
    let lines = Ask.MultiSelect.view features NoColour 60 { Ask.MultiSelect.init features with Chosen = Set.ofList [ 1 ] }
    Assert.Equal<string list>(
        [ "? Features (space toggles, enter confirms) › "; "❯ ◯ auth"; "  ◉ cache"; "  ◯ logs" ],
        lines
    )

[<Fact>]
let ``ctrl+a selects all visible and again clears them`` () =
    let env, _ = keysEnv [ Key.Ctrl 'a'; Key.Enter ]
    Assert.Equal(Ok [ "auth"; "cache"; "logs" ], Ask.multiSelect env features)
    let env2, _ = keysEnv [ Key.Ctrl 'a'; Key.Ctrl 'a'; Key.Enter ]
    Assert.Equal(Ok [], Ask.multiSelect env2 features)

[<Fact>]
let ``items can start selected`` () =
    let cfg = features |> Ask.MultiSelect.withSelected (fun f -> f <> "cache")
    let env, _ = keysEnv [ Key.Enter ]
    Assert.Equal(Ok [ "auth"; "logs" ], Ask.multiSelect env cfg)

[<Fact>]
let ``the selection survives changing the filter`` () =
    let cfg = features |> Ask.MultiSelect.withFilter
    // select auth, filter to "lo", select logs, clear the filter, done
    let keys = [ Key.Character ' ' ] @ typed "lo" @ [ Key.Character ' '; Key.Ctrl 'u'; Key.Enter ]
    let env, _ = keysEnv keys
    Assert.Equal(Ok [ "auth"; "logs" ], Ask.multiSelect env cfg)

[<Fact>]
let ``ctrl+a only touches the filtered rows`` () =
    let cfg = features |> Ask.MultiSelect.withFilter
    // "a" matches auth and cache but not logs
    let env, _ = keysEnv (typed "a" @ [ Key.Ctrl 'a'; Key.Ctrl 'u'; Key.Enter ])
    Assert.Equal(Ok [ "auth"; "cache" ], Ask.multiSelect env cfg)

[<Fact>]
let ``multi-select pages like select`` () =
    let cfg = Ask.MultiSelect.config "N" id numbers |> Ask.MultiSelect.withPageSize 3
    let env, _ = keysEnv [ Key.PageDown; Key.PageDown; Key.Character ' '; Key.Enter ]
    Assert.Equal(Ok [ "item7" ], Ask.multiSelect env cfg)
    let lines = Ask.MultiSelect.view cfg NoColour 60 (Ask.MultiSelect.init cfg)
    Assert.Equal("  (1/10)", List.last lines)

[<Fact>]
let ``multi-select cancels and restores the cursor`` () =
    let env, out = keysEnv [ Key.Character ' '; Key.Escape ]
    Assert.Equal(Error PromptError.Cancelled, Ask.multiSelect env features)
    Assert.StartsWith(hide, out ())
    Assert.EndsWith("✘ Features · cancelled\n" + show, out ())

[<Fact>]
let ``off a terminal multi-select takes the default selection`` () =
    let env, _ = envWith false [] []
    Assert.Equal(Ok [], Ask.multiSelect env features)
    let cfg = features |> Ask.MultiSelect.withSelected (fun f -> f = "logs")
    Assert.Equal(Ok [ "logs" ], Ask.multiSelect env cfg)
