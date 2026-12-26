module Flap.Console.Tests.PromptTests

open System
open Xunit
open Flap.Console

/// A fake terminal that records everything written to it.
let fakeTerm (isTty: bool) (level: ColourLevel) =
    let log = ResizeArray<string>()

    let term = TestTerminal.make log.Add 40 isTty level

    term, (fun () -> String.concat "" log)

/// An environment whose input has these keys (a terminal) and lines (for `Ask` on a pipe).
let envWith (isTty: bool) (keys: Key list) (lines: string list) =
    let term, out = fakeTerm isTty NoColour
    Ask.env term (TerminalInput.scripted isTty keys lines), out

let keysEnv (keys: Key list) = envWith true keys []

let typed (s: string) = TerminalInput.typeText s

let asInt (s: string) =
    match Int32.TryParse s with
    | true, n -> Ok n
    | _ -> Error "not a number"

let collapse = "\r\u001b[J"

// ---- text ----------------------------------------------------------------------------------------------

[<Fact>]
let ``text returns what was typed and collapses the prompt to one line`` () =
    let env, out = keysEnv (typed "Devon" @ [ Key.Enter ])
    let r = Ask.text env (Ask.Text.config "Name")
    Assert.Equal(Ok "Devon", r)
    Assert.EndsWith(collapse + "✔ Name › Devon\n", out ())

[<Fact>]
let ``text shows the prompt and the typed text as it goes`` () =
    let env, out = keysEnv (typed "ab" @ [ Key.Enter ])
    Ask.text env (Ask.Text.config "Name") |> ignore
    Assert.Contains("? Name › ", out ())
    Assert.Contains("? Name › ab", out ())

[<Fact>]
let ``text shows the default and takes it on empty input`` () =
    let env, out = keysEnv [ Key.Enter ]
    let r = Ask.text env (Ask.Text.config "Name" |> Ask.Text.withDefault "world")
    Assert.Equal(Ok "world", r)
    Assert.Contains("? Name (world) › ", out ())
    Assert.EndsWith("✔ Name › world\n", out ())

[<Fact>]
let ``typed text wins over the default`` () =
    let env, _ = keysEnv (typed "x" @ [ Key.Enter ])
    Assert.Equal(Ok "x", Ask.text env (Ask.Text.config "Name" |> Ask.Text.withDefault "world"))

[<Fact>]
let ``backspace and ctrl+u edit the buffer`` () =
    let env, _ = keysEnv (typed "abc" @ [ Key.Backspace; Key.Backspace; Key.Backspace; Key.Backspace ] @ typed "zz" @ [ Key.Ctrl 'u' ] @ typed "ok" @ [ Key.Enter ])
    Assert.Equal(Ok "ok", Ask.text env (Ask.Text.config "Name"))

[<Fact>]
let ``a value that does not parse shows a styled error and asks again`` () =
    let keys = typed "abc" @ [ Key.Enter; Key.Backspace; Key.Backspace; Key.Backspace ] @ typed "42" @ [ Key.Enter ]
    let term, out = fakeTerm true Colour16
    let env = Ask.env term (TerminalInput.scripted true keys [])
    let r = Ask.text env (Ask.Text.config "Port" |> Ask.Text.withParser asInt)
    Assert.Equal(Ok 42, r)
    // the error is red, above the input line, and gone from the collapsed line
    Assert.Contains("\u001b[31mnot a number\u001b[0m", out ())
    Assert.DoesNotContain("not a number", (out ()).Substring((out ()).LastIndexOf collapse))

[<Fact>]
let ``editing after an error clears it and the buffer is kept`` () =
    let cfg = Ask.Text.config "Port" |> Ask.Text.withParser asInt
    let s0 = Ask.Text.init

    let s1 =
        [ Key.Character 'a'; Key.Enter ]
        |> List.fold
            (fun s k ->
                match Ask.Text.update cfg k s with
                | PromptStep.Continue n -> n
                | _ -> failwith "expected Continue")
            s0

    Assert.Equal(Some "not a number", s1.Error)
    Assert.Equal("a", s1.Buffer)

    match Ask.Text.update cfg (Key.Character 'b') s1 with
    | PromptStep.Continue s2 ->
        Assert.Equal("ab", s2.Buffer)
        Assert.Equal(None, s2.Error)
    | _ -> failwith "expected Continue"

[<Fact>]
let ``the default goes through the parser too`` () =
    let env, _ = keysEnv [ Key.Enter ]
    let r = Ask.text env (Ask.Text.config "Port" |> Ask.Text.withDefault "8080" |> Ask.Text.withParser asInt)
    Assert.Equal(Ok 8080, r)

