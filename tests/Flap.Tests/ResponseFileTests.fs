module Flap.Tests.ResponseFileTests

open System.Collections.Generic
open Xunit
open Flap

let private files (xs: (string * string) list) : string -> string option =
    let d = dict xs
    fun p -> match d.TryGetValue p with | true, v -> Some v | _ -> None

let private app =
    Command.create "app"
    |> Command.arg (Arg.create "n" |> Arg.short 'n' |> Arg.long "n")
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag)
    |> Command.arg (Arg.create "rest" |> Arg.positional 1 |> Arg.numArgs 0 100)
    |> Command.subcommand (Command.create "sub" |> Command.arg (Arg.create "x" |> Arg.long "x"))
    |> Command.responseFiles "@"

let private expand read argv =
    match Command.expandResponseFiles read argv app with
    | Ok a -> a
    | Error e -> failwithf "unexpected: %s" (ParseError.render e)

let private fails read argv =
    match Command.expandResponseFiles read argv app with
    | Error(ResponseFileError(p, r, _)) -> p, r
    | other -> failwithf "expected a response file error, got %A" (other |> Result.map List.length)

[<Fact>]
let ``a file expands to one argument per line`` () =
    let read = files [ "args.txt", "--n\n5\n-v\n" ]
    Assert.Equal<string list>([ "--n"; "5"; "-v" ], expand read [ "@args.txt" ])

[<Fact>]
let ``words around a file keep their order`` () =
    let read = files [ "a", "1\n2" ]
    Assert.Equal<string list>([ "x"; "1"; "2"; "y" ], expand read [ "x"; "@a"; "y" ])

[<Fact>]
let ``empty lines are skipped and CRLF is handled`` () =
    let read = files [ "a", "one\r\n\r\ntwo\r\n" ]
    Assert.Equal<string list>([ "one"; "two" ], expand read [ "@a" ])

[<Fact>]
let ``files nest`` () =
    let read = files [ "a", "1\n@b\n4"; "b", "2\n3" ]
    Assert.Equal<string list>([ "1"; "2"; "3"; "4" ], expand read [ "@a" ])

[<Fact>]
let ``a doubled prefix is a literal`` () =
    Assert.Equal<string list>([ "@x" ], expand (files []) [ "@@x" ])
    let read = files [ "a", "@@y" ]
    Assert.Equal<string list>([ "@y" ], expand read [ "@a" ])

[<Fact>]
let ``a lone prefix is a plain word`` () =
    Assert.Equal<string list>([ "@" ], expand (files []) [ "@" ])

[<Fact>]
let ``nothing after double dash is expanded`` () =
    let read = files [ "a", "1" ]
    Assert.Equal<string list>([ "1"; "--"; "@a" ], expand read [ "@a"; "--"; "@a" ])

[<Fact>]
let ``a double dash inside a file ends expansion after it`` () =
    let read = files [ "a", "1\n--"; "b", "2" ]
    Assert.Equal<string list>([ "1"; "--"; "@b" ], expand read [ "@a"; "@b" ])

[<Fact>]
let ``a missing file is an error`` () =
    let p, r = fails (files []) [ "@nope" ]
    Assert.Equal("nope", p)
    Assert.Contains("cannot be read", r)

[<Fact>]
let ``a file that includes itself is an error`` () =
    let p, r = fails (files [ "a", "@a" ]) [ "@a" ]
    Assert.Equal("a", p)
    Assert.Contains("itself", r)

[<Fact>]
let ``mutual recursion is an error`` () =
    let _, r = fails (files [ "a", "@b"; "b", "@a" ]) [ "@a" ]
    Assert.Contains("itself", r)

[<Fact>]
let ``the depth limit is enforced`` () =
    let read = files [ "a", "@b"; "b", "@c"; "c", "ok" ]
    let shallow = app |> Command.responseFilesWithDepth "@" 2
    Assert.True(match Command.expandResponseFiles read [ "@a" ] shallow with Error(ResponseFileError("c", r, _)) -> r.Contains "deep" | _ -> false)
    let ok = app |> Command.responseFilesWithDepth "@" 3
    Assert.Equal(Ok [ "ok" ], Command.expandResponseFiles read [ "@a" ] ok)

