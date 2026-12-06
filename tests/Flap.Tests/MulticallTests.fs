module Flap.Tests.MulticallTests

open Xunit
open Flap

let private ls =
    Command.create "ls"
    |> Command.alias "dir"
    |> Command.hiddenAlias "ll"
    |> Command.about "List files"
    |> Command.arg (Arg.create "all" |> Arg.short 'a' |> Arg.long "all" |> Arg.flag)
    |> Command.arg (Arg.create "path" |> Arg.positional 1 |> Arg.numArgs 0 10)
    |> Command.subcommand (Command.create "deep" |> Command.arg (Arg.create "n" |> Arg.long "n"))

let private cp =
    Command.create "cp" |> Command.arg (Arg.create "src" |> Arg.positional 1 |> Arg.required)

let private app =
    Command.create "app"
    |> Command.version "1.2.3"
    |> Command.envPrefix "MYAPP"
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag |> Arg.global')
    |> Command.arg (Arg.create "rootonly" |> Arg.long "root-only" |> Arg.flag)
    |> Command.subcommand ls
    |> Command.subcommand cp
    |> Command.multicall

let private parse cmd argv =
    match Command.tryParse argv cmd with
    | Ok m -> m
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``the program name promotes the subcommand to the root`` () =
    let c = Command.forProgram "ls" app
    Assert.Equal("ls", c.Name)
    let m = parse c [ "-a"; "x" ]
    Assert.Equal("ls", m.CommandName)
    Assert.True(Matches.flag "all" m)
    Assert.Equal<string list>([ "x" ], Matches.getMany "path" m)

[<Fact>]
let ``directory, exe suffix, aliases and hidden aliases are understood`` () =
    for argv0 in [ "/usr/local/bin/ls"; "C:\\tools\\ls.EXE"; "dir"; "ll"; "./ls" ] do
        Assert.Equal("ls", (Command.forProgram argv0 app).Name)

[<Fact>]
let ``the root's own name or an unknown name is normal dispatch`` () =
    for argv0 in [ "app"; "/bin/app.exe"; "other"; "" ] do
        let c = Command.forProgram argv0 app
        Assert.Equal("app", c.Name)
        let m = parse c [ "ls"; "-a" ]
        Assert.True(Matches.trySubcommand "ls" m |> Option.exists (Matches.flag "all"))

[<Fact>]
let ``off by default: the program name is ignored`` () =
    let plain = { app with Multicall = false }
    Assert.Equal("app", (Command.forProgram "ls" plain).Name)

[<Fact>]
let ``usage and errors name the applet`` () =
    let c = Command.forProgram "cp" app
    match Command.tryParse [] c with
    | Error(MissingRequired(_, usage)) -> let usage = usageText usage in Assert.Contains("Usage: cp", usage); Assert.DoesNotContain("app cp", usage)
    | other -> failwithf "unexpected %A" (other |> Result.map (fun _ -> ()))
    match Command.tryParse [ "--bogus" ] (Command.forProgram "ls" app) with
    | Error e -> Assert.Contains("Usage: ls", ParseError.render e)
    | Ok _ -> failwith "expected an error"

[<Fact>]
let ``help is the applet's help`` () =
    match Command.tryParse [ "--help" ] (Command.forProgram "ls" app) with
    | Error(DisplayHelpText text) ->
        Assert.Contains("List files", text)
        Assert.Contains("Usage: ls", text)
        Assert.Contains("--verbose", text)
        Assert.DoesNotContain("--root-only", text)
    | _ -> failwith "expected help"

[<Fact>]
let ``root globals apply, root-only args do not`` () =
    let c = Command.forProgram "ls" app
    Assert.True(Matches.flag "verbose" (parse c [ "-v" ]))
    Assert.True(Matches.flag "verbose" (parse c [ "--verbose"; "-a" ]))
    Assert.True(match Command.tryParse [ "--root-only" ] c with Error(UnknownArgument _) -> true | _ -> false)

[<Fact>]
let ``version comes from the root when the applet has none`` () =
    match Command.tryParse [ "--version" ] (Command.forProgram "ls" app) with
    | Error(DisplayVersion text) -> Assert.Contains("1.2.3", text)
    | _ -> failwith "expected version"

[<Fact>]
let ``env variables keep the names they have under the root`` () =
    let c = Command.forProgram "ls" (app |> Command.multicall)
    let m = Command.tryParseWith (function "MYAPP_LS_ALL" -> Some "true" | _ -> None) [] c |> Result.defaultWith (fun _ -> failwith "x")
    Assert.True(Matches.flag "all" m)

[<Fact>]
let ``nested subcommands, double dash and clusters work under the applet`` () =
    let c = Command.forProgram "ls" app
    let m = parse c [ "-av"; "--"; "-x" ]
    Assert.True(Matches.flag "all" m)
    Assert.Equal<string list>([ "-x" ], Matches.getMany "path" m)
    let d = parse c [ "deep"; "--n"; "3" ]
    Assert.Equal(Some "3", Matches.trySubcommand "deep" d |> Option.bind (Matches.tryString "n"))
    match Command.tryParse [ "deep"; "--help" ] c with
    | Error(DisplayHelpText text) -> Assert.Contains("Usage: ls deep", text)
    | _ -> failwith "expected help"

[<Fact>]
let ``handlers run for the applet`` () =
    let seen = ref ""
    let handled =
        app |> fun a -> { a with Subcommands = a.Subcommands |> List.map (fun s -> if s.Name = "ls" then s |> Command.handler (fun ctx -> seen.Value <- Context.getString "path" ctx; 0) else s) }
    let io: RunIo =
        { Env = (fun _ -> None); Out = ignore; Err = ignore; OutTty = false; ErrTty = false
          OnInterrupt = (fun _ -> ignore); Exit = ignore }
    Assert.Equal(0, Command.runWith io [ "somewhere" ] (Command.forProgram "ls" handled))
    Assert.Equal("somewhere", seen.Value)

[<Fact>]
let ``completions and the spec follow the applet`` () =
    let c = Command.forProgram "ls" app
    let script = Completions.generate Shell.Bash c
    Assert.Contains("--all", script)
    Assert.DoesNotContain("--root-only", script)
    let spec = Docs.spec SpecOptions.create c
    Assert.Contains("\"name\": \"ls\"", spec.Replace("\":\"", "\": \""))

[<Fact>]
let ``check rejects multicall without subcommands`` () =
    Assert.NotEmpty(Command.check (Command.create "x" |> Command.multicall))
    Assert.Empty(Command.check app)