[<Fact>]
let ``nonEmpty rejects a blank answer until something is typed`` () =
    let env, _ = keysEnv ([ Key.Enter ] @ typed "x" @ [ Key.Enter ])
    Assert.Equal(Ok "x", Ask.text env (Ask.Text.config "Name" |> Ask.Text.withParser Ask.Text.nonEmpty))

[<Fact>]
let ``text can mask what is typed`` () =
    let env, out = keysEnv (typed "abc" @ [ Key.Enter ])
    let r = Ask.text env (Ask.Text.config "Code" |> Ask.Text.masked '*')
    Assert.Equal(Ok "abc", r)
    Assert.Contains("? Code › ***", out ())
    Assert.DoesNotContain("abc", out ())

[<Fact>]
let ``escape cancels, leaves a cancelled line and does not throw`` () =
    let env, out = keysEnv (typed "ab" @ [ Key.Escape ])
    Assert.Equal(Error PromptError.Cancelled, Ask.text env (Ask.Text.config "Name"))
    Assert.EndsWith(collapse + "✘ Name · cancelled\n", out ())

[<Fact>]
let ``ctrl+c cancels and ctrl+d cancels only an empty buffer`` () =
    let env, _ = keysEnv [ Key.Ctrl 'c' ]
    Assert.Equal(Error PromptError.Cancelled, Ask.text env (Ask.Text.config "Name"))
    let env2, _ = keysEnv [ Key.Ctrl 'd' ]
    Assert.Equal(Error PromptError.Cancelled, Ask.text env2 (Ask.Text.config "Name"))
    let env3, _ = keysEnv (typed "a" @ [ Key.Ctrl 'd'; Key.Enter ])
    Assert.Equal(Ok "a", Ask.text env3 (Ask.Text.config "Name"))

[<Fact>]
let ``running out of keys is EndOfInput`` () =
    let env, _ = keysEnv (typed "a")
    Assert.Equal(Error PromptError.EndOfInput, Ask.text env (Ask.Text.config "Name"))

[<Fact>]
let ``a long answer is shown from its end so it never wraps`` () =
    let env, out = keysEnv (typed (String('x', 100) + "END") @ [ Key.Enter ])
    Ask.text env (Ask.Text.config "Name") |> ignore

    for frame in (out ()).Split([| collapse |], StringSplitOptions.None) do
        for line in frame.Split '\n' do
            Assert.True(Width.display line < 40, line)

[<Fact>]
let ``colour is applied to the prompt and absent without it`` () =
    let term, out = fakeTerm true Colour16
    let env = Ask.env term (TerminalInput.scripted true (typed "a" @ [ Key.Enter ]) [])
    Ask.text env (Ask.Text.config "Name") |> ignore
    Assert.Contains("\u001b[", out ())
    Assert.Equal("✔ Name › a\n", Width.stripAnsi ((out ()).Substring((out ()).LastIndexOf collapse + collapse.Length)))

    let env2, out2 = keysEnv (typed "a" @ [ Key.Enter ])
    Ask.text env2 (Ask.Text.config "Name") |> ignore
    Assert.DoesNotContain("\u001b[3", out2 ())

// ---- confirm -------------------------------------------------------------------------------------------

[<Fact>]
let ``confirm hint shows the default`` () =
    Assert.Equal("[Y/n]", Ask.Confirm.hint true)
    Assert.Equal("[y/N]", Ask.Confirm.hint false)

[<Fact>]
let ``confirm answers on y and n in either case`` () =
    for k, expected in [ 'y', true; 'Y', true; 'n', false; 'N', false ] do
        let env, _ = keysEnv [ Key.Character k ]
        Assert.Equal(Ok expected, Ask.confirm env (Ask.Confirm.config "Go?" (not expected)))

[<Fact>]
let ``confirm takes the default on Enter`` () =
    let env, out = keysEnv [ Key.Enter ]
    Assert.Equal(Ok false, Ask.confirm env (Ask.Confirm.config "Overwrite?" false))
    Assert.Contains("? Overwrite? [y/N] › ", out ())
    Assert.EndsWith("✔ Overwrite? › No\n", out ())

[<Fact>]
let ``confirm ignores other keys`` () =
    let env, _ = keysEnv [ Key.Character 'x'; Key.Up; Key.Tab; Key.Character 'y' ]
    Assert.Equal(Ok true, Ask.confirm env (Ask.Confirm.config "Go?" false))

