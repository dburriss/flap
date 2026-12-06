module Flap.Tests.PossibleValueTests

open Xunit
open Flap

let private turbo =
    PossibleValue.create "turbo"
    |> PossibleValue.help "Skip safety checks"
    |> PossibleValue.alias "t"

let private safe = PossibleValue.create "safe" |> PossibleValue.help "Run every check"
let private debug = PossibleValue.create "debug" |> PossibleValue.hidden

let private modeArg =
    Arg.create "mode"
    |> Arg.long "mode"
    |> Arg.short 'm'
    |> Arg.env "APP_MODE"
    |> Arg.possibleValue turbo
    |> Arg.possibleValue safe
    |> Arg.possibleValue debug

let private app = Command.create "app" |> Command.arg modeArg

let private parse (a: Arg) argv =
    Command.tryParse argv (Command.create "app" |> Command.arg a)

let private modeOf argv =
    match Command.tryParse argv app with
    | Ok m -> Matches.tryString "mode" m
    | Error e -> failwith (ParseError.render e)

let private helpOf (cmd: Command) argv =
    match Command.tryParse argv cmd with
    | Error(DisplayHelpText t) -> t
    | _ -> failwith "expected help"

let private helpOfApp (app: App) argv =
    match App.tryParse argv app with
    | Error(DisplayHelp _ as e) -> renderHelpFor app e
    | _ -> failwith "expected help"

let private errorOf (cmd: Command) argv =
    match Command.tryParse argv cmd with
    | Error e -> ParseError.render e
    | Ok _ -> failwith "expected an error"

let private lines (s: string) = s.Split('\n') |> List.ofArray

// --- builder ---

[<Fact>]
let ``PossibleValue builder sets name, help, aliases and hidden`` () =
    let pv =
        PossibleValue.create "x"
        |> PossibleValue.help "h"
        |> PossibleValue.alias "a"
        |> PossibleValue.aliases [ "b"; "c" ]
        |> PossibleValue.hidden
    Assert.Equal("x", pv.Name)
    Assert.Equal(Some "h", pv.Help)
    Assert.Equal<string list>([ "a"; "b"; "c" ], pv.Aliases)
    Assert.True pv.Hidden
    let plain = PossibleValue.create "y"
    Assert.Equal(None, plain.Help)
    Assert.False plain.Hidden

[<Fact>]
let ``possibleValues is a shortcut for possibleValue per name`` () =
    let a = Arg.create "x" |> Arg.possibleValues [ "a"; "b" ]
    Assert.Equal<string list>([ "a"; "b" ], a.PossibleValues |> List.map (fun pv -> pv.Name))
    Assert.True(a.PossibleValues |> List.forall (fun pv -> pv.Help.IsNone && not pv.Hidden && pv.Aliases.IsEmpty))

[<Fact>]
let ``possibleValue appends and possibleValuesWith replaces`` () =
    let a = Arg.create "x" |> Arg.possibleValues [ "a" ] |> Arg.possibleValue (PossibleValue.create "b")
    Assert.Equal(2, a.PossibleValues.Length)
    let b = a |> Arg.possibleValuesWith [ PossibleValue.create "z" ]
    Assert.Equal<string list>([ "z" ], b.PossibleValues |> List.map (fun pv -> pv.Name))

// --- parsing: aliases, ignoreCase, canonical storage, hidden ---

[<Fact>]
let ``an alias is accepted and the canonical name is stored`` () =
    Assert.Equal(Some "turbo", modeOf [ "--mode"; "t" ])
    Assert.Equal(Some "turbo", modeOf [ "--mode=t" ])
    Assert.Equal(Some "turbo", modeOf [ "--mode"; "turbo" ])

[<Fact>]
let ``without ignoreCase the case must match`` () =
    match Command.tryParse [ "--mode"; "TURBO" ] app with
    | Error(InvalidValue(_, "TURBO", _, _, _)) -> ()
    | _ -> failwith "expected InvalidValue"