[<Fact>]
let ``off by default: words are untouched`` () =
    let plain = app |> fun c -> { c with ResponseFiles = None }
    Assert.Equal(Ok [ "@a" ], Command.expandResponseFiles (files [ "a", "1" ]) [ "@a" ] plain)
    match Command.tryParse [ "@a" ] plain with
    | Ok m -> Assert.Equal<string list>([ "@a" ], Matches.getMany "rest" m)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``tryParse stays pure and leaves the word literal`` () =
    match Command.tryParse [ "@a" ] app with
    | Ok m -> Assert.Equal<string list>([ "@a" ], Matches.getMany "rest" m)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``expanded words parse: options, clusters and subcommands`` () =
    let read = files [ "a", "-v\n--n=7"; "s", "sub\n--x\n1" ]
    match Command.expandResponseFiles read [ "@a"; "@s" ] app |> Result.bind (fun a -> Command.tryParse a app) with
    | Ok m ->
        Assert.True(Matches.flag "verbose" m)
        Assert.Equal(Some "7", Matches.tryString "n" m)
        Assert.Equal(Some "1", Matches.trySubcommand "sub" m |> Option.bind (Matches.tryString "x"))
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``a global argument given in a file reaches the subcommand`` () =
    let cmd =
        Command.create "app"
        |> Command.arg (Arg.create "g" |> Arg.long "g" |> Arg.global')
        |> Command.subcommand (Command.create "sub")
        |> Command.responseFiles "@"
    let read = files [ "a", "--g\nv" ]
    match Command.expandResponseFiles read [ "@a"; "sub" ] cmd |> Result.bind (fun a -> Command.tryParse a cmd) with
    | Ok m -> Assert.Equal(Some "v", Matches.tryString "g" m)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``another prefix works`` () =
    let cmd = app |> Command.responseFiles "+"
    Assert.Equal(Ok [ "1" ], Command.expandResponseFiles (files [ "a", "1" ]) [ "+a" ] cmd)
    Assert.Equal(Ok [ "@a" ], Command.expandResponseFiles (files [ "a", "1" ]) [ "@a" ] cmd)

[<Fact>]
let ``check rejects bad prefixes and depths`` () =
    Assert.NotEmpty(Command.check (app |> Command.responseFiles ""))
    Assert.NotEmpty(Command.check (app |> Command.responseFiles "-"))
    Assert.NotEmpty(Command.check (app |> Command.responseFiles "a b"))
    Assert.NotEmpty(Command.check (app |> Command.responseFilesWithDepth "@" 0))
    Assert.Empty(Command.check app)

[<Fact>]
let ``tryParseIn with a reader expands then parses`` () =
    let input = ParseInput.defaults |> ParseInput.withResponseFiles (files [ "args.txt", "-n\n5" ])
    let m = Command.tryParseIn input [ "@args.txt"; "-v" ] app |> Result.defaultWith (fun e -> failwith (ParseError.render e))
    Assert.Equal(Some "5", Matches.tryString "n" m)
    Assert.True(Matches.flag "verbose" m)

[<Fact>]
let ``without a reader @file words are left as they are`` () =
    match Command.tryParse [ "@args.txt" ] app with
    | Error(UnknownArgument _) | Error(UnknownSubcommand _) | Ok _ -> ()
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``parseIn prints a file error and ends with 2`` () =
    let r = parseEdge (fun _ -> None) false false (ParseInput.defaults |> ParseInput.withResponseFiles (files [])) [ "@nope" ] app
    Assert.Equal(Error 2, r.Result)
    Assert.Contains("response file 'nope'", r.Err)

[<Fact>]
let ``runIn uses the handler after expansion`` () =
    let seen = ref ""
    let cmd = app |> Command.handler (fun ctx -> seen.Value <- Context.getString "n" ctx; 0)
    let io: RunIo =
        { Env = (fun _ -> None); Out = ignore; Err = ignore; OutTty = false; ErrTty = false
          OnInterrupt = (fun _ -> ignore); Exit = ignore }
    let input read = ParseInput.defaults |> ParseInput.withResponseFiles read
    Assert.Equal(0, Command.runIn io (input (files [ "a", "-n\n9" ])) [ "@a" ] cmd)
    Assert.Equal("9", seen.Value)
    Assert.Equal(2, Command.runIn io (input (files [])) [ "@a" ] cmd)

[<Fact>]
let ``completion words are not expanded`` () =
    let env = function "APP_COMPLETE" -> Some "bash" | _ -> None
    let called = ref false
    let read p = called.Value <- true; None
    parseEdge env false false (ParseInput.defaults |> ParseInput.withResponseFiles read) [ "app"; "@par" ] app |> ignore
    Assert.False called.Value
