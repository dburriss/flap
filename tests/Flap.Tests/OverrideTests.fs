module Flap.Tests.OverrideTests

open Xunit
open Flap

let colour = Arg.create "color" |> Arg.long "color" |> Arg.short 'c' |> Arg.flag |> Arg.negatable |> Arg.help "Use colour"

let base' = Command.create "app" |> Command.version "1"

let withArgs (xs: Arg list) = base' |> Command.args xs

let parseEnv (env: (string * string) list) argv cmd =
    Command.tryParseWith (fun k -> List.tryFind (fun (n, _) -> n = k) env |> Option.map snd) argv cmd

let parse argv cmd = Command.tryParse argv cmd

let ok r =
    match r with
    | Ok m -> m
    | Error e -> failwithf "unexpected error: %s" (ParseError.render e)

let helpOf cmd =
    match Command.tryParse [ "--help" ] cmd with
    | Error(DisplayHelpText t) -> t
    | _ -> failwith "expected help"

let hasProblem (frag: string) (problems: string list) =
    problems |> List.exists (fun p -> p.Contains frag)

// ---- P1 negatable ----

[<Fact>]
let ``negatable: --no-x sets false and --x sets true`` () =
    let cmd = withArgs [ colour ]
    let m = parse [ "--no-color" ] cmd |> ok
    Assert.False(Matches.flag "color" m)
    Assert.Equal(Some CommandLine, Matches.valueSource "color" m)
    Assert.True(parse [ "--color" ] cmd |> ok |> Matches.flag "color")
    Assert.False(parse [] cmd |> ok |> Matches.flag "color")

[<Fact>]
let ``negatable: last one wins in both orders`` () =
    let cmd = withArgs [ colour ]
    Assert.False(parse [ "--color"; "--no-color" ] cmd |> ok |> Matches.flag "color")
    Assert.True(parse [ "--no-color"; "--color" ] cmd |> ok |> Matches.flag "color")
    Assert.True(parse [ "-c"; "--no-color"; "-c" ] cmd |> ok |> Matches.flag "color")

[<Fact>]
let ``negatable: --no-x takes no value`` () =
    match parse [ "--no-color=yes" ] (withArgs [ colour ]) with
    | Error(TooManyValues("--no-color", "yes", _)) -> ()
    | _ -> failwith "expected TooManyValues"

[<Fact>]
let ``negatable: aliases get a no- form`` () =
    let cmd = withArgs [ colour |> Arg.alias "colour" ]
    Assert.False(parse [ "--no-colour" ] cmd |> ok |> Matches.flag "color")

[<Fact>]
let ``non-negatable flag has no --no- form`` () =
    let cmd = withArgs [ Arg.create "color" |> Arg.long "color" |> Arg.flag ]
    match parse [ "--no-color" ] cmd with
    | Error(UnknownArgument("--no-color", _, _, _)) -> ()
    | _ -> failwith "expected UnknownArgument"

[<Fact>]
let ``negatable: did-you-mean suggests --no-x`` () =
    match parse [ "--no-colr" ] (withArgs [ colour ]) with
    | Error(UnknownArgument("--no-colr", Some "--no-color", _, _)) -> ()
    | _ -> failwith "expected a --no-color suggestion"

[<Fact>]
let ``negatable: env var applies only when the command line is silent`` () =
    let cmd = withArgs [ colour |> Arg.env "APP_COLOR" ]
    let on = [ "APP_COLOR", "true" ]
    let off = [ "APP_COLOR", "0" ]
    Assert.True(parseEnv on [] cmd |> ok |> Matches.flag "color")
    Assert.Equal(Some EnvVar, parseEnv on [] cmd |> ok |> Matches.valueSource "color")
    Assert.False(parseEnv off [] cmd |> ok |> Matches.flag "color")
    // the command line beats the environment in both directions
    let m = parseEnv on [ "--no-color" ] cmd |> ok
    Assert.False(Matches.flag "color" m)
    Assert.Equal(Some CommandLine, Matches.valueSource "color" m)
    Assert.True(parseEnv off [ "--color" ] cmd |> ok |> Matches.flag "color")

