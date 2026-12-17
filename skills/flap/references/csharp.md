# Flap.CSharp reference

`dotnet add package Flap.CSharp --prerelease` (depends on `Flap`; .NET 10 SDK, also `netstandard2.1`). A C# layer over Flap: the same functions as the F# modules, as fluent extension methods, with no `Microsoft.FSharp` type in anything a caller passes or gets back. Use it when the user's project is **C#**; for F# use the F# API (`references/reference.md`). Contents: setup · naming · types · handlers · reading values · errors · gotchas · not covered.

```csharp
using Flap;          // types: Command, Arg, Context, Matches, HandlerError, ParseError
using Flap.CSharp;   // functions: FlapCommand, FlapArg, FlapApp, FlapValue, ... and Result<T, TError>

var port = FlapArg.Create("port").Short('p').Long("port").DefaultValue("8080").Typed(FlapValue.Int);

var serve = FlapCommand.Create("serve")
    .About("Start the server")
    .ArgKey(port)                                   // typed handle: `--port abc` is a usage error (exit 2)
    .Handler(ctx => { ctx.Write($"port {ctx.Get(port)}\n"); return 0; });

return FlapCommand.Create("myapp").Version("1.0").Subcommand(serve).Run(args);   // parse, run the handler, exit code
```

## Naming
Every public function of the F# modules `Command`, `Arg`, `App`, `Value`, `Matches`, `Context`, `HandlerError` and `ParseError` has a twin in the class `FlapCommand`, `FlapArg`, `FlapApp`, `FlapValue`, `FlapMatches`, `FlapContext`, `FlapHandlerError`, `FlapParseError`, with the F# name in PascalCase (`Arg.defaultValue` is `DefaultValue`, `Arg.global'` is `Global`). When the F# function takes the command, arg, app, matches or context last it is an **extension method** (`cmd.About("x")`); otherwise a plain static method (`FlapCommand.Create`, `FlapValue.Int`, and `FlapCommand.Error(cmd, "msg")`). The complete list with F# signatures is `src/Flap.CSharp/api/flap-api.txt` in the repository.

## Types
| F# | C# |
|---|---|
| list parameter / list returned | `IEnumerable<T>` / `IReadOnlyList<T>` |
| `option` | nullable (`string?`, `int?`); an `out` parameter for `Matches.TryGet`, `Context.TryGet`, `Matches.TryGetWith` |
| `Result<'T,'E>` | `Flap.CSharp.Result<T, TError>`: `Ok(v)`, `Fail(e)`, `IsOk`, `Value`, `Error`, `TryGetValue(out v, out e)`, `Match`, `Map`, `GetValueOrDefault` |
| `Result<unit,'E>` | the error, or `null` for success |
| `a -> b` / `a -> unit` | `Func<a,b>` / `Action<a>` |
| `Task<'T>` | `Task<T>`; `Async` has no twin, use the `Task` variants (`HandlerTask`, `RunTask`) |

## Handlers and validators
`Handler(Func<Context,int>)`; `HandlerResult(Func<Context, Result<int,HandlerError>>)` (a failure prints `error:` and exits with its code: `FlapHandlerError.Fail("msg").WithTip("t").WithCode(74)`); `HandlerTask` and `HandlerTaskResult` for async (`ctx.Cancel` is a `CancellationToken`, cancelled by the first Ctrl+C); `Middleware(Func<Context, Func<Context,int>, int>)`; `Before(Func<Context, HandlerError?>)` returns `null` to carry on; `After(Func<Context,int,int>)`; `Arg.Validate(Func<string,string?>)` and `Command.Validate(Func<Matches,string?>)` return the message, or `null` when fine. A value parser is `Func<string, Result<T,string>>`, passed to `Typed` or `Parser` (`FlapValue.Int` as a method group works).

`Run(args)` parses, runs the deepest handler and returns the exit code (blocks on a `Task` handler); `TryParse(args)` is the pure form and returns `Result<Matches, ParseError>`; `DebugAssert()` throws on a bad definition and `Check()` lists the problems.

## Reading values
On `Matches` and `Context` (a `Context` looks at the command being run, then its parents, so globals work): `Get(key)`, `TryGet(key, out v)`, `GetAll(key)`, `Flag(id)`, `Count(id)`, `Contains(id)`, `GetString`/`TryString`/`GetMany`, `GetInt`/`TryInt` (a `Result`). `ctx.Write(text)` / `ctx.WriteError(text)` write to stdout / stderr (no newline). `m.Subcommand()` is `(string, Matches)?`.
Where a value came from: `Source(id)` (`ValueSourceKind?`: `CommandLine`, `EnvVar`, `Config`, `DefaultValue`; `null` for no value), `SourceOrigin(id)` (a config file path), `Occurrences(id)` (what was typed, one list per appearance). On `Context`, `Source` uses the nearest command with a value, like `Get`; `Occurrences` collects every appearance in the chain, so an arg typed before and after a subcommand gives both.

## Parse errors
A failed `TryParse` has a `ParseError`; help and `--version` are errors with `ExitCode() == 0`. Switch on `error.Kind()` (a `ParseErrorKind`, one value per F# case) and ask for fields: `Argument()`, `Arguments()`, `Value()`, `Reason()`, `Related()`, `Suggestion()`, `Tip()`, `Candidates()`, each `null` or empty when the case has none. `Render()` is Flap's wording (no colour), `ExitCode()` is 0 or 2, `WithTip(text)` adds advice. Never match on the F# union; `FlapCommand.Error(cmd, "msg")` makes an error of your own.

## Gotchas
- **No `Microsoft.FSharp` in C# code.** If you need `FSharpResult`, `FSharpOption`, `FSharpList` or `Unit`, a member is missing: say so, do not work around it with F# types.
- **Use the methods, not the F# fields.** `Arg`, `Command` and `Matches` are F# records, so IntelliSense also shows fields such as `arg.Long` (an F# option) next to the method `Long("x")`. A call `arg.Long("x")` compiles to the method; reading the field gives an F# type.
- **From F# tests, call the static form** (`FlapArg.Long(arg, "x")`, `FlapMatches.Occurrences(m, "n")`), because in F# a record field hides an extension method of the same name. C# is not affected.
- **`Parse` and `Run` are the edge**: they print and (for `Parse`) exit the process. Use `TryParse`/`TryRun` in tests and when you handle errors yourself.
- **Prerelease, and not checked for Native AOT.** Add `--prerelease`. The package is marked AOT compatible on net10.0, but a Native AOT publish of a C# app has not been verified; do not promise it.
- **Contributors:** `src/Flap.CSharp/Generated/` is written by `tools/Flap.CSharp.Gen` from the F# API; never edit it, run `dotnet run --project tools/Flap.CSharp.Gen` after changing the F# API.

## Not covered
Not wrapped: `Flap.Console` (colour, tables, prompts, spinners), `Flap.Tui`, `Flap.Testing`, plugins, config files, generated docs, completion scripts, help models. `TryParseIn` and `RunIn` take an F# `ParseInput` / `RunIo` that is built from F#. For those, tell the user to use the F# libraries (or a small F# project), and do not invent C# members.
