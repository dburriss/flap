# Flap core reference (package `Flap`)

Builders take the thing being built last, so they pipe. Namespace `Flap`. Contents: Command · Arg · Matches · typed handles · Value · App · Running and handlers · Errors · Config files · Completions and docs · Testing · Localisation · AOT.

## Command
`Command.create name` then: `version v`, `about a`, `longAbout a`, `example cmdline desc`, `beforeHelp`/`afterHelp t`, `arg a`/`args xs`, `argKey key` (typed handle), `subcommand c`/`subcommands cs`, `alias`/`hiddenAlias`, `group id members required multiple`, `deprecated msg`, `defaultSubcommand name`, `subcommandRequired`, `subcommandNegatesRequired`, `argRequiredElseHelp`, `hidden`, `propagateVersion`, `inferSubcommands`, `inferLongArgs`, `stopAtFirstPositional` (wrapper tools), `disableHelpSubcommand`, `sortHelp`, `helpHeading`, `displayOrder n`, `validate (Matches -> Result<unit,string>)` (cross-argument check, becomes a styled error), `error cmd msg`, `check cmd` (definition errors as `string list`), `debugAssert cmd` (throws; use in tests/startup).

## Arg
`Arg.create id`, then spellings `short 'c'`, `long "name"`, `alias`, `hiddenAlias`, `shortAlias`; text `help`, `longHelp`, `valueName`, `helpHeading`, `hidden`; placement `positional i` (1-based), `global'` (propagates to subcommands); value rules `required`, `defaultValue "v"`, `defaultTyped`, `defaultWith f`, `env "VAR"`, `delimiter c`, `possibleValues [..]` (+ `ignoreCase`; richer: `PossibleValue.create n |> PossibleValue.help h`), `validate f`, `parser p`, `typed p` (finish as `ArgKey<'T>`, put last), `typedWith vp`, `readsStdin`; relationships `requires id`, `conflictsWith id`, `requiredUnless id`, `requiredIfEq id v`, `requiresIf v id`, `defaultValueIf id v d`, `exclusive`, `group g`; flag niceties `negatable` (`--no-x`), `overridesWith id`, `defaultMissingValue v`, `requireEquals`, `allowHyphenValues`, `trailingVarArg`; completion `valueHint`, `completer`, `completerValues`.

Kinds (pick one): `flag` (bool), `count` (`-vvv`), `append` (repeatable option), `manyValues`, `numArgs min max`; none of these means an option with one value.

Deprecations: `Arg.deprecated msg`, `Arg.deprecatedAlias`, `Command.deprecated`: the old spelling still works and warns on stderr.

## Matches (untyped reads)
`contains`, `tryString`, `getString` (throws if absent), `getMany`, `flag`, `count`, `tryInt`/`tryBool`/`tryFloat` (`Result<'T option,string>`), `getInt`/`getBool`/`getFloat`, `subcommand`, `trySubcommand name`, `externalArgs`, `valueSource id` (`DefaultValue | EnvVar | CommandLine`), `occurrences id`, `indicesOf id`.

## Typed handles
```fsharp
let port = Arg.create "port" |> Arg.long "port" |> Arg.defaultValue "8080" |> Arg.typed Value.int
cmd |> Command.argKey port
Matches.get port m        // 'T, throws if absent;  Matches.tryGet port m : 'T option;  Matches.getAll
Context.get port ctx      // inside a handler
```
The value is checked while parsing, so a bad value is a usage error (exit 2) and reading cannot fail.

## Value parsers (`string -> Result<'T,string>`)
`string int int64 uint uint64 float decimal bool oneOf [ "a", A; "b", B ] guid ipv4 uri duration timeSpan date dateTime dateTimeOffset size file dir existingFile fs existingDir fs fileOrStdin`. Combinators: `map`, `andThen`/`bind`, `filter pred msg`, `mapError`, `range lo hi`, `atLeast`, `atMost`. `Value.describe` / `Value.Described.*` add a value name and completion hint for `Arg.typedWith`. Hand-written and culture-invariant (durations `5s`, `1h30m`; sizes `10MB`, `1.5GiB`).