[<Fact>]
let ``negatable: a negated flag counts as not given for conflicts, requires and groups`` () =
    let json = Arg.create "json" |> Arg.long "json" |> Arg.flag
    // conflicts: `--no-color --json` is fine, `--color --json` is not
    let c1 = withArgs [ colour |> Arg.conflictsWith "json"; json ]
    parse [ "--no-color"; "--json" ] c1 |> ok |> ignore
    match parse [ "--color"; "--json" ] c1 with
    | Error(ArgumentConflict _) -> ()
    | _ -> failwith "expected conflict"
    // requires, as source and as target
    let c2 = withArgs [ colour |> Arg.requires "json"; json ]
    parse [ "--no-color" ] c2 |> ok |> ignore
    match parse [ "--color" ] c2 with
    | Error(MissingRequiredBy _) -> ()
    | _ -> failwith "expected MissingRequiredBy"
    let c3 = withArgs [ json |> Arg.requires "color"; colour ]
    match parse [ "--json"; "--no-color" ] c3 with
    | Error(MissingRequiredBy _) -> ()
    | _ -> failwith "expected MissingRequiredBy when the target is negated"
    parse [ "--json"; "--color" ] c3 |> ok |> ignore
    // groups: only one member may be present, and a negated one is not present
    let other = Arg.create "plain" |> Arg.long "plain" |> Arg.flag
    let c4 = withArgs [ colour |> Arg.group "style"; other |> Arg.group "style" ]
    parse [ "--no-color"; "--plain" ] c4 |> ok |> ignore
    match parse [ "--color"; "--plain" ] c4 with
    | Error(GroupConflict _) -> ()
    | _ -> failwith "expected GroupConflict"

[<Fact>]
let ``negatable: a negated flag still satisfies required, but not requiredUnless`` () =
    let req = withArgs [ colour |> Arg.required ]
    parse [ "--no-color" ] req |> ok |> ignore
    match parse [] req with
    | Error(MissingRequired _) -> ()
    | _ -> failwith "expected MissingRequired"
    let other = Arg.create "file" |> Arg.long "file" |> Arg.requiredUnless "color"
    let c = withArgs [ colour; other ]
    match parse [ "--no-color" ] c with
    | Error(MissingRequired _) -> ()
    | _ -> failwith "a negated flag must not satisfy requiredUnless"
    parse [ "--color" ] c |> ok |> ignore

[<Fact>]
let ``negatable: help shows --[no-]x`` () =
    let h = helpOf (withArgs [ colour |> Arg.alias "colour" ])
    Assert.Contains("-c, --[no-]color, --[no-]colour", h)

[<Fact>]
let ``negatable: hidden arg hides its negation in completions`` () =
    let cmd = withArgs [ colour |> Arg.hidden ]
    for sh in [ Bash; Zsh; Fish; PowerShell; Nushell ] do
        Assert.DoesNotContain("no-color", Completions.generate sh (App.ofCommand cmd))

[<Fact>]
let ``negatable: every shell completes --no-x`` () =
    let cmd = withArgs [ colour ]
    for sh in [ Bash; Zsh; Fish; PowerShell; Nushell ] do
        let script = Completions.generate sh (App.ofCommand cmd)
        Assert.True(script.Contains "no-color", sprintf "%A lacks no-color" sh)
    let cs = Complete.candidates [ "--no-" ] (App.ofCommand cmd) |> List.map (fun c -> c.Value)
    Assert.Equal<string list>([ "--no-color" ], cs)

[<Fact>]
let ``negatable: check rejects bad definitions`` () =
    let bad (a: Arg) = Command.check (withArgs [ a ]) |> hasProblem "negatable"
    Assert.True(bad (Arg.create "n" |> Arg.long "n" |> Arg.negatable)) // option, not a flag
    Assert.True(bad (Arg.create "n" |> Arg.short 'n' |> Arg.flag |> Arg.negatable)) // no long name
    Assert.True(bad (Arg.create "n" |> Arg.long "n" |> Arg.count |> Arg.negatable))
    Assert.True(bad (Arg.create "n" |> Arg.positional 1 |> Arg.negatable))
    Assert.False(bad colour)

[<Fact>]
let ``negatable: check rejects a clash with an existing --no-x arg`` () =
    let clash = Arg.create "nocolor" |> Arg.long "no-color" |> Arg.flag
    Assert.True(Command.check (withArgs [ colour; clash ]) |> hasProblem "'--no-color' is already used")
    // an alias clashes too, and so does a global seen from a subcommand
    let viaAlias =
        Command.check (withArgs [ colour |> Arg.alias "colour"; Arg.create "x" |> Arg.long "no-colour" |> Arg.flag ])
    Assert.NotEmpty viaAlias
    let g = base' |> Command.arg (colour |> Arg.global') |> Command.subcommand (Command.create "sub" |> Command.arg clash)
    Assert.True(Command.check g |> hasProblem "negated form of global")
    // and a parse reports it as a definition error
    match parse [] (withArgs [ colour; clash ]) with
    | Error(DefinitionError _) -> ()
    | _ -> failwith "expected DefinitionError"