[<Fact>]
let ``ignoreCase accepts names and aliases in any case and stores the declared name`` () =
    let cmd = Command.create "app" |> Command.arg (modeArg |> Arg.ignoreCase)
    let get argv =
        match Command.tryParse argv cmd with
        | Ok m -> Matches.tryString "mode" m
        | Error e -> failwith (ParseError.render e)
    Assert.Equal(Some "turbo", get [ "--mode"; "TURBO" ])
    Assert.Equal(Some "turbo", get [ "--mode"; "T" ])
    Assert.Equal(Some "safe", get [ "--mode"; "SaFe" ])

[<Fact>]
let ``Value.oneOf and Arg.typed see the canonical value`` () =
    let cases = [ "turbo", 1; "safe", 2 ]
    let key =
        Arg.create "mode"
        |> Arg.long "mode"
        |> Arg.possibleValue turbo
        |> Arg.possibleValue safe
        |> Arg.ignoreCase
        |> Arg.typed (Value.oneOf cases)
    let cmd = Command.create "app" |> Command.argKey key
    match Command.tryParse [ "--mode"; "T" ] cmd with
    | Ok m -> Assert.Equal(1, Matches.get key m)
    | Error e -> failwith (ParseError.render e)
    match Command.tryParse [ "--mode"; "SAFE" ] cmd with
    | Ok m -> Assert.Equal(2, Matches.get key m)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``Arg.parser and validate receive the canonical value`` () =
    let seen = System.Collections.Generic.List<string>()
    let a =
        Arg.create "mode"
        |> Arg.long "mode"
        |> Arg.possibleValue turbo
        |> Arg.parser (fun s -> seen.Add("parser:" + s); Ok s)
        |> Arg.validate (fun s -> seen.Add("validate:" + s); Ok())
    Assert.True((parse a [ "--mode"; "t" ]).IsOk)
    Assert.Equal<string list>([ "parser:turbo"; "validate:turbo" ], List.ofSeq seen)

[<Fact>]
let ``append and delimiter store canonical names`` () =
    let a =
        Arg.create "modes"
        |> Arg.long "modes"
        |> Arg.append
        |> Arg.delimiter ','
        |> Arg.possibleValue turbo
        |> Arg.possibleValue safe
    match parse a [ "--modes"; "t,safe"; "--modes"; "t" ] with
    | Ok m -> Assert.Equal<string list>([ "turbo"; "safe"; "turbo" ], Matches.getMany "modes" m)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``a hidden value is accepted when parsing`` () =
    Assert.Equal(Some "debug", modeOf [ "--mode"; "debug" ])

[<Fact>]
let ``a hidden value is left out of the expected-one-of list`` () =
    let msg = errorOf app [ "--mode"; "nope" ]
    Assert.Contains("expected one of: turbo, safe", msg)
    Assert.DoesNotContain("debug", msg)

[<Fact>]
let ``aliases are not listed in the expected-one-of list`` () =
    Assert.DoesNotContain("t,", errorOf app [ "--mode"; "nope" ])
    Assert.DoesNotContain(", t", errorOf app [ "--mode"; "nope" ])

[<Fact>]
let ``env values accept aliases and store the canonical name`` () =
    let env n = if n = "APP_MODE" then Some "t" else None
    match Command.tryParseWith env [] app with
    | Ok m ->
        Assert.Equal(Some "turbo", Matches.tryString "mode" m)
        Assert.Equal(Some EnvVar, Matches.valueSource "mode" m)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``a default given as an alias is stored as the canonical name`` () =
    let a = modeArg |> Arg.defaultValue "t"
    match parse a [] with
    | Ok m -> Assert.Equal(Some "turbo", Matches.tryString "mode" m)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``defaultMissingValue as an alias is stored as the canonical name`` () =
    let a = modeArg |> Arg.numArgs 0 1 |> Arg.defaultMissingValue "t"
    match parse a [ "--mode" ] with
    | Ok m -> Assert.Equal(Some "turbo", Matches.tryString "mode" m)
    | Error e -> failwith (ParseError.render e)