[<Fact>]
let ``confirm cancels on escape and ctrl+c`` () =
    for k in [ Key.Escape; Key.Ctrl 'c' ] do
        let env, out = keysEnv [ k ]
        Assert.Equal(Error PromptError.Cancelled, Ask.confirm env (Ask.Confirm.config "Go?" true))
        Assert.EndsWith("✘ Go? · cancelled\n", out ())

let showCursor = "\u001b[?25h"

// ---- toggle --------------------------------------------------------------------------------------------

[<Fact>]
let ``toggle takes the default on Enter and shows both labels`` () =
    let env, out = keysEnv [ Key.Enter ]
    Assert.Equal(Ok false, Ask.toggle env (Ask.Toggle.config "Overwrite?" false))
    Assert.Contains("? Overwrite?   Yes  [No]", out ())
    Assert.EndsWith("✔ Overwrite? › No\n" + showCursor, out ())

[<Fact>]
let ``toggle moves the highlight with the arrows, h, l and Tab`` () =
    for keys, expected in
        [ [ Key.Right; Key.Enter ], false
          [ Key.Left; Key.Enter ], true
          [ Key.Character 'l'; Key.Enter ], false
          [ Key.Character 'h'; Key.Enter ], true
          [ Key.Tab; Key.Enter ], false
          [ Key.Tab; Key.Tab; Key.Enter ], true ] do
        let env, _ = keysEnv keys
        Assert.Equal(Ok expected, Ask.toggle env (Ask.Toggle.config "Go?" true))

[<Fact>]
let ``toggle redraws the highlight as it moves`` () =
    let env, out = keysEnv [ Key.Right; Key.Enter ]
    Ask.toggle env (Ask.Toggle.config "Go?" true) |> ignore
    Assert.Contains("[Yes]  No ", out ())
    Assert.Contains(" Yes  [No]", out ())

[<Fact>]
let ``toggle answers on y and n whatever is highlighted`` () =
    for k, expected in [ 'y', true; 'Y', true; 'n', false; 'N', false ] do
        let env, _ = keysEnv [ Key.Character k ]
        Assert.Equal(Ok expected, Ask.toggle env (Ask.Toggle.config "Go?" (not expected)))

[<Fact>]
let ``toggle ignores other keys`` () =
    let env, _ = keysEnv [ Key.Character 'x'; Key.Up; Key.Down; Key.Enter ]
    Assert.Equal(Ok true, Ask.toggle env (Ask.Toggle.config "Go?" true))

[<Fact>]
let ``toggle cancels on escape and ctrl+c`` () =
    for k in [ Key.Escape; Key.Ctrl 'c' ] do
        let env, out = keysEnv [ k ]
        Assert.Equal(Error PromptError.Cancelled, Ask.toggle env (Ask.Toggle.config "Go?" true))
        Assert.EndsWith("✘ Go? · cancelled\n" + showCursor, out ())

[<Fact>]
let ``toggle withLabels shows and answers with the custom labels`` () =
    let cfg = Ask.Toggle.config "Delete it?" false |> Ask.Toggle.withLabels "Delete" "Keep"
    let env, out = keysEnv [ Key.Enter ]
    Assert.Equal(Ok false, Ask.toggle env cfg)
    Assert.Contains(" Delete  [Keep]", out ())
    Assert.EndsWith("✔ Delete it? › Keep\n" + showCursor, out ())
    let env, out = keysEnv [ Key.Left; Key.Enter ]
    Assert.Equal(Ok true, Ask.toggle env cfg)
    Assert.EndsWith("✔ Delete it? › Delete\n" + showCursor, out ())

[<Fact>]
let ``toggle view reverses the highlighted label when colour is on`` () =
    let cfg = Ask.Toggle.config "Go?" true
    let on = Ask.Toggle.view cfg Colour16 40 true |> String.concat ""
    let off = Ask.Toggle.view cfg Colour16 40 false |> String.concat ""
    Assert.Contains("\u001b[", on)
    Assert.NotEqual<string>(on, off)
    Assert.Equal<string list>([ "? Go?  [Yes]  No " ], Ask.Toggle.view cfg NoColour 40 true)

[<Fact>]
let ``toggle view shortens long labels to fit`` () =
    let cfg = Ask.Toggle.config "Go?" true |> Ask.Toggle.withLabels (String('a', 60)) (String('b', 60))
    for line in Ask.Toggle.view cfg NoColour 30 true do
        Assert.True(Width.display line < 30, line)

[<Fact>]
let ``off a terminal toggle takes its default`` () =
    let env, out = envWith false [] []
    Assert.Equal(Ok true, Ask.toggle env (Ask.Toggle.config "Go?" true))
    Assert.Equal("", out ())

