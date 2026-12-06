module Flap.Tests.HelpTests

open Xunit
open Flap

let private helpOf argv cmd =
    match App.tryParse argv cmd with
    | Error(DisplayHelp _ as e) -> renderHelpFor cmd e
    | _ -> failwith "expected help"

let private usageLine (t: string) =
    t.Split('\n') |> Array.find (fun l -> l.StartsWith "Usage:")

let private errorOf argv cmd =
    match Command.tryParse argv cmd with
    | Error e -> ParseError.render e
    | Ok _ -> failwith "expected an error"

// --- H2: required options in the usage line ---

let private name' = Arg.create "name" |> Arg.short 'n' |> Arg.long "name" |> Arg.required |> Arg.help "Who"
let private input = Arg.create "input" |> Arg.positional 1 |> Arg.required
let private verbose = Arg.create "verbose" |> Arg.long "verbose" |> Arg.flag

let private req = Command.create "app" |> Command.arg name' |> Command.arg verbose |> Command.arg input

[<Fact>]
let ``usage lists required options before OPTIONS`` () =
    Assert.Equal("Usage: app --name <NAME> [OPTIONS] <INPUT>", usageLine (helpOf [ "-h" ] (App.ofCommand req)))
    Assert.Equal("Usage: app --name <NAME> [OPTIONS] <INPUT>", usageLine (helpOf [ "--help" ] (App.ofCommand req)))

[<Fact>]
let ``usage forms of required options`` () =
    let shortOnly = Arg.create "n" |> Arg.short 'n' |> Arg.required |> Arg.valueName "N"
    let eq = Arg.create "eq" |> Arg.long "eq" |> Arg.required |> Arg.requireEquals
    let many = Arg.create "many" |> Arg.long "many" |> Arg.required |> Arg.append
    let flag = Arg.create "force" |> Arg.long "force" |> Arg.flag |> Arg.required
    let c = Command.create "app" |> Command.args [ shortOnly; eq; many; flag ]
    Assert.Equal("Usage: app -n <N> --eq=<EQ> --many <MANY>... --force [OPTIONS]", usageLine (helpOf [ "-h" ] (App.ofCommand c)))

[<Fact>]
let ``usage drops OPTIONS when nothing optional is left`` () =
    // no built-in help flag and no other optional option
    let c = Command.create "app" |> Command.disableHelpFlag |> Command.arg name' |> Command.arg (Arg.create "x" |> Arg.positional 1)
    match Command.tryParse [ "--bogus" ] c with
    | Error(UnknownArgument(_, _, _, u)) -> Assert.Equal("Usage: app --name <NAME> [<X>]", usageText u)
    | _ -> failwith "expected UnknownArgument"

[<Fact>]
let ``hidden optional options do not keep OPTIONS but the help flag does`` () =
    let c = Command.create "app" |> Command.arg name' |> Command.arg (verbose |> Arg.hidden)
    Assert.Equal("Usage: app --name <NAME> [OPTIONS]", usageLine (helpOf [ "-h" ] (App.ofCommand c)))
    let noHelp = c |> Command.disableHelpFlag
    match Command.tryParse [ "--bogus" ] noHelp with
    | Error(UnknownArgument(_, _, _, u)) -> Assert.Equal("Usage: app --name <NAME>", usageText u)
    | _ -> failwith "expected UnknownArgument"

[<Fact>]
let ``required unless is not spelled out`` () =
    let other = Arg.create "other" |> Arg.long "other"
    let a = Arg.create "cfg" |> Arg.long "cfg" |> Arg.required |> Arg.requiredUnless "other"
    let c = Command.create "app" |> Command.args [ a; other ]
    Assert.Equal("Usage: app [OPTIONS]", usageLine (helpOf [ "-h" ] (App.ofCommand c)))

[<Fact>]
let ``required group of options is shown as alternatives`` () =
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "a" |> Arg.long "a" |> Arg.flag)
        |> Command.arg (Arg.create "b" |> Arg.long "b" |> Arg.valueName "B")
        |> Command.group "mode" [ "a"; "b" ] true false
    Assert.Equal("Usage: app <--a|--b <B>> [OPTIONS]", usageLine (helpOf [ "-h" ] (App.ofCommand c)))
    let multi = { c with Groups = [ { c.Groups.Head with Multiple = true } ] }
    Assert.Equal("Usage: app <--a|--b <B>>... [OPTIONS]", usageLine (helpOf [ "-h" ] (App.ofCommand multi)))