// ---- P2 overridesWith ----

let fmt = Arg.create "format" |> Arg.long "format" |> Arg.possibleValues [ "text"; "json" ] |> Arg.defaultValue "text"
let jsonFlag = Arg.create "json" |> Arg.long "json" |> Arg.flag
let yamlFlag = Arg.create "yaml" |> Arg.long "yaml" |> Arg.flag

[<Fact>]
let ``overridesWith: the later one wins in either order`` () =
    let cmd = withArgs [ jsonFlag |> Arg.overridesWith "yaml"; yamlFlag |> Arg.conflictsWith "json" ]
    let m1 = parse [ "--yaml"; "--json" ] cmd |> ok
    Assert.True(Matches.flag "json" m1)
    Assert.False(Matches.contains "yaml" m1)
    // declared on json only, but the order still decides: yaml given last removes json
    let m2 = parse [ "--json"; "--yaml" ] cmd |> ok
    Assert.True(Matches.flag "yaml" m2)
    Assert.False(Matches.contains "json" m2)

[<Fact>]
let ``overridesWith: without it the same arguments conflict`` () =
    let cmd = withArgs [ jsonFlag |> Arg.conflictsWith "yaml"; yamlFlag ]
    match parse [ "--yaml"; "--json" ] cmd with
    | Error(ArgumentConflict _) -> ()
    | _ -> failwith "expected conflict"

[<Fact>]
let ``overridesWith: an overridden option falls back to its default, not its env var`` () =
    let fmtEnv = fmt |> Arg.env "APP_FORMAT"
    let cmd = withArgs [ fmtEnv; jsonFlag |> Arg.overridesWith "format" ]
    let m = parseEnv [ "APP_FORMAT", "json" ] [ "--format"; "json"; "--json" ] cmd |> ok
    Assert.Equal(Some DefaultValue, Matches.valueSource "format" m)
    Assert.Equal("text", Matches.getString "format" m)
    Assert.True(Matches.flag "json" m)
    // env still applies when nothing overrides it
    let m2 = parseEnv [ "APP_FORMAT", "json" ] [] cmd |> ok
    Assert.Equal(Some EnvVar, Matches.valueSource "format" m2)

[<Fact>]
let ``overridesWith: accepts a group id and removes every member`` () =
    let cmd =
        withArgs
            [ jsonFlag |> Arg.group "fmt"
              yamlFlag |> Arg.group "fmt"
              Arg.create "other" |> Arg.long "other" |> Arg.flag |> Arg.overridesWith "fmt" ]
    let m = parse [ "--json"; "--yaml"; "--other" ] cmd |> ok
    Assert.False(Matches.contains "json" m)
    Assert.False(Matches.contains "yaml" m)
    Assert.True(Matches.flag "other" m)
    // the group still rejects two members given without the override
    match parse [ "--json"; "--yaml" ] cmd with
    | Error(GroupConflict _) -> ()
    | _ -> failwith "expected GroupConflict"
    // and the later group member removes the earlier overrider
    let m2 = parse [ "--other"; "--yaml" ] cmd |> ok
    Assert.False(Matches.contains "other" m2)
    Assert.True(Matches.flag "yaml" m2)

[<Fact>]
let ``overridesWith itself keeps only the last occurrence of an append option`` () =
    let tag = Arg.create "tag" |> Arg.long "tag" |> Arg.append
    let normal = parse [ "--tag"; "a"; "--tag"; "b" ] (withArgs [ tag ]) |> ok
    Assert.Equal<string list>([ "a"; "b" ], Matches.getMany "tag" normal)
    let last = parse [ "--tag"; "a"; "--tag"; "b" ] (withArgs [ tag |> Arg.overridesWith "tag" ]) |> ok
    Assert.Equal<string list>([ "b" ], Matches.getMany "tag" last)

[<Fact>]
let ``a repeated plain option already keeps the last value`` () =
    let m = parse [ "--format"; "json"; "--format"; "text" ] (withArgs [ fmt ]) |> ok
    Assert.Equal("text", Matches.getString "format" m)

[<Fact>]
let ``overridesWith: check rejects unknown ids and positionals`` () =
    Assert.True(Command.check (withArgs [ jsonFlag |> Arg.overridesWith "nope" ]) |> hasProblem "unknown arg 'nope'")
    let pos = Arg.create "p" |> Arg.positional 1 |> Arg.overridesWith "p"
    Assert.True(Command.check (withArgs [ pos ]) |> hasProblem "cannot use overridesWith")

