module Flap.Tests.WindowsHelpTests

open Xunit
open Flap

let private app =
    Command.create "app"
    |> Command.about "About"
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag)
    |> Command.arg (Arg.create "name" |> Arg.long "name")
    |> Command.arg (Arg.create "file" |> Arg.positional 1)
    |> Command.subcommand (Command.create "sub" |> Command.about "Sub")

let private win = app |> Command.windowsHelp

let private isHelp argv cmd =
    match Command.tryParse argv cmd with
    | Error(DisplayHelp _) -> true
    | _ -> false

let private shortHelp cmd =
    match Command.tryParse [ "-h" ] cmd with
    | Error(DisplayHelpText t) -> t
    | _ -> failwith "expected help"

[<Fact>]
let ``-? and /? are not help unless enabled`` () =
    match Command.tryParse [ "-?" ] app with
    | Error(UnknownArgument("-?", _, _, _)) -> ()
    | _ -> failwith "expected an unknown argument"
    // `/?` is just a positional value
    match Command.tryParse [ "/?" ] app with
    | Ok m -> Assert.Equal(Some "/?", Matches.tryString "file" m)
    | Error _ -> failwith "expected a value"

[<Fact>]
let ``-? and /? show short help like -h`` () =
    for tok in [ "-?"; "/?" ] do
        match Command.tryParse [ tok ] win with
        | Error(DisplayHelpText t) -> Assert.Equal(shortHelp win, t)
        | _ -> failwith ("expected help for " + tok)

[<Fact>]
let ``they work after other args and on subcommands`` () =
    Assert.True(isHelp [ "-v"; "-?" ] win)
    Assert.True(isHelp [ "sub"; "/?" ] win)
    Assert.True(isHelp [ "sub"; "-?" ] win)

[<Fact>]
let ``only whole words count: a cluster is still an unknown flag`` () =
    match Command.tryParse [ "-v?" ] win with
    | Error(UnknownArgument("-?", _, _, _)) -> ()
    | _ -> failwith "expected an unknown argument for -?"
    Assert.False(isHelp [ "-v?" ] win)

[<Fact>]
let ``after -- they are values`` () =
    match Command.tryParse [ "--"; "-?" ] win with
    | Ok m -> Assert.Equal(Some "-?", Matches.tryString "file" m)
    | Error _ -> failwith "expected a value"

[<Fact>]
let ``an option value /? stays a value`` () =
    match Command.tryParse [ "--name"; "/?" ] win with
    | Ok m -> Assert.Equal(Some "/?", Matches.tryString "name" m)
    | Error _ -> failwith "expected a value"

[<Fact>]
let ``it does nothing when the help flag is disabled`` () =
    Assert.False(isHelp [ "-?" ] (win |> Command.disableHelpFlag))

[<Fact>]
let ``check reports an arg that uses -? as its short flag`` () =
    let clash = Command.create "app" |> Command.arg (Arg.create "q" |> Arg.short '?' |> Arg.flag)
    Assert.Empty(Command.check clash)
    Assert.True(Result.isOk (Command.tryParse [ "-?" ] clash))
    match Command.check (clash |> Command.windowsHelp) with
    | [ e ] -> Assert.Contains("arg 'q' uses '-?', which hides the Windows-style help alias", e)
    | other -> failwithf "expected one error, got %d" other.Length

[<Fact>]
let ``check also catches it on a subcommand`` () =
    let sub = Command.create "sub" |> Command.arg (Arg.create "q" |> Arg.short '?' |> Arg.flag)
    let c = Command.create "app" |> Command.subcommand sub |> Command.windowsHelp
    Assert.Equal(1, (Command.check c).Length)

[<Fact>]
let ``the help text is unchanged`` () =
    Assert.Equal(shortHelp app, shortHelp win)
