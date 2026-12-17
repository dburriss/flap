/// Where a value came from (`Matches.Source`, `SourceOrigin`) and what was typed (`Matches.Occurrences`), without
/// the F# `Map`s that `Matches` holds them in.
module Flap.CSharp.Tests.MatchesSourceTests

open System
open Microsoft.FSharp.Reflection
open Xunit
open Flap
open Flap.CSharp

// F# record fields (`Arg.Long`) hide extension methods of the same name in F#, not in C#: call the static forms.
let private long (name: string) (a: Arg) = FlapArg.Long(a, name)

let private cmd () : Command =
    let a = FlapArg.Create("a") |> long "a" |> fun a -> a.DefaultValue "d"
    let b = FlapArg.Create("b") |> long "b" |> fun a -> FlapArg.Env(a, "B_VAR")
    let c = FlapArg.Create("c") |> long "c"
    let n = FlapArg.Create("n") |> long "n" |> fun a -> a.Append()
    FlapCommand.Create("t").Arg(a).Arg(b).Arg(c).Arg(n)

// `Matches.Occurrences` is also an F# record field (a `Map`), so F# calls the static form. C# calls `m.Occurrences(id)`.
let private occurrences (id: string) (m: Matches) = FlapMatches.Occurrences(m, id)

let private parse (env: (string * string) list) (argv: string list) : Matches =
    let lookup = Func<string, string>(fun k -> env |> List.tryFind (fun (n, _) -> n = k) |> Option.map snd |> Option.toObj)
    let r = (cmd ()).TryParseWith(lookup, argv)
    Assert.True(r.IsOk)
    r.Value

[<Fact>]
let ``a value typed on the command line says so`` () =
    let m = parse [] [ "--a"; "x" ]
    Assert.Equal(Nullable ValueSourceKind.CommandLine, m.Source "a")

[<Fact>]
let ``a default says so`` () =
    let m = parse [] []
    Assert.Equal(Nullable ValueSourceKind.DefaultValue, m.Source "a")

[<Fact>]
let ``a value from the environment says so`` () =
    let m = parse [ "B_VAR", "from env" ] []
    Assert.Equal(Nullable ValueSourceKind.EnvVar, m.Source "b")

[<Fact>]
let ``a value from config says so, and where the config came from`` () =
    let config = Config.ofList "/etc/app.yaml" [ "c", [ "from config" ] ]
    let input = ParseInput.defaults |> ParseInput.withConfig config
    let r = (cmd ()).TryParseIn(input, [])
    Assert.True r.IsOk
    let m = r.Value
    Assert.Equal(Nullable ValueSourceKind.Config, m.Source "c")
    Assert.Equal("/etc/app.yaml", m.SourceOrigin "c")

[<Fact>]
let ``an arg with no value has no source`` () =
    let m = parse [] []
    Assert.False((m.Source "c").HasValue)
    Assert.Null(m.SourceOrigin "c")
    Assert.False((m.Source "no-such-arg").HasValue)

[<Fact>]
let ``only a config source has an origin`` () =
    let m = parse [] [ "--a"; "x" ]
    Assert.Null(m.SourceOrigin "a")

[<Fact>]
let ``occurrences are what was typed, one entry per appearance`` () =
    let m = parse [] [ "--n"; "1"; "--n"; "2" ]
    let o = occurrences "n" m
    Assert.Equal(2, o.Count)
    Assert.Equal<string list>([ "1" ], List.ofSeq o[0])
    Assert.Equal<string list>([ "2" ], List.ofSeq o[1])

[<Fact>]
let ``a value that was not typed has no occurrences`` () =
    let m = parse [ "B_VAR", "from env" ] []
    Assert.Empty(occurrences "n" m)
    Assert.Empty(occurrences "b" m)
    Assert.Empty(occurrences "a" m)

[<Fact>]
let ``every case of the F# union has a kind`` () =
    let cases = FSharpType.GetUnionCases(typeof<ValueSource>) |> Array.map (fun c -> c.Name) |> Array.sort
    let kinds = Enum.GetNames(typeof<ValueSourceKind>) |> Array.sort
    Assert.Equal<string[]>(cases, kinds)
