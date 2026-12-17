# Flap.CSharp changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- First version: C# extension methods over Flap, one for each public function of the F# `App`, `Command`, `Arg`, `Matches`, `Context`, `HandlerError` and `Value` modules, named in PascalCase (`Command.about` is `command.About(...)`, `Arg.long` is `arg.Long(...)`). Collections are `IEnumerable<T>`, functions are `Func`/`Action`, and F# options are nullable. The `Async` variants have no twin: use the `Task` ones.
- No F# type in the public API. `Result<T, TError>` (`Ok`, `Fail`, `IsOk`, `Value`, `Error`, `Match`, `Map`, `TryGetValue`) replaces F# results: `TryParse`, `TryRun`, the typed `Matches` accessors, value parsers and handlers that can fail all use it. A hook or validator with no value returns the error, or `null` for success (`Before`, `Validate`). F# options are nullable (or an out parameter for `Matches.TryGet`, `Context.TryGet` and `TryGetWith`), returned lists are `IReadOnlyList<T>`, and `ctx.Write` / `ctx.WriteError` replace `ctx.Out` / `ctx.Err`. A test fails if a public member of the package mentions a `Microsoft.FSharp` type.
- `ParseError` for C# callers: `error.Kind()` (a `ParseErrorKind` enum with one value per case, help and version included), `Render()`, `ExitCode()`, `WithTip(...)`, and accessors for the fields of the cases that return `null` or an empty list when the case has none: `Argument()`, `Arguments()`, `Value()`, `Reason()`, `Related()`, `Suggestion()`, `Tip()`, `Candidates()`. Nobody needs to match on the F# union.
- `Matches` without the F# maps: `m.Source(id)` says where a value came from (a `ValueSourceKind`: `CommandLine`, `EnvVar`, `Config` or `DefaultValue`; `null` when the arg has no value), `m.SourceOrigin(id)` where a config value was loaded from, and `m.Occurrences(id)` what was typed, one list of values per appearance on the command line.
- `ctx.Source(id)` and `ctx.SourceOrigin(id)` in a handler: the same as on `Matches`, for the nearest command that has a value for the arg, the way `ctx.Get` finds it, so an arg set on the root is found from a subcommand.
- `ctx.Occurrences(id)` in a handler: what was typed for an arg, one list of values per appearance, in command line order, across the whole chain. Unlike `ctx.Source` and `ctx.Get` it does not stop at the nearest command with a value: an arg typed before and after a subcommand gives both.