[<Fact>]
let ``optional group and group with positional members are not spelled out`` () =
    let a = Arg.create "a" |> Arg.long "a" |> Arg.flag
    let p = Arg.create "p" |> Arg.positional 1
    let optional = Command.create "app" |> Command.arg a |> Command.group "g" [ "a" ] false false
    Assert.Equal("Usage: app [OPTIONS]", usageLine (helpOf [ "-h" ] (App.ofCommand optional)))
    let mixed = Command.create "app" |> Command.args [ a; p ] |> Command.group "g" [ "a"; "p" ] true false
    Assert.Equal("Usage: app [OPTIONS] [<P>]", usageLine (helpOf [ "-h" ] (App.ofCommand mixed)))

[<Fact>]
let ``MissingRequired error shows the required options in its usage`` () =
    let t = errorOf [] (Command.create "app" |> Command.arg name' |> Command.arg input)
    Assert.Contains("Usage: app --name <NAME> [OPTIONS] <INPUT>", t)
    Assert.Contains("--name", t)

let private withGlobal =
    Command.create "app"
    |> Command.arg (Arg.create "token" |> Arg.long "token" |> Arg.required |> Arg.global')
    |> Command.subcommand (
        Command.create "remote"
        |> Command.subcommand (Command.create "add" |> Command.arg (Arg.create "url" |> Arg.positional 1 |> Arg.required))
    )

[<Fact>]
let ``required global options appear in the usage of every subcommand`` () =
    Assert.Equal("Usage: app --token <TOKEN> [OPTIONS] [COMMAND]", usageLine (helpOf [ "-h" ] (App.ofCommand withGlobal)))
    Assert.Equal("Usage: app remote --token <TOKEN> [OPTIONS] [COMMAND]", usageLine (helpOf [ "remote"; "--token"; "t"; "-h" ] (App.ofCommand withGlobal)))
    Assert.Equal("Usage: app remote add --token <TOKEN> [OPTIONS] <URL>", usageLine (helpOf [ "remote"; "add"; "--token"; "t"; "--help" ] (App.ofCommand withGlobal)))
    Assert.Equal("Usage: app remote add --token <TOKEN> [OPTIONS] <URL>", usageLine (helpOf [ "help"; "remote"; "add" ] (App.ofCommand withGlobal)))
    Assert.Contains("Usage: app remote add --token <TOKEN> [OPTIONS] <URL>", errorOf [ "remote"; "add"; "--token"; "t" ] withGlobal)

[<Fact>]
let ``usage with required options wraps to the width and colours`` () =
    let t = helpOf [ "-h" ] (req |> App.ofCommand |> App.helpWidth 30)
    Assert.All(t.Split('\n'), fun l -> Assert.True(Flap.Console.Width.display l <= 30, l))
    let col = helpOf [ "-h" ] (req |> App.ofCommand |> App.colour ColourChoice.Always)
    Assert.Contains("\u001b[", col)
    Assert.Equal("Usage: app --name <NAME> [OPTIONS] <INPUT>", usageLine (Flap.Console.Width.stripAnsi col))

// --- H3: per-arg long help ---

let private plain (t: string) = Flap.Console.Width.stripAnsi t

let private lh =
    Command.create "app"
    |> Command.arg (
        Arg.create "name" |> Arg.long "name" |> Arg.help "The name"
        |> Arg.longHelp "The name of the thing.\n\nSecond paragraph with more detail."
        |> Arg.defaultValue "x"
    )
    |> Command.arg (Arg.create "plain" |> Arg.long "plain" |> Arg.help "Plain opt")
    |> Command.arg (Arg.create "file" |> Arg.positional 1 |> Arg.help "A file" |> Arg.longHelp "A file to read.")

[<Fact>]
let ``short help shows help and long help shows longHelp in the long layout`` () =
    let s = helpOf [ "-h" ] (App.ofCommand lh)
    Assert.Contains("The name [default: x]", s)
    Assert.DoesNotContain("Second paragraph", s)
    Assert.DoesNotContain("The name of the thing", s)
    let l = helpOf [ "--help" ] (App.ofCommand lh)
    let expected =
        String.concat "\n"
            [ "Usage: app [OPTIONS] [<FILE>]"
              ""
              "Arguments:"
              "  <FILE>"
              "          A file to read."
              ""
              "Options:"
              "      --name <NAME>"
              "          The name of the thing."
              ""
              "          Second paragraph with more detail."
              ""
              "          [default: x]"
              ""
              "      --plain <PLAIN>"
              "          Plain opt"
              ""
              "  -h, --help"
              "          Print help (see a summary with '-h')"
              "" ]
    Assert.Equal(expected, l)

[<Fact>]
let ``the long layout applies only when some arg has long help`` () =
    let c = Command.create "app" |> Command.arg (Arg.create "plain" |> Arg.long "plain" |> Arg.help "Plain opt")
    Assert.Contains("      --plain <PLAIN>  Plain opt", helpOf [ "--help" ] (App.ofCommand c))

[<Fact>]
let ``long help falls back to help and help falls back to the first paragraph of long help`` () =
    let only = Arg.create "only" |> Arg.long "only" |> Arg.longHelp "First line.\n\nMore."
    let c = Command.create "app" |> Command.arg only
    Assert.Contains("      --only <ONLY>  First line.", helpOf [ "-h" ] (App.ofCommand c))
    Assert.DoesNotContain("More.", helpOf [ "-h" ] (App.ofCommand c))
    let l = helpOf [ "--help" ] (App.ofCommand c)
    Assert.Contains("          First line.\n\n          More.", l)
    // help only: --help shows it too (in the long layout, because another arg has long help)
    let both = c |> Command.arg (Arg.create "p" |> Arg.long "p" |> Arg.help "Just help")
    Assert.Contains("--p <P>\n          Just help", helpOf [ "--help" ] (App.ofCommand both))

[<Fact>]
let ``long help wraps to the width and the layout keeps blank lines`` () =
    let c =
        lh |> App.ofCommand |> App.helpWidth 40
    let l = helpOf [ "--help" ] c
    Assert.All(l.Split('\n'), fun x -> Assert.True(Flap.Console.Width.display x <= 40, x))
    Assert.Contains("          The name of the thing.\n\n          Second paragraph with more\n          detail.", l)
    // -h with a width still uses the short layout
    Assert.Contains("--name <NAME>", helpOf [ "-h" ] c)

[<Fact>]
let ``long layout with colour has the same text`` () =
    let col = helpOf [ "--help" ] (lh |> App.ofCommand |> App.colour ColourChoice.Always)
    Assert.Contains("\u001b[", col)
    Assert.Equal(helpOf [ "--help" ] (App.ofCommand lh), plain col)

let private subWithLong =
    Command.create "app"
    |> Command.subcommand (
        Command.create "build"
        |> Command.arg (Arg.create "out" |> Arg.long "out" |> Arg.help "Output" |> Arg.longHelp "Where the output goes.")
        |> Command.subcommand (Command.create "inner" |> Command.arg (Arg.create "x" |> Arg.long "x" |> Arg.help "X" |> Arg.longHelp "Long X."))
    )

[<Fact>]
let ``subcommand help uses the long layout for help sub and sub --help`` () =
    for argv in [ [ "help"; "build" ]; [ "build"; "--help" ] ] do
        Assert.Contains("      --out <OUT>\n          Where the output goes.", helpOf argv (App.ofCommand subWithLong))
    Assert.Contains("      --out <OUT>  Output", helpOf [ "build"; "-h" ] (App.ofCommand subWithLong))

[<Fact>]
let ``nested usage path and long help`` () =
    let t = helpOf [ "help"; "build"; "inner" ] (App.ofCommand subWithLong)
    Assert.Contains("Usage: app build inner [OPTIONS]", t)
    Assert.Contains("--x <X>\n          Long X.", t)
    Assert.Contains("--x <X>  X", helpOf [ "build"; "inner"; "-h" ] (App.ofCommand subWithLong))

[<Fact>]
let ``long help is in global args too`` () =
    let g = Arg.create "g" |> Arg.long "g" |> Arg.global' |> Arg.help "G" |> Arg.longHelp "Global long."
    let c = Command.create "app" |> Command.arg g |> Command.subcommand (Command.create "sub")
    Assert.Contains("--g <G>\n          Global long.", helpOf [ "sub"; "--help" ] (App.ofCommand c))
    Assert.Contains("--g <G>  G", helpOf [ "sub"; "-h" ] (App.ofCommand c))

[<Fact>]
let ``completions use the short help`` () =
    let fish = Completions.generate Fish (App.ofCommand lh)
    Assert.Contains("The name", fish)
    Assert.DoesNotContain("Second paragraph", fish)
    Assert.DoesNotContain("The name of the thing", fish)
    let onlyLong = Command.create "app" |> Command.arg (Arg.create "only" |> Arg.long "only" |> Arg.longHelp "First line.\n\nMore.")
    for shell in [ Bash; Zsh; Fish; PowerShell; Nushell ] do
        let t = Completions.generate shell (App.ofCommand onlyLong)
        Assert.DoesNotContain("More.", t)
    Assert.Contains("First line.", Completions.generate Fish (App.ofCommand onlyLong))

[<Fact>]
let ``check rejects long help on a hidden arg`` () =
    let c = Command.create "app" |> Command.arg (Arg.create "x" |> Arg.long "x" |> Arg.hidden |> Arg.longHelp "never shown")
    Assert.Contains("has longHelp but is hidden", String.concat ";" (Command.check c))

// --- H9: hide an arg from -h or --help ---

let private vis =
    Command.create "app"
    |> Command.arg (Arg.create "basic" |> Arg.long "basic" |> Arg.help "Basic")
    |> Command.arg (Arg.create "adv" |> Arg.long "adv" |> Arg.help "Advanced" |> Arg.hideShortHelp)
    |> Command.arg (Arg.create "only" |> Arg.long "only" |> Arg.help "Short only" |> Arg.hideLongHelp)
    |> Command.arg (Arg.create "none" |> Arg.long "none" |> Arg.help "Nowhere" |> Arg.hidden)
    |> Command.arg (Arg.create "both" |> Arg.long "both" |> Arg.help "Both hidden" |> Arg.hideShortHelp |> Arg.hideLongHelp)
    |> Command.arg (Arg.create "pos" |> Arg.positional 1 |> Arg.help "Hidden positional" |> Arg.hideShortHelp)

[<Fact>]
let ``hideShortHelp and hideLongHelp pick which help shows the arg`` () =
    let s = helpOf [ "-h" ] (App.ofCommand vis)
    Assert.Contains("--basic", s)
    Assert.Contains("--only", s)
    Assert.DoesNotContain("--adv", s)
    Assert.DoesNotContain("Arguments:", s)
    let l = helpOf [ "--help" ] (App.ofCommand vis)
    Assert.Contains("--basic", l)
    Assert.Contains("--adv", l)
    Assert.Contains("Arguments:", l)
    Assert.DoesNotContain("--only", l)
    for t in [ s; l ] do
        Assert.DoesNotContain("--none", t)
        Assert.DoesNotContain("--both", t)

[<Fact>]
let ``hide settings do not affect parsing`` () =
    match Command.tryParse [ "--adv"; "1"; "--only"; "2"; "--none"; "3"; "--both"; "4" ] vis with
    | Ok m -> Assert.Equal("1", Matches.getString "adv" m)
    | Error e -> failwith (ParseError.render e)

[<Fact>]
let ``hide settings work with a width and colour`` () =
    let c = vis |> App.ofCommand |> App.helpWidth 40 |> App.colour ColourChoice.Always
    Assert.DoesNotContain("--adv", plain (helpOf [ "-h" ] c))
    Assert.Contains("--adv", plain (helpOf [ "--help" ] c))
    Assert.DoesNotContain("--only", plain (helpOf [ "--help" ] c))

[<Fact>]
let ``hiding applies to subcommand help and inherited globals`` () =
    let g = Arg.create "g" |> Arg.long "g" |> Arg.global' |> Arg.help "G" |> Arg.hideShortHelp
    let c =
        Command.create "app" |> Command.arg g
        |> Command.subcommand (Command.create "build" |> Command.subcommand (Command.create "inner"))
    for argv, long in [ [ "build"; "-h" ], false; [ "build"; "--help" ], true; [ "help"; "build" ], true; [ "build"; "inner"; "-h" ], false; [ "help"; "build"; "inner" ], true ] do
        Assert.Equal(long, (helpOf argv (App.ofCommand c)).Contains "--g")

[<Fact>]
let ``OPTIONS in usage ignores a mode-only hidden option unless it is hidden in both`` () =
    let only h = Command.create "app" |> Command.disableHelpFlag |> Command.arg h
    let usageOf c = match Command.tryParse [ "--bogus" ] c with Error(UnknownArgument(_, _, _, u)) -> usageText u | _ -> failwith "x"
    Assert.Equal("Usage: app [OPTIONS]", usageOf (only (Arg.create "a" |> Arg.long "a" |> Arg.hideShortHelp)))
    Assert.Equal("Usage: app", usageOf (only (Arg.create "a" |> Arg.long "a" |> Arg.hideShortHelp |> Arg.hideLongHelp)))

[<Fact>]
let ``completions keep an arg hidden only from one help but drop one hidden in both`` () =
    for shell in [ Bash; Zsh; Fish; PowerShell; Nushell ] do
        let t = Completions.generate shell (App.ofCommand vis)
        Assert.Contains("adv", t)
        Assert.Contains("only", t)
        Assert.DoesNotContain("--none", t)
        Assert.DoesNotContain("--both", t)
        Assert.DoesNotContain("none", t.Replace("nonexistent", ""))

[<Fact>]
let ``check rejects long help on an arg hidden from long help`` () =
    let c = Command.create "app" |> Command.arg (Arg.create "x" |> Arg.long "x" |> Arg.hideLongHelp |> Arg.longHelp "never shown")
    Assert.Contains("longHelp", String.concat ";" (Command.check c))
    let ok = Command.create "app" |> Command.arg (Arg.create "x" |> Arg.long "x" |> Arg.hideShortHelp |> Arg.longHelp "shown by --help")
    Assert.Empty(Command.check ok)

// --- H7: examples ---

let private ex =
    Command.create "app"
    |> Command.about "About"
    |> Command.afterHelp "AFTER"
    |> Command.example "app build --release" "Build for release"
    |> Command.example "app run" ""
    |> Command.subcommand (
        Command.create "build"
        |> Command.example "app build --release --out dist" "Build for release into a directory, which takes a good while on large projects"
    )

[<Fact>]
let ``examples render in --help before the after-help`` () =
    let l = helpOf [ "--help" ] (App.ofCommand ex)
    Assert.Contains("Examples:\n  # Build for release\n  app build --release\n\n  app run\n\nAFTER", l)
    Assert.DoesNotContain("Examples:", helpOf [ "-h" ] (App.ofCommand ex))
    Assert.Contains("Examples:", helpOf [ "help" ] (App.ofCommand ex))
    Assert.True(l.IndexOf "Examples:" > l.IndexOf "Options:")

[<Fact>]
let ``examples without any description are compact`` () =
    let c = Command.create "app" |> Command.example "app a" "" |> Command.example "app b" ""
    Assert.Contains("Examples:\n  app a\n  app b\n", helpOf [ "--help" ] (App.ofCommand c))

[<Fact>]
let ``examples are per command and wrap descriptions but not command lines`` () =
    let c = ex |> App.ofCommand |> App.helpWidth 30
    for argv in [ [ "build"; "--help" ]; [ "help"; "build" ] ] do
        let t = helpOf argv c
        Assert.Contains("  # Build for release into a\n  # directory, which takes a\n", t)
        Assert.Contains("  app build --release --out dist", t)
        Assert.DoesNotContain("app run", t)
    Assert.DoesNotContain("Examples:", helpOf [ "build"; "-h" ] c)
    let nested = Command.create "app" |> Command.subcommand (Command.create "a" |> Command.subcommand (Command.create "b" |> Command.example "app a b" "Nested"))
    Assert.Contains("Usage: app a b", helpOf [ "help"; "a"; "b" ] (App.ofCommand nested))
    Assert.Contains("  # Nested\n  app a b", helpOf [ "help"; "a"; "b" ] (App.ofCommand nested))

[<Fact>]
let ``examples have the same text with colour`` () =
    Assert.Equal(helpOf [ "--help" ] (App.ofCommand ex), plain (helpOf [ "--help" ] (ex |> App.ofCommand |> App.colour ColourChoice.Always)))

// --- Width: help wraps on grapheme clusters, so emoji sequences stay whole and aligned ---

[<Fact>]
let ``help wraps descriptions with ZWJ emoji and flags without splitting them`` () =
    let family = System.Char.ConvertFromUtf32 0x1F468 + "‍" + System.Char.ConvertFromUtf32 0x1F469 + "‍" + System.Char.ConvertFromUtf32 0x1F467
    let flag = System.Char.ConvertFromUtf32 0x1F1F3 + System.Char.ConvertFromUtf32 0x1F1F1
    let c =
        Command.create "app"
        |> Command.arg (Arg.create "who" |> Arg.long "who" |> Arg.help ("Invite the whole " + family + " " + family + family + family + " to " + flag + flag + flag + " now"))
        |> App.ofCommand
        |> App.helpWidth 28

    let t = helpOf [ "-h" ] c
    Assert.All(t.Split('\n'), fun l -> Assert.True(Flap.Console.Width.display l <= 28, l))
    // every family and flag in the output is whole
    Assert.Equal(4, t.Split([| family |], System.StringSplitOptions.None).Length - 1)
    Assert.Equal(3, t.Split([| flag |], System.StringSplitOptions.None).Length - 1)