// --- help ---

let private plainApp =
    Command.create "app"
    |> Command.arg (Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "fast"; "slow" ] |> Arg.help "The mode")

[<Fact>]
let ``possible values without descriptions keep the compact form in -h and --help`` () =
    let expected = "      --mode <MODE>  The mode [possible values: fast, slow]"
    Assert.Contains(expected, lines (helpOf plainApp [ "-h" ]))
    Assert.Contains(expected, lines (helpOf plainApp [ "--help" ]))

[<Fact>]
let ``-h with descriptions keeps the compact form and leaves out hidden values`` () =
    let h = helpOf app [ "-h" ]
    Assert.Contains("[possible values: turbo, safe]", h)
    Assert.DoesNotContain("Skip safety checks", h)
    Assert.DoesNotContain("debug", h)

let private describedApp =
    Command.create "app"
    |> Command.arg (
        Arg.create "mode"
        |> Arg.long "mode"
        |> Arg.help "The mode"
        |> Arg.possibleValue (turbo |> PossibleValue.help "Skip safety checks, which is rather risky")
        |> Arg.possibleValue safe
        |> Arg.possibleValue (PossibleValue.create "plain")
        |> Arg.possibleValue debug
    )

[<Fact>]
let ``--help with descriptions lists the possible values in the long layout`` () =
    let expected =
        String.concat
            "\n"
            [ "Usage: app [OPTIONS]"
              ""
              "Options:"
              "      --mode <MODE>"
              "          The mode"
              ""
              "          Possible values:"
              "          - turbo: Skip safety checks, which is rather risky"
              "          - safe: Run every check"
              "          - plain"
              ""
              "  -h, --help"
              "          Print help (see a summary with '-h')"
              "" ]
    Assert.Equal(expected, helpOf describedApp [ "--help" ])

[<Fact>]
let ``--help possible values wrap to helpWidth with a hanging indent`` () =
    let h = helpOfApp (describedApp |> App.ofCommand |> App.helpWidth 40) [ "--help" ]
    let expected =
        [ "          Possible values:"
          "          - turbo: Skip safety checks,"
          "            which is rather risky"
          "          - safe: Run every check"
          "          - plain" ]
    Assert.Equal<string list>(expected, lines h |> List.skipWhile (fun l -> l <> "          Possible values:") |> List.take 5)

[<Fact>]
let ``-h with descriptions and a width keeps the compact form`` () =
    let h = helpOfApp (describedApp |> App.ofCommand |> App.helpWidth 100) [ "-h" ]
    Assert.Contains("[possible values: turbo, safe, plain]", h)
    Assert.DoesNotContain("Possible values:", h)

[<Fact>]
let ``--help notes such as default stay before the possible values list`` () =
    let cmd =
        Command.create "app"
        |> Command.arg (
            Arg.create "mode"
            |> Arg.long "mode"
            |> Arg.defaultValue "safe"
            |> Arg.possibleValue safe
        )
    let h = helpOf cmd [ "--help" ]
    let l = lines h
    let iDefault = l |> List.findIndex (fun x -> x.Contains "[default: safe]")
    let iValues = l |> List.findIndex (fun x -> x.Contains "Possible values:")
    Assert.True(iDefault < iValues)
    Assert.DoesNotContain("[possible values", h)