[<Fact>]
let ``Ask on a pipe answers toggle from a line`` () =
    for line, expected in [ "y", true; "n", false; "", false ] do
        let env, _ = envWith false [] [ line ]
        let env = env |> Ask.withNonInteractive NonInteractive.Ask
        Assert.Equal(Ok expected, Ask.toggle env (Ask.Toggle.config "Go?" false))

// ---- not interactive -----------------------------------------------------------------------------------

[<Fact>]
let ``off a terminal the default is taken without drawing or reading`` () =
    let env, out = envWith false [ Key.Character 'x' ] []
    Assert.Equal(Ok "world", Ask.text env (Ask.Text.config "Name" |> Ask.Text.withDefault "world"))
    Assert.Equal("", out ())

[<Fact>]
let ``off a terminal confirm takes its default`` () =
    let env, _ = envWith false [] []
    Assert.Equal(Ok true, Ask.confirm env (Ask.Confirm.config "Go?" true))

[<Fact>]
let ``off a terminal without a default it fails with a message naming the prompt`` () =
    let env, out = envWith false [] []

    match Ask.text env (Ask.Text.config "Name") with
    | Error(PromptError.NotInteractive msg) ->
        Assert.Contains("Name", msg)
        Assert.Contains("no default", msg)
    | other -> failwithf "unexpected %s" (string other)

    Assert.Equal("", out ())

[<Fact>]
let ``an invalid default is reported not interactive`` () =
    let env, _ = envWith false [] []

    match Ask.text env (Ask.Text.config "Port" |> Ask.Text.withDefault "x" |> Ask.Text.withParser asInt) with
    | Error(PromptError.NotInteractive msg) -> Assert.Contains("not a number", msg)
    | _ -> failwith "expected NotInteractive"

[<Fact>]
let ``the Fail policy fails even with a default`` () =
    let env, _ = envWith false [] []
    let env = env |> Ask.withNonInteractive NonInteractive.Fail

    match Ask.text env (Ask.Text.config "Name" |> Ask.Text.withDefault "world") with
    | Error(PromptError.NotInteractive _) -> ()
    | _ -> failwith "expected NotInteractive"

[<Fact>]
let ``CI counts as not interactive even on a terminal`` () =
    let env, out = envWith true [ Key.Character 'x' ] []
    let env = env |> Ask.withCi true
    Assert.Equal(Ok "world", Ask.text env (Ask.Text.config "Name" |> Ask.Text.withDefault "world"))
    Assert.Equal("", out ())

[<Fact>]
let ``Fail on a terminal still asks`` () =
    let env, _ = keysEnv (typed "a" @ [ Key.Enter ])
    let env = env |> Ask.withNonInteractive NonInteractive.Fail
    Assert.Equal(Ok "a", Ask.text env (Ask.Text.config "Name"))

[<Fact>]
let ``Ask reads a line per question when there is no terminal`` () =
    let env, out = envWith false [] [ "Devon" ]
    let env = env |> Ask.withNonInteractive NonInteractive.Ask
    Assert.Equal(Ok "Devon", Ask.text env (Ask.Text.config "Name"))
    Assert.Equal("? Name › \n> ", out ())

[<Fact>]
let ``Ask on a pipe uses the default for an empty line`` () =
    let env, _ = envWith false [] [ "" ]
    let env = env |> Ask.withNonInteractive NonInteractive.Ask
    Assert.Equal(Ok "world", Ask.text env (Ask.Text.config "Name" |> Ask.Text.withDefault "world"))

[<Fact>]
let ``Ask on a pipe asks again after an invalid line and shows the error`` () =
    let env, out = envWith false [] [ "abc"; "7" ]
    let env = env |> Ask.withNonInteractive NonInteractive.Ask
    Assert.Equal(Ok 7, Ask.text env (Ask.Text.config "Port" |> Ask.Text.withParser asInt))
    Assert.Contains("✘ not a number", out ())

[<Fact>]
let ``Ask on a pipe answers confirm from a line`` () =
    let env, _ = envWith false [] [ "y" ]
    let env = env |> Ask.withNonInteractive NonInteractive.Ask
    Assert.Equal(Ok true, Ask.confirm env (Ask.Confirm.config "Go?" false))

[<Fact>]
let ``Ask on a pipe is EndOfInput when stdin runs out`` () =
    let env, _ = envWith false [] []
    let env = env |> Ask.withNonInteractive NonInteractive.Ask
    Assert.Equal(Error PromptError.EndOfInput, Ask.text env (Ask.Text.config "Name"))

