# C# reference

`Flap.CSharp` (`dotnet add package Flap.CSharp --prerelease`) is a C# layer over Flap and `Flap.Console`. Every public function of the F# modules it covers has a C# twin with the same name in PascalCase, and no `Microsoft.FSharp` type appears in a parameter, a return type or a property of the package. The how-to is [Use Flap from C#](../how-to/use-flap-from-csharp.md).

Namespaces: `Flap` for the types (`Command`, `Arg`, `App`, `Context`, `Matches`, `HandlerError`, `ParseError`), `Flap.Console` for the types of the terminal toolkit (`Table`, `Style`, `Theme`, `Terminal`, ...), `Flap.CSharp` for the functions and the types of this package (`Result<T, TError>`, `ParseErrorKind`, `ValueSourceKind`). `Look` and `ValueSource` are a type in both `Flap` and `Flap.Console`: qualify the one you mean when you import both namespaces.

## Classes

Each F# module is a static class of the same functions.

| F# module | C# class | What it holds |
|---|---|---|
| `Command` | `FlapCommand` | build a command tree, handlers, middleware and hooks, parse and run |
| `Arg` | `FlapArg` | build an arg: names, defaults, env, relationships, typed handles, completers |
| `App` | `FlapApp` | settings only the root has (theme, colour, env prefix, messages, ...), parse and run |
| `Value` | `FlapValue` | value parsers and the combinators that build them |
| `Matches` | `FlapMatches` | read the result of a parse |
| `Context` | `FlapContext` | read values and write output in a handler |
| `HandlerError` | `FlapHandlerError` | an error with a tip and an exit code |
| `ParseError` | `FlapParseError` | draw a parse error, its exit code and its fields |

The complete list, with the F# signature of each function and the C# member it became, is generated with the code and kept in the repository: [`src/Flap.CSharp/api/flap-api.txt`](../../src/Flap.CSharp/api/flap-api.txt). Its line `Arg.required : Arg -> Arg [FlapArg.Required]` says the C# call is `arg.Required()`.

### Flap.Console

Every public module of `Flap.Console` is a static class named `Console` and the module: `Table` is `ConsoleTable`, a nested module such as `Ask.Text` is `ConsoleAskText`. The one exception is `Color`, which is `ConsoleColour`, because `ConsoleColor` is a type of `System`. A test fails if a module of `Flap.Console` has no class, or a function no twin.

| Area | Classes |
|---|---|
| colour and text | `ConsoleColour`, `ConsoleLink`, `ConsoleStyle`, `ConsolePaint`, `ConsoleCapability`, `ConsoleTheme`, `ConsoleSymbols`, `ConsoleWidth`, `ConsoleMarkup`, `ConsoleMarkupOptions`, `ConsoleFormat` |
| layout | `ConsoleBlock`, `ConsoleGridOptions`, `ConsoleRegion`, `ConsoleViewport`, `ConsoleEditBuffer` |
| components | `ConsoleTable` (with `ConsoleCell`, `ConsoleBorder`, `ConsoleTableStyle`), `ConsolePanel`, `ConsoleTree`, `ConsoleDivider`, `ConsoleBullets`, `ConsoleBarChart`, `ConsoleBreakdown`, `ConsoleSparkline`, `ConsoleFiglet`, `ConsoleCalendar`, `ConsoleCalendarDate`, the highlighters `ConsoleJsonHighlight`, `ConsoleYamlHighlight`, `ConsoleMarkdownHighlight`, and the `...Style` and `...Options` class of each |
| progress | `ConsoleProgress`, `ConsoleSpinner`, `ConsoleLine`, `ConsoleMulti`, `ConsoleDriver` |
| terminal and prompts | `ConsoleTerminal`, `ConsoleTerminalInput`, `ConsoleRecording`, `ConsoleAsk`, `ConsoleAskText`, `ConsoleAskConfirm`, `ConsoleAskToggle`, `ConsoleAskPassword`, `ConsoleAskSelect`, `ConsoleAskMultiSelect`, `ConsoleAskEditor`, `ConsoleAnsi` |

The list with the F# signatures is [`src/Flap.CSharp/api/flap-console-api.txt`](../../src/Flap.CSharp/api/flap-console-api.txt). The calling rules are those of Flap, with one difference: a function is an extension method on its subject type wherever that parameter is (`table.Render(width)` for `Table.render table width`), and a function that takes its subject type twice (`ConsoleCalendarDate.DaysBetween(a, b)`, `ConsoleTheme.WithBasic(basic, theme)`) is a plain static method, so the arguments cannot be swapped. A prompt config is the receiver of its builders: `ConsoleAskText.Config("Name").WithDefault("world")`.

