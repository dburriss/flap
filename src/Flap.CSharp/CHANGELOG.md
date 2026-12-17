# Flap.CSharp changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- First version: C# extension methods over Flap, one for each public function of the F# `App`, `Command`, `Arg`, `Matches`, `Context`, `HandlerError` and `Value` modules, named in PascalCase (`Command.about` is `command.About(...)`, `Arg.long` is `arg.Long(...)`). Collections are `IEnumerable<T>`, functions are `Func`/`Action`, and F# options are nullable. The `Async` variants have no twin: use the `Task` ones.