[<Fact>]
let ``hidePossibleValues, hideDefaultValue and hideEnv leave the notes out of help`` () =
    let a =
        Arg.create "mode"
        |> Arg.long "mode"
        |> Arg.env "APP_MODE"
        |> Arg.defaultValue "safe"
        |> Arg.possibleValue (safe |> PossibleValue.help "Run every check")
    let h (a: Arg) argv = helpOf (Command.create "app" |> Command.arg a) argv
    Assert.Contains("[env: APP_MODE]", h a [ "-h" ])
    Assert.DoesNotContain("[possible values", h (a |> Arg.hidePossibleValues) [ "-h" ])
    Assert.DoesNotContain("Possible values:", h (a |> Arg.hidePossibleValues) [ "--help" ])
    Assert.DoesNotContain("[default", h (a |> Arg.hideDefaultValue) [ "-h" ])
    Assert.Contains("[env: APP_MODE]", h (a |> Arg.hideDefaultValue) [ "-h" ])
    Assert.DoesNotContain("[env", h (a |> Arg.hideEnv) [ "-h" ])
    Assert.Contains("[default: safe]", h (a |> Arg.hideEnv) [ "-h" ])

[<Fact>]
let ``hidePossibleValues still accepts and completes the values`` () =
    let a = Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "fast" ] |> Arg.hidePossibleValues
    Assert.True((parse a [ "--mode"; "fast" ]).IsOk)
    let cmd = Command.create "app" |> Command.arg a
    Assert.Equal<string list>([ "fast" ], Complete.candidates [ "--mode"; "" ] (App.ofCommand cmd) |> List.map (fun c -> c.Value))

// --- did-you-mean ---

[<Fact>]
let ``an invalid value on the command line gets a tip`` () =
    let msg = errorOf app [ "--mode"; "turb" ]
    Assert.Contains("tip: a similar value exists: 'turbo'", msg)
    match Command.tryParse [ "--mode"; "turb" ] app with
    | Error(InvalidValue(_, "turb", _, Some "turbo", _)) -> ()
    | _ -> failwith "expected InvalidValue with a suggestion"

[<Fact>]
let ``the tip comes between the reason and the usage`` () =
    let msg = errorOf app [ "--mode"; "turb" ]
    let iTip = msg.IndexOf "tip:"
    Assert.True(msg.IndexOf "expected one of" < iTip && iTip < msg.IndexOf "Usage:")

[<Fact>]
let ``there is no tip when nothing is similar`` () =
    Assert.DoesNotContain("tip:", errorOf app [ "--mode"; "zzzzzz" ])

[<Fact>]
let ``a hidden value is never suggested`` () =
    Assert.DoesNotContain("tip:", errorOf app [ "--mode"; "debu" ])

[<Fact>]
let ``an alias can be suggested`` () =
    let a =
        Arg.create "mode"
        |> Arg.long "mode"
        |> Arg.possibleValue (PossibleValue.create "production" |> PossibleValue.alias "release")
    let cmd = Command.create "app" |> Command.arg a
    Assert.Contains("tip: a similar value exists: 'release'", errorOf cmd [ "--mode"; "releas" ])

[<Fact>]
let ``ignoreCase suggests the declared spelling`` () =
    let cmd = Command.create "app" |> Command.arg (modeArg |> Arg.ignoreCase)
    Assert.Contains("tip: a similar value exists: 'turbo'", errorOf cmd [ "--mode"; "TURB" ])

[<Fact>]
let ``an invalid env value says where it came from and gets a tip`` () =
    let env n = if n = "APP_MODE" then Some "safee" else None
    match Command.tryParseWith env [] app with
    | Error(InvalidValue(_, "safee", reason, Some "safe", _) as e) ->
        Assert.StartsWith("from environment variable APP_MODE: expected one of", reason)
        Assert.Contains("tip: a similar value exists: 'safe'", ParseError.render e)
    | _ -> failwith "expected InvalidValue with a suggestion"

[<Fact>]
let ``a bad default is caught by Command.check naming the visible values`` () =
    let a = modeArg |> Arg.defaultValue "nope"
    let errs = Command.check (Command.create "app" |> Command.arg a)
    Assert.Single errs |> ignore
    Assert.Contains("default 'nope' for arg 'mode' is not one of: turbo, safe", errs.Head)