The records and unions of `Flap.Console` (`Table`, `Style`, `Color`, ...) are passed through as they are, so you build them with the functions, and a union case with no fields is a static property (`ColourLevel.TrueColour`). A case that holds an F# list or option has a hand-written factory: `ConsoleColour.Rgb(r, g, b)`, `ConsoleTable.AfterRows(rows)`, `ConsoleLine.Bar(style, width)`, `ConsoleLine.TaskView(...)`, `ConsoleMulti.TaskLine(...)`, `ConsoleBarChart.CustomGlyphs(full, partials)`, `ConsoleAnsi.Palette(...)`. Other hand-written members: `ConsoleTree.OfFlat` (a class key) and `OfFlatStruct` (a struct key), `ConsoleAsk.IfMissing` and `IfMissingStruct`, and `ConsoleTerminal.Create(write, ...)`, a terminal that writes through an `Action<string>` and reads nothing from the console, for tests and logs.

Not mirrored: the state machines of the `Confirm` and `MultiSelect` prompts (`machine`, `update`), whose state is an F# `unit` or list. Run those prompts with `ConsoleAsk.Confirm` and `ConsoleAsk.MultiSelect`.

## Naming and calling

| F# | C# |
|---|---|
| `Command.about "x" cmd` (the command comes last) | `cmd.About("x")`: an extension method on `Command` |
| `Command.create "x"`, `Value.int` (no command, arg or app to extend) | `FlapCommand.Create("x")`, `FlapValue.Int`: a plain static method; pass a parser as a method group |
| `Command.error cmd "msg"` (the subject comes first) | `FlapCommand.Error(cmd, "msg")`: static |
| `Arg.global'` | `Global()`: apostrophes are dropped |
| `Command.parse`, `Command.run` | `cmd.Parse(args)`, `cmd.Run(args)` |

A function that takes an `App` or a `Command` is on both (`FlapApp.Run`, `FlapCommand.Run`), as in F#. `Parse` and `Run` are the edge: they print help, version and errors and `Parse` exits the process on a failure. `TryParse` and `TryRun` are the pure forms, which return a `Result` and print nothing.

## Types

| F# | C# |
|---|---|
| a list argument (`string list`) | `IEnumerable<string>` |
| a list returned (`string list`) | `IReadOnlyList<string>` |
| `option` | nullable: `string?`, `int?`, `ValueSourceKind?`; a tuple option is `(string, Matches)?` |
| `option` of a type parameter (`Matches.tryGet`) | an `out` parameter: `bool TryGet<T>(key, out T value)` |
| `Result<'T, 'E>` | `Flap.CSharp.Result<T, TError>` |
| `Result<unit, 'E>` | the error, or `null` for success: `HandlerError?`, `string?` |
| a function `a -> b` | `Func<a, b>`; `a -> unit` is `Action<a>` |
| a tuple | a value tuple |
| `Task<'T>` | `Task<T>` |
| `Async<'T>` | no twin: use the `Task` variant |

### `Result<T, TError>`

A sealed class with no public constructor.

| Member | Meaning |
|---|---|
| `Result<T, TError>.Ok(value)` / `.Fail(error)` | make one |
| `IsOk`, `IsError` | which side it is |
| `Value` | the value; throws `InvalidOperationException` on a failure |
| `Error` | the error; throws `InvalidOperationException` on a success |
| `TryGetValue(out value, out error)` | `true` and the value, or `false` and the error |
| `Match(ok, error)` | turn either side into one value |
| `Map(f)` | change the value of a success; a failure stays as it is |
| `GetValueOrDefault(fallback)` | the value, or `fallback` on a failure |

## Handlers, middleware and validators

| Member | Signature |
|---|---|
| `Handler` | `Func<Context, int>`: the exit code |
| `HandlerResult` | `Func<Context, Result<int, HandlerError>>`: a failure is printed as `error:` and exits with its code |
| `HandlerTask`, `HandlerTaskResult` | the same, returning a `Task` |
| `Middleware`, `MiddlewareHere` | `Func<Context, Func<Context, int>, int>`: call `next(ctx)` to run what is inside; `Here` applies to this command only |
| `MiddlewareTask`, `MiddlewareTaskHere` | the same around a `Task` |
| `Before` | `Func<Context, HandlerError?>`: `null` carries on, a `HandlerError` stops the run |
| `After` | `Func<Context, int, int>`: the exit code so far in, the final exit code out |
| `Arg.Validate` | `Func<string, string?>`: the message, or `null` when the value is fine |
| `Command.Validate` | `Func<Matches, string?>`: the same across arguments |
| `Arg.Typed`, `Arg.Parser` | `Func<string, Result<T, string>>`; `Typed` returns an `ArgKey<T>` for `ArgKey`, `Get` and `TryGet` |

`Run` blocks until a `Task` handler finishes; `RunTask` returns the `Task<int>`. `ctx.Cancel` is a `CancellationToken` cancelled by the first Ctrl+C (the second exits with code 130).

## Reading values

On `Matches` (the result of a parse) and `Context` (in a handler). A `Context` looks at the command being run first and then its parents, so a global arg is found from a subcommand.

