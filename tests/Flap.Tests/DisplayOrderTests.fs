module Flap.Tests.DisplayOrderTests

open Xunit
open Flap

let private flag (id: string) = Arg.create id |> Arg.long id |> Arg.flag |> Arg.help id

let private names (g: HelpGroup<HelpArg>) = g.Items |> List.map (fun a -> a.Id)
let private optionIds (cmd: Command) =
    (Help.page Messages.english false "app" cmd []).Args |> List.find (fun g -> g.Heading = "Options") |> names

let private helpOf argv cmd =
    match Command.tryParse argv cmd with
    | Error(DisplayHelpText t) -> t
    | _ -> failwith "expected help"

let private app =
    Command.create "app"
    |> Command.version "1"
    |> Command.args [ flag "zebra"; flag "apple"; flag "Mango" ]

[<Fact>]
let ``insertion order is the default`` () =
    Assert.Equal<string list>([ "zebra"; "apple"; "Mango"; "help"; "version" ], optionIds app)

[<Fact>]
let ``sortHelp sorts alphabetically ignoring case, built-ins stay last`` () =
    Assert.Equal<string list>([ "apple"; "Mango"; "zebra"; "help"; "version" ], optionIds (app |> Command.sortHelp))

[<Fact>]
let ``displayOrder puts lower numbers first and keeps insertion order for ties`` () =
    let c =
        Command.create "app"
        |> Command.args [ flag "a"; flag "b" |> Arg.displayOrder 2; flag "c"; flag "d" |> Arg.displayOrder -1 ]
    Assert.Equal<string list>([ "d"; "a"; "c"; "b"; "help" ], optionIds c)

[<Fact>]
let ``displayOrder comes before alphabetical order`` () =
    let c =
        Command.create "app"
        |> Command.args [ flag "a"; flag "z" |> Arg.displayOrder -1; flag "m" ]
        |> Command.sortHelp
    Assert.Equal<string list>([ "z"; "a"; "m"; "help" ], optionIds c)

[<Fact>]
let ``ordering is per heading`` () =
    let c =
        Command.create "app"
        |> Command.args [ flag "b"; flag "x" |> Arg.helpHeading "More"; flag "a"; flag "w" |> Arg.helpHeading "More" ]
        |> Command.sortHelp
    let p = Help.page Messages.english false "app" c []
    Assert.Equal<string list>([ "a"; "b"; "help" ], names (p.Args |> List.find (fun g -> g.Heading = "Options")))
    Assert.Equal<string list>([ "w"; "x" ], names (p.Args |> List.find (fun g -> g.Heading = "More")))

[<Fact>]
let ``the rendered help follows the order`` () =
    let text = helpOf [ "-h" ] (app |> Command.sortHelp)
    Assert.True(text.IndexOf "--apple" < text.IndexOf "--Mango")
    Assert.True(text.IndexOf "--Mango" < text.IndexOf "--zebra")
    let plain = helpOf [ "-h" ] app
    Assert.True(plain.IndexOf "--zebra" < plain.IndexOf "--apple")

[<Fact>]
let ``inherited globals are ordered together with the command's own args`` () =
    let sub = Command.create "sub" |> Command.arg (flag "mid")
    let root =
        Command.create "app"
        |> Command.arg (flag "zed" |> Arg.global')
        |> Command.arg (flag "alpha" |> Arg.global')
        |> Command.subcommand sub
        |> Command.sortHelp
    let text = helpOf [ "sub"; "-h" ] root
    let pos (s: string) = text.IndexOf("--" + s)
    Assert.True(pos "alpha" < pos "mid")
    Assert.True(pos "mid" < pos "zed")

[<Fact>]
let ``positionals are always listed by index`` () =
    let c =
        Command.create "app"
        |> Command.args [ Arg.create "second" |> Arg.positional 2 |> Arg.displayOrder -5; Arg.create "first" |> Arg.positional 1 ]
        |> Command.sortHelp
    let p = Help.page Messages.english false "app" c []
    Assert.Equal<string list>([ "first"; "second" ], names (p.Args |> List.find (fun g -> g.Heading = "Arguments")))

[<Fact>]
let ``hidden args stay hidden when ordering`` () =
    let c = Command.create "app" |> Command.args [ flag "b"; flag "a" |> Arg.hidden ] |> Command.sortHelp
    Assert.Equal<string list>([ "b"; "help" ], optionIds c)

[<Fact>]
let ``subcommands: displayOrder and sortHelp per heading`` () =
    let s n = Command.create n |> Command.about n
    let c =
        Command.create "app"
        |> Command.subcommands [ s "zip"; s "build"; s "run" |> Command.displayOrder -1; s "x" |> Command.helpHeading "Extra"; s "a" |> Command.helpHeading "Extra" ]
    let cmds (c: Command) (heading: string) =
        (Help.page Messages.english false "app" c []).Commands |> List.find (fun g -> g.Heading = heading) |> fun g -> g.Items |> List.map (fun x -> x.Name)
    Assert.Equal<string list>([ "run"; "zip"; "build"; "help" ], cmds c "Commands")
    Assert.Equal<string list>([ "x"; "a" ], cmds c "Extra")
    let sorted = c |> Command.sortHelp
    Assert.Equal<string list>([ "run"; "build"; "zip"; "help" ], cmds sorted "Commands")
    Assert.Equal<string list>([ "a"; "x" ], cmds sorted "Extra")

[<Fact>]
let ``subcommands inherit sortHelp`` () =
    let sub = Command.create "sub" |> Command.args [ flag "z"; flag "a" ]
    let c = Command.create "app" |> Command.subcommand sub |> Command.sortHelp
    let text = helpOf [ "sub"; "-h" ] c
    Assert.True(text.IndexOf "--a" < text.IndexOf "--z")

[<Fact>]
let ``generated docs follow the help order`` () =
    let man = Docs.man (ManOptions.create "2026-12-04") (app |> Command.sortHelp |> App.ofCommand)
    Assert.True(man.IndexOf "apple" < man.IndexOf "zebra")