[<Fact>]
let ``Ask in CI on a terminal still reads keys`` () =
    let env, _ = keysEnv (typed "k" @ [ Key.Enter ])
    let env = env |> Ask.withNonInteractive NonInteractive.Ask |> Ask.withCi true
    Assert.Equal(Ok "k", Ask.text env (Ask.Text.config "Name"))

[<Fact>]
let ``output that is not a terminal is not interactive`` () =
    let term, out = fakeTerm false NoColour
    let env = Ask.env term (TerminalInput.scripted true [ Key.Character 'x' ] [])
    Assert.Equal(Ok "d", Ask.text env (Ask.Text.config "Name" |> Ask.Text.withDefault "d"))
    Assert.Equal("", out ())

// ---- arg or prompt -------------------------------------------------------------------------------------

[<Fact>]
let ``ifMissing uses the argument and never asks`` () =
    let asked = ref false

    let r =
        Ask.ifMissing (Some "from-arg") (fun () ->
            asked.Value <- true
            Ok "x")

    Assert.Equal(Ok "from-arg", r)
    Assert.False asked.Value

[<Fact>]
let ``ifMissing asks when there is no argument`` () =
    let env, _ = keysEnv (typed "typed" @ [ Key.Enter ])
    let r = Ask.ifMissing None (fun () -> Ask.text env (Ask.Text.config "Name"))
    Assert.Equal(Ok "typed", r)

[<Fact>]
let ``ifMissing passes a failure through`` () =
    let env, _ = envWith false [] []
    let r = Ask.ifMissing None (fun () -> Ask.text env (Ask.Text.config "Name"))
    Assert.True(Result.isError r)

[<Fact>]
let ``isCi reads the CI variable`` () =
    let look (v: string option) = fun (name: string) -> if name = "CI" then v else None
    Assert.True(Ask.isCi (look (Some "true")))
    Assert.True(Ask.isCi (look (Some "1")))
    Assert.False(Ask.isCi (look (Some "")))
    Assert.False(Ask.isCi (look (Some "0")))
    Assert.False(Ask.isCi (look (Some "False")))
    Assert.False(Ask.isCi (look None))

[<Fact>]
let ``usesKeys needs a terminal for keys and one to draw on, and no CI unless the policy is Ask`` () =
    let tty, _ = envWith true [] []
    let pipe, _ = envWith false [] []
    Assert.True(Ask.usesKeys tty)
    Assert.False(Ask.usesKeys pipe)
    Assert.False(Ask.usesKeys (tty |> Ask.withCi true))
    Assert.True(Ask.usesKeys (tty |> Ask.withCi true |> Ask.withNonInteractive NonInteractive.Ask))

[<Fact>]
let ``describe gives a sentence for each error`` () =
    Assert.Equal("cancelled", Ask.describe PromptError.Cancelled)
    Assert.Equal("no more input", Ask.describe PromptError.EndOfInput)
    Assert.Equal("x", Ask.describe (PromptError.NotInteractive "x"))

// ---- redrawing in place --------------------------------------------------------------------------------

/// A terminal `width` by `height` that records each write; `onWrite` sees the writes so far (to resize mid-prompt).
let sizedTerm (width: int ref) (height: int) (onWrite: ResizeArray<string> -> unit) =
    let log = ResizeArray<string>()
    let term =
        { TestTerminal.make (fun s -> log.Add s; onWrite log) 40 true NoColour with
            Width = (fun () -> width.Value)
            Height = (fun () -> height) }
    term, log

/// A machine that shows `frames.[n]` after `n` keys (the last frame from then on); Enter answers.
let framesMachine (hideCursor: bool) (frames: string list list) : PromptMachine<int, int> =
    { Title = "T"
      Init = 0
      Update =
        fun _ _ key n ->
            match key with
            | Key.Enter -> PromptStep.Done n
            | _ -> PromptStep.Continue(n + 1)
      View = fun _ _ _ n -> frames.[min n (frames.Length - 1)]
      Answer = string
      Fallback = fun () -> Error "none"
      HideCursor = hideCursor
      Reset = id }

/// The frames drawn (the writes without the cursor hide and show).
let draws (log: ResizeArray<string>) =
    log |> Seq.filter (fun s -> s <> "\u001b[?25l" && s <> "\u001b[?25h") |> List.ofSeq

let lines (n: int) = [ for i in 0 .. n - 1 -> $"l{i}" ]

[<Fact>]
let ``a line wider than the terminal counts as the rows it wraps onto when going back up`` () =
    let term, log = sizedTerm (ref 40) 24 ignore
    let env = Ask.env term (TerminalInput.scripted true [ Key.Character 'a'; Key.Enter ] [])
    Ask.run env (framesMachine false [ [ String.replicate 50 "x" ]; [ "short" ] ]) |> ignore
    let d = draws log
    Assert.Equal("\u001b[1A\r\u001b[Jshort", d.[1])
    Assert.StartsWith("\r\u001b[J", d.[2])