// ---- P3 defaultMissingValue ----

let colourOpt =
    Arg.create "color" |> Arg.long "color" |> Arg.possibleValues [ "always"; "auto"; "never" ]
    |> Arg.defaultValue "auto" |> Arg.defaultMissingValue "always"

let file = Arg.create "file" |> Arg.positional 1

[<Fact>]
let ``defaultMissingValue: bare, equals and absent`` () =
    let cmd = withArgs [ colourOpt ]
    let bare = parse [ "--color" ] cmd |> ok
    Assert.Equal("always", Matches.getString "color" bare)
    Assert.Equal(Some CommandLine, Matches.valueSource "color" bare)
    Assert.Equal("never", parse [ "--color=never" ] cmd |> ok |> Matches.getString "color")
    Assert.Equal("never", parse [ "--color"; "never" ] cmd |> ok |> Matches.getString "color")
    let absent = parse [] cmd |> ok
    Assert.Equal("auto", Matches.getString "color" absent)
    Assert.Equal(Some DefaultValue, Matches.valueSource "color" absent)

[<Fact>]
let ``defaultMissingValue: a following flag is not taken, short form works`` () =
    let cmd = withArgs [ colourOpt |> Arg.short 'c'; jsonFlag ]
    let m = parse [ "--color"; "--json" ] cmd |> ok
    Assert.Equal("always", Matches.getString "color" m)
    Assert.True(Matches.flag "json" m)
    Assert.Equal("always", parse [ "-c" ] cmd |> ok |> Matches.getString "color")
    Assert.Equal("never", parse [ "-c=never" ] cmd |> ok |> Matches.getString "color")

[<Fact>]
let ``defaultMissingValue: without requireEquals the next word is the value`` () =
    let cmd = withArgs [ colourOpt; file ]
    match parse [ "--color"; "notes.txt" ] cmd with
    | Error(InvalidValue("--color", "notes.txt", _, _, _)) -> ()
    | _ -> failwith "the greedy next word should be checked as the value"

[<Fact>]
let ``defaultMissingValue: env applies only when absent`` () =
    let cmd = withArgs [ colourOpt |> Arg.env "APP_COLOR" ]
    let env = [ "APP_COLOR", "never" ]
    Assert.Equal("never", parseEnv env [] cmd |> ok |> Matches.getString "color")
    Assert.Equal("always", parseEnv env [ "--color" ] cmd |> ok |> Matches.getString "color")

[<Fact>]
let ``defaultMissingValue: the missing value is checked like a default`` () =
    let bad = colourOpt |> Arg.defaultMissingValue "sometimes"
    Assert.True(Command.check (withArgs [ bad ]) |> hasProblem "default missing value 'sometimes'")
    // the parser path (not via check) also rejects it
    let r = Parser.parseCommand (fun _ -> None) App.defaultOptions "app" (withArgs [ bad ]) [] [ "--color" ]
    match r with
    | Error(InvalidValue(_, "sometimes", reason, _, _)) -> Assert.Contains("default missing value", reason)
    | _ -> failwith "expected InvalidValue"
    // a parser and a validator are applied too
    let typed = Arg.create "n" |> Arg.long "n" |> Arg.parser Value.int |> Arg.defaultMissingValue "x"
    Assert.True(Command.check (withArgs [ typed ]) |> hasProblem "default missing value 'x'")
    let validated =
        Arg.create "n" |> Arg.long "n"
        |> Arg.validate (fun v -> if v = "x" then Error "no x" else Ok())
        |> Arg.defaultMissingValue "x"
    Assert.True(Command.check (withArgs [ validated ]) |> hasProblem "no x")

[<Fact>]
let ``defaultMissingValue: check rejects flags, positionals and required values`` () =
    let probs (a: Arg) = Command.check (withArgs [ a ]) |> List.filter (fun p -> p.Contains "default missing")
    Assert.NotEmpty(probs (Arg.create "f" |> Arg.long "f" |> Arg.flag |> Arg.defaultMissingValue "x"))
    Assert.NotEmpty(probs (Arg.create "p" |> Arg.positional 1 |> Arg.defaultMissingValue "x"))
    Assert.NotEmpty(probs (Arg.create "o" |> Arg.long "o" |> Arg.defaultMissingValue "x" |> Arg.numArgs 1 1))
    Assert.NotEmpty(probs (Arg.create "o" |> Arg.long "o" |> Arg.defaultMissingValue "x" |> Arg.numArgs 0 3))
    Assert.Empty(probs (Arg.create "o" |> Arg.long "o" |> Arg.defaultMissingValue "x"))

