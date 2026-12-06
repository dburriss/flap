module Flap.Tests.StdinTests

open System.IO
open System.Text
open Xunit
open Flap

let private input = Arg.create "input" |> Arg.short 'i' |> Arg.long "input" |> Arg.typedWith Value.Described.fileOrStdin
let private file = Arg.create "file" |> Arg.positional 1 |> Arg.typedWith Value.Described.fileOrStdin
let private flag = Arg.create "verbose" |> Arg.short 'v' |> Arg.flag

let private optionCmd = Command.create "app" |> Command.argKey input |> Command.arg flag
let private positionalCmd = Command.create "app" |> Command.argKey file |> Command.arg flag

let private parse cmd argv =
    match Command.tryParse argv cmd with
    | Ok m -> m
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``fileOrStdin turns - into Stdin and anything else into a path`` () =
    Assert.Equal(Ok Input.Stdin, Value.fileOrStdin "-")
    Assert.Equal(Ok(Input.Path "a.txt"), Value.fileOrStdin "a.txt")
    Assert.Equal(Ok(Input.Path "--"), Value.fileOrStdin "--")
    Assert.Equal(Ok(Input.Path "-x"), Value.fileOrStdin "-x")
    Assert.Equal(Error "expected a file path, or - for standard input", Value.fileOrStdin "")

[<Fact>]
let ``an option takes - as its value`` () =
    Assert.Equal(Input.Stdin, Matches.get input (parse optionCmd [ "--input"; "-" ]))
    Assert.Equal(Input.Stdin, Matches.get input (parse optionCmd [ "-i"; "-" ]))
    Assert.Equal(Input.Stdin, Matches.get input (parse optionCmd [ "--input=-" ]))
    Assert.Equal(Input.Stdin, Matches.get input (parse optionCmd [ "-i-" ]))
    Assert.Equal(Input.Path "a", Matches.get input (parse optionCmd [ "-i"; "a" ]))

[<Fact>]
let ``a positional takes - and is not mistaken for a flag`` () =
    Assert.Equal(Input.Stdin, Matches.get file (parse positionalCmd [ "-" ]))
    Assert.Equal(Input.Stdin, Matches.get file (parse positionalCmd [ "-v"; "-" ]))
    Assert.Equal(Input.Stdin, Matches.get file (parse positionalCmd [ "-"; "-v" ]))
    Assert.True(Matches.flag "verbose" (parse positionalCmd [ "-"; "-v" ]))

[<Fact>]
let ``after -- a hyphen is a plain value`` () =
    Assert.Equal(Input.Stdin, Matches.get file (parse positionalCmd [ "--"; "-" ]))
    Assert.Equal(Input.Path "-v", Matches.get file (parse positionalCmd [ "--"; "-v" ]))

[<Fact>]
let ``allowHyphenValues lets a path start with a hyphen but - stays stdin`` () =
    let loose = Arg.create "file" |> Arg.positional 1 |> Arg.allowHyphenValues |> Arg.typedWith Value.Described.fileOrStdin
    let cmd = Command.create "app" |> Command.argKey loose |> Command.arg flag
    Assert.Equal(Input.Stdin, Matches.get loose (parse cmd [ "-" ]))
    Assert.Equal(Input.Path "-weird.txt", Matches.get loose (parse cmd [ "-weird.txt" ]))

[<Fact>]
let ``an option does not take a following flag as its value`` () =
    match Command.tryParse [ "-i"; "-v" ] optionCmd with
    | Error(MissingValue _) -> ()
    | _ -> failwith "expected a missing value"

[<Fact>]
let ``an empty value is a usage error`` () =
    match Command.tryParse [ "--input"; "" ] optionCmd with
    | Error e -> Assert.Contains("invalid value '' for '--input': expected a file path, or - for standard input", ParseError.render e)
    | Ok _ -> failwith "expected an error"

[<Fact>]
let ``the parser has a value name, a path hint and reads stdin`` () =
    Assert.Equal(Some "FILE", input.Arg.ValueName)
    Assert.Equal(Some FilePath, input.Arg.ValueHint)
    Assert.True input.Arg.ReadsStdin
    match Command.tryParse [ "--help" ] optionCmd with
    | Error(DisplayHelpText t) -> Assert.Contains("--input <FILE>", t)
    | _ -> failwith "expected help"

// --- the edge ---

let private fakeStdin (text: string) () : Stream = upcast new MemoryStream(Encoding.UTF8.GetBytes text)

[<Fact>]
let ``readAllTextWith reads the fake stdin for - and never touches it for a path`` () =
    let boom () : Stream = failwith "stdin was read"
    Assert.Equal("héllo\nworld", Input.readAllTextWith (fakeStdin "héllo\nworld") Input.Stdin)
    let path = Path.GetTempFileName()
    try
        File.WriteAllText(path, "from file")
        Assert.Equal("from file", Input.readAllTextWith boom (Input.Path path))
        use s = Input.openReadWith boom (Input.Path path)
        Assert.Equal(9L, s.Length)
    finally
        File.Delete path

[<Fact>]
let ``readAllTextWith honours a byte order mark`` () =
    let bytes = Array.append [| 0xEFuy; 0xBBuy; 0xBFuy |] (Encoding.UTF8.GetBytes "x")
    Assert.Equal("x", Input.readAllTextWith (fun () -> upcast new MemoryStream(bytes)) Input.Stdin)

[<Fact>]
let ``isStdin`` () =
    Assert.True(Input.isStdin Input.Stdin)
    Assert.False(Input.isStdin (Input.Path "a"))

[<Fact>]
let ``parsing does not read stdin`` () =
    // tryParse is pure: the matches only say Stdin; nothing opened it.
    Assert.Equal(Input.Stdin, Matches.get file (parse positionalCmd [ "-" ]))

// --- Command.check ---

[<Fact>]
let ``check reports two args that both read stdin`` () =
    let other = Arg.create "config" |> Arg.long "config" |> Arg.typedWith Value.Described.fileOrStdin
    let cmd = Command.create "app" |> Command.argKey input |> Command.argKey other
    match Command.check cmd with
    | [ msg ] -> Assert.Equal("app: args 'input', 'config' can all read standard input ('-'), but it can only be read once", msg)
    | xs -> failwith (sprintf "expected one problem, got %d" xs.Length)

[<Fact>]
let ``check accepts one stdin reader and sees custom ones`` () =
    Assert.Empty(Command.check optionCmd)
    let mine = Arg.create "data" |> Arg.long "data" |> Arg.readsStdin
    Assert.Empty(Command.check (Command.create "app" |> Command.arg mine))
    let both = Command.create "app" |> Command.arg mine |> Command.argKey input
    Assert.Single(Command.check both) |> ignore

[<Fact>]
let ``check sees a global stdin reader in a subcommand`` () =
    let g = Arg.create "input" |> Arg.long "input" |> Arg.global' |> Arg.typedWith Value.Described.fileOrStdin
    let sub = Command.create "run" |> Command.argKey file
    let cmd = Command.create "app" |> Command.argKey g |> Command.subcommand sub
    Assert.Single(Command.check cmd) |> ignore