[<Fact>]
let ``a line exactly as wide as the terminal takes one row`` () =
    let term, log = sizedTerm (ref 40) 24 ignore
    let env = Ask.env term (TerminalInput.scripted true [ Key.Character 'a'; Key.Enter ] [])
    Ask.run env (framesMachine false [ [ "top"; String.replicate 40 "x" ]; [ "short" ] ]) |> ignore
    Assert.Equal("\u001b[1A\r\u001b[Jshort", (draws log).[1])

[<Fact>]
let ``a list taller than the terminal keeps its first rows, and going back up reaches the first`` () =
    let term, log = sizedTerm (ref 40) 4 ignore
    let env = Ask.env term (TerminalInput.scripted true [ Key.Character 'a'; Key.Enter ] [])
    Ask.run env (framesMachine true [ lines 10 ]) |> ignore
    let d = draws log
    Assert.Equal("\r\u001b[Jl0\nl1\nl2\nl3", d.[0])
    Assert.Equal("\u001b[3A\r\u001b[Jl0\nl1\nl2\nl3", d.[1])

[<Fact>]
let ``a typed-input prompt taller than the terminal keeps its last rows, where the cursor is`` () =
    let term, log = sizedTerm (ref 40) 4 ignore
    let env = Ask.env term (TerminalInput.scripted true [ Key.Enter ] [])
    Ask.run env (framesMachine false [ lines 10 ]) |> ignore
    Assert.Equal("\r\u001b[Jl6\nl7\nl8\nl9", (draws log).[0])

[<Fact>]
let ``a line that does not fit whole in the rows left is cut to them`` () =
    let term, log = sizedTerm (ref 10) 3 ignore
    let env = Ask.env term (TerminalInput.scripted true [ Key.Character 'a'; Key.Enter ] [])
    Ask.run env (framesMachine true [ [ "head"; String.replicate 30 "x" ] ]) |> ignore
    let d = draws log
    Assert.Equal("\r\u001b[Jhead\n" + String.replicate 20 "x", d.[0])
    Assert.StartsWith("\u001b[2A\r\u001b[J", d.[1])

[<Fact>]
let ``each redraw reads the terminal's width again`` () =
    let width = ref 40
    let term, log = sizedTerm width 24 (fun log -> if log.Count = 1 then width.Value <- 20)
    let env = Ask.env term (TerminalInput.scripted true [ Key.Character 'a'; Key.Character 'a'; Key.Enter ] [])
    Ask.run env (framesMachine false [ [ String.replicate 30 "x" ] ]) |> ignore
    let d = draws log
    // drawn at 40 columns on one row, then the terminal narrows to 20: it rewraps that line onto two rows
    Assert.StartsWith("\u001b[1A\r\u001b[J", d.[1])
    Assert.StartsWith("\u001b[1A\r\u001b[J", d.[2])

[<Fact>]
let ``a select with a page taller than the terminal stays on the screen, question first`` () =
    let term, log = sizedTerm (ref 40) 8 ignore
    let env = Ask.env term (TerminalInput.scripted true [ Key.Down; Key.Enter ] [])
    let cfg = Ask.Select.config "Pick" id [ for i in 1..40 -> $"item{i}" ] |> Ask.Select.withPageSize 30
    Assert.Equal(Ok "item2", Ask.select env cfg)
    let first = (draws log).[0]
    Assert.Equal(8, first.Split('\n').Length)
    Assert.Contains("Pick", first.Split('\n').[0])
    Assert.StartsWith("\u001b[7A\r\u001b[J", (draws log).[1])

// ---- lists that fit the terminal's height -------------------------------------------------------------

let private forty = [ for i in 1..40 -> $"item{i}" ]

[<Fact>]
let ``a select machine pages by the rows that fit the height it is given`` () =
    let m = Ask.Select.machine (Ask.Select.config "Pick" id forty |> Ask.Select.withPageSize 30)
    match m.Update 40 8 Key.PageDown m.Init with
    | PromptStep.Continue s -> Assert.Equal(6, s.Cursor)
    | _ -> failwith "expected to continue"
    match m.Update 40 100 Key.PageDown m.Init with
    | PromptStep.Continue s -> Assert.Equal(30, s.Cursor)
    | _ -> failwith "expected to continue"
    Assert.Equal(8, (m.View (Ask.defaultLook NoColour) 40 8 m.Init).Length)

