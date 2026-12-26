/// `flap file`: browse directories (a fixed tree here) and print the path picked. Paths go to stdout, the list to
/// stderr. The last tests read real directories through `FileSystem.system`.
module Flap.Cli.Tests.FileTests

open System.IO
open Xunit
open Flap.Console
open Flap.Testing
open Flap.Cli
open Flap.Cli.Prompts
open Flap.Cli.Tests.TestCli

let private plain = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots"))

// In list order, /work is: docs/ empty/ link/ locked/ src/ a.txt b.md broken
let private tree : World =
    { world with StdinTty = true }
    |> withTree
        [ "/", Ok [ dir "work"; dir "etc" ]
          "/etc", Ok [ file "hosts" 10L ]
          "/work",
          Ok
              [ file "b.md" 2048L
                file "a.txt" 12L
                dir "src"
                dir "docs"
                dir "empty"
                dir "locked"
                file ".env" 5L
                dir ".git"
                { dir "link" with Link = Some "../etc" }
                { file "broken" 0L with
                    Kind = EntryKind.Unknown
                    Size = None
                    Mode = None
                    Link = Some "gone"
                    Error = Some "broken link" } ]
          "/work/src", Ok [ file "main.fs" 100L; file "Lib.fs" 200L; file "notes.txt" 3L ]
          "/work/docs", Ok [ file ".hidden" 1L ]
          "/work/empty", Ok []
          "/work/locked", Error "permission denied"
          "/work/link", Ok [ file "hosts" 10L ] ]

let private browse (ks: Key list) (argv: string list) =
    run (tree |> withTty |> withKeys ks) ("file" :: argv) Cli.app

let private typed (text: string) = TerminalInput.typeText text
let private drawn (r: CliResult) = Width.stripAnsi r.Stderr

/// The answer of these keys: exit 0 and this on stdout.
let private picks (expected: string) (ks: Key list) (argv: string list) =
    let r = browse ks argv
    Assert.Equal("", (if r.ExitCode = 0 then "" else r.Stderr))
    Assert.Equal(expected, r.Stdout)

// ---- one file ----------------------------------------------------------------------------------------------

[<Fact>]
let ``directories come first, by name, and only the path goes to stdout`` () =
    let r = browse [ Key.End; Key.Up; Key.Up; Key.Enter ] []
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("/work/a.txt\n", r.Stdout)
    let text = drawn r
    let at (s: string) = text.IndexOf(s, System.StringComparison.Ordinal)
    Assert.True(at "docs/" < at "src/" && at "src/" < at "a.txt" && at "a.txt" < at "b.md")

[<Fact>]
let ``Enter and Right go into a directory, Enter picks a file at once`` () =
    picks "/work/src/Lib.fs\n" (typed "src" @ [ Key.Enter; Key.Enter ]) []
    picks "/work/src/main.fs\n" (typed "src" @ [ Key.Right; Key.Down; Key.Enter ]) []

[<Fact>]
let ``Left goes up with the cursor on the directory just left`` () =
    picks "/work/src/Lib.fs\n" [ Key.Left; Key.Right; Key.Enter ] [ "src" ]
    picks "/etc/hosts\n" [ Key.Left; Key.Up; Key.Enter; Key.Enter ] []

[<Fact>]
let ``Left at the root stays there`` () =
    picks "/etc/hosts\n" [ Key.Left; Key.Left; Key.Enter; Key.Enter ] [ "/etc"; "--glob"; "h*" ]

[<Fact>]
let ``Right on a file does nothing`` () =
    picks "/work/src/Lib.fs\n" [ Key.Right; Key.Enter ] [ "src" ]

[<Fact>]
let ``typing filters by name, not by size, and Backspace edits the filter before it goes up`` () =
    picks "/work/b.md\n" (typed "md" @ [ Key.Enter ]) []
    picks "/work/src/main.fs\n" (typed "mx" @ [ Key.Backspace; Key.Enter ]) [ "src" ]
    picks "/work/a.txt\n" (Key.Backspace :: typed "a.t" @ [ Key.Enter ]) [ "src" ]
    let r = browse (typed "KiB" @ [ Key.Escape ]) [ "--size" ]
    Assert.Contains("no matches", drawn r)