// --- Command.check ---

let private check (a: Arg) = Command.check (Command.create "app" |> Command.arg a)

[<Fact>]
let ``check accepts a default or default missing value that is an alias or hidden`` () =
    Assert.Empty(check (modeArg |> Arg.defaultValue "t"))
    Assert.Empty(check (modeArg |> Arg.defaultValue "debug"))
    Assert.Empty(check (modeArg |> Arg.numArgs 0 1 |> Arg.defaultMissingValue "t"))

[<Fact>]
let ``check rejects a default missing value that is not a possible value`` () =
    let errs = check (modeArg |> Arg.numArgs 0 1 |> Arg.defaultMissingValue "nope")
    Assert.Contains(errs, fun e -> e.Contains "default missing value 'nope'")

[<Fact>]
let ``check rejects a default that differs only in case unless ignoreCase`` () =
    Assert.NotEmpty(check (modeArg |> Arg.defaultValue "TURBO"))
    Assert.Empty(check (modeArg |> Arg.ignoreCase |> Arg.defaultValue "TURBO"))

[<Fact>]
let ``check rejects a duplicate possible value name`` () =
    let a = Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "a"; "b"; "a" ]
    let errs = check a
    Assert.Single errs |> ignore
    Assert.Contains("'a' more than once", errs.Head)

[<Fact>]
let ``check rejects an alias that repeats another value or alias`` () =
    let a =
        Arg.create "mode"
        |> Arg.long "mode"
        |> Arg.possibleValue (PossibleValue.create "fast" |> PossibleValue.alias "f")
        |> Arg.possibleValue (PossibleValue.create "full" |> PossibleValue.alias "f" |> PossibleValue.alias "fast")
    let errs = check a
    Assert.Equal(2, errs.Length)
    Assert.Contains(errs, fun e -> e.Contains "'f' more than once")
    Assert.Contains(errs, fun e -> e.Contains "'fast' more than once")

[<Fact>]
let ``check compares case-insensitively with ignoreCase`` () =
    let a = Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "Fast"; "fast" ]
    Assert.Empty(check a)
    let errs = check (a |> Arg.ignoreCase)
    Assert.Single errs |> ignore
    Assert.Contains("ignoring case", errs.Head)

// --- completions ---

let private compCmd =
    Command.create "app"
    |> Command.arg (
        Arg.create "mode"
        |> Arg.long "mode"
        |> Arg.possibleValue (turbo |> PossibleValue.help "Skip it")
        |> Arg.possibleValue (PossibleValue.create "safe")
        |> Arg.possibleValue debug
    )

let private plainCompCmd =
    Command.create "app" |> Command.arg (Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "turbo"; "safe" ])

[<Fact>]
let ``dynamic candidates carry the description and leave out hidden values and aliases`` () =
    let cs = Complete.candidates [ "--mode"; "" ] (App.ofCommand compCmd)
    Assert.Equal<Candidate list>([ { Value = "turbo"; Help = Some "Skip it" }; { Value = "safe"; Help = None } ], cs)

[<Fact>]
let ``dynamic candidates filter by prefix, ignoring case with ignoreCase`` () =
    Assert.Empty(Complete.candidates [ "--mode"; "TU" ] (App.ofCommand compCmd))
    let ic = Command.create "app" |> Command.arg (modeArg |> Arg.ignoreCase)
    Assert.Equal<string list>([ "turbo" ], Complete.candidates [ "--mode"; "TU" ] (App.ofCommand ic) |> List.map (fun c -> c.Value))

[<Fact>]
let ``dynamic candidates also work for --opt=value and positionals`` () =
    Assert.Equal(Some "Skip it", (Complete.candidates [ "--mode=tu" ] (App.ofCommand compCmd)).Head.Help)
    let pos = Command.create "app" |> Command.arg (Arg.create "p" |> Arg.positional 1 |> Arg.possibleValue (turbo |> PossibleValue.help "Skip it"))
    Assert.Equal(Some "Skip it", (Complete.candidates [ "tu" ] (App.ofCommand pos)).Head.Help)

