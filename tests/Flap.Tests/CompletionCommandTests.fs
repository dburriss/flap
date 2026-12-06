module Flap.Tests.CompletionCommandTests

open Xunit
open Flap

let app =
    Command.create "my-tool"
    |> Command.arg (Arg.create "in" |> Arg.positional 1 |> Arg.required)
    |> Command.subcommand (Command.create "build")
    |> App.ofCommand
    |> App.withCompletionCommand

let shells = [ Bash; Zsh; Fish; PowerShell; Nushell; Elvish ]

let text argv cmd =
    match App.tryParse argv cmd with
    | Error(DisplayOutput t) -> t
    | other -> failwithf "expected DisplayOutput, got %s" (other.GetType().Name)

[<Fact>]
let ``prints the script for every shell, named after the app`` () =
    for sh in shells do
        let t = text [ "completion"; Completions.shellName sh ] app
        Assert.StartsWith(Completions.generate sh app, t)
        Assert.Contains("my-tool", t)

[<Fact>]
let ``the script lists the completion subcommand`` () =
    Assert.Contains("completion", Completions.generate Bash app)

[<Fact>]
let ``--instructions prints setup text per shell`` () =
    for sh in shells do
        let t = text [ "completion"; Completions.shellName sh; "--instructions" ] app
        Assert.Contains("my-tool completion " + Completions.shellName sh, t)
        Assert.DoesNotContain(Completions.generate sh app, t)
    Assert.Contains("~/.bashrc", text [ "completion"; "bash"; "--instructions" ] app)
    Assert.Contains("~/.zshrc", text [ "completion"; "zsh"; "--instructions" ] app)
    Assert.Contains("config.fish", text [ "completion"; "fish"; "--instructions" ] app)
    Assert.Contains("$PROFILE", text [ "completion"; "powershell"; "--instructions" ] app)
    Assert.Contains("config.nu", text [ "completion"; "nushell"; "--instructions" ] app)
    Assert.Contains("rc.elv", text [ "completion"; "elvish"; "--instructions" ] app)

[<Fact>]
let ``display completion exits 0`` () =
    Assert.Equal(0, ParseError.exitCode (DisplayOutput "x"))
    let r = parseEdge (fun _ -> None) false false ParseInput.defaults [ "completion"; "bash" ] app
    Assert.Equal(Error 0, r.Result)
    Assert.Contains("my-tool", r.Out)

[<Fact>]
let ``shell is required and validated`` () =
    match App.tryParse [ "completion" ] app with
    | Error(MissingRequired _) -> ()
    | _ -> failwith "expected MissingRequired"
    match App.tryParse [ "completion"; "tcsh" ] app with
    | Error(InvalidValue _) -> ()
    | _ -> failwith "expected InvalidValue"

[<Fact>]
let ``help lists the shells with descriptions and the install text`` () =
    match App.tryParse [ "completion"; "--help" ] app with
    | Error(DisplayHelpText t) ->
        Assert.Contains("Usage: my-tool completion", t)
        Assert.Contains("bash", t)
        Assert.Contains("Nushell", t)
        Assert.Contains("--instructions", t)
        Assert.Contains("Installing:", t)
        Assert.Contains("~/.bashrc", t)
    | _ -> failwith "expected help"

[<Fact>]
let ``help of the app lists the subcommand unless hidden`` () =
    let help c =
        match App.tryParse [ "--help" ] c with
        | Error(DisplayHelpText t) -> t
        | _ -> failwith "expected help"
    Assert.Contains("completion", help app)
    let hid = Command.create "my-tool" |> App.ofCommand |> App.withCompletionCommandWith CompletionOptions.hidden
    Assert.DoesNotContain("completion", help hid)
    // hidden still works, and is not offered by completions
    Assert.Contains("my-tool", text [ "completion"; "zsh" ] hid)
    Assert.DoesNotContain("completion", Complete.candidates [ "" ] hid |> List.map (fun c -> c.Value))
    Assert.Contains("completion", Complete.candidates [ "" ] app |> List.map (fun c -> c.Value))

[<Fact>]
let ``custom name and shells`` () =
    let c =
        Command.create "t"
        |> App.ofCommand
        |> App.withCompletionCommandWith (CompletionOptions.named "completions" >> CompletionOptions.shells [ Bash; Fish ])
    Assert.Contains("t", text [ "completions"; "fish" ] c)
    match App.tryParse [ "completions"; "zsh" ] c with
    | Error(InvalidValue _) -> ()
    | _ -> failwith "expected InvalidValue for a shell that is not offered"
    Assert.Contains("t completions bash", text [ "completions"; "bash"; "--instructions" ] c)

[<Fact>]
let ``required root args do not block the completion command`` () =
    // `my-tool` has a required positional; `completion` still works
    Assert.Contains("my-tool", text [ "completion"; "bash" ] app)
    match App.tryParse [] app with
    | Error(MissingRequired _) -> ()
    | _ -> failwith "root still requires its arg"

[<Fact>]
let ``works with subcommandRequired and argRequiredElseHelp`` () =
    let c = Command.create "t" |> Command.subcommandRequired |> Command.argRequiredElseHelp |> Command.subcommand (Command.create "go") |> App.ofCommand |> App.withCompletionCommand
    Assert.Contains("t", text [ "completion"; "bash" ] c)
    match App.tryParse [] c with
    | Error(DisplayHelp _) -> ()
    | _ -> failwith "empty argv shows help"

[<Fact>]
let ``external subcommands do not swallow completion`` () =
    let c = Command.create "t" |> Command.allowExternalSubcommands |> App.ofCommand |> App.withCompletionCommand
    Assert.Contains("t", text [ "completion"; "bash" ] c)
    match App.tryParse [ "other"; "x" ] c with
    | Ok m -> Assert.Equal("other", fst m.Sub.Value)
    | _ -> failwith "unknown names still go external"

[<Fact>]
let ``calling it twice replaces the subcommand and clashes are checked`` () =
    let c = app |> App.withCompletionCommand
    Assert.Equal(1, c.Command.Subcommands |> List.filter (fun s -> s.Name = "completion") |> List.length)
    Assert.Empty(App.check c)
    let clash = Command.create "t" |> Command.subcommand (Command.create "completion") |> App.ofCommand |> App.withCompletionCommand
    Assert.NotEmpty(App.check clash)

[<Fact>]
let ``other subcommands parse as before`` () =
    match App.tryParse [ "x"; "build" ] app with
    | Ok m -> Assert.Equal("build", fst m.Sub.Value)
    | _ -> failwith "expected Ok"
