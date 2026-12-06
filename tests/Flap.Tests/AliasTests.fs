module Flap.Tests.AliasTests

open Xunit
open Flap

let private colour =
    Arg.create "colour" |> Arg.short 'c' |> Arg.long "colour" |> Arg.alias "color"
    |> Arg.hiddenAlias "kolor" |> Arg.shortAlias 'k' |> Arg.visibleShortAlias 'C'
    |> Arg.help "Colour" |> Arg.valueName "WHEN"

let private verbose = Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag |> Arg.hiddenAlias "chatty" |> Arg.shortAlias 'V' |> Arg.negatable

let private app =
    Command.create "app"
    |> Command.arg colour
    |> Command.arg verbose
    |> Command.arg (Arg.create "plain" |> Arg.short 'p' |> Arg.flag)
    |> Command.subcommand (Command.create "install" |> Command.about "Install" |> Command.alias "add" |> Command.hiddenAlias "inst")
    |> Command.subcommand (Command.create "remove" |> Command.about "Remove")

let private ok argv = match Command.tryParse argv app with Ok m -> m | Error e -> failwith (ParseError.render e)
let private help argv = match Command.tryParse argv app with Error(DisplayHelpText t) -> t | _ -> failwith "help"

[<Fact>]
let ``every long and short alias reaches the same arg`` () =
    for a in [ "-c"; "-k"; "-C"; "--colour"; "--color"; "--kolor" ] do
        let m = ok [ a; "always" ]
        Assert.Equal(Some "always", Matches.tryString "colour" m)

[<Fact>]
let ``short aliases work in a cluster and attached`` () =
    let m = ok [ "-pkalways" ]
    Assert.Equal(Some "always", Matches.tryString "colour" m)
    Assert.True(Matches.flag "plain" m)
    Assert.True(Matches.flag "verbose" (ok [ "-V" ]))

[<Fact>]
let ``a hidden long alias of a negatable flag has a negated form`` () =
    Assert.Equal(Some "false", Matches.tryString "verbose" (ok [ "--no-chatty" ]))

[<Fact>]
let ``help shows visible aliases and leaves hidden ones out`` () =
    let h = help [ "--help" ]
    Assert.Contains("-c, -C, --colour, --color <WHEN>", h)
    Assert.DoesNotContain("kolor", h)
    Assert.DoesNotContain("-k", h)
    Assert.DoesNotContain("chatty", h)
    Assert.Contains("install, add", h)
    Assert.DoesNotContain("inst", h.Replace("install", ""))

[<Fact>]
let ``a short alias alone lines up like a short name`` () =
    let c = Command.create "t" |> Command.arg (Arg.create "x" |> Arg.long "xx" |> Arg.visibleShortAlias 'x' |> Arg.flag)
    match Command.tryParse [ "--help" ] c with
    | Error(DisplayHelpText t) -> Assert.Contains("  -x, --xx", t)
    | _ -> failwith "help"

[<Fact>]
let ``subcommand aliases, visible or hidden, dispatch`` () =
    for n in [ "install"; "add"; "inst" ] do
        Assert.Equal(Some "install", ok [ n ] |> Matches.subcommand |> Option.map fst)

[<Fact>]
let ``help for a hidden subcommand alias works`` () =
    match Command.tryParse [ "help"; "inst" ] app with
    | Error(DisplayHelpText t) -> Assert.Contains("Install", t)
    | _ -> failwith "help"

[<Fact>]
let ``an unknown flag is still unknown`` () =
    match Command.tryParse [ "--nope" ] app with
    | Error(UnknownArgument("--nope", _, _, _)) -> ()
    | r -> failwithf "unexpected %s" (match r with Ok _ -> "ok" | Error e -> ParseError.render e)