[<Fact>]
let ``a select shows only the rows that fit and keeps the cursor in view`` () =
    let term, log = sizedTerm (ref 40) 8 ignore
    let env = Ask.env term (TerminalInput.scripted true (List.replicate 20 Key.Down @ [ Key.Enter ]) [])
    let cfg = Ask.Select.config "Pick" id forty |> Ask.Select.withPageSize 30
    Assert.Equal(Ok "item21", Ask.select env cfg)
    let frames = draws log
    let first = frames.[0].Split('\n')
    Assert.Equal(8, first.Length)
    Assert.Contains("(1/40)", first.[7])
    let last = frames.[frames.Length - 2].Split('\n')
    Assert.Equal(8, last.Length)
    Assert.Contains(last, fun l -> l.Contains "item21")
    Assert.Contains("(21/40)", last.[7])

[<Fact>]
let ``PageDown in a select moves by the rows that fit`` () =
    let term, _ = sizedTerm (ref 40) 8 ignore
    let env = Ask.env term (TerminalInput.scripted true [ Key.PageDown; Key.Enter ] [])
    Assert.Equal(Ok "item7", Ask.select env (Ask.Select.config "Pick" id forty |> Ask.Select.withPageSize 30))

[<Fact>]
let ``PageDown in a multi-select moves by the rows that fit`` () =
    let term, log = sizedTerm (ref 60) 8 ignore
    let env = Ask.env term (TerminalInput.scripted true [ Key.PageDown; Key.Character ' '; Key.Enter ] [])
    Assert.Equal(Ok [ "item7" ], Ask.multiSelect env (Ask.MultiSelect.config "Pick" id forty |> Ask.MultiSelect.withPageSize 30))
    Assert.Equal(8, (draws log).[0].Split('\n').Length)

[<Fact>]
let ``a list asked on a pipe shows its whole page`` () =
    let m = Ask.Select.machine (Ask.Select.config "Pick" id forty |> Ask.Select.withPageSize 30)
    Assert.Equal(32, (m.View (Ask.defaultLook NoColour) 40 System.Int32.MaxValue m.Init).Length)

[<Fact>]
let ``a list whose question wraps shows a row fewer and keeps its footer`` () =
    let term, log = sizedTerm (ref 40) 8 ignore
    let env = Ask.env term (TerminalInput.scripted true [ Key.PageDown; Key.Character ' '; Key.Enter ] [])
    // "? Pick (space toggles, enter confirms) › " is 41 columns: two rows on a terminal 40 wide.
    Assert.Equal(Ok [ "item6" ], Ask.multiSelect env (Ask.MultiSelect.config "Pick" id forty |> Ask.MultiSelect.withPageSize 30))
    let first = (draws log).[0].Split('\n')
    Assert.Equal(7, first.Length)
    Assert.Contains("(1/40)", first.[6])

// ---- redrawing on a resize ----------------------------------------------------------------------------

/// A terminal `width` by `height` that records each write and can be resized by hand, and keys that run
/// `before n` just before the `n`th key (from 0) is read: a resize while the prompt waits for that key.
let private resizing (width: int) (height: int) (keys: Key list) (before: (int -> int -> unit) -> int -> unit) =
    let log = ResizeArray<string>()
    let term, resize = Terminal.resizable width height (TestTerminal.make log.Add width true NoColour)
    let queue = ref keys
    let count = ref 0
    let input =
        { TerminalInput.scripted true [] [] with
            ReadKey =
                fun () ->
                    before resize count.Value
                    count.Value <- count.Value + 1
                    match queue.Value with
                    | k :: rest ->
                        queue.Value <- rest
                        Some k
                    | [] -> None }
    Ask.env term input, log, resize

[<Fact>]
let ``a resize redraws the prompt at the new size without waiting for a key`` () =
    let env, log, _ = resizing 40 24 [ Key.Enter ] (fun resize n -> if n = 0 then resize 40 8)
    let cfg = Ask.Select.config "Pick" id forty |> Ask.Select.withPageSize 30
    Assert.Equal(Ok "item1", Ask.select env cfg)
    let d = draws log
    // the first frame (24 rows), the redraw at 8 rows, the answered line
    Assert.Equal(3, d.Length)
    Assert.Equal(24, d.[0].Split('\n').Length)
    Assert.StartsWith("\u001b[23A\r\u001b[J", d.[1])
    Assert.Equal(8, d.[1].Split('\n').Length)
    Assert.StartsWith("\u001b[7A\r\u001b[J", d.[2])

