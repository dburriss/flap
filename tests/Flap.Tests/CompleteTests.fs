module Flap.Tests.CompleteTests

open Xunit
open Flap

let private projects (w: string) =
    [ "alpha"; "alpine"; "beta" ]
    |> List.filter (fun p -> p.StartsWith(w, System.StringComparison.Ordinal))
    |> List.map (fun p -> { Value = p; Help = Some("project " + p) })

let app =
    Command.create "my-tool"
    |> Command.arg (Arg.create "mode" |> Arg.short 'm' |> Arg.long "mode" |> Arg.possibleValues [ "fast"; "slow" ])
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.action SetTrue)
    |> Command.arg (Arg.create "level" |> Arg.long "level" |> Arg.global' |> Arg.possibleValues [ "low"; "high" ])
    |> Command.arg (Arg.create "secret" |> Arg.long "secret-opt" |> Arg.hidden |> Arg.possibleValues [ "x" ])
    |> Command.subcommand (
        Command.create "deploy"
        |> Command.alias "ship"
        |> Command.arg (Arg.create "project" |> Arg.long "project" |> Arg.completer projects)
        |> Command.arg (Arg.create "target" |> Arg.positional 1 |> Arg.completerValues (fun _ -> [ "prod"; "stage" ]))
    )
    |> Command.subcommand (Command.create "status")
    |> Command.subcommand (Command.create "internal" |> Command.hidden)

let private values (argv: string list) =
    Complete.candidates argv (App.ofCommand app) |> List.map (fun c -> c.Value)

[<Fact>]
let ``envVarName is per app, upper-cased, non-alphanumerics become underscores`` () =
    Assert.Equal("MY_TOOL_COMPLETE", Complete.envVarName app)
    Assert.Equal("X_COMPLETE", Complete.envVarName (Command.create "x"))

[<Fact>]
let ``empty argv completes visible subcommands, not hidden ones`` () =
    let v = values [ "" ]
    Assert.Contains("deploy", v)
    Assert.Contains("status", v)
    Assert.DoesNotContain("internal", v)

[<Fact>]
let ``subcommand names and aliases are filtered by prefix`` () =
    Assert.Equal<string list>([ "status" ], values [ "st" ])
    Assert.Equal<string list>([ "ship" ], values [ "sh" ])

[<Fact>]
let ``dash completes flags, never hidden ones`` () =
    let v = values [ "-" ]
    Assert.Contains("--mode", v)
    Assert.Contains("-m", v)
    Assert.Contains("--verbose", v)
    Assert.Contains("--level", v)
    Assert.DoesNotContain("--secret-opt", v)

[<Fact>]
let ``long flag prefix filters`` () =
    Assert.Equal<string list>([ "--mode" ], values [ "--mo" ])

[<Fact>]
let ``option value completes static values`` () =
    Assert.Equal<string list>([ "fast"; "slow" ], values [ "--mode"; "" ])
    Assert.Equal<string list>([ "slow" ], values [ "-m"; "s" ])

[<Fact>]
let ``option=value completes the value part`` () =
    Assert.Equal<string list>([ "fast" ], values [ "--mode=f" ])

[<Fact>]
let ``completer receives the partial word and keeps its help text`` () =
    let cs = Complete.candidates [ "deploy"; "--project"; "al" ] (App.ofCommand app)
    Assert.Equal<Candidate list>(
        [ { Value = "alpha"; Help = Some "project alpha" }; { Value = "alpine"; Help = Some "project alpine" } ],
        cs
    )

[<Fact>]
let ``subcommand alias resolves to the same context`` () =
    Assert.Equal<string list>([ "alpha"; "alpine"; "beta" ], values [ "ship"; "--project=" ])

[<Fact>]
let ``positional completer is used for its slot`` () =
    Assert.Equal<string list>([ "prod"; "stage" ], values [ "deploy"; "" ])

[<Fact>]
let ``positional slot advances after a value is given`` () =
    Assert.Equal<string list>([], values [ "deploy"; "prod"; "" ])

[<Fact>]
let ``a consumed option value does not count as a positional`` () =
    Assert.Equal<string list>([ "prod"; "stage" ], values [ "deploy"; "--project"; "alpha"; "" ])

[<Fact>]
let ``global option is available inside a subcommand`` () =
    Assert.Equal<string list>([ "low"; "high" ], values [ "deploy"; "--level"; "" ])
    Assert.Contains("--level", values [ "deploy"; "-" ])

[<Fact>]
let ``after double dash everything is positional`` () =
    Assert.Equal<string list>([], values [ "--"; "-" ])
    Assert.Equal<string list>([], values [ "deploy"; "--"; "prod"; "" ])

[<Fact>]
let ``unknown input never throws and yields nothing`` () =
    Assert.Equal<string list>([], values [ "nope"; "--bogus="; ])
    Assert.Equal<string list>([], values [ "--bogus"; "x"; "y" ])

[<Fact>]
let ``empty argv is treated as completing an empty word`` () =
    Assert.Equal<string list>(values [ "" ], values [])

[<Fact>]
let ``render bash is one value per line`` () =
    let cs = [ { Value = "a"; Help = Some "ignored" }; { Value = "b"; Help = None } ]
    Assert.Equal("a\nb\n", Complete.render Bash cs)

[<Fact>]
let ``render other shells is value TAB help with the column always present`` () =
    let cs = [ { Value = "a"; Help = Some "first" }; { Value = "b"; Help = None } ]
    for sh in [ Zsh; Fish; PowerShell; Nushell ] do
        Assert.Equal("a\tfirst\nb\t\n", Complete.render sh cs)

[<Fact>]
let ``render collapses tabs and newlines so each candidate stays on one line`` () =
    let cs = [ { Value = "a\tb"; Help = Some "x\ny\r\nz" } ]
    Assert.Equal("a b\tx y  z\n", Complete.render Zsh cs)

// ---- Command.parseIn completion mode ------------------------------------------------------

let private runParse (env: (string * string) list) (argv: string list) =
    let lookup n = env |> List.tryFind (fun (k, _) -> k = n) |> Option.map snd
    let r = parseEdge lookup false false ParseInput.defaults argv (App.ofCommand app)
    r.Out, (match r.Result with Error code -> code | Ok _ -> -1)

[<Fact>]
let ``tryParseShell accepts known names case-insensitively and rejects others`` () =
    Assert.Equal(Some Bash, Complete.tryParseShell "BASH")
    Assert.Equal(Some PowerShell, Complete.tryParseShell "pwsh")
    Assert.Equal(Some Nushell, Complete.tryParseShell "nu")
    Assert.Equal(None, Complete.tryParseShell "tcsh")

[<Fact>]
let ``completion mode prints rendered candidates and exits 0`` () =
    let out, code = runParse [ "MY_TOOL_COMPLETE", "bash" ] [ "deploy"; "--project"; "be" ]
    Assert.Equal(0, code)
    Assert.Equal("beta\n", out)

[<Fact>]
let ``completion mode uses the shell's output format`` () =
    let out, _ = runParse [ "MY_TOOL_COMPLETE", "zsh" ] [ "deploy"; "--project"; "be" ]
    Assert.Equal("beta\tproject beta\n", out)

[<Fact>]
let ``another app's variable does not trigger completion mode`` () =
    let out, code = runParse [ "OTHER_COMPLETE", "bash" ] [ "status" ]
    Assert.Equal("", out)
    Assert.Equal(-1, code) // normal parse succeeded; exit was never called

[<Fact>]
let ``an unrecognised shell name falls through to normal parsing`` () =
    let out, code = runParse [ "MY_TOOL_COMPLETE", "tcsh" ] [ "status" ]
    Assert.Equal("", out)
    Assert.Equal(-1, code)

[<Fact>]
let ``bash-style split option = value is treated like option=value`` () =
    // COMP_WORDS for `app deploy --project=al` is: deploy --project = al
    Assert.Equal<string list>([ "alpha"; "alpine" ], values [ "deploy"; "--project"; "="; "al" ])
    // cursor right after the `=`
    Assert.Equal<string list>([ "alpha"; "alpine"; "beta" ], values [ "deploy"; "--project"; "=" ])

[<Fact>]
let ``respond is pure: Some only when the app's variable names a known shell`` () =
    let env (k, v) = fun n -> if n = k then Some v else None
    Assert.Equal(Some "beta\n", Complete.respond (env ("MY_TOOL_COMPLETE", "bash")) [ "deploy"; "--project"; "be" ] (App.ofCommand app))
    Assert.Equal(None, Complete.respond (env ("OTHER_COMPLETE", "bash")) [ "status" ] (App.ofCommand app))
    Assert.Equal(None, Complete.respond (env ("MY_TOOL_COMPLETE", "tcsh")) [ "status" ] (App.ofCommand app))
    Assert.Equal(None, Complete.respond (fun _ -> None) [ "status" ] (App.ofCommand app))

// ---- generated scripts: hybrid call-back -----------------------------------------------------

let private staticOnly =
    Command.create "plain"
    |> Command.arg (Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "fast"; "slow" ])

[<Fact>]
let ``scripts only call back into the program when an arg has a completer`` () =
    for sh, name in [ Bash, "bash"; Zsh, "zsh"; Fish, "fish"; PowerShell, "powershell"; Nushell, "nushell" ] do
        Assert.DoesNotContain("_COMPLETE", Completions.generate sh (App.ofCommand staticOnly))
        Assert.Contains("MY_TOOL_COMPLETE", Completions.generate sh (App.ofCommand app))
        Assert.Contains(name, Completions.generate sh (App.ofCommand app))

[<Fact>]
let ``static values and flags are still emitted next to dynamic ones`` () =
    for sh in [ Bash; Zsh; Fish; PowerShell; Nushell ] do
        let s = Completions.generate sh (App.ofCommand app)
        Assert.Contains("fast", s)   // --mode keeps its static list
        Assert.Contains("deploy", s) // subcommands are still static

[<Fact>]
let ``nushell dynamic completer keeps values as strings`` () =
    let s = Completions.generate Nushell (App.ofCommand app)
    Assert.Contains("[context: string]", s)
    Assert.Contains("from tsv --noheaders --no-infer", s)