## App (root-only settings)
`App.ofCommand cmd`, `App.command app`, `map f`, `colour ColourChoice.Auto|Always|Never`, `theme t`, `themeFromEnv "MYAPP_THEME"`, `themeFlag "theme"` (see themes.md), `helpWidth n`, `helpRenderer r`, `messages m`, `envPrefix "MYAPP"` (every option reads `MYAPP_<PATH>_<LONG>`; `Arg.env` wins, `Arg.noEnv` opts out), `configUnknownKeys`, `responseFiles "@"`, `multicall` (busybox style), `withCompletionCommand`, `plugin host` (plugin author side, see plugins.md), `check app`, `debugAssert app`, `error app msg`.

## Running and handlers
- `Command.handler (fun ctx -> exitCode)`; `handlerResult` (`Result<int, HandlerError>`: `Error` prints `error:`/`tip:` and exits with its code); `handlerTask`, `handlerAsync` (`ctx.Cancel` fires on the first Ctrl+C; a cancelled handler exits 130).
- `middleware f` (`Context -> (Context -> int) -> int`), `before` (`Result<unit,HandlerError>`), `after` (`Context -> int -> int`) wrap every handler below a command.
- `Context`: `Leaf`, `Chain`, `Path`, `Command`, `External`, `Cancel`, `Out`, `Err`, `Theme`, `Look`. Read values with the `Context` module (`get`, `tryGet`, `flag`, `count`, `tryString`, `getString`, `getAll`); it searches the leaf then its parents.
- Edges: `App.run argv`, `App.runTask`, `App.runAsync` (.NET, process I/O, return the exit code for `main`); `App.parse argv` (prints help/errors and exits, returns `Matches`); `App.runWith io argv`, `App.runIn io input argv` (all I/O passed in: testable, also Fable).
- Pure core: `App.tryParse argv app`, `tryParseWith env`, `tryParseIn input`, `tryParseAll` (every error), `tryParsePartial`, `tryRun`. Input: `ParseInput.defaults |> ParseInput.withEnv env |> ParseInput.withConfig cfg`.
- `Command.*` has the same functions for a plain `Command` with default settings.

## Errors
`ParseError` is data (no colour). `ParseError.render e` is plain, `renderWith true e` coloured. Exit codes: usage error 2, help/version 0, handler errors their own code. `Command.error cmd msg` / `App.error app msg` raise an app-level error in the parser's style.

## Config files (.NET) and layering
Precedence: command line > env > config > default. `Command.parseWithConfigFiles (ConfigSearch.defaultFor "myapp")` reads `/etc`, the user config dir and `.myapp.yaml`, plus `--config FILE` (`Arg.configFile`). JSON and YAML via the `Flexi.Json` / `Flexi.Yaml` dependencies. `Command.showConfigKeys` shows `[config: key]` in help.

## Completions and docs
- `App.withCompletionCommand` adds `myapp completion bash|zsh|fish|powershell|nushell|elvish` (`--instructions` explains installing). Runtime values: `Arg.completer (fun word -> [ candidates ])` or `completerValues`.
- Pure generators (you write the files): `Docs.manPages`, `Docs.markdown`, `Docs.markdownFiles`, `Docs.replaceBetween` (a README section), `Docs.spec` (versioned JSON for agents and completion engines).

## Testing (`Flap.Testing`, .NET only)
`Cli.run (Cli.defaults |> Cli.withEnv [ ... ] |> Cli.withWidth 80) argv app` returns `{ ExitCode; Stdout; Stderr; Parsed }` with fixed env, width, colour and theme, never touching the process. `Cli.parse` is the pure parse. Snapshots: `Snapshot.help`, `errors`, `completions`, `docs`, or `*.cli` case files (`Cases`) against files on disk; `FLAP_UPDATE_SNAPSHOTS=1` accepts new output (review the diff, never leave it set). Works with any test framework; tests run in parallel, so do not mutate the process environment.

## Localisation
The text Flap writes itself is a `Messages` record: English by default, `Messages.dutch`, `Messages.german`, or your own: `App.messages Messages.dutch`. `Messages.fromLocale` reads `LC_ALL`/`LANG` at the edge.

## AOT and Fable
Flap is reflection-free, but your app is only as AOT/Fable-safe as its own code: if it targets either, avoid `%A` and `sprintf`/`printf` formatting (it can crash at run time while the build passes) and use `string x` and concatenation. Otherwise use whatever formatting you like. Under Fable the blocking `run` is unavailable: use `runTaskWith`/`runAsyncWith`; `App.parse`/`run` need a console, so they are .NET only.
