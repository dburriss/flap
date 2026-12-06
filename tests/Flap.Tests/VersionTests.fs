module Flap.Tests.VersionTests

open Xunit
open Flap

let private leaf = Command.create "add" |> Command.about "Add"
let private mid = Command.create "remote" |> Command.subcommand leaf
let private app =
    Command.create "app" |> Command.version "1.2.3" |> Command.subcommand mid |> Command.subcommand (Command.create "ls")

let private versionOf argv cmd =
    match Command.tryParse argv cmd with
    | Error(DisplayVersion t) -> t
    | Error e -> failwith ("expected version, got: " + ParseError.render e)
    | Ok _ -> failwith "expected version"

let private helpOf argv cmd =
    match Command.tryParse argv cmd with
    | Error(DisplayHelpText t) -> t
    | _ -> failwith "expected help"

// --- propagateVersion ---

[<Fact>]
let ``subcommands have no -V unless version propagates`` () =
    match Command.tryParse [ "ls"; "-V" ] app with
    | Error(UnknownArgument("-V", _, _, _)) -> ()
    | _ -> failwith "expected an unknown argument"
    Assert.DoesNotContain("--version", helpOf [ "ls"; "--help" ] app)

[<Fact>]
let ``propagated version prints the subcommand path and the version`` () =
    let c = app |> Command.propagateVersion
    Assert.Equal("app 1.2.3\n", versionOf [ "-V" ] c)
    Assert.Equal("app ls 1.2.3\n", versionOf [ "ls"; "-V" ] c)
    Assert.Equal("app ls 1.2.3\n", versionOf [ "ls"; "--version" ] c)
    Assert.Equal("app remote add 1.2.3\n", versionOf [ "remote"; "add"; "-V" ] c)

[<Fact>]
let ``propagated version is listed in the subcommand's help`` () =
    let c = app |> Command.propagateVersion
    Assert.Contains("-V, --version", helpOf [ "ls"; "--help" ] c)
    Assert.Contains("-V, --version", helpOf [ "help"; "remote"; "add" ] c)

[<Fact>]
let ``a subcommand's own version wins and is passed on`` () =
    let own = Command.create "ls" |> Command.version "9.9" |> Command.subcommand (Command.create "deep")
    let c = Command.create "app" |> Command.version "1.2.3" |> Command.subcommand own |> Command.propagateVersion
    Assert.Equal("app ls 9.9\n", versionOf [ "ls"; "-V" ] c)
    Assert.Equal("app ls deep 9.9\n", versionOf [ "ls"; "deep"; "-V" ] c)

[<Fact>]
let ``a disabled version flag is not propagated`` () =
    let c = app |> Command.disableVersionFlag |> Command.propagateVersion
    match Command.tryParse [ "ls"; "-V" ] c with
    | Error(UnknownArgument("-V", _, _, _)) -> ()
    | _ -> failwith "expected an unknown argument"

[<Fact>]
let ``a subcommand can opt out with disableVersionFlag`` () =
    let ls = Command.create "ls" |> Command.disableVersionFlag
    let c = Command.create "app" |> Command.version "1" |> Command.subcommand ls |> Command.propagateVersion
    match Command.tryParse [ "ls"; "-V" ] c with
    | Error(UnknownArgument("-V", _, _, _)) -> ()
    | _ -> failwith "expected an unknown argument"

// --- Command.check ---

let private clash = Arg.create "verbose" |> Arg.short 'V' |> Arg.flag
let private withClash = Command.create "ls" |> Command.arg clash
let private tree = Command.create "app" |> Command.version "1" |> Command.subcommand withClash

[<Fact>]
let ``check is silent about -V on a subcommand without propagation`` () =
    Assert.Empty(Command.check tree)
    Assert.True(Result.isOk (Command.tryParse [ "ls"; "-V" ] tree))

[<Fact>]
let ``check reports a subcommand arg that hides the propagated -V`` () =
    match Command.check (tree |> Command.propagateVersion) with
    | [ e ] ->
        Assert.Contains("ls: arg 'verbose' uses '-V', which hides the built-in version flag", e)
        Assert.Contains("Command.disableVersionFlag", e)
    | other -> failwithf "expected one error, got %A" other.Length

[<Fact>]
let ``disableVersionFlag on that subcommand resolves the clash`` () =
    let fixed' = Command.create "ls" |> Command.arg clash |> Command.disableVersionFlag
    let c = Command.create "app" |> Command.version "1" |> Command.subcommand fixed' |> Command.propagateVersion
    Assert.Empty(Command.check c)
    Assert.True(Result.isOk (Command.tryParse [ "ls"; "-V" ] c))

// --- longVersion ---

[<Fact>]
let ``--version shows the long version and -V the short one`` () =
    let c = app |> Command.longVersion "1.2.3 (build 4f2c1a)"
    Assert.Equal("app 1.2.3\n", versionOf [ "-V" ] c)
    Assert.Equal("app 1.2.3 (build 4f2c1a)\n", versionOf [ "--version" ] c)

[<Fact>]
let ``a long version alone enables both flags`` () =
    let c = Command.create "app" |> Command.longVersion "1.0 (abc)"
    Assert.Equal("app 1.0 (abc)\n", versionOf [ "-V" ] c)
    Assert.Equal("app 1.0 (abc)\n", versionOf [ "--version" ] c)
    Assert.Contains("--version", helpOf [ "--help" ] c)

[<Fact>]
let ``without a long version both flags print the version`` () =
    Assert.Equal("app 1.2.3\n", versionOf [ "--version" ] app)

[<Fact>]
let ``long version propagates to subcommands`` () =
    let c = app |> Command.longVersion "1.2.3 (abc)" |> Command.propagateVersion
    Assert.Equal("app remote add 1.2.3\n", versionOf [ "remote"; "add"; "-V" ] c)
    Assert.Equal("app remote add 1.2.3 (abc)\n", versionOf [ "remote"; "add"; "--version" ] c)
