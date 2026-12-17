/// The C# `Result` type and how Flap.CSharp uses it in place of F# results, options and lists.
module Flap.CSharp.Tests.ResultTests

open System
open Xunit
open Flap
open Flap.CSharp
open Flap.Testing

// ---------------------------------------------------------------- the type

[<Fact>]
let ``an Ok result has a value and no error`` () =
    let r = Result<int, string>.Ok 3
    Assert.True r.IsOk
    Assert.False r.IsError
    Assert.Equal(3, r.Value)
    Assert.Throws<InvalidOperationException>(fun () -> r.Error |> ignore) |> ignore

[<Fact>]
let ``a failed result has an error and no value`` () =
    let r = Result<int, string>.Fail "boom"
    Assert.True r.IsError
    Assert.Equal("boom", r.Error)
    Assert.Throws<InvalidOperationException>(fun () -> r.Value |> ignore) |> ignore
    Assert.Equal(7, r.GetValueOrDefault 7)

[<Fact>]
let ``Match, Map and TryGetValue work on both sides`` () =
    let ok = Result<int, string>.Ok 2
    let bad = Result<int, string>.Fail "no"
    Assert.Equal("ok 2", ok.Match((fun v -> $"ok {v}"), (fun e -> $"error {e}")))
    Assert.Equal("error no", bad.Match((fun v -> $"ok {v}"), (fun e -> $"error {e}")))
    Assert.Equal(4, ok.Map(fun v -> v * 2).Value)
    Assert.Equal("no", bad.Map(fun v -> v * 2).Error)
    let mutable v = 0
    let mutable e = null
    Assert.True(ok.TryGetValue(&v, &e))
    Assert.Equal(2, v)
    Assert.False(bad.TryGetValue(&v, &e))
    Assert.Equal("no", e)

// F# record fields (`Arg.Long`, `Command.Handler`) hide extension methods of the same name in F#, though not in C#,
// so these tests call the static forms of those.
let private long (name: string) (a: Arg) = FlapArg.Long(a, name)
let private handler (f: Func<Context, int>) (c: Command) = FlapCommand.Handler(c, f)
let private noError = Unchecked.defaultof<HandlerError>

// ---------------------------------------------------------------- parsing returns it

let private app () =
    let n = FlapArg.Create("n") |> long "n" |> fun a -> a.DefaultValue("1").Typed(Func<string, Result<int, string>>(FlapValue.Int))
    FlapCommand.Create("t").ArgKey(n), n

[<Fact>]
let ``TryParse gives an Ok result with the matches`` () =
    let cmd, n = app ()
    let r = cmd.TryParse [ "--n"; "5" ]
    Assert.True r.IsOk
    Assert.Equal("t", r.Value.CommandName)
    Assert.Equal(5, r.Value.Get n)

[<Fact>]
let ``TryParse gives a failed result with the parse error`` () =
    let cmd, _ = app ()
    let r = cmd.TryParse [ "--n"; "five" ]
    Assert.True r.IsError
    Assert.NotNull(box r.Error)

[<Fact>]
let ``a custom parser returning a failed result is a parse error`` () =
    let parse = Func<string, Result<int, string>>(fun s -> if s = "ok" then Result<int, string>.Ok 1 else Result<int, string>.Fail "not ok")
    let n = FlapArg.Create("n") |> long "n" |> fun a -> a.Typed parse
    let cmd = FlapCommand.Create("t").ArgKey n
    Assert.True((cmd.TryParse [ "--n"; "ok" ]).IsOk)
    Assert.True((cmd.TryParse [ "--n"; "nope" ]).IsError)

[<Fact>]
let ``TryParseAll returns every error as a list`` () =
    let cmd, _ = app ()
    let r = cmd.TryParseAll [ "--n"; "five"; "--bogus" ]
    Assert.True r.IsError
    Assert.True(Seq.length r.Error >= 1)

// ---------------------------------------------------------------- options become nullable, out parameters

[<Fact>]
let ``Matches.TryGet says whether a value is there`` () =
    let n = FlapArg.Create("n") |> long "n" |> fun a -> a.Typed(Func<string, Result<int, string>>(FlapValue.Int))
    let cmd = FlapCommand.Create("t").ArgKey n
    let given = (cmd.TryParse [ "--n"; "9" ]).Value
    let absent = (cmd.TryParse []).Value
    let ok, v = FlapMatches.TryGet(given, n)
    Assert.True ok
    Assert.Equal(9, v)
    let ok2, _ = FlapMatches.TryGet(absent, n)
    Assert.False ok2

[<Fact>]
let ``a typed accessor on a missing arg is a null, not an F# option`` () =
    let cmd = FlapCommand.Create("t").Arg(FlapArg.Create("n") |> long "n")
    let m = (cmd.TryParse []).Value
    let r = m.TryInt "n"
    Assert.True r.IsOk
    Assert.False r.Value.HasValue
    let m2 = (cmd.TryParse [ "--n"; "4" ]).Value
    Assert.Equal(Nullable 4, (m2.TryInt "n").Value)

[<Fact>]
let ``Matches.Subcommand is a nullable tuple`` () =
    let cmd = FlapCommand.Create("t").Subcommand(FlapCommand.Create("sub"))
    let none = (cmd.TryParse []).Value.Subcommand()
    Assert.False none.HasValue
    let some = (cmd.TryParse [ "sub" ]).Value.Subcommand()
    Assert.True some.HasValue
    let struct (name, _) = some.Value
    Assert.Equal("sub", name)

// ---------------------------------------------------------------- handlers: null is "carry on"

let private run (cmd: Command) (argv: string list) = Cli.run Cli.defaults argv (App.ofCommand cmd)

[<Fact>]
let ``a Before hook returning null lets the handler run`` () =
    let cmd =
        FlapCommand.Create("t")
            .Before(Func<Context, HandlerError>(fun _ -> noError))
        |> handler (Func<Context, int>(fun ctx -> ctx.Write "ran"; 0))
    let r = run cmd []
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("ran", r.Stdout)

[<Fact>]
let ``a Before hook returning an error stops the command with its code`` () =
    let cmd =
        FlapCommand.Create("t")
            .Before(Func<Context, HandlerError>(fun _ -> FlapHandlerError.Fail("no").WithCode 9))
        |> handler (Func<Context, int>(fun ctx -> ctx.Write "ran"; 0))
    let r = run cmd []
    Assert.Equal(9, r.ExitCode)
    Assert.Equal("", r.Stdout)

[<Fact>]
let ``a validator returns the message, or null when the value is fine`` () =
    let arg =
        FlapArg.Create("n") |> long "n" |> fun a -> a.Validate(Func<string, string>(fun s -> if s = "good" then null else "bad value"))
    let cmd = FlapCommand.Create("t").Arg arg
    Assert.True((cmd.TryParse [ "--n"; "good" ]).IsOk)
    Assert.True((cmd.TryParse [ "--n"; "other" ]).IsError)

[<Fact>]
let ``a handler can fail with a result`` () =
    let cmd =
        FlapCommand.Create("t")
            .HandlerResult(Func<Context, Result<int, HandlerError>>(fun _ -> Result<int, HandlerError>.Fail(FlapHandlerError.Fail("nope").WithCode 5)))
    Assert.Equal(5, (run cmd []).ExitCode)