[<Fact>]
let ``after a terminal narrows, going back up counts the last frame at the new width`` () =
    let env, log, _ = resizing 40 24 [ Key.Enter ] (fun resize n -> if n = 0 then resize 20 24)
    Ask.run env (framesMachine false [ [ String.replicate 30 "x" ] ]) |> ignore
    let d = draws log
    // one row at 40 columns; rewrapped by the terminal onto two at 20
    Assert.StartsWith("\u001b[1A\r\u001b[J", d.[1])

[<Fact>]
let ``a resize after the answer draws nothing`` () =
    let env, log, resize = resizing 40 24 [ Key.Enter ] (fun _ _ -> ())
    Ask.run env (framesMachine false [ [ "a" ] ]) |> ignore
    let written = log.Count
    resize 30 10
    Assert.Equal(written, log.Count)

// ---- wrapped labels that fit the terminal's height ----------------------------------------------------

/// Labels that wrap onto three lines in a list on a terminal 40 wide (37 columns for the label).
let private long = [ for i in 1..20 -> $"item{i:D2} " + String.concat " " (List.replicate 14 "word") ]

/// The screen rows a frame takes on a terminal 40 wide, without the cursor movement in front of it.
let private frameRows (frame: string) =
    frame.Split('\n') |> Array.sumBy (fun l -> max 1 ((Width.display l + 39) / 40))

[<Fact>]
let ``a wrapping list counts lines, not items, to fit the terminal and keeps the cursor in view`` () =
    let term, log = sizedTerm (ref 40) 10 ignore
    let env = Ask.env term (TerminalInput.scripted true (List.replicate 12 Key.Down @ [ Key.Enter ]) [])
    let cfg = Ask.Select.config "Pick" id long |> Ask.Select.withPageSize 7 |> Ask.Select.withWrap
    Assert.Equal(Ok(List.item 12 long), Ask.select env cfg)
    for frame in List.truncate (List.length (draws log) - 1) (draws log) do
        Assert.True(frameRows frame <= 10, $"a frame took {frameRows frame} rows:\n{frame}")
        Assert.Contains("/20)", frame)
    let last = (draws log).[List.length (draws log) - 2]
    Assert.Contains("item13", last)

[<Fact>]
let ``PageDown in a wrapping list moves by the items shown`` () =
    // 10 rows: the question, the footer and 8 lines, which hold two labels of three lines
    let term, _ = sizedTerm (ref 40) 10 ignore
    let env = Ask.env term (TerminalInput.scripted true [ Key.PageDown; Key.Enter ] [])
    let cfg = Ask.Select.config "Pick" id long |> Ask.Select.withPageSize 7 |> Ask.Select.withWrap
    Assert.Equal(Ok(List.item 2 long), Ask.select env cfg)

[<Fact>]
let ``a wrapping multi-select fits the terminal too`` () =
    let term, log = sizedTerm (ref 40) 10 ignore
    let env = Ask.env term (TerminalInput.scripted true [ Key.PageDown; Key.Character ' '; Key.Enter ] [])
    let cfg = Ask.MultiSelect.config "Pick" id long |> Ask.MultiSelect.withPageSize 7 |> Ask.MultiSelect.withWrap
    Assert.Equal(Ok [ List.item 2 long ], Ask.multiSelect env cfg)
    Assert.True(frameRows (draws log).[0] <= 10)

[<Fact>]
let ``a cursor label taller than the terminal is cut to fit, ending with an ellipsis`` () =
    let term, log = sizedTerm (ref 40) 6 ignore
    let env = Ask.env term (TerminalInput.scripted true [ Key.Enter ] [])
    let huge = String.concat " " (List.replicate 60 "word")
    let cfg = Ask.Select.config "Pick" id [ huge; "b" ] |> Ask.Select.withWrap
    Assert.Equal(Ok huge, Ask.select env cfg)
    let first = (draws log).[0]
    Assert.True(frameRows first <= 6, $"the frame took {frameRows first} rows:\n{first}")
    Assert.Contains("…", first)
    Assert.Contains("(1/2)", first)

[<Fact>]
let ``a redraw goes back to the first column itself, for a resize while a key read holds raw mode`` () =
    // raw mode turns off the terminal's own \n to \r\n, so every line break must carry its \r
    let env, log, _ = resizing 40 24 [ Key.Enter ] (fun resize n -> if n = 0 then resize 40 8)
    let cfg = Ask.Select.config "Pick" id forty |> Ask.Select.withPageSize 30
    Ask.select env cfg |> ignore
    // the first frame (drawn between keys), the redraw on the resize, the answered line
    let resized = (draws log).[1]
    Assert.Equal(8, resized.Split("\r\n").Length)
    Assert.DoesNotMatch("[^\r]\n", resized)
