module Flap.Console.Tests.EditorPromptTests

open System.IO
open Xunit
open Flap.Console
open Flap.Console.Tests.PromptTests

/// A launcher that records what it was asked to run and edits the file like an editor would.
type FakeEditor(edit: string -> string, exitCode: int) =
    member val Calls = ResizeArray<string * string list>()
    member val SeenInitial = "" with get, set
    member val Path = "" with get, set

    member this.Launcher: Ask.Editor.Launcher =
        fun program args ->
            this.Calls.Add((program, args))
            let path = List.last args
            this.Path <- path
            this.SeenInitial <- File.ReadAllText path
            File.WriteAllText(path, edit this.SeenInitial)
            exitCode

let cfg = Ask.Editor.config "Notes"

[<Fact>]
let ``the editor command prefers VISUAL, then EDITOR, then a default`` () =
    let look pairs = fun n -> pairs |> List.tryFind (fst >> (=) n) |> Option.map snd
    Assert.Equal("code -w", Ask.Editor.command (look [ "VISUAL", "code -w"; "EDITOR", "nano" ]) false)
    Assert.Equal("nano", Ask.Editor.command (look [ "EDITOR", "nano" ]) false)
    Assert.Equal("nano", Ask.Editor.command (look [ "VISUAL", "  "; "EDITOR", "nano" ]) false)
    Assert.Equal("vi", Ask.Editor.command (look []) false)
    Assert.Equal("notepad", Ask.Editor.command (look []) true)

[<Fact>]
let ``a command splits on spaces and keeps quoted words together`` () =
    Assert.Equal<string list>([ "code"; "-w" ], Ask.Editor.split "code -w")
    Assert.Equal<string list>([ "C:\\Program Files\\x.exe"; "-w"; "--new" ], Ask.Editor.split "\"C:\\Program Files\\x.exe\"  -w --new")
    Assert.Equal<string list>([], Ask.Editor.split "   ")

[<Fact>]
let ``the text the editor leaves is returned without the trailing newline`` () =
    let ed = FakeEditor((fun _ -> "line 1\nline 2\n"), 0)
    Assert.Equal(Ok "line 1\nline 2", Ask.Editor.edit ed.Launcher "vi" cfg)

[<Fact>]
let ``the file starts with the initial text, has the extension and is deleted afterwards`` () =
    let ed = FakeEditor(id, 0)
    Ask.Editor.edit ed.Launcher "vi" (cfg |> Ask.Editor.withInitial "# draft" |> Ask.Editor.withExtension ".md") |> ignore
    Assert.Equal("# draft", ed.SeenInitial)
    Assert.EndsWith(".md", ed.Path)
    Assert.False(File.Exists ed.Path)

[<Fact>]
let ``the command's own arguments come before the file`` () =
    let ed = FakeEditor(id, 0)
    Ask.Editor.edit ed.Launcher "code -w" cfg |> ignore
    let program, args = ed.Calls.[0]
    Assert.Equal("code", program)
    Assert.Equal("-w", args.[0])
    Assert.Equal(2, args.Length)

[<Fact>]
let ``a failing editor is an error and the file is still deleted`` () =
    let ed = FakeEditor(id, 3)

    match Ask.Editor.edit ed.Launcher "vi" cfg with
    | Error(PromptError.EditorFailed m) -> Assert.Contains("exited with code 3", m)
    | _ -> failwith "expected EditorFailed"

    Assert.False(File.Exists ed.Path)

[<Fact>]
let ``an editor that cannot start is an error not an exception`` () =
    let boom: Ask.Editor.Launcher = fun _ _ -> failwith "no such program"

    match Ask.Editor.edit boom "nope" cfg with
    | Error(PromptError.EditorFailed m) -> Assert.Contains("no such program", m)
    | _ -> failwith "expected EditorFailed"

[<Fact>]
let ``an empty command is an error`` () =
    match Ask.Editor.edit (fun _ _ -> 0) "  " cfg with
    | Error(PromptError.EditorFailed _) -> ()
    | _ -> failwith "expected EditorFailed"

[<Fact>]
let ``Enter opens the editor and the answer is the edited text`` () =
    let ed = FakeEditor((fun _ -> "hello\n"), 0)
    let env, out = keysEnv [ Key.Enter ]
    Assert.Equal(Ok "hello", Ask.Editor.askWith ed.Launcher "vi" env cfg)
    Assert.Equal(1, ed.Calls.Count)
    Assert.Contains("? Notes (press Enter to open the editor) › ", out ())
    Assert.Contains("✔ Notes › edited in your editor", out ())

[<Fact>]
let ``escape before opening cancels and starts no editor`` () =
    let ed = FakeEditor(id, 0)
    let env, _ = keysEnv [ Key.Escape ]
    Assert.Equal(Error PromptError.Cancelled, Ask.Editor.askWith ed.Launcher "vi" env cfg)
    Assert.Equal(0, ed.Calls.Count)

[<Fact>]
let ``without a terminal the editor is never started`` () =
    let ed = FakeEditor(id, 0)
    let env, out = envWith false [] []

    match Ask.Editor.askWith ed.Launcher "vi" env cfg with
    | Error(PromptError.NotInteractive m) -> Assert.Contains("needs a terminal", m)
    | _ -> failwith "expected NotInteractive"

    Assert.Equal(0, ed.Calls.Count)
    Assert.Equal("", out ())

[<Fact>]
let ``reading answers from a pipe never starts the editor either`` () =
    let ed = FakeEditor(id, 0)
    let env, _ = envWith false [] [ "" ]
    let env = env |> Ask.withNonInteractive NonInteractive.Ask
    Assert.True(Result.isError (Ask.Editor.askWith ed.Launcher "vi" env cfg))
    Assert.Equal(0, ed.Calls.Count)

[<Fact>]
let ``CI on a terminal does not start the editor`` () =
    let ed = FakeEditor(id, 0)
    let env, _ = keysEnv [ Key.Enter ]
    let env = env |> Ask.withCi true |> Ask.withNonInteractive NonInteractive.Ask
    Assert.True(Result.isError (Ask.Editor.askWith ed.Launcher "vi" env cfg))
    Assert.Equal(0, ed.Calls.Count)