[<Fact>]
let ``rendered protocol has the description column`` () =
    let cs = Complete.candidates [ "--mode"; "" ] (App.ofCommand compCmd)
    Assert.Equal("turbo\tSkip it\nsafe\t\n", Complete.render Nushell cs)
    Assert.Equal("turbo\tSkip it\nsafe\t\n", Complete.render Zsh cs)
    Assert.Equal("turbo\nsafe\n", Complete.render Bash cs)
    Assert.DoesNotContain("debug", Complete.render Fish cs)

let private script shell = Completions.generate shell (App.ofCommand compCmd)

[<Fact>]
let ``zsh shows descriptions with compadd -d`` () =
    let z = script Zsh
    Assert.Contains("vals=('turbo' 'safe'); vdesc=('turbo -- Skip it' 'safe')", z)
    Assert.Contains("compadd -d vdesc", z)
    Assert.DoesNotContain("debug", z)

[<Fact>]
let ``fish puts the description after a tab`` () =
    let f = script Fish
    Assert.Contains("""printf "%s\\t%s\\n" "turbo" "Skip it" "safe" ""  """.Trim(), f)
    Assert.DoesNotContain("debug", f)

[<Fact>]
let ``powershell uses the description as the tooltip`` () =
    let p = script PowerShell
    Assert.Contains("$vals = @('turbo', 'safe'); $vdesc = @('Skip it', '')", p)
    Assert.Contains("'ParameterValue', $d)", p)
    Assert.DoesNotContain("debug", p)

[<Fact>]
let ``nushell completer returns value and description records`` () =
    let n = script Nushell
    Assert.Contains("{ value: \"turbo\", description: \"Skip it\" } { value: \"safe\" }", n)
    Assert.DoesNotContain("debug", n)

[<Fact>]
let ``bash completes the names only`` () =
    let b = script Bash
    Assert.Contains("vals=('turbo' 'safe')", b)
    Assert.DoesNotContain("Skip it", b)
    Assert.DoesNotContain("debug", b)

[<Fact>]
let ``descriptions are collapsed to one line`` () =
    let cmd =
        Command.create "app"
        |> Command.arg (Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValue (PossibleValue.create "a" |> PossibleValue.help "one\ntwo"))
    Assert.Contains("'a -- one two'", Completions.generate Zsh (App.ofCommand cmd))
    Assert.Contains("\"a\" \"one two\"", Completions.generate Fish (App.ofCommand cmd))
    Assert.Equal("a\tone two\n", Complete.render Zsh (Complete.candidates [ "--mode"; "" ] (App.ofCommand cmd)))

[<Fact>]
let ``scripts without descriptions are unchanged`` () =
    let z = Completions.generate Zsh (App.ofCommand plainCompCmd)
    Assert.DoesNotContain("vdesc", z)
    Assert.Contains("vals=('turbo' 'safe')", z)
    Assert.DoesNotContain("vdesc", Completions.generate PowerShell (App.ofCommand plainCompCmd))
    Assert.Contains("""printf "%s\\n" "turbo" "safe" """.Trim(), Completions.generate Fish (App.ofCommand plainCompCmd))
    Assert.Contains("[ \"turbo\" \"safe\" ]", Completions.generate Nushell (App.ofCommand plainCompCmd))

[<Fact>]
let ``a value-less hidden-only arg gets no completion spec`` () =
    let cmd =
        Command.create "app"
        |> Command.arg (Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValue debug)
    Assert.Empty(Complete.candidates [ "--mode"; "" ] (App.ofCommand cmd))
    Assert.DoesNotContain("nu-complete", Completions.generate Nushell (App.ofCommand cmd))
