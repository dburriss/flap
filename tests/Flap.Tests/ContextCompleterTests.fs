module Flap.Tests.ContextCompleterTests

open Xunit
open Flap

let branches (remote: string option) =
    match remote with
    | Some "origin" -> [ "main"; "develop"; "feature/x" ]
    | Some "upstream" -> [ "main"; "release" ]
    | _ -> [ "local-only" ]

let seen = ResizeArray<CompletionContext>()

let app =
    Command.create "git"
    |> Command.arg (Arg.create "remote" |> Arg.long "remote" |> Arg.global' |> Arg.possibleValues [ "origin"; "upstream" ])
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag)
    |> Command.arg (Arg.create "jobs" |> Arg.long "jobs" |> Arg.parser Value.int)
    |> Command.arg (Arg.create "must" |> Arg.long "must" |> Arg.required)
    |> Command.subcommand (
        Command.create "checkout"
        |> Command.arg (
            Arg.create "branch"
            |> Arg.positional 1
            |> Arg.completerValuesWith (fun ctx ->
                seen.Add ctx
                branches (CompletionContext.tryString "remote" ctx) |> List.filter (fun b -> b.StartsWith ctx.Word))
        )
        |> Command.arg (Arg.create "onto" |> Arg.long "onto" |> Arg.completerValuesWith (fun ctx -> branches (CompletionContext.tryString "remote" ctx)))
        |> Command.subcommand (
            Command.create "deep"
            |> Command.arg (Arg.create "leaf" |> Arg.positional 1 |> Arg.completerWith (fun ctx ->
                [ { Value = String.concat "/" ctx.Path; Help = Some ctx.ArgId } ]))
        )
    )

// the subcommand name `deep` is offered next to the positional's values; these tests are about the values
let vals argv =
    Complete.candidates argv (App.ofCommand app) |> List.map (fun c -> c.Value) |> List.filter (fun v -> v <> "deep")

[<Fact>]
let ``completer sees the value of an option typed earlier`` () =
    Assert.Equal<string list>([ "main"; "develop"; "feature/x" ], vals [ "checkout"; "--remote"; "origin"; "" ])
    Assert.Equal<string list>([ "main"; "release" ], vals [ "checkout"; "--remote"; "upstream"; "" ])
    Assert.Equal<string list>([ "local-only" ], vals [ "checkout"; "" ])

[<Fact>]
let ``the word being completed is passed and used`` () =
    Assert.Equal<string list>([ "develop" ], vals [ "checkout"; "--remote"; "origin"; "de" ])

[<Fact>]
let ``--opt=value and bash's split of it both work`` () =
    Assert.Equal<string list>([ "main"; "release" ], vals [ "checkout"; "--remote=upstream"; "" ])
    Assert.Equal<string list>([ "main"; "release" ], vals [ "checkout"; "--remote"; "="; "upstream"; "" ])
    // completing the value of an option that has a completer, with `=`
    Assert.Equal<string list>([ "main"; "release" ], vals [ "checkout"; "--remote=upstream"; "--onto=" ])
    Assert.Equal<string list>([ "main"; "release" ], vals [ "checkout"; "--remote=upstream"; "--onto"; "=" ])

[<Fact>]
let ``a global given before the subcommand is seen`` () =
    Assert.Equal<string list>([ "main"; "release" ], vals [ "--remote"; "upstream"; "checkout"; "" ])

[<Fact>]
let ``completing an option value sees the other options but not itself`` () =
    Assert.Equal<string list>([ "main"; "develop"; "feature/x" ], vals [ "checkout"; "--remote"; "origin"; "--onto"; "" ])
    seen.Clear()
    vals [ "checkout"; "--remote"; "origin"; "--onto"; "" ] |> ignore
    Assert.Empty seen // the positional completer was not asked

[<Fact>]
let ``invalid preceding args do not break the context`` () =
    // unknown flag, invalid typed value, missing required arg, unknown value for remote
    Assert.Equal<string list>([ "main"; "develop"; "feature/x" ], vals [ "--bogus"; "checkout"; "--remote"; "origin"; "" ])
    Assert.Equal<string list>([ "main"; "develop"; "feature/x" ], vals [ "--jobs"; "abc"; "checkout"; "--remote"; "origin"; "" ])
    Assert.Equal<string list>([ "main"; "develop"; "feature/x" ], vals [ "-x"; "checkout"; "--remote"; "origin"; "" ])
    // an invalid value for --remote is not stored, so the completer sees no remote
    Assert.Equal<string list>([ "local-only" ], vals [ "checkout"; "--remote"; "nowhere"; "" ])

[<Fact>]
let ``partial preceding args do not break the context`` () =
    // `--remote=` with its value still empty, and an unfinished flag `--rem`: skipped, the rest is kept
    Assert.Equal<string list>([ "local-only" ], vals [ "checkout"; "--remote="; "" ])
    Assert.Equal<string list>([ "local-only" ], vals [ "checkout"; "--rem"; "" ])
    Assert.Equal<string list>([ "main"; "develop"; "feature/x" ], vals [ "--remote=origin"; "checkout"; "--rem"; "" ])
    // a trailing option that still waits for its value
    Assert.Equal<string list>([ "main"; "develop"; "feature/x" ], vals [ "--remote"; "origin"; "checkout"; "--onto"; "" ])