[<Fact>]
let ``Ctrl+U clears the filter and Ctrl+W deletes a word`` () =
    picks "/work/src/Lib.fs\n" (typed "main" @ [ Key.Ctrl 'u'; Key.Enter ]) [ "src" ]
    picks "/work/src/Lib.fs\n" (typed "main" @ [ Key.Ctrl 'w'; Key.Enter ]) [ "src" ]

[<Fact>]
let ``the filter is cleared in another directory`` () =
    picks "/work/src/Lib.fs\n" (typed "sr" @ [ Key.Right; Key.Enter ]) []

[<Fact>]
let ``cancel exits 130 with nothing on stdout`` () =
    for key in [ Key.Escape; Key.Ctrl 'c' ] do
        let r = browse [ key ] []
        Assert.Equal(130, r.ExitCode)
        Assert.Equal("", r.Stdout)
        Assert.Contains("cancelled", drawn r)

[<Fact>]
let ``--clear erases the answered line`` () =
    Assert.EndsWith("\u001b[1A\r\u001b[2K", (browse [ Key.Enter ] [ "src"; "--clear" ]).Stderr)

// ---- directories that are not plain ones -------------------------------------------------------------------

[<Fact>]
let ``a link to a directory is entered like one, and left by the way it was entered`` () =
    picks "/work/link/hosts\n" (typed "link" @ [ Key.Enter; Key.Enter ]) []
    picks "/work/link/hosts\n" (typed "link" @ [ Key.Enter; Key.Left; Key.Enter; Key.Enter ]) []

[<Fact>]
let ``an empty directory can be entered and left`` () =
    let r = browse (typed "empty" @ [ Key.Enter; Key.Enter; Key.Down; Key.Right; Key.Left; Key.End; Key.Up; Key.Enter ]) []
    Assert.Contains("empty directory", drawn r)
    Assert.Equal("/work/b.md\n", r.Stdout)

[<Fact>]
let ``a directory that cannot be read says why and can be left`` () =
    let r = browse (typed "locked" @ [ Key.Enter; Key.Enter; Key.Left; Key.End; Key.Up; Key.Enter ]) []
    Assert.Contains("cannot read this directory: permission denied", drawn r)
    Assert.Equal("/work/b.md\n", r.Stdout)

[<Fact>]
let ``an entry that cannot be read is listed with the reason, and Enter does nothing on it`` () =
    let r = browse [ Key.End; Key.Enter; Key.Up; Key.Enter ] []
    Assert.Contains("broken → gone (broken link)", drawn r)
    Assert.Equal("/work/b.md\n", r.Stdout)

[<Fact>]
let ``hidden entries need --all, and a directory of only those says so`` () =
    let r = browse (typed "docs" @ [ Key.Enter; Key.Escape ]) []
    Assert.DoesNotContain(".git", drawn r)
    Assert.Contains("only hidden entries (--all shows them)", drawn r)
    picks "/work/.env\n" (typed ".env" @ [ Key.Enter ]) [ "--all" ]

[<Fact>]
let ``control characters in a name are not drawn but are printed`` () =
    let name = "x\u001b[31m\u0007y"
    let w = world |> withTree [ "/work", Ok [ file name 1L ] ] |> withTty |> withKeys [ Key.Enter ]
    let r = run w [ "file" ] Cli.app
    Assert.Equal("/work/" + name + "\n", r.Stdout)
    Assert.DoesNotContain("\u001b[31m\u0007", r.Stderr)
    Assert.Contains("x?y", drawn r)

// ---- where it starts ---------------------------------------------------------------------------------------

[<Fact>]
let ``a file as PATH opens its directory with the cursor on it, even a hidden one`` () =
    picks "/work/src/notes.txt\n" [ Key.Enter ] [ "src/notes.txt" ]
    picks "/work/.env\n" [ Key.Enter ] [ ".env" ]

