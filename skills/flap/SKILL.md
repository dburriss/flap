---
name: flap
description: How to build command-line apps in F# (or C#) with the Flap NuGet packages (Flap, Flap.Console, Flap.Tui, Flap.Testing, Flap.CSharp, Flap.Plugins.Dotnet), a clap-style, pipe-friendly CLI parser with no attributes or reflection. Use this whenever the user is writing or editing F# code that opens `Flap`, `Flap.Console` or `Flap.Tui`, or C# code that uses `Flap.CSharp` (`FlapCommand`, `FlapArg`, `using Flap.CSharp`), or asks to add a CLI, subcommands, flags, options, help, shell completions, coloured output, tables, prompts, spinners, progress bars, themes, a full-screen terminal UI or a plugin system to an F# project, or how to structure a larger F# CLI (domain plus CLI slices), or mentions `Command.create`, `Arg.create`, `App.ofCommand`, `FlapCommand.Create`, `dotnet add package Flap`, or a clap/argparse equivalent for F#, even if they never say "Flap".
---

# Flap (F# CLI toolkit)

Flap describes a CLI with pipes (`Command.create ... |> Command.arg ...`), parses to typed `Matches`, and renders help, errors and completions itself. No attributes, no reflection, so it is Native AOT and Fable safe. `Flap`, `Flap.Console` and `Flap.Testing` are stable releases; `Flap.Tui`, `Flap.CSharp` and `Flap.Plugins.Dotnet` are beta (add with `--prerelease`).

| Package | Use it for |
|---|---|
| `Flap` | parser, help, completions, handlers, config files, plugins host |
| `Flap.Console` | colour, themes, tables, panels, charts, prompts, spinners, progress (no dependency on `Flap`) |
| `Flap.Tui` | full-screen terminal UIs; runs as a Flap command handler |
| `Flap.Testing` | `Cli.run` and snapshot tests for a CLI (.NET only) |
| `Flap.CSharp` | the parser, handlers and errors of `Flap` as a fluent C# API, with no F# types (for a C# project) |
| `Flap.Plugins.Dotnet` | `gh:` / `ghcli:` / `nuget:` plugin installers (.NET only) |

```
dotnet add package Flap                  # needs the .NET 10 SDK; also targets netstandard2.1
```

## Minimal program

```fsharp
open Flap

let port = Arg.create "port" |> Arg.short 'p' |> Arg.long "port" |> Arg.defaultValue "8080" |> Arg.typed Value.int

let serve =
    Command.create "serve"
    |> Command.about "Start the server"
    |> Command.argKey port                                   // typed handle: `--port abc` is a usage error (exit 2)
    |> Command.arg (Arg.create "tls" |> Arg.long "tls" |> Arg.flag |> Arg.negatable)
    |> Command.handler (fun ctx -> ctx.Out("port " + string (Context.get port ctx) + "\n"); 0)

[<EntryPoint>]
let main argv =
    Command.create "myapp"
    |> Command.version "1.0"
    |> Command.about "Does things"
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.count)
    |> Command.subcommand serve
    |> App.ofCommand                                         // settings only the root has live on App
    |> App.withCompletionCommand                             // `myapp completion <shell>`
    |> App.run (List.ofArray argv)                           // parse, run the deepest handler, return exit code
```

Handlers get a `Context`: read values with `Context.get key ctx` (leaf first, then parents, so globals work) and write with `ctx.Out` / `ctx.Err`.

## How to work

1. **Define, then parse.** Build the `Command` tree; call `App.ofCommand` once; run with `App.run` (handlers) or `App.parse` (just `Matches`). `Command.run`/`Command.parse` work for a plain command with default settings.
2. **Prefer typed handles** (`Arg.typed Value.int`, `Value.duration`, `Value.oneOf`...) over reading strings: bad input becomes a styled usage error for free.
3. **Root-only settings go on `App`** (`App.theme`, `App.envPrefix "MYAPP"`, `App.colour`, `App.messages`, `App.responseFiles`), never on a subcommand.
4. **Validate the definition** in a test or at startup: `App.debugAssert app` throws on duplicate ids/shorts and bad settings.
5. **Keep parsing pure** for tests: `App.tryParse argv app` returns `Result<Matches, ParseError>`; only `parse`/`run` print and exit. Use `Flap.Testing` (`Cli.run`, `Snapshot.help`) to pin help and errors.
6. **Printf is your call.** Flap is reflection-free; whether your app is too depends on where it runs. Only if it targets Native AOT or Fable, avoid `%A` and `sprintf`/`printf` (they can crash at run time while build and tests pass); otherwise ordinary F# formatting is fine.
7. **Output to the right stream.** Data on stdout; spinners, progress, prompts and `error:` on stderr, so pipes stay clean. Colour turns off by itself for pipes, `NO_COLOR` and `TERM=dumb`.
8. **Report, don't fake.** If something cannot run, say so; never substitute hand-written output for what the library should produce.
9. **Tui inputs use the components** (`TextInput` for text, `Picker` for select, `Picker` with `Multi = true` for multiselect, `TableView`, `Tabs`) instead of hand-rolled editing and list code: they handle graphemes, paging, filtering, mouse and focus. See `references/tui.md`.

## Where to look next (read only what the task needs)

- `references/reference.md`: the `Command`, `Arg`, `Matches`, `App`, `Value` and `ParseError` API, config files, completions, generated docs, testing. Read when writing or debugging any parser code.
- `references/console.md`: `Flap.Console`: styles, markup, tables, layout, charts, banners, calendars, prompts, spinners, progress, `Terminal`. Read for any output beyond `printfn`.
- `references/themes.md`: the elements and the seven named themes, choosing, user-selectable themes, custom themes. Read when colouring help or output.
- `references/tui.md`: `Flap.Tui` programs, components, `TuiCommand`, mouse, scripted tests. Read for full-screen UIs.
- `references/testing.md`: `Flap.Testing`: `Cli.run`, snapshots of help/errors/completions/docs, `.cli` case files. Read when writing tests for a CLI.
- `references/architecture.md`: structuring a larger app as a domain project plus a CLI project, one slice per command (typed keys, pure mapper, handler), composition without DI, errors and exit codes. Read when starting a non-trivial app or deciding where code belongs.
- `references/csharp.md`: `Flap.CSharp`: the C# API over the parser (`FlapCommand`, `FlapArg`, `Result<T, TError>`, `ParseErrorKind`), how F# types map to C#, handlers, reading values and where they came from, what is not wrapped. Read when the user's project is C#.
- `references/plugins.md`: `git foo`-style plugins: author side, host side, installers. Read when an app should run or be extended by `app-foo` executables.

When these references do not cover a detail, check the package's XML doc comments (hover or `go to definition`) or the docs at https://github.com/dburriss/flap before guessing a signature.
