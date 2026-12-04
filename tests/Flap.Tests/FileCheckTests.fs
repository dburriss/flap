module Flap.Tests.FileCheckTests

open System.IO
open Xunit
open Flap

let private fake =
    FileSystem.create (fun p -> p = "a.txt" || p = "dir/b.txt") (fun p -> p = "dir" || p = ".")

let private ok r = match r with Ok v -> v | Error e -> failwith ("expected Ok: " + e)
let private err r = match r with Error e -> e | Ok v -> failwith ("expected Error: " + string v)

[<Fact>]
let ``file and dir only shape the value`` () =
    Assert.Equal("nope.txt", ok (Value.file "nope.txt"))
    Assert.Equal("nope", ok (Value.dir "nope"))
    Assert.Equal("expected a file path", err (Value.file ""))
    Assert.Equal("expected a directory path", err (Value.dir ""))

[<Fact>]
let ``existingFile asks the file system it is given`` () =
    Assert.Equal("a.txt", ok (Value.existingFile fake "a.txt"))
    Assert.Equal("dir/b.txt", ok (Value.existingFile fake "dir/b.txt"))
    Assert.Equal("file not found", err (Value.existingFile fake "missing.txt"))
    Assert.Equal("is a directory, not a file", err (Value.existingFile fake "dir"))
    Assert.Equal("expected a file path", err (Value.existingFile fake ""))

[<Fact>]
let ``existingDir asks the file system it is given`` () =
    Assert.Equal("dir", ok (Value.existingDir fake "dir"))
    Assert.Equal("directory not found", err (Value.existingDir fake "missing"))
    Assert.Equal("is a file, not a directory", err (Value.existingDir fake "a.txt"))
    Assert.Equal("expected a directory path", err (Value.existingDir fake ""))

[<Fact>]
let ``existingFileOrStdin skips the check for - only`` () =
    let explode = FileSystem.create (fun _ -> failwith "looked") (fun _ -> failwith "looked")
    Assert.Equal(Input.Stdin, ok (Value.existingFileOrStdin explode "-"))
    Assert.Equal(Input.Path "a.txt", ok (Value.existingFileOrStdin fake "a.txt"))
    Assert.Equal("file not found", err (Value.existingFileOrStdin fake "missing"))

[<Fact>]
let ``a missing file is a usage error with the parser's frame`` () =
    let f = Arg.create "in" |> Arg.long "in" |> Arg.typedWith (Value.Described.existingFile fake)
    let cmd = Command.create "app" |> Command.argKey f
    match Command.tryParse [ "--in"; "missing.txt" ] cmd with
    | Error e -> Assert.Contains("invalid value 'missing.txt' for '--in': file not found", ParseError.render e)
    | Ok _ -> failwith "expected an error"
    match Command.tryParse [ "--in"; "a.txt" ] cmd with
    | Ok m -> Assert.Equal("a.txt", Matches.get f m)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``the existence check also covers env values and defaults`` () =
    let make d = Arg.create "in" |> Arg.long "in" |> Arg.env "APP_IN" |> Arg.defaultValue d |> Arg.typedWith (Value.Described.existingFile fake)
    // a default is checked by Command.check, like any default
    let bad = Command.create "app" |> Command.argKey (make "gone.txt")
    Assert.Contains("default 'gone.txt' for arg 'in' is invalid: file not found", String.concat "\n" (Command.check bad))
    let f = make "dir/b.txt"
    let cmd = Command.create "app" |> Command.argKey f
    Assert.Empty(Command.check cmd)
    match Command.tryParseWith (fun _ -> None) [] cmd with
    | Ok m -> Assert.Equal("dir/b.txt", Matches.get f m)
    | Error e -> failwith (ParseError.render e)
    match Command.tryParseWith (fun n -> if n = "APP_IN" then Some "gone.txt" else None) [] cmd with
    | Error e -> Assert.Contains("file not found", ParseError.render e)
    | Ok _ -> failwith "expected an error"
    match Command.tryParseWith (fun n -> if n = "APP_IN" then Some "a.txt" else None) [] cmd with
    | Ok m -> Assert.Equal("a.txt", Matches.get f m)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``described file parsers set names, hints and stdin`` () =
    Assert.Equal(Some "FILE", Value.Described.file.DefaultName)
    Assert.Equal(Some FilePath, Value.Described.file.DefaultHint)
    Assert.Equal(Some "DIR", Value.Described.dir.DefaultName)
    Assert.Equal(Some DirPath, Value.Described.dir.DefaultHint)
    Assert.Equal(Some DirPath, (Value.Described.existingDir fake).DefaultHint)
    Assert.True (Value.Described.existingFileOrStdin fake).ReadsStdin
    Assert.False (Value.Described.existingFile fake).ReadsStdin

[<Fact>]
let ``the real file system sees files and directories`` () =
    let dir = Path.Combine(Path.GetTempPath(), "flap-fs-" + string (System.Guid.NewGuid()))
    Directory.CreateDirectory dir |> ignore
    let file = Path.Combine(dir, "x.txt")
    File.WriteAllText(file, "x")
    try
        Assert.Equal(file, ok (Value.existingFile FileSystem.system file))
        Assert.Equal(dir, ok (Value.existingDir FileSystem.system dir))
        Assert.Equal("file not found", err (Value.existingFile FileSystem.system (file + ".no")))
        Assert.Equal("is a directory, not a file", err (Value.existingFile FileSystem.system dir))
        Assert.Equal("is a file, not a directory", err (Value.existingDir FileSystem.system file))
        Assert.Equal("directory not found", err (Value.existingDir FileSystem.system (dir + "-no")))
    finally
        Directory.Delete(dir, true)