[<Fact>]
let ``--default starts the cursor there, in its directory`` () =
    picks "/work/src/main.fs\n" [ Key.Enter ] [ "--default"; "src/main.fs" ]
    picks "/work/src/main.fs\n" [ Key.Enter ] [ "src"; "--default"; "src/main.fs" ]

// ---- what can be picked ------------------------------------------------------------------------------------

[<Fact>]
let ``--directory picks directories with Enter, enters with Right, and has a row for the directory itself`` () =
    picks "/work\n" [ Key.Enter ] [ "--directory" ]
    picks "/work/docs\n" [ Key.Down; Key.Enter ] [ "--directory" ]
    picks "/work/src\n" (typed "src" @ [ Key.Right; Key.Right; Key.Enter ]) [ "--directory" ]
    picks "/work/empty\n" (typed "emp" @ [ Key.Right; Key.Enter ]) [ "--directory" ]
    Assert.DoesNotContain("a.txt", drawn (browse [ Key.Escape ] [ "--directory" ]))

[<Fact>]
let ``--file with --directory picks either`` () =
    picks "/work/docs\n" [ Key.Down; Key.Enter ] [ "--directory"; "--file" ]
    picks "/work/a.txt\n" (typed "a.t" @ [ Key.Enter ]) [ "--directory"; "--file" ]

[<Fact>]
let ``--glob leaves files out but keeps directories`` () =
    let r = browse (typed "src" @ [ Key.Enter; Key.Enter ]) [ "--glob"; "*.TXT" ]
    Assert.Equal("/work/src/notes.txt\n", r.Stdout)
    Assert.DoesNotContain("b.md", drawn r)
    picks "/work/src/Lib.fs\n" [ Key.Enter ] [ "src"; "--glob"; "*.txt"; "--glob"; "L?b.*" ]
    Assert.Contains("no files match *.zip", drawn (browse [ Key.Escape ] [ "src"; "--glob"; "*.zip" ]))

// ---- --multi -----------------------------------------------------------------------------------------------

[<Fact>]
let ``--multi keeps what is selected in other directories`` () =
    let r =
        browse
            ([ Key.Character ' '; Key.Left; Key.End; Key.Up; Key.Character ' ' ] @ typed "docs" @ [ Key.Enter ])
            [ "src"; "--multi" ]
    Assert.Equal("/work/b.md\n/work/src/Lib.fs\n", r.Stdout)
    Assert.Contains("(2 selected)", drawn r)

[<Fact>]
let ``--multi: Space toggles, and selects only what can be picked`` () =
    picks "/work/src/main.fs\n" [ Key.Character ' '; Key.Character ' '; Key.Down; Key.Character ' '; Key.Enter ] [ "src"; "--multi" ]
    // on a directory Space does nothing, so Enter goes in and then takes the row under the cursor
    picks "/work/src/Lib.fs\n" (typed "src" @ [ Key.Character ' '; Key.Enter; Key.Enter ]) [ "--multi" ]

[<Fact>]
let ``--multi: Ctrl+A selects the files in view and Ctrl+D none`` () =
    picks "/work/a.txt\n/work/b.md\n" [ Key.Ctrl 'a'; Key.Enter ] [ "--multi" ]
    picks "/work/src/Lib.fs\n" [ Key.Ctrl 'a'; Key.Ctrl 'd'; Key.Enter ] [ "src"; "--multi" ]

[<Fact>]
let ``--multi: Escape clears the selection, then cancels`` () =
    picks "/work/src/Lib.fs\n" [ Key.Down; Key.Character ' '; Key.Escape; Key.Up; Key.Enter ] [ "src"; "--multi" ]
    Assert.Equal(130, (browse [ Key.Character ' '; Key.Escape; Key.Escape ] [ "src"; "--multi" ]).ExitCode)

[<Fact>]
let ``--multi: every --default starts selected`` () =
    picks "/work/a.txt\n/work/src/main.fs\n" [ Key.Enter ] [ "--multi"; "--default"; "src/main.fs"; "--default"; "a.txt" ]

// ---- output ------------------------------------------------------------------------------------------------