[<Fact>]
let ``defaultMissingValue: delimiter splits the value`` () =
    let a = Arg.create "l" |> Arg.long "l" |> Arg.delimiter ',' |> Arg.append |> Arg.defaultMissingValue "a,b"
    Assert.Equal<string list>([ "a"; "b" ], parse [ "--l" ] (withArgs [ a ]) |> ok |> Matches.getMany "l")

[<Fact>]
let ``defaultMissingValue: help shows the optional value`` () =
    let h = helpOf (withArgs [ colourOpt ])
    Assert.Contains("--color [<COLOR>]", h)
    Assert.Contains("[default missing: always]", h)

// ---- P4 requireEquals ----

let reqEq = colourOpt |> Arg.short 'c' |> Arg.requireEquals

[<Fact>]
let ``requireEquals: --opt=val and -o=val work, bare uses the missing value`` () =
    let cmd = withArgs [ reqEq; file ]
    Assert.Equal("never", parse [ "--color=never" ] cmd |> ok |> Matches.getString "color")
    Assert.Equal("never", parse [ "-c=never" ] cmd |> ok |> Matches.getString "color")
    Assert.Equal("always", parse [ "--color" ] cmd |> ok |> Matches.getString "color")
    // the positional that followed is no longer swallowed
    let m = parse [ "--color"; "notes.txt" ] cmd |> ok
    Assert.Equal("always", Matches.getString "color" m)
    Assert.Equal("notes.txt", Matches.getString "file" m)

[<Fact>]
let ``requireEquals: a separate value is an error with a tip`` () =
    let plain = Arg.create "out" |> Arg.long "out" |> Arg.short 'o' |> Arg.requireEquals
    let cmd = withArgs [ plain ]
    match parse [ "--out"; "x.txt" ] cmd with
    | Error(RequiresEquals("--out", "--out=x.txt", _) as e) ->
        let text = ParseError.render e
        Assert.Contains("equal sign is needed", text)
        Assert.Contains("tip: use '--out=x.txt'", text)
        Assert.Equal(2, ParseError.exitCode e)
    | _ -> failwith "expected RequiresEquals"
    match parse [ "--out" ] cmd with
    | Error(RequiresEquals(_, "--out=<VALUE>", _)) -> ()
    | _ -> failwith "expected RequiresEquals with a placeholder"
    match parse [ "-o"; "x" ] cmd with
    | Error(RequiresEquals("-o", "-o=x", _)) -> ()
    | _ -> failwith "expected RequiresEquals for the short form"
    match parse [ "-ox" ] cmd with
    | Error(RequiresEquals("-o", "-o=x", _)) -> ()
    | _ -> failwith "expected RequiresEquals for the attached short value"

[<Fact>]
let ``requireEquals: env and default still apply`` () =
    let plain = Arg.create "out" |> Arg.long "out" |> Arg.env "APP_OUT" |> Arg.defaultValue "d" |> Arg.requireEquals
    let cmd = withArgs [ plain ]
    Assert.Equal("d", parse [] cmd |> ok |> Matches.getString "out")
    Assert.Equal("e", parseEnv [ "APP_OUT", "e" ] [] cmd |> ok |> Matches.getString "out")

[<Fact>]
let ``requireEquals: check rejects flags and positionals`` () =
    Assert.NotEmpty(Command.check (withArgs [ Arg.create "f" |> Arg.long "f" |> Arg.flag |> Arg.requireEquals ]))
    Assert.NotEmpty(Command.check (withArgs [ Arg.create "p" |> Arg.positional 1 |> Arg.requireEquals ]))
    Assert.Empty(Command.check (withArgs [ reqEq ]))

[<Fact>]
let ``requireEquals: help and completions`` () =
    let h = helpOf (withArgs [ reqEq ])
    Assert.Contains("-c, --color[=<COLOR>]", h)
    let plain = Arg.create "out" |> Arg.long "out" |> Arg.requireEquals
    Assert.Contains("--out=<OUT>", helpOf (withArgs [ plain ]))
    // `--color` does not swallow the next word, so a following word completes as a positional
    let cmd = withArgs [ reqEq; file |> Arg.possibleValues [ "alpha" ] ]
    let words = Complete.candidates [ "--color"; "" ] (App.ofCommand cmd) |> List.map (fun c -> c.Value)
    Assert.Equal<string list>([ "alpha" ], words)
    // the value after `=` still completes
    let after = Complete.candidates [ "--color=n" ] (App.ofCommand cmd) |> List.map (fun c -> c.Value)
    Assert.Equal<string list>([ "never" ], after)
