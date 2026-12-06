module Flap.Tests.InferSubcommandTests

open Xunit
open Flap

let private sub name = Command.create name |> Command.about (name + " it") |> Command.arg (Arg.create "force" |> Arg.long "force" |> Arg.flag)

let private baseApp =
    Command.create "app"
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.flag)
    |> Command.subcommand (sub "install" |> Command.alias "add" |> Command.hiddenAlias "setup")
    |> Command.subcommand (sub "init")
    |> Command.subcommand (sub "remove" |> Command.alias "rm")
    |> Command.subcommand (sub "secret" |> Command.hidden)
    |> Command.subcommand (
        sub "remote"
        |> Command.inferSubcommands
        |> Command.subcommand (sub "add")
        |> Command.subcommand (sub "show")
    )

let private app = baseApp |> Command.inferSubcommands

let private subOf argv cmd =
    match Command.tryParse argv cmd with
    | Ok m -> m.Sub |> Option.map fst
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``a unique prefix is the subcommand`` () =
    Assert.Equal(Some "install", subOf [ "ins" ] app)
    Assert.Equal(Some "remote", subOf [ "remot" ] app)
    Assert.Equal(Some "remove", subOf [ "remov" ] app)

[<Fact>]
let ``the whole name or an alias always wins`` () =
    Assert.Equal(Some "init", subOf [ "init" ] app)
    Assert.Equal(Some "install", subOf [ "add" ] app)
    Assert.Equal(Some "install", subOf [ "setup" ] app)
    // `re` fits remove and remote: ambiguous, but `rm` and `remove` are whole names
    Assert.Equal(Some "remove", subOf [ "rm" ] app)

[<Fact>]
let ``a prefix of an alias reaches the subcommand`` () =
    Assert.Equal(Some "install", subOf [ "ad" ] app)
    // `r` is a prefix of remove, rm (alias of remove) and remote: remove twice is one subcommand
    match Command.tryParse [ "r" ] app with
    | Error(AmbiguousSubcommand("r", names, _)) -> Assert.Equal<string list>([ "remove"; "remote" ], names)
    | _ -> failwith "expected ambiguity"

[<Fact>]
let ``an ambiguous prefix is an error listing the candidates`` () =
    match Command.tryParse [ "in" ] app with
    | Error(AmbiguousSubcommand("in", names, _) as e) ->
        Assert.Equal<string list>([ "install"; "init" ], names)
        Assert.Contains("error: the subcommand 'in' is ambiguous; it could be 'install', 'init'", ParseError.render e)
        Assert.Equal(2, ParseError.exitCode e)
    | _ -> failwith "expected ambiguity"

[<Fact>]
let ``the name and alias of one subcommand are not ambiguous`` () =
    // `a` is a prefix of the alias `add` only; `i` fits install and init
    Assert.Equal(Some "install", subOf [ "a" ] app)
    let c = Command.create "app" |> Command.subcommand (sub "remove" |> Command.alias "rename") |> Command.inferSubcommands
    Assert.Equal(Some "remove", subOf [ "re" ] c)

[<Fact>]
let ``hidden subcommands and hidden aliases are not reached by a prefix`` () =
    match Command.tryParse [ "sec" ] app with
    | Error(UnknownSubcommand("sec", _, _)) | Error(UnknownArgument("sec", _, _, _)) -> ()
    | _ -> failwith "expected unknown"
    Assert.Equal(Some "secret", subOf [ "secret" ] app)
    match Command.tryParse [ "set" ] app with
    | Error _ -> ()
    | _ -> failwith "a hidden alias needs its whole name"

[<Fact>]
let ``off by default`` () =
    match Command.tryParse [ "ins" ] baseApp with
    | Error(UnknownSubcommand("ins", Some "init", _)) | Error(UnknownSubcommand("ins", _, _)) -> ()
    | _ -> failwith "expected unknown subcommand"

[<Fact>]
let ``it works after options and in nested commands that opt in`` () =
    Assert.Equal(Some "install", subOf [ "-v"; "ins" ] app)
    let m = match Command.tryParse [ "rem"; "s" ] (baseApp |> Command.inferSubcommands) with Error(AmbiguousSubcommand _) -> None | Ok m -> Some m | Error e -> failwith (ParseError.render e)
    Assert.True m.IsNone // `rem` fits remove and remote
    match Command.tryParse [ "remote"; "sh" ] baseApp with
    | Ok m -> Assert.Equal(Some "show", m.Sub |> Option.get |> snd |> fun x -> x.Sub |> Option.map fst)
    | Error e -> failwith (ParseError.render e)
    // the parent's setting is not the child's
    match Command.tryParse [ "install"; "x" ] (baseApp |> Command.inferSubcommands) with
    | Error(UnknownArgument _) | Error(UnknownSubcommand _) -> ()
    | _ -> failwith "install has no subcommands"

[<Fact>]
let ``options of the chosen subcommand still parse`` () =
    match Command.tryParse [ "ins"; "--force" ] app with
    | Ok m -> Assert.True(Matches.flag "force" (m.Sub.Value |> snd))
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``after -- a word is never a subcommand`` () =
    let c = Command.create "app" |> Command.arg (Arg.create "rest" |> Arg.positional 1 |> Arg.numArgs 0 5) |> Command.inferSubcommands |> Command.subcommand (sub "install")
    match Command.tryParse [ "--"; "ins" ] c with
    | Ok m -> Assert.Equal(None, m.Sub |> Option.map fst); Assert.Equal(Some "ins", Matches.tryString "rest" m)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``a word is not a prefix while a positional is waiting for it`` () =
    let c = Command.create "app" |> Command.arg (Arg.create "target" |> Arg.positional 1) |> Command.inferSubcommands |> Command.subcommand (sub "install")
    match Command.tryParse [ "ins" ] c with
    | Ok m -> Assert.Equal(None, m.Sub |> Option.map fst); Assert.Equal(Some "ins", Matches.tryString "target" m)
    | Error e -> failwith (ParseError.render e)
    // the whole name still selects the subcommand
    match Command.tryParse [ "install" ] c with
    | Ok m -> Assert.Equal(Some "install", m.Sub |> Option.map fst)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``help for an abbreviated subcommand`` () =
    match Command.tryParse [ "help"; "ins" ] app with
    | Error(DisplayHelpText t) -> Assert.Contains("install it", t)
    | _ -> failwith "expected help"
    match Command.tryParse [ "help"; "in" ] app with
    | Error(AmbiguousSubcommand("in", _, _)) -> ()
    | _ -> failwith "expected ambiguity"

[<Fact>]
let ``a deprecated subcommand still warns when reached by a prefix`` () =
    let c =
        Command.create "app"
        |> Command.subcommand (sub "list" |> Command.deprecatedAlias "legacy-list" "renamed")
        |> Command.inferSubcommands
    match Command.tryParse [ "leg" ] c with
    | Ok m -> Assert.Equal(1, (Matches.warnings m).Length)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``check rejects inference with external subcommands`` () =
    let c = Command.create "app" |> Command.inferSubcommands |> Command.allowExternalSubcommands
    Assert.Contains(Command.check c, fun p -> p.Contains "inferSubcommands")

[<Fact>]
let ``tryParseAll reports an ambiguous subcommand`` () =
    match Command.tryParseAll [ "in" ] app with
    | Error [ AmbiguousSubcommand _ ] -> ()
    | _ -> failwith "expected one error"