[<Fact>]
let ``flags and clusters before the cursor are parsed`` () =
    seen.Clear()
    vals [ "-v"; "checkout"; "--remote=origin"; "" ] |> ignore
    let ctx = seen |> Seq.last
    Assert.True(CompletionContext.flag "verbose" ctx)
    Assert.Equal(Some "origin", CompletionContext.tryString "remote" ctx)

[<Fact>]
let ``the context has the arg, word and subcommand path`` () =
    let cs = Complete.candidates [ "checkout"; "deep"; "ab" ] (App.ofCommand app)
    Assert.Equal<Candidate list>([ { Value = "checkout/deep"; Help = Some "leaf" } ], cs)
    seen.Clear()
    vals [ "checkout"; "par" ] |> ignore
    let ctx = seen |> Seq.last
    Assert.Equal("par", ctx.Word)
    Assert.Equal("branch", ctx.ArgId)
    Assert.Equal<string list>([ "checkout" ], ctx.Path)

[<Fact>]
let ``local is the deepest command and values look outwards`` () =
    seen.Clear()
    Complete.candidates [ "--remote"; "origin"; "checkout"; "deep"; "x" ] (App.ofCommand app) |> ignore
    let c = Complete.candidates [ "--remote"; "origin"; "checkout"; "" ] (App.ofCommand app)
    ignore c
    let ctx = seen |> Seq.last
    Assert.Equal("checkout", (CompletionContext.local ctx).CommandName)
    Assert.Equal<string list>([ "origin" ], CompletionContext.values "remote" ctx)
    Assert.Equal<string list>([], CompletionContext.values "nothing" ctx)

[<Fact>]
let ``required args and validators are not enforced for the context`` () =
    // `must` is required and absent; the completer still runs
    Assert.NotEmpty(vals [ "checkout"; "" ])
    let failing = app |> Command.validate (fun _ -> Error "never")
    Assert.NotEmpty(Complete.candidates [ "checkout"; "" ] (App.ofCommand failing))

[<Fact>]
let ``env values and defaults are in the context`` () =
    let c =
        Command.create "t"
        |> Command.arg (Arg.create "remote" |> Arg.long "remote" |> Arg.env "T_REMOTE")
        |> Command.arg (Arg.create "mode" |> Arg.long "mode" |> Arg.defaultValue "fast")
        |> Command.arg (
            Arg.create "x" |> Arg.positional 1
            |> Arg.completerValuesWith (fun ctx -> [ defaultArg (CompletionContext.tryString "remote" ctx) "-" + "," + defaultArg (CompletionContext.tryString "mode" ctx) "-" ])
        )
    let env k = if k = "T_REMOTE" then Some "upstream" else None
    Assert.Equal<string list>([ "upstream,fast" ], Complete.candidatesWith env [ "" ] (App.ofCommand c) |> List.map (fun c -> c.Value))
    Assert.Equal<string list>([ "-,fast" ], Complete.candidates [ "" ] (App.ofCommand c) |> List.map (fun c -> c.Value))
    // respond passes the environment on
    let out = Complete.respond (fun k -> if k = "T_COMPLETE" then Some "bash" elif k = "T_REMOTE" then Some "upstream" else None) [ "" ] (App.ofCommand c)
    Assert.Equal(Some "upstream,fast\n", out)

[<Fact>]
let ``the partial word completer still works unchanged`` () =
    let c =
        Command.create "t"
        |> Command.arg (Arg.create "x" |> Arg.positional 1 |> Arg.completerValues (fun w -> [ w + "!" ]))
        |> Command.arg (Arg.create "y" |> Arg.long "y" |> Arg.completer (fun w -> [ { Value = w; Help = Some "h" } ]))
    Assert.Equal<string list>([ "ab!" ], Complete.candidates [ "ab" ] (App.ofCommand c) |> List.map (fun c -> c.Value))
    Assert.Equal<Candidate list>([ { Value = "z"; Help = Some "h" } ], Complete.candidates [ "--y=z" ] (App.ofCommand c))

[<Fact>]
let ``parseLenient keeps what parses and skips what does not`` () =
    let m = Parser.parseLenient (fun _ -> None) (App.ofCommand app).Options app [ "--bogus"; "--jobs"; "abc"; "-v"; "--remote"; "origin"; "checkout"; "--onto" ]
    Assert.True(Matches.flag "verbose" m)
    Assert.Equal(Some "origin", Matches.tryString "remote" m)
    Assert.False(Matches.contains "jobs" m)
    Assert.Equal("checkout", (Matches.subcommand m |> Option.get |> fst))
    // the strict parser rejects the same words
    Assert.True(Result.isError (Command.tryParse [ "--bogus"; "-v" ] app))
    // nothing parses: still a Matches
    Assert.Equal("git", (Parser.parseLenient (fun _ -> None) (App.ofCommand app).Options app [ "-x"; "--" ; "--zzz" ]).CommandName)
