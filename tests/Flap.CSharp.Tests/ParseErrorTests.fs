/// `ParseError` for C# callers: a `Kind` to switch on, the fields of the cases as plain accessors, `Render` and
/// `ExitCode`, without matching on the F# union.
module Flap.CSharp.Tests.ParseErrorTests

open System
open Microsoft.FSharp.Reflection
open Xunit
open Flap
open Flap.CSharp

// F# record fields (`Arg.Long`) hide extension methods of the same name in F#, not in C#: call the static forms.
let private long (name: string) (a: Arg) = FlapArg.Long(a, name)
let private required (a: Arg) = FlapArg.Required a

let private cmd () : Command =
    let n = FlapArg.Create("n") |> long "n"
    let n = n.Typed(Func<string, Result<int, string>>(FlapValue.Int))
    let mode = FlapArg.Create("mode") |> long "mode" |> required
    FlapCommand.Create("t").ArgKey(n).Arg(mode).Subcommand(FlapCommand.Create("sub"))

/// The error of a command line that does not parse.
let private fail (argv: string list) : ParseError =
    let r = (cmd ()).TryParse argv
    Assert.True(r.IsError, "expected a parse error")
    r.Error

[<Fact>]
let ``an unknown argument says what it is and what it is not`` () =
    let e = fail [ "--mode"; "x"; "--bogus" ]
    Assert.Equal(ParseErrorKind.UnknownArgument, e.Kind())
    Assert.Equal("--bogus", e.Argument())
    Assert.Equal(2, e.ExitCode())
    Assert.Contains("--bogus", e.Render())

[<Fact>]
let ``a typo comes with a suggestion`` () =
    let e = fail [ "--mod"; "x" ]
    // `--mod` is an unambiguous prefix only when inference is on: here it is an unknown argument that resembles `--mode`.
    Assert.Equal(ParseErrorKind.UnknownArgument, e.Kind())
    Assert.Equal("--mode", e.Suggestion())

[<Fact>]
let ``an invalid value has the argument, the value and the reason`` () =
    let e = fail [ "--mode"; "x"; "--n"; "five" ]
    Assert.Equal(ParseErrorKind.InvalidValue, e.Kind())
    Assert.Equal("five", e.Value())
    Assert.False(String.IsNullOrEmpty(e.Reason()))
    Assert.NotNull(e.Argument())

[<Fact>]
let ``a missing required arg lists the args`` () =
    let e = fail []
    Assert.Equal(ParseErrorKind.MissingRequired, e.Kind())
    Assert.NotEmpty(e.Arguments())
    Assert.Contains("--mode", e.Render())

[<Fact>]
let ``an unknown subcommand names it`` () =
    let e = fail [ "nope" ]
    Assert.Equal(ParseErrorKind.UnknownSubcommand, e.Kind())
    Assert.Equal("nope", e.Argument())

[<Fact>]
let ``help and version are errors with exit code 0`` () =
    let help = fail [ "--help" ]
    Assert.Equal(ParseErrorKind.DisplayHelp, help.Kind())
    Assert.Equal(0, help.ExitCode())
    let v = (FlapCommand.Create("t").Version "1.2.3").TryParse [ "--version" ]
    Assert.True v.IsError
    Assert.Equal(ParseErrorKind.DisplayVersion, v.Error.Kind())
    Assert.Equal(0, v.Error.ExitCode())

[<Fact>]
let ``a custom error has its tip`` () =
    let e = FlapParseError.WithTip(FlapCommand.Error(cmd (), "it broke"), "try again")
    Assert.Equal(ParseErrorKind.Custom, e.Kind())
    Assert.Equal("try again", e.Tip())
    Assert.Contains("it broke", e.Render())

[<Fact>]
let ``accessors that do not apply give null or empty, not an exception`` () =
    let e = fail [ "--help" ]
    Assert.Null(e.Argument())
    Assert.Null(e.Suggestion())
    Assert.Null(e.Tip())
    Assert.Null(e.Value())
    Assert.Empty(e.Arguments())
    Assert.Empty(e.Candidates())

[<Fact>]
let ``every case of the F# union has a kind`` () =
    let cases = FSharpType.GetUnionCases(typeof<ParseError>) |> Array.map (fun c -> c.Name) |> Array.sort
    let kinds = Enum.GetNames(typeof<ParseErrorKind>) |> Array.sort
    Assert.Equal<string[]>(cases, kinds)