[<Fact>]
let ``--relative prints from the working directory, also above it`` () =
    picks "src/Lib.fs\n" [ Key.Enter ] [ "src"; "--relative" ]
    picks "../etc/hosts\n" [ Key.Enter ] [ "/etc"; "--relative" ]
    picks ".\n" [ Key.Enter ] [ "--directory"; "--relative" ]

[<Fact>]
let ``--relative keeps a leading dash from reading as an option`` () =
    let w = world |> withTree [ "/work", Ok [ file "-rf" 1L ] ] |> withTty |> withKeys [ Key.Enter ]
    Assert.Equal("./-rf\n", (run w [ "file"; "--relative" ] Cli.app).Stdout)

// ---- drawing -----------------------------------------------------------------------------------------------

let private cmd : FileCmd.Browse =
    { Header = "Choose a file"
      Start = "/work"
      Focus = None
      Defaults = []
      Files = true
      Directories = false
      All = false
      Multi = false
      Globs = []
      Height = 10
      Size = true
      Permissions = true }

let private drawing (look: Look) (cmd: FileCmd.Browse) (width: int) (list: string -> Result<Entry list, string>) =
    let m = FileCmd.machine cmd list id
    (String.concat "\n" (m.View look width 24 m.Init)) + "\n"

let private listing = (ports tree).Files.List

[<Fact>]
let ``the browser matches its snapshots`` () =
    let look = Ask.defaultLook NoColour
    Snapshot.verifyAll
        plain
        "file-view"
        [ "file-view/plain.txt", drawing look cmd 60 listing
          "file-view/ascii-multi.txt",
          drawing { look with Glyphs = GlyphSet.Ascii } { cmd with Multi = true; Defaults = [ "/work/a.txt" ]; Height = 5 } 60 listing
          "file-view/narrow.txt", drawing look { cmd with Permissions = false } 24 listing ]
    Snapshot.verify (plain |> Snapshot.withColour SnapshotColour.Escaped) "file-view-colour.txt" (drawing (Ask.defaultLook TrueColour) cmd 60 listing)

[<Fact>]
let ``--permissions has no column where there are none (Windows)`` () =
    let none path = listing path |> Result.map (List.map (fun e -> { e with Mode = None }))
    let look = Ask.defaultLook NoColour
    Assert.Equal(drawing look { cmd with Permissions = false } 60 none, drawing look cmd 60 none)

[<Fact>]
let ``permissions read as in ls -l`` () =
    let mode (n: int) : UnixFileMode = enum n
    Assert.Equal("-rw-r--r--", FileCmd.permissions EntryKind.File false (mode 0o644))
    Assert.Equal("drwxr-x--x", FileCmd.permissions EntryKind.Directory false (mode 0o751))
    Assert.Equal("lrwxrwxrwx", FileCmd.permissions EntryKind.File true (mode 0o777))

[<Fact>]
let ``no more lines than the terminal has, with the cursor row in view`` () =
    let many = world |> withTree [ "/work", Ok [ for i in 1..40 -> file ("f" + string (100 + i)) 1L ] ]
    let m = FileCmd.machine cmd (ports many).Files.List id
    match m.Update 60 8 Key.PageDown m.Init with
    | PromptStep.Continue s ->
        let lines = m.View (Ask.defaultLook NoColour) 60 8 s
        Assert.True(lines.Length <= 8)
        Assert.Contains(lines, fun l -> l.StartsWith "❯")
        Assert.Contains("f106", lines |> List.find (fun l -> l.StartsWith "❯"))
    | _ -> failwith "PageDown should move"

// ---- nobody to ask, and usage ------------------------------------------------------------------------------