| Member | Meaning |
|---|---|
| `Get(key)` | the typed value of a required or defaulted arg; throws if it has none |
| `TryGet(key, out value)` | `false` when the arg has no value |
| `GetAll(key)`, `GetMany(id)` | every value of a repeated arg |
| `Flag(id)`, `Count(id)` | a flag; the number of times a `Count()` arg was given |
| `Contains(id)` | whether the arg has a value, a default included |
| `GetString(id)`, `TryString(id)` | the raw string |
| `GetInt`, `GetBool`, `GetFloat` and `TryInt`, `TryBool`, `TryFloat` (on `Matches`) | `Result` (`Try...`: nullable inside the `Result`) |
| `Subcommand()` (on `Matches`) | `(string, Matches)?`: the name and the matches of the subcommand that matched; `null` when none did |
| `Write(text)`, `WriteError(text)` (on `Context`) | write to stdout or stderr, with no newline added |
| `ctx.Cancel` | a plain `CancellationToken`, cancelled by the first Ctrl+C. It is a field of the F# `Context` record, so it is not a `Flap.CSharp` method |

### Where a value came from

| Member | Meaning |
|---|---|
| `Source(id)` | a `ValueSourceKind?`: `CommandLine`, `EnvVar`, `Config` or `DefaultValue`; `null` when the arg has no value |
| `SourceOrigin(id)` | for `Config`, where it was loaded from (a file path); otherwise `null` |
| `Occurrences(id)` | `IReadOnlyList<IReadOnlyList<string>>`: what was typed, one list of values per appearance; empty for a value from the environment, config or a default |

On `Matches` they read that command's result. On `Context`, `Source` and `SourceOrigin` use the nearest command in the chain that has a value (as `Get` does), and `Occurrences` collects what was typed on every command in the chain, in command line order: a global arg typed before and after a subcommand gives both.

## Parse errors

`TryParse`, `TryParseAll`, `TryRun` and the other `Try...` functions return a `Result` whose error is a `ParseError`. Help, `--version` and the output of the `completion` command are errors too, with exit code 0, because they stop the run.

| Member | Meaning |
|---|---|
| `Kind()` | a `ParseErrorKind` with one value per case of the F# union (`UnknownArgument`, `InvalidValue`, `MissingRequired`, `DisplayHelp`, `DisplayVersion`, ...) |
| `Render()` | Flap's wording, without colour; `RenderWith(colour)`, `RenderThemed(theme)` for colour |
| `ExitCode()` | 0 for help, version and output, 2 for every other error |
| `WithTip(text)` | the same error with a second line of advice |
| `Argument()` | the argument, subcommand or group the error is about |
| `Arguments()` | all the missing args for `MissingRequired`; otherwise `Argument()` as a list, or empty |
| `Value()`, `Reason()` | the value that was given, and why it was refused |
| `Related()` | the other arg involved: the one in conflict, or the one that is required |
| `Suggestion()`, `Tip()` | what was probably meant; a second line of advice |
| `Candidates()` | the full spellings an abbreviation could mean |

Each accessor is `null`, or an empty list, when the case does not have that field. `ParseErrorKind` is generated from the F# union, and a test fails if a case has no kind. A parse error of your own is `FlapCommand.Error(cmd, "message")`, and `WithTip` adds advice to it.

## Not wrapped

Covered: `Command`, `Arg`, `App`, `Value`, `Matches`, `Context`, `HandlerError` and `ParseError` of Flap, and every module of `Flap.Console`. Not wrapped, because they are F# libraries or take F# data you cannot build from C#:

- `Flap.Tui` and `Flap.Testing`;
- plugins, config files, generated documentation, completion scripts and help models (`Plugins`, `Config`, `Docs`, `Completions`, `Help`);
- the F# `Async` variants (`RunAsync`, `HandlerAsync`, `MiddlewareAsync`, ...): use the `Task` ones.

`TryParseIn` and `RunIn` exist, but take an F# `ParseInput` or `RunIo`: records whose fields are F# types (functions, maps, options). Build them from F#; from C# you use `TryParse`, `TryParseWith(env, argv)` (an environment lookup as a `Func<string, string?>`) and `Run`.

The F# model types (`Matches`, `Context`, `Command`, `Arg`, and the records of `Flap.Console`) are passed through as they are, so their F# fields show in IntelliSense next to the C# methods: `ctx.Path` is an F# list and `ctx.Theme` a `Flap.Console` type, and a call such as `arg.Long("x")` picks the method, not the field of that name. Prefer the methods; `ctx.Cancel` is the one field you can use as it is, and `Write` and `WriteError` stand in for the F# `Out` and `Err` functions.

## Platforms and AOT

`net10.0` and `netstandard2.1`. The package is marked AOT compatible on `net10.0`, and the C# sample (`samples/Flap.CSharp.Handlers`, which draws a `Flap.Console` table) publishes as Native AOT with no warnings and behaves like its F# twin. Flap itself is Native AOT and Fable safe; Fable does not apply to C#.

## How it is made

The classes in `src/Flap.CSharp/Generated` are written by `tools/Flap.CSharp.Gen` from the public API of `Flap` and `Flap.Console` by reflection, and a test fails when they are out of date. A few members that have no good generated form (an option of a type parameter, a record built from F# lists) are written by hand next to them, in the `*.Extras.cs` files. This only matters if you contribute: see `AGENTS.md`.
