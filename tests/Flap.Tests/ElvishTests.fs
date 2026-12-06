module Flap.Tests.ElvishTests

open Xunit
open Flap

let app =
    Command.create "my-tool"
    |> Command.arg (Arg.create "mode" |> Arg.short 'm' |> Arg.long "mode" |> Arg.possibleValues [ "fast"; "slow" ])
    |> Command.arg (
        Arg.create "fmt" |> Arg.long "fmt"
        |> Arg.possibleValuesWith [ PossibleValue.create "json" |> PossibleValue.help "JSON"; PossibleValue.create "it's" ]
    )
    |> Command.arg (Arg.create "out" |> Arg.long "out" |> Arg.valueHint FilePath)
    |> Command.arg (Arg.create "dir" |> Arg.long "dir" |> Arg.valueHint DirPath)
    |> Command.arg (Arg.create "cfg" |> Arg.long "cfg" |> Arg.valueHint (FileWithExt [ "json"; "yaml" ]))
    |> Command.arg (Arg.create "who" |> Arg.long "who" |> Arg.completerValues (fun _ -> []) |> Arg.noSpace)
    |> Command.arg (Arg.create "secret" |> Arg.long "secret" |> Arg.hidden |> Arg.possibleValues [ "x" ])
    |> Command.arg (Arg.create "level" |> Arg.long "level" |> Arg.global' |> Arg.possibleValues [ "low"; "high" ])
    |> Command.arg (Arg.create "target" |> Arg.positional 1 |> Arg.possibleValues [ "alpha"; "beta" ])
    |> Command.subcommand (
        Command.create "deploy"
        |> Command.alias "dep"
        |> Command.arg (Arg.create "env" |> Arg.long "env" |> Arg.possibleValues [ "prod"; "staging" ])
    )
    |> Command.subcommand (Command.create "hidden-cmd" |> Command.hidden)

let script = Completions.generate Elvish (App.ofCommand app)

[<Fact>]
let ``registers an arg-completer for the app`` () =
    Assert.StartsWith("use str\nset edit:completion:arg-completer['my-tool'] = {|@words|", script)
    Assert.EndsWith("}\n", script)

[<Fact>]
let ``flags and subcommands per command`` () =
    Assert.Contains("'my_tool'=[&opts=['-h' '--help' '-m' '--mode'", script)
    Assert.Contains("&subs=['deploy' 'dep']", script) // hidden-cmd is not offered
    Assert.DoesNotContain("&subs=['deploy' 'dep' 'hidden-cmd']", script)
    Assert.DoesNotContain("--secret", script.Replace("'my_tool,--secret'", ""))

[<Fact>]
let ``transitions cover names and aliases`` () =
    Assert.Contains("&'my_tool,deploy'='my_tool__deploy'", script)
    Assert.Contains("&'my_tool,dep'='my_tool__deploy'", script)

[<Fact>]
let ``options that take a value`` () =
    Assert.Contains("&'my_tool,--mode'=$true", script)
    Assert.Contains("&'my_tool,-m'=$true", script)
    Assert.DoesNotContain("&'my_tool,--help'=$true", script)
    // the global is inherited by the subcommand
    Assert.Contains("&'my_tool__deploy,--level'=$true", script)

[<Fact>]
let ``possible values carry descriptions, quoting and hidden ones are left out`` () =
    Assert.Contains("&'my_tool,--mode'=[&vals=['fast' 'slow'] &descs=['' '']]", script)
    Assert.Contains("&vals=['json' 'it''s'] &descs=['JSON' '']", script)
    Assert.DoesNotContain("&vals=['x']", script)

[<Fact>]
let ``path hints, extensions, dynamic and directives`` () =
    Assert.Contains("'my_tool,--out'=[&vals=[] &descs=[] &hint='f']", script)
    Assert.Contains("&hint='d']", script)
    Assert.Contains("&hint='f' &exts=['json' 'yaml']]", script)
    Assert.Contains("&dyn=$true &nospace=$true]", script)

[<Fact>]
let ``positional slots`` () =
    Assert.Contains("&slots=[[&first=0 &last=0 &spec=[&vals=['alpha' 'beta']", script)

[<Fact>]
let ``the callback uses the per-app variable`` () =
    Assert.Contains("set E:MY_TOOL_COMPLETE = elvish", script)
    Assert.Contains("del E:MY_TOOL_COMPLETE", script)

[<Fact>]
let ``the dynamic call is always present`` () =
    // the callback code is constant: only the tables carry `&dyn=$true`
    Assert.DoesNotContain("&dyn=$true", Completions.generate Elvish ((App.ofCommand (Command.create "x"))))

[<Fact>]
let ``empty tables are empty maps`` () =
    let s = Completions.generate Elvish ((App.ofCommand (Command.create "bare")))
    Assert.Contains("var trans = [&]", s)
    Assert.Contains("var valopts = [&]", s)
    Assert.Contains("var optspecs = [&]", s)

[<Fact>]
let ``runtime protocol accepts elvish with a description column`` () =
    Assert.Equal(Some Elvish, Complete.tryParseShell "elvish")
    Assert.Equal(Some Elvish, Complete.tryParseShell "Elvish")
    Assert.Equal("a\td\nb\t\n", Complete.render Elvish [ { Value = "a"; Help = Some "d" }; { Value = "b"; Help = None } ])
    let out = Complete.respond (fun k -> if k = "MY_TOOL_COMPLETE" then Some "elvish" else None) [ "--mode"; "f" ] (App.ofCommand app)
    Assert.Equal(Some "fast\t\n", out)

[<Fact>]
let ``other shells are unchanged by the new shell`` () =
    let before = Completions.generate Bash (App.ofCommand app)
    Assert.DoesNotContain("elvish", before.ToLowerInvariant())