let private cases : (string * string list * int) list =
    [ "default", [ "file"; "--default"; "src/main.fs" ], 0
      "default-relative", [ "file"; "--relative"; "--default"; "src/main.fs" ], 0
      "multi-default", [ "file"; "--multi"; "--default"; "src/main.fs"; "--default"; "a.txt" ], 0
      "directory-default", [ "file"; "--directory"; "--default"; "src/" ], 0
      "no-default", [ "file"; "src" ], 3
      "fail", [ "file"; "--default"; "a.txt"; "--fail-if-no-tty" ], 3
      "bad-path", [ "file"; "nope" ], 2
      "bad-default", [ "file"; "--default"; "nope" ], 2
      "empty-default", [ "file"; "--default"; "" ], 2
      "default-is-a-directory", [ "file"; "--default"; "src" ], 2
      "default-is-a-file", [ "file"; "--directory"; "--default"; "a.txt" ], 2
      "two-defaults", [ "file"; "--default"; "a.txt"; "--default"; "b.md" ], 2
      "bad-height", [ "file"; "--height"; "0" ], 2 ]

[<Fact>]
let ``with nobody to ask, what file prints matches the snapshots`` () =
    let results = cases |> List.map (fun (name, argv, code) -> name, argv, code, run tree argv Cli.app)
    for (_, _, code, r) in results do
        Assert.Equal(code, r.ExitCode)
    Snapshot.verifyAll plain "file" [ for (name, argv, _, r) in results -> "file/no-tty-" + name + ".cli", Snapshot.transcript "flap" argv r ]

// ---- the real file system ----------------------------------------------------------------------------------

[<Fact>]
let ``the real listing follows links and names every entry`` () =
    let root = Directory.CreateTempSubdirectory("flap-file-").FullName
    let at (name: string) = Path.Combine(root, name)
    let fs = FileSystem.system false
    try
        File.WriteAllText(at "a.txt", "hello")
        Directory.CreateDirectory(at "sub") |> ignore
        Directory.CreateDirectory(at "locked") |> ignore
        File.WriteAllText(at ".hidden", "")
        File.CreateSymbolicLink(at "to-sub", "sub") |> ignore
        File.CreateSymbolicLink(at "to-file", "a.txt") |> ignore
        File.CreateSymbolicLink(at "broken", "gone") |> ignore
        File.CreateSymbolicLink(at "loop", "loop") |> ignore
        File.SetUnixFileMode(at "a.txt", enum 0o640)
        File.SetUnixFileMode(at "locked", enum 0)

        let entries =
            match fs.List root with
            | Ok es -> es |> List.map (fun e -> e.Name, e) |> Map.ofList
            | Error e -> failwith e

        Assert.Equal<string list>(
            [ ".hidden"; "a.txt"; "broken"; "locked"; "loop"; "sub"; "to-file"; "to-sub" ],
            entries |> Map.toList |> List.map fst |> List.sortWith (fun a b -> System.String.CompareOrdinal(a, b)))
        Assert.True entries.[".hidden"].Hidden
        Assert.Equal(Some 5L, entries.["a.txt"].Size)
        Assert.Equal(Some(enum<UnixFileMode> 0o640), entries.["a.txt"].Mode)
        Assert.Equal(EntryKind.Directory, entries.["to-sub"].Kind)
        Assert.Equal(Some "sub", entries.["to-sub"].Link)
        Assert.Equal(EntryKind.File, entries.["to-file"].Kind)
        Assert.Equal(Some 5L, entries.["to-file"].Size)
        for name in [ "broken"; "loop" ] do
            Assert.Equal(EntryKind.Unknown, entries.[name].Kind)
            Assert.Equal(Some "broken link", entries.[name].Error)
        Assert.Equal(EntryKind.Directory, entries.["locked"].Kind)

        Assert.Equal(Ok [], fs.List(at "sub"))
        // root reads everything
        if System.Environment.UserName <> "root" then
            Assert.Equal(Error "permission denied", fs.List(at "locked"))
        Assert.Equal(Error "not found", fs.List(at "nope"))
        Assert.Equal(None, fs.Find(at "nope"))
        Assert.Equal(Some EntryKind.Directory, fs.Find(at "to-sub") |> Option.map (fun e -> e.Kind))
        Assert.True((fs.Find(at "broken")).IsSome)
    finally
        File.SetUnixFileMode(at "locked", enum 0o700)
        Directory.Delete(root, true)