[<Fact>]
let ``completions offer visible names only, but hidden ones still take a value`` () =
    let flags = Complete.candidates [ "-" ] (App.ofCommand app) |> List.map (fun c -> c.Value)
    Assert.Contains("-C", flags)
    Assert.DoesNotContain("-k", flags)
    Assert.DoesNotContain("--kolor", flags)
    let subs = Complete.candidates [ "" ] (App.ofCommand app) |> List.map (fun c -> c.Value)
    Assert.Contains("add", subs)
    Assert.DoesNotContain("inst", subs)
    // completing the value of a hidden alias works
    let c = Command.create "t" |> Command.arg (Arg.create "m" |> Arg.long "mode" |> Arg.hiddenAlias "md" |> Arg.possibleValues [ "fast"; "slow" ])
    Assert.Equal<string list>([ "fast"; "slow" ], Complete.candidates [ "--md"; "" ] (App.ofCommand c) |> List.map (fun c -> c.Value))

[<Fact>]
let ``the completion after a hidden subcommand alias is the subcommand's`` () =
    let c =
        Command.create "t"
        |> Command.subcommand (Command.create "install" |> Command.hiddenAlias "inst" |> Command.arg (Arg.create "f" |> Arg.long "force" |> Arg.flag))
    Assert.Contains("--force", Complete.candidates [ "inst"; "--" ] (App.ofCommand c) |> List.map (fun c -> c.Value))

[<Fact>]
let ``shell scripts list visible aliases only`` () =
    let fish = Completions.generate Fish (App.ofCommand app)
    Assert.Contains("-s C", fish)
    Assert.Contains("-l color", fish)
    Assert.DoesNotContain("-l kolor", fish)
    Assert.DoesNotContain("-s k", fish)
    // the Bash list of offered flags and subcommands
    let bash = Completions.generate Bash (App.ofCommand app)
    let offered = bash.Split('\n') |> Array.filter (fun l -> l.Contains "opts=(" || l.Contains "subs=(")
    Assert.NotEmpty offered
    Assert.All(offered, fun l -> Assert.DoesNotContain("kolor", l); Assert.DoesNotContain("'inst'", l))
    Assert.Contains(offered, fun l -> l.Contains "'-C'")

[<Fact>]
let ``spec and markdown leave hidden aliases out`` () =
    let spec = Docs.spec SpecOptions.create (App.ofCommand app)
    Assert.DoesNotContain("kolor", spec)
    Assert.DoesNotContain("chatty", spec)
    Assert.Contains("\"color\"", spec)

[<Fact>]
let ``check reports clashes across every kind of alias`` () =
    let clash =
        Command.create "t"
        |> Command.arg (Arg.create "a" |> Arg.short 'a' |> Arg.long "aa" |> Arg.shortAlias 'q' |> Arg.hiddenAlias "same")
        |> Command.arg (Arg.create "b" |> Arg.short 'q' |> Arg.long "bb" |> Arg.visibleShortAlias 'a' |> Arg.alias "same")
        |> Command.subcommand (Command.create "one" |> Command.alias "x")
        |> Command.subcommand (Command.create "two" |> Command.hiddenAlias "x")
    let problems = Command.check clash
    Assert.Contains(problems, fun p -> p.Contains "duplicate short '-q'")
    Assert.Contains(problems, fun p -> p.Contains "duplicate short '-a'")
    Assert.Contains(problems, fun p -> p.Contains "duplicate long '--same'")
    Assert.Contains(problems, fun p -> p.Contains "duplicate subcommand name or alias 'x'")

[<Fact>]
let ``check reports a short alias that hides -h or a hidden alias that hides --help`` () =
    let c = Command.create "t" |> Command.arg (Arg.create "a" |> Arg.long "aa" |> Arg.shortAlias 'h' |> Arg.hiddenAlias "help")
    let problems = Command.check c
    Assert.NotEmpty problems
    Assert.Contains(problems, fun p -> p.Contains "-h")
    Assert.Contains(problems, fun p -> p.Contains "--help")
