# Structuring a Flap application

For anything bigger than a few commands, use two projects, both organised by **slice** (one folder per command), not by layer. Contents: the idea · layout · a CLI slice · composition · use cases and ports · errors and exit codes · configuration · AOT · the alternative.

## The idea
```
parse args -> map to a domain command -> run the use case -> render the result -> exit code
```
- The **domain project** knows nothing about the command line or Flap.
- The **CLI project** references the domain and Flap. Flap types never cross into the domain; each slice's mapper is the seam. It holds no business logic: it declares commands, maps arguments, runs use cases and renders results.
- `App.run` owns parsing, help, version, usage errors, handler errors, completion and exit codes. A slice only says what its command does.

## Layout
```
Todo.Domain/                 no reference to Flap
  Shared.fs                  only what 2+ slices share (types, errors, ports)
  Add/AddTodo.fs             command type + use case (`handle`)
  List/ListTodos.fs          a read-only use case takes a Query

Todo.Cli/                    references Todo.Domain and Flap
  Shared.fs                  shared value parsing, Output helpers
  FileStore.fs               adapter implementing the `Store` port
  Add/AddCli.fs              typed keys + mapper + command with handler
  List/ListCli.fs
  Cli.fs                     root app: composes each slice's `command`
  Program.fs                 `Cli.root FileStore.store |> App.run (List.ofArray argv)`
```
Adding a feature is a folder in each project and one line in `Cli.fs`; `Program.fs` does not change. Do not create `Commands/`, `Handlers/` or `Router` layer folders. Name domain modules (`AddTodo`) and CLI modules (`AddCli`) differently, so they do not clash with union cases or the F# `List` module.

## A CLI slice
One module, three parts:
```fsharp
module AddCli =
    // 1. Typed keys: the handler reads values without string ids.
    let private title = Arg.create "title" |> Arg.positional 1 |> Arg.required |> Arg.typed Value.string
    let private priority =
        Arg.create "priority" |> Arg.long "priority"
        |> Arg.possibleValues Priorities.names           // completion and validation share one list
        |> Arg.defaultValue "normal" |> Arg.typed Priorities.parse

    // 2. Mapper: Context -> domain command. Pure and cannot fail (typed parsers already rejected bad input).
    let map (ctx: Context) : AddTodo.Command =
        { Title = Context.get title ctx; Priority = Context.get priority ctx }

    // 3. Command + handler: run the use case, render the result. Dependencies are closed over.
    let command (store: Store) =
        Command.create "add" |> Command.about "Add a todo"
        |> Command.argKey title |> Command.argKey priority
        |> Command.handlerResult (fun ctx ->
            AddTodo.handle store (map ctx) |> Output.report ctx (fun t -> "added " + Output.describe t))
```
- Register typed args with `Command.argKey`; read with `Context.get` (or `Context.tryGet` when optional). Flags added with `Command.arg` are read with `Context.flag "name" ctx`.
- Feed `Arg.possibleValues` and the typed parser (`Value.oneOf cases`) from one list of names so they cannot drift.
- Domain commands carry only validated data: no `Context` or `Matches` leaks in. A key built from a dependency (a completer reading the store) is built inside `command` and passed to `map`.
- A read-only slice can use `Command.handler` (returns the exit code) and print through `ctx.Out`.

## Composition
`Cli.fs` is the composition root; it takes the dependencies and hands them to each slice:
```fsharp
let root (store: Store) =
    Command.create "todo" |> Command.version "0.1.0" |> Command.subcommandRequired
    |> Command.subcommand (AddCli.command store)
    |> Command.subcommand (ListCli.command store)
    |> App.ofCommand |> App.withCompletionCommand
```
- **No DI container, no `Deps` record.** A handler is a function, so it closes over what it needs; the compiler reports a missing dependency and AOT/Fable stay safe. With many dependencies pass the few functions a slice calls, or group them in a record. Setup that depends on a flag: a `Command.before` hook on the root, or build it in the handler from `Context.flag`.
- A command with subcommands and no handler prints its help (exit 0); a leaf without a handler is a definition error. Use `Command.subcommandRequired` so a missing subcommand is a usage error.
- Async and Ctrl+C: `Command.handlerAsync` / `handlerTask` (and `Result` variants); `ctx.Cancel` fires on the first Ctrl+C, a cancelled handler exits 130.
- `completion <shell>` comes from `App.withCompletionCommand`; a command that never reaches the domain is just a slice whose handler does not call it.
- Test with `Command.tryRun argv root`: it returns the `Context` and chosen handler without running it, so assert on `AddCli.map ctx`. `Command.runWith` with a captured `RunIo` (or `Flap.Testing`'s `Cli.run`) runs handlers and captures output.

## Use cases and ports
A use case lives in the domain slice beside its command type. Dependencies come in first, as a record of functions (a port such as `Store = { Load; Save }`) that the host supplies; the adapter implementing it (`FileStore`) lives in the CLI project.
```fsharp
module AddTodo =
    type Command = { Title: string; Priority: Priority }
    let handle (store: Store) (cmd: Command) : Result<Todo, DomainError> = ...
```
Put types and ports in the domain's `Shared.fs` only when 2+ slices use them.

## Errors and exit codes
- Usage errors (bad or missing args) are Flap's: printed with usage, exit **2**. The mapper produces none.
- Use cases return `Result<'a, DomainError>`. A shared `Output.report ctx render result` prints success through `ctx.Out`, or returns `Error(HandlerError.fail msg |> HandlerError.withCode n)`, which Flap prints as `error: ...` on stderr (no usage) and turns into the exit code. Keep the `DomainError -> message/code` translation in one place in the CLI (`NotFound` 3, `Validation` 4, `Conflict` 5 distinguishes them from usage errors).
- An unexpected exception in a handler prints `error: <message>` and exits 1.
- Never `printfn` from a slice: write through `ctx.Out` / `ctx.Err` so tests can capture output. Data on stdout, errors on stderr.

## Configuration
Read environment and files at the edge (the adapter that needs them, or `main` when building dependencies), never in the domain; fail fast on missing configuration. Decode settings into a plain record in `main`, pass values or ports to `Cli.root`, never the config object. Decide which side owns each option: Flap for the command surface (`Arg.env`, `App.envPrefix`, config files, see reference.md), or a layered config library for settings that also come from files; do not define the same option in both.

## AOT
Flap is reflection-free, but companion libraries may not be. For a Native AOT host prefer reflection-free ones (for example Foncig for layered config, Flexi.Json and Flexi.Yaml for documents) over reflection-based binders and serialisers, and map their untyped values to your own types in the adapter that owns the file. Project settings: `PublishAot`, `InvariantGlobalization`. FSharp.Core can raise IL2104/IL3053 warnings that fail publish under `TreatWarningsAsErrors`; add `<WarningsNotAsErrors>IL2104;IL3053</WarningsNotAsErrors>`. Check any added package under `PublishAot`.

## Alternative: explicit match dispatch
Use only for full control (a pure parse with no handlers, your own error rendering). `Command.tryParse` returns `Result<Matches, ParseError>` and ignores handlers; each slice exposes a pure mapper from `Matches`, a partial active pattern (`(|AddCmd|_|) m = Matches.trySubcommand "add" m |> Option.map map`) and a `run`, and `Program.fs` has one `match` line per command. You then own what `App.run` gave you: the completion command, `HandlerError` mapping, rendering `ParseError`/help/version and their exit codes, Ctrl+C and async, and a catch-all for commands you forgot. Prefer `App.ofCommand` + `App.run`.
