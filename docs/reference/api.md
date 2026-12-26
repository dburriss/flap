# API reference

All builders take the thing being built as their last argument, so they pipe: `Arg.create "x" |> Arg.long "x"`.

## `Command`

| Function | Purpose |
|---|---|
| `create name` | New command |
| `version v` | Version text (enables `-V` and `--version`) |
| `longVersion v` | The text `--version` prints after the command name; `-V` keeps the short `version`. With no `version`, both print it |
| `propagateVersion` | Subcommands without a version of their own accept `-V` / `--version` and print `app sub <version>`. Opt-in; `check` reports subcommand args that use `-V` or `--version` then |
| `about a` | Short description |
| `longAbout a` | Description shown for `--help` only |
| `example cmdline description` | Add an entry to the `Examples:` section of `--help` (not `-h`), after the options and before the after-help text. The description may be empty |
| `beforeHelp t` / `afterHelp t` | Text above / below the help sections |
| `author a` | Author text |
| `arg a` / `args xs` | Add argument(s) |
| `subcommand c` / `subcommands cs` | Add subcommand(s) |
| `alias a` / `hiddenAlias a` | Alternate command name: shown in help and offered by completions / accepted but left out of help, docs and completions (see [Parsing options](parsing-options.md)) |
| `group id members required multiple` | Define an argument group |
| `deprecated message` / `deprecatedWith message replacement` / `deprecatedAlias name message` | Still accepted, warns when used; help marks it `[deprecated]` (see [Deprecation reference](deprecation.md)) |
| `defaultSubcommand name` | Run the subcommand `name` when none is given; the root reads its own options, the rest goes to the default (see [Default subcommand](../how-to/default-subcommand.md)) |
| `subcommandRequired` | Error when no subcommand given |
| `subcommandNegatesRequired` | When a subcommand is given, don't enforce this command's required args or required groups |
| `argRequiredElseHelp` | Show help when no args given |
| `allowExternalSubcommands` | Collect unknown subcommands (see `Matches.externalArgs`) |
| `passthrough` | Describe this subcommand in full (help, docs, completions) but forward every word after its name untouched to `Matches.externalArgs` / `Context.External`; the parent's globals do not apply inside it. See [Plugins reference](plugins.md#passthrough) |
| `disableHelpFlag` / `disableVersionFlag` | Remove the built-in flags |
| `hidden` | Hide from help and completions |
| `windowsHelp` | Also show short help for `-?` and `/?` (whole words only). Opt-in; subcommands inherit it. `check` reports an arg whose short flag is `-?` |
| `stopAtFirstPositional` | Read options only up to the first positional; the rest are values, for wrapper tools. Opt-in, this command only; `check` rejects it with no positional to stop at (see [Parsing options](parsing-options.md#stop-parsing-options-at-the-first-positional)) |
| `inferSubcommands` | Accept a subcommand named by an unambiguous prefix (`app ins`); ambiguous prefixes are an `AmbiguousSubcommand` error. Opt-in, this command only; `check` rejects it with `allowExternalSubcommands` (see [Parsing options](parsing-options.md#prefix-matched-subcommands)) |
| `disableHelpSubcommand` | Leave out the built-in `help` subcommand of this command; `-h` / `--help` stay. Opt-in (see [Parsing options](parsing-options.md#help-subcommand-and-args-versus-subcommands)) |
| `argsConflictWithSubcommands` | Args of this command cannot be typed together with a subcommand (`ArgumentConflict`). Opt-in; `check` rejects it without subcommands or own args, with a default subcommand, or with required args unless `subcommandNegatesRequired` |
| `subcommandPrecedenceOverArg` | A subcommand name ends the values of a multi-value option once it has enough. Opt-in; `check` rejects it without subcommands |
| `inferLongArgs` | Accept a long option shortened to an unambiguous prefix (`--verb`); ambiguous prefixes are an `AmbiguousArgument` error. Opt-in, this command only (see [Parsing options](parsing-options.md#prefix-matched-long-options)) |
| `displayOrder n` | Where this subcommand is listed in its parent's help among the commands under its heading: lower first (default 0). Help only |
| `sortHelp` | List args and subcommands alphabetically within each heading (`displayOrder` still first). Opt-in; subcommands inherit it. `-h` / `-V` stay last |
| `helpHeading h` | List this subcommand under a custom heading in its parent's help (help only) |
| `validate f` | Add a `Matches -> Result<unit, string>` check across arguments. Runs after a successful parse, outermost command first; a failure is a `Custom` error. See [Custom validation and errors](../how-to/custom-validation-and-errors.md) |
| `error cmd msg` / `errorAt path root msg` | Build a `Custom` parse error for the app: `error:`, the message and the usage of `cmd` (or of the subcommand at `path`) |
| `showConfigKeys` | Help shows `[config: key]` after `[env: ..]` (opt-in) |
| `check cmd` | List definition errors (`string list`): duplicate ids, shorts, longs, positional indexes or subcommand names/aliases; unknown `requires`/`conflictsWith`/`requiredUnless`/`requiredIfEq`/`requiredUnlessAll`/`requiresIf`/`defaultValueIf` refs, condition values outside the possible values, invalid `defaultValueIf` defaults, and `exclusive` args that are also required, need another arg or are global; non-contiguous positionals, a misplaced `trailingVarArg` or a positional after an unbounded one; args with no short, long or index; invalid defaults or `required` with a default; args hiding the built-in `-h`/`--help`/`-V`/`--version`; subcommand args reusing an inherited global's flag. Every parse runs it and fails with `DefinitionError` |
| `debugAssert cmd` | Throw on definition errors (use in tests/startup) |

### Parsing

These take a `Command` with the default settings; each has the same name on `App` ([below](#app)) for a program with settings.

| Function | Returns | Notes |
|---|---|---|
| `tryParseIn input argv cmd` | `Result<Matches, ParseError>` | The pure core. Everything but `argv` is in a `ParseInput` (below). No console, process or terminal; the result is data, drawn later |
| `tryParse argv cmd` / `tryParseWith env argv cmd` | `Result<Matches, ParseError>` | `tryParseIn` with `ParseInput.defaults` / with an environment lookup for `Arg.env` |
| `tryParseAllIn input argv cmd` / `tryParseAll argv cmd` | `Result<Matches, ParseError list>` | Every error found, not just the first (see [Parsing options](parsing-options.md#reporting-all-errors)) |
| `tryParsePartialIn input argv cmd` / `tryParsePartial argv cmd` | `Matches * ParseError list` | What parsed plus every error (see [Parsing options](parsing-options.md#partial-parsing)) |
| `parseIn io input argv cmd` | `Result<Matches, int>` | The edge, testable: answers completion requests, parses with `tryParseIn`, prints help/version/output to `io.Out` and errors to `io.Err` (each drawn for its stream) and prints deprecation warnings. `Error code` means something was printed and the program should end with `code` (0 or 2); nothing exits. The environment is `io.Env` |
| `parseWithConfigFiles search argv cmd` | `Matches` | .NET only. Reads the config files of a `ConfigSearch` and `--config FILE`, then parses, prints and exits |
| `parse argv cmd` | `Matches` | Uses console, prints and exits; detects TTY, `NO_COLOR` and `TERM`; expands `@file` words. Not available under Fable |

`ParseInput` is plain data, like `RunIo`: `{ Env; Config; ReadFile; ConfigProblems }`, built from `ParseInput.defaults` with pipe-friendly setters.

| | |
|---|---|
| `ParseInput.defaults` | No environment variables, no config, no response files, no config problems |
| `ParseInput.withEnv env` | Resolve environment variables (`Arg.env`, `App.envPrefix`) |
| `ParseInput.withConfig config` | Layer config values under the command line and the environment (see the [Config reference](config.md)) |
| `ParseInput.withResponseFiles read` | Expand `@file` words (`App.responseFiles`) by reading files with `read` |
| `ParseInput.withConfigProblems problems` | Config files that could not be read (rendered), reported as an error unless help or version was asked for |

```fsharp
let input = ParseInput.defaults |> ParseInput.withEnv env |> ParseInput.withConfig config
Command.tryParseIn input argv cmd
```

### Handlers and running

See [Handlers and dispatch](../how-to/handlers-and-dispatch.md).

| Function | Returns | Notes |
|---|---|---|
| `handler f cmd` | `Command` | `f: Context -> int`, the exit code |
| `handlerResult f cmd` | `Command` | `f: Context -> Result<int, HandlerError>`; `Error` prints `error:` / `tip:` to stderr and exits with the error's code |
| `handlerTask` / `handlerTaskResult` / `handlerAsync` / `handlerAsyncResult` | `Command` | A `Task` or `Async` handler; `ctx.Cancel` is cancelled by the first Ctrl+C, a cancelled handler exits 130 |
| `middleware f` / `middlewareHere f` | `Command` | Wrap this command's handler and its subcommands' / only its own: `f: Context -> (Context -> int) -> int`. `middlewareTask`, `middlewareTaskHere`, `middlewareAsync`, `middlewareAsyncHere` take `Task` / `Async`. See [Hooks reference](hooks.md) |
| `before f` / `after f` | `Command` | Persistent hooks: `before: Context -> Result<unit, HandlerError>` (an `Error` stops the run), `after: Context -> int -> int` (changes the exit code) |
| `tryRunIn input argv cmd` / `tryRun argv cmd` | `Result<Invocation, ParseError>` | Pure: parse and pick the handler of the deepest matched command, without running it |
| `runIn io input argv cmd` | `int` | Parse (with `parseIn`) and run with a `RunIo` (env, stdout, stderr, tty flags) and a `ParseInput` (config, `@file` reader); returns the exit code, never exits. Fable-safe |
| `runWith io argv cmd` | `int` | `runIn` with `ParseInput.defaults` |
| `runTaskIn io input argv cmd` / `runAsyncIn io input argv cmd` | `Task<int>` / `Async<int>` | Awaits `Task` and `Async` handlers; subscribes to `io.OnInterrupt` while they run (first press cancels `ctx.Cancel`, second calls `io.Exit 130`). Fable-safe |
| `runTaskWith io argv cmd` / `runAsyncWith io argv cmd` | `Task<int>` / `Async<int>` | The same with `ParseInput.defaults` |
| `run argv cmd` | `int` | `runIn` on the process's I/O and files (`@file` words are expanded); returns the exit code for `main`; waits for a `Task` handler. .NET only |
| `runTask argv cmd` / `runAsync argv cmd` | `Task<int>` / `Async<int>` | `runTaskIn` on the process's I/O (Ctrl+C is `Console.CancelKeyPress`). .NET only |

`Context` has `Leaf`, `Chain`, `Path`, `Command`, `External`, `Cancel`, `Out`, `Err`; `RunIo` has `Env`, `Out`, `Err`, `OutTty`, `ErrTty`, `OnInterrupt`, `Exit`. The `Context` module reads values from the leaf outwards: `get`, `tryGet`, `getAll` (typed keys), `tryString`, `getString`, `getMany`, `flag`, `count`, `contains`. `HandlerError.fail`, `withTip` and `withCode` build errors.

`ParseError.render e` gives plain text; `ParseError.renderWith true e` colours the `error:` and `tip:` prefixes.

## `App`

A program is a command tree plus the settings only the root has. Build the tree with `Command`, lift it once with `App.ofCommand`, and set the rest with `App`: a subcommand is a plain `Command` that has no field for them, so it cannot carry one by mistake.

```fsharp
Command.create "app" |> Command.arg ... |> Command.subcommand ...
|> App.ofCommand |> App.theme Theme.winter |> App.envPrefix "APP" |> App.run argv
```

`App = { Command; Options: AppOptions; Look: Look }`. `Options` is what the author fixes (`EnvPrefix`, `ConfigUnknown`, `ResponseFiles`, `Multicall`, `Completion`, `Plugin`, `HostPlugins`, `Messages`); `Look` is how it is drawn (`Theme`, `ThemeEnv`, `ThemeFlag`, `Colour`, `HelpWidth`, `HelpRenderer`) and can change for a single run (`App.withLook`, as `Flap.Testing` and the terminal's width do). Parsing never reads the look, so `tryParse` gives the same `Matches` and `ParseError` whatever it is.

| Function | Purpose |
|---|---|
| `ofCommand cmd` / `command app` | Lift a tree into a program with the default options and look / the tree of a program |
| `map f app` | Change the tree: `app \|> App.map (Command.arg a)`. Environment variable names of anything new are filled in when `envPrefix` is set |
| `withOptions f` / `withLook f` | Change the `AppOptions` / `Look` record |
| `colour c` | When help and errors are coloured: `ColourChoice.Auto` (default), `Always` or `Never` |
| `theme t` | The colours of help, usage and errors: a `Flap.Console.Theme` such as `Theme.winter`. Subcommands show their help in it. Default `Theme.defaultTheme`. See [Themes](themes.md) |
| `themeFromEnv name` | Let the end user choose the theme by name in the environment variable `name` (`MYAPP_THEME=winter`). It wins over `theme`; an unknown name is ignored |
| `themeFlag id` | Let the end user choose the theme with the option whose id is `id` (`--theme winter`). It is found on the command line before parsing, so help and errors follow it; it wins over `themeFromEnv` and `theme`. `App.check` reports an id that is not an option of the root |
| `helpWidth n` | Wrap help to `n` columns. Without it, `parse` wraps to the terminal width (at most 100) when stdout is a terminal; other parse functions don't wrap |
| `helpRenderer r` | Draw `-h`, `--help` and `help <sub>` with `r: HelpRenderer` (a function from a `HelpContext` and a `HelpPage` to text). See [Draw help yourself](../how-to/custom-help-renderer.md) |
| `messages m` / `messagesOf app` | The text Flap writes itself, from a `Messages` record (see [Messages](messages.md)) / the record an app uses |
| `envPrefix p` | Every option reads `P_<PATH>_<LONG>` (`--port` is `MYAPP_PORT`, `remote add --url` is `MYAPP_REMOTE_ADD_URL`); `Arg.env` wins, `Arg.noEnv` opts out. The names are filled in at once. See [Config reference](config.md#environment-prefix) |
| `configUnknownKeys mode` | What to do with config keys that match no arg: `UnknownConfigKeys.Ignore` (default), `Warn` or `Reject` |
| `responseFiles prefix` / `responseFilesWithDepth prefix depth` | Read `@file` words as response files: one argument per line, nested (8 deep by default), `@@x` is a literal `@x`. `check` rejects an empty prefix, one that starts with `-` or has whitespace, and a depth below 1 (see [Parsing options](parsing-options.md#response-files)) |
| `multicall` | Busybox style: the program name picks the subcommand (`ls` runs `app ls`). `check` rejects it without subcommands (see [Parsing options](parsing-options.md#multicall)) |
| `withCompletionCommand` / `withCompletionCommandWith f` | Add a `completion <shell>` subcommand that prints the completion script (`--instructions` prints how to install it); `f` takes `CompletionOptions.named`, `hidden`, `shells` and `about`. See [Completions reference](completions.md) |
| `plugin host` / `pluginWith f` | Make the program a plugin of `host`: a hidden `--flap-describe` prints its command tree as JSON (`DisplayOutput`), and usage says `app foo` when the host started it. `PluginOptions.forHost`, `minHostApi`, `ownTheme`. See [Plugins reference](plugins.md) |
| `check app` / `debugAssert app` | `Command.check` plus the rules about the settings: the response file prefix, `multicall` without subcommands, two args that read one environment variable, `--flap-describe`. `debugAssert` throws |
| `error app msg` / `errorWith env app msg` / `errorAt path app msg` / `errorAtWith env path app msg` | Like `Command.error` and `errorAt`, with the usage worded by the app's messages; the `With` forms take the environment so a plugin's usage says `app foo` |
| `forProgram argv0 app` | Pure. With `multicall`: the subcommand named by the program name, promoted to the root with the root's options and look; otherwise `app`. `parse`, `run`, `runTask` and `parseWithConfigFiles` apply it to the real `argv[0]` |
| `expandResponseFiles read argv app` | Pure `@file` expansion with your `string -> string option` reader; `tryParseIn` does it for you when its `ParseInput` has a reader |
| `renderErrorWith env outTty errTty app e` | `string`. Draw a `ParseError` as `parseIn` prints it: theme and colour from the look, the environment and the terminals; the app's messages and help renderer |
| `explicitConfigPath env explicitArg argv app` | `string option`. Pure: the config file named by `--config FILE` (or its env variable), found with a lenient parse |
| `tryParse`, `tryParseWith`, `tryParseIn`, `tryParseAll(In)`, `tryParsePartial(In)`, `tryRun(In)`, `parseIn`, `run(In/With)`, `runTask(In/With)`, `runAsync(In/With)`, `parse`, `parseWithConfigFiles`, `run`, `runTask`, `runAsync` | The functions of [Parsing](#parsing) and [Handlers and dispatch](../how-to/handlers-and-dispatch.md), taking an `App`. The `Command` versions of the same names take a plain `Command` and stand for `App.ofCommand` followed by the `App` function: use them to parse with the default settings, or when you only want `Matches` |

## `Arg`

| Function | Purpose |
|---|---|
| `create id` | New argument |
| `short c` / `long l` / `alias l` | Option spellings (`-c`, `--l`); long aliases are listed after the long name in help (`-c, --colour, --color`) |
| `hiddenAlias l` / `shortAlias c` / `visibleShortAlias c` | More spellings: a hidden long alias, a hidden short alias, a short alias that help shows (`-c, -k, --colour`). See [Parsing options](parsing-options.md) |
| `help h` / `valueName n` | Help text / placeholder name |
| `longHelp h` | Longer help for `--help` only; `-h` and completions use `help` (or the first paragraph of `longHelp` when there is no `help`). Paragraphs are separated by a blank line |
| `helpHeading h` | Group under a custom help section |
| `displayOrder n` | Where the arg is listed among the args under its heading: lower first (default 0); ties keep insertion order, or go alphabetical with `Command.sortHelp`. Positionals are listed by index |
| `hideShortHelp` / `hideLongHelp` | Leave the arg out of `-h` only / `--help` only. It still parses and completes. Both together equal `hidden` |
| `hidden` | Hide from help and completions |
| `global'` | Propagate to all subcommands |
| `positional i` | Positional at 1-based index |
| `required` | Must be supplied |
| `defaultValue v` | Value when absent |
| `defaultTyped format v` / `defaultWith f` | A typed default (formatted once) / a default computed when needed (parse time, help, `Command.check`). `defaultOf a` reads it. See [Value parsers](value-parsers.md#defaults) |
| `env name` | Read from environment variable when absent |
| `delimiter c` | Split a value on `c` |
| `possibleValues vs` | Restrict (and complete) to these names; each becomes a `PossibleValue.create` |
| `possibleValue pv` / `possibleValuesWith pvs` | Add one `PossibleValue` / replace the list with these. See [`PossibleValue`](#possiblevalue) |
| `ignoreCase` | Possible values (names and aliases) match in any case; the declared name is stored |
| `hidePossibleValues` / `hideDefaultValue` / `hideEnv` | Leave `[possible values: ..]` (and the `--help` list) / `[default: ..]` / `[env: ..]` out of help |
| `typed p` | Finish the arg as a typed handle `ArgKey<'T>` (sets `parser p`); put it last. See [Typed handles](#typed-handles) |
| `typedWith vp` / `parserWith vp` | Like `typed` / `parser` for a `ValueParser` (`Value.Described.duration`, `Value.describe`): also sets its default value name and completion hint unless the arg has its own |
| `readsStdin` | The value can be `-` (standard input); `Command.check` rejects two such args in one command |
| `parser p` | Check each value with a typed parser `string -> Result<'T, string>` (e.g. `Value.int`) during parsing; a value that does not convert is an `InvalidValue` error (exit code 2). Runs before `validate` |
| `validate f` | Custom `string -> Result<unit, string>` |
| `requires id` / `conflictsWith id` / `requiredUnless id` | Relationships to other args |
| `requiredIfEq id v` / `requiredIfEqAny pairs` / `requiredIfEqAll pairs` | Required when arg `id` has value `v` (any pair / all pairs). Error `MissingRequiredIf`. See [Argument relationships](../how-to/argument-relationships.md) |
| `exclusive` | The arg must be used on its own (only command-line occurrences count; globals are exempt). Error `ExclusiveConflict` |
| `requiredUnlessAll ids` | Required unless all of these args (or groups) are present |
| `requiresIf v id` / `requiresIfs pairs` | When this arg has value `v`, arg or group `id` must be present |
| `defaultValueIf id v d` / `defaultValueIfPresent id d` / `defaultValueIfs rules` | Default `d` when arg `id` has value `v` (or is present); the first match wins over `defaultValue` |
| `group g` | Add to argument group `g` |
| `valueHint h` | Hint for path completion |
| `completer f` | Runtime completer `string -> Candidate list` (see [Completions reference](completions.md)) |
| `completerValues f` | Runtime completer `string -> string list`, without descriptions |
| `directive d` | Tell shells how to treat the candidates: `Directive` with `NoSpace`, `NoFileFallback`, `KeepOrder` |
| `noSpace` / `noFileFallback` / `keepOrder` | Set one directive. Shells ignore what they cannot do (see [Completions reference](completions.md#directives)) |
| `completerWith f` | Runtime completer `CompletionContext -> Candidate list`: sees the args parsed so far, the word, the arg and the subcommand path |
| `completerValuesWith f` | Like `completerWith`, without descriptions |
| `negatable` | A `flag` with a long name also accepts `--no-<long>` (sets false); help shows `--[no-]long`. See [Negatable flags and overrides](../how-to/negatable-flags-and-overrides.md) |
| `overridesWith id` | When given, remove arg or group `id`: the later one wins. Own id keeps the last occurrence of an `append` option |
| `defaultMissingValue v` | Value when the option is given without one (`--color` = `v`); allows 0 values |
| `requireEquals` | Option takes its value only as `--opt=v` / `-o=v` |
| `allowHyphenValues` | Value may start with `-` |
| `trailingVarArg` | Last positional takes everything after its first value verbatim |

### `PossibleValue`

A value an option or positional accepts. Not generic: turning the string into a typed value stays the parser's job (`Value.oneOf`, `Arg.parser`, `Arg.typed`). The type is opaque (build it with `create`), so it can grow without breaking callers. Read it with `.Name`, `.Aliases`, `.Help` and `.Hidden`. See [Possible values](../how-to/possible-values.md).

| Function | Purpose |
|---|---|
| `PossibleValue.create name` | A value with this canonical name (what is stored and shown) |
| `help h` | Description for `--help` and for shells that show completion descriptions |
| `alias a` / `aliases xs` | Other accepted spellings. Can be repeated; not shown in help or completions |
| `hidden` | Accepted, but left out of help, errors, completions and suggestions |

`Arg.resolveValue arg v` is like `Arg.checkValue`, and returns the value to store (the declared name when `v` was an alias or another case).

### Argument kinds

| Function | Action | Values |
|---|---|---|
| `flag` | `SetTrue` | 0 |
| `count` | `Count` (`-vvv`) | 0 |
| `append` | `Append`, repeatable option | 1 per occurrence |
| `manyValues` | `Append` | 1 to unlimited |
| `numArgs min max` | | `min` to `max` (per occurrence for options, total for positionals) |
| `action a` | Set `ArgAction` directly | |

`ArgAction`: `Set`, `Append`, `SetTrue`, `SetFalse`, `Count`, `Help`, `Version`.
`ValueHint`: `AnyPath`, `FilePath`, `DirPath`, `FileWithExt exts`, `Other`.

## `Matches`

| Function | Returns |
|---|---|
| `contains id` | `bool` |
| `tryString id` | `string option` |
| `getString id` | `string` (throws if absent) |
| `getMany id` | `string list` |
| `flag id` | `bool` |
| `count id` | `int` |
| `tryInt` / `tryBool` / `tryFloat id` | `Result<'T option, string>`: `Ok None` if absent, `Error` if unparseable |
| `getInt` / `getBool` / `getFloat id` | `Result<'T, string>` (required) |
| `tryGetWith parse id` / `getWith parse id` / `getManyWith parse id` | Same, with your own parser |
| `tryGet key` | `'T option` for an `ArgKey<'T>`; `None` if absent |
| `get key` | `'T` (throws if absent) |
| `getAll key` | `'T list`, every value (`append`, `manyValues`) |
| `occurrences id` | `string list list`: the values of each appearance on the command line, grouped (see [Parsing options](parsing-options.md#occurrences-and-indices)) |
| `indicesOf id` | `int list`: the argv index of each typed value |
| `occurrenceList id` | `Occurrence list` (`Position`, `Values`, `Indices`) |
| `valueSource id` | `ValueSource option`: `DefaultValue`, `EnvVar`, `CommandLine` |
| `subcommand` | `(string * Matches) option` |
| `trySubcommand name` | `Matches option` |
| `externalArgs` | Tokens given to an external subcommand |

## Typed handles

`Arg.typed p` returns an `ArgKey<'T> = { Arg: Arg; Parse: string -> Result<'T, string> }`. Add it with
`Command.argKey key`, and read it with `Matches.get` / `tryGet` / `getAll`:

```fsharp
let port = Arg.create "port" |> Arg.long "port" |> Arg.defaultValue "8080" |> Arg.typed Value.int
let cmd = Command.create "app" |> Command.argKey port
let p : int = Command.parse argv cmd |> Matches.get port
```

The value is checked while parsing, so a value that does not convert is a usage error (exit code 2), and
reading it cannot fail. No reflection is involved: the key holds your parser function and runs it on the stored string.

## `Value` parsers

`Value.string`, `int`, `int64`, `uint`, `uint64`, `float`, `decimal`, `bool` (`true/yes/1/on`, `false/no/0/off`),
`oneOf [ "a", A; "b", B ]`, `guid`, `ipv4`, `uri`, `duration`, `timeSpan`, `date`, `dateTime`, `dateTimeOffset`, `size`, `file`, `dir`,
`existingFile fs`, `existingDir fs` and `fileOrStdin` (`-` is `Input.Stdin`). Each is `string -> Result<'T, string>`.
Combinators build your own: `map`, `andThen` / `bind`, `filter pred message`, `mapError`, `range lo hi`, `atLeast`, `atMost`.
`Value.describe` and `Value.Described.*` bring a default value name and completion hint (`Arg.typedWith`). Accepted
formats, grammars and messages are in [Value parsers](value-parsers.md); to write your own, see
[Write your own value parser](../how-to/write-a-value-parser.md).

## `ParseError`

| Case | Meaning |
|---|---|
| `DisplayHelp request` / `DisplayVersion text` | Help or version requested (exit code 0). `DisplayHelp` carries a `HelpRequest` (the `HelpPage`), drawn when the error is rendered; `DisplayVersion` carries its plain text |
| `DisplayOutput` | Text to print before exiting with code 0: the completion script or install instructions of the built-in `completion` subcommand, a plugin's `--flap-describe` answer |
| `MissingRequired`, `MissingValue`, `MissingSubcommand` | Something required is absent |
| `AmbiguousSubcommand` | An abbreviated subcommand (`Command.inferSubcommands`) that fits several subcommands, with their names |
| `ResponseFileError` | A `@file` that cannot be read, includes itself or is nested too deeply (`App.responseFiles`): path, reason, usage |
| `AmbiguousArgument` | An abbreviated long option (`Command.inferLongArgs`) that fits several options, with the candidates |
| `UnknownArgument`, `UnknownSubcommand` | Unrecognised input, with an optional suggestion; `UnknownArgument` also has an optional `tip` (see [Parsing options](parsing-options.md#unknown-short-flags)) |
| `InvalidValue`, `TooManyValues`, `TooFewValues` | Bad values. `InvalidValue(arg, value, reason, suggestion, usage)` has an optional did-you-mean for a value outside the possible values |
| `RequiresEquals` | An option with `requireEquals` was given a separate value; carries the `--opt=value` tip |
| `ArgumentConflict`, `MissingRequiredBy` | `conflictsWith` / `requires` violations |
| `ExclusiveConflict(arg, usage)` | An `exclusive` arg was used with another arg or a subcommand |
| `MissingRequiredIf(arg, reason, usage)` | A conditionally required arg is missing (`requiredIfEq`, `requiredUnlessAll`, `requiresIf`); `reason` is e.g. `required when '--mode' is 'remote'` |
| `GroupConflict`, `GroupRequired` | Group violations |
| `Custom(message, tip, usage)` | An error raised by the app (`Command.error`) or a `Command.validate` validator. `ParseError.withTip` sets the tip |
| `DefinitionError` | The command definition is invalid |

A `ParseError` is data: nothing in it is coloured or themed. Every case that shows usage carries an `ErrorUsage` (the usage line as a `HelpUsage`), built when the error is raised and drawn when it is rendered, wrapped to the width of the `HelpContext`. `ParseError` supports `=`; two `HelpRequest`s are equal when they name the same command path and help variant.

| Function | Notes |
|---|---|
| `ParseError.renderUsing renderer ctx e` | Draw an error, with the usage line and requested help drawn as the `HelpContext` `ctx` says: its `Theme` (already converted to the terminal's colour level; `Theme.plain` for plain text), `Width` and `Messages`. `renderer` is the app's `HelpRenderer` (`None` = built-in layout) |
| `ParseError.renderMessages messages theme e` | `renderUsing None` with no width |
| `ParseError.renderThemed theme e` / `renderWith colour e` / `render e` | The same in English, in a theme / in the default theme or plain / plain. Help uses the built-in layout |
 What `Command.parse` prints: the theme of the stream (stdout for help and other exit-0 output, stderr for errors) from `ColourChoice`, the environment and the terminals, with the command's messages and help renderer |
| `ParseError.exitCode e` | `0` for help, version and other output, `2` otherwise |

## `Help`

Help is drawn when it is rendered (see `ParseError`), so colour is decided then, not while parsing.

| Function | Notes |
|---|---|
| `usage path cmd` / `usageWith colour path cmd` | The `Usage: ...` line, plain or coloured. Required options are spelled out: `app --name <NAME> [OPTIONS] <INPUT>` |
| `usageWithGlobals colour path cmd globals` | Same, including the required global args the command inherits |
| `render path cmd globals long` / `renderWith colour path cmd globals long` | Full help text, plain or coloured |
| `usageThemed theme path cmd` / `usageWithGlobalsThemed theme path cmd globals` / `renderThemed theme path cmd globals long` | The same, drawn in a `Theme` (already converted to the terminal's colour level; `Theme.plain` gives plain text). The `colour: bool` versions use the default theme |

| `page long path cmd globals` / `pageWith includeHidden long path cmd globals` | The help of a command as data: a `HelpPage` of usage, texts and `HelpGroup`s of `HelpArg` / `HelpCommand`. See the [help model reference](help-model.md) |
| `renderPage ctx page` | Flap's own renderer for a page (a `HelpRenderer`); `render*` draw `page` with it |
| `show theme path cmd globals long` | Help as `-h` prints it: through the command's `helpRenderer`, or `renderPage` |

`Command.tryParse*`/`parse*` use these for you; call them directly only to render help yourself.

## Config

See the [Config reference](config.md).

| Function | Notes |
|---|---|
| `Arg.configKey key` / `noConfig` / `hideConfigKey` / `noEnv` | The key relative to the command's section; never read from config; hide `[config: ..]`; no automatic env var |
| `Arg.configFile` | `--config <FILE>` (global, not read from config, completes `.json` / `.yaml` / `.yml`) |
| `Config.ofList origin pairs` / `add` / `layer` / `tryFind` / `keys` / `unknownKeys` | `Config` is flat dotted keys with values and an origin |
| `ConfigFiles.parseJson` / `parseYaml` / `parse` / `loadFile` | Text or a file to a `Config`; errors are `ConfigError` (`ConfigError.render`) |
| `ConfigSearch.defaultFor app` / `defaultWith env os app` / `layer` / `load` | Where config files are looked for |
| `Dirs.configDirWith` / `dataDirWith` / `cacheDirWith` / `systemConfigDirWith` (and `configDir` ... on .NET) | XDG and `%APPDATA%` directories of an app |
| `ValueSource.Config origin` | In `Matches.valueSource`: the value came from config |

## `Output`

`--output table|json|yaml|csv|tsv|markdown` for a command that prints rows (uses `Flexi.Json` and `Flexi.Yaml`). See [Style and export tables](../how-to/style-and-export-tables.md#output-format-option). `OutputFormat` is `Table | Json | Yaml | Csv | Tsv | Markdown`, used qualified.

| Function | Returns | Notes |
|---|---|---|
| `Output.names` | `string list` | The format names, for `Arg.possibleValues` |
| `Output.format s` | `Result<OutputFormat, string>` | Case-insensitive; `md` is `markdown` |
| `Output.parser` | `ValueParser<OutputFormat>` | For `Arg.typedWith`; value name `FORMAT` |
| `Output.render format width table` | `string` | Raw values; only `Table` uses `width`; no trailing newline |
| `Output.renderWith source format width table` | `string` | `source` is `RawValues` or `DisplayText` |
| `Output.renderFor glyphs format width table` / `Output.renderWithGlyphs source glyphs format width table` | `string` | The `table` format with a `GlyphSet` (`term.Glyphs`): ASCII border and `...` for a cut cell with `GlyphSet.Ascii`; the other formats are unchanged |
| `Output.toJson table` / `Output.toJsonWith source table` | `JsonValue` | An array of objects keyed by `Table.key` or the header |
| `Output.toYaml table` / `Output.toYamlWith source table` | `YamlValue` | A sequence of mappings |

## `Flap.Console`

A separate package with no dependency on `Flap` (`Flap` uses it for coloured help). Namespace `Flap.Console`. See [Colour console output](../how-to/colour-output.md) for usage.

### `Color` and `Style`

`ColourLevel`: `NoColour | Colour16 | Colour256 | TrueColour`.

`Color`: `Black`, `Red`, `Green`, `Yellow`, `Blue`, `Magenta`, `Cyan`, `White`, their `Bright*` variants, `Ansi256 of byte` (xterm palette index) and `Rgb of byte * byte * byte`.

| Function | Returns | Notes |
|---|---|---|
| `Color.tryHex text` | `Color option` | `#rrggbb`, `rrggbb`, `#rgb` or `rgb` to `Rgb` |
| `Color.tryName text` | `Color option` | The 16 ANSI names, case-insensitive; `bright-red`, `bright red`; `gray`/`grey` is bright black |
| `Color.tryParse text` | `Color option` | A name, hex, or `ansi256:N` (0 to 255) |
| `Color.toRgb c` | `byte * byte * byte` | xterm values for the 16 standard colours and the 256 palette |

`Style` is a record `{ Fg; Bg; Bold; Underline; Dim; Italic; Inverse; Strikethrough; Hidden; Blink; Overline }` (colours are `Color option`, the rest `bool`). Build it from `Style.empty`.

| Function | Returns | Notes |
|---|---|---|
| `Style.empty` | `Style` | Changes nothing |
| `Style.fg c` / `Style.bg c` | `Style -> Style` | Foreground / background colour |
| `Style.bold` / `underline` / `dim` / `italic` / `inverse` / `strikethrough` / `hidden` / `blink` / `overline` | `Style -> Style` | Text attributes. `hidden`, `blink` and `overline` are not supported by every terminal |
| `Style.render style text` | `string` | Always emits ANSI codes and ends with a reset (`ESC[0m`). Resets already inside `text` (nested styles) are followed by the opening codes again, so the outer style continues. An empty style or empty text is returned unchanged |
| `Style.renderIf enabled style text` | `string` | Plain `text` when `enabled` is false |

### `Paint`

`string -> string` shortcuts that always emit ANSI codes: `black`, `red`, `green`, `yellow`, `blue`, `magenta`, `cyan`, `white`, `bold`, `underline`, `dim`, `italic`, `inverse`, `strikethrough`.

### `Markup`

A small markup language mapped onto `Style` (see [Markup](../how-to/markup.md) for the syntax). Pure.

Types: `MarkupSpan = { Text: string; Style: Style; Icon: Symbol option }`, `MarkupError` (`UnknownTag`, `BadColour`, `EmptyTag`, `UnterminatedTag`, `UnclosedTag`, `StrayClose`, `MismatchedClose`, `StrayBracket`, `BadLink`, `UnknownIcon`; each carries its 0-based position) and `MarkupOptions` (`MarkupLevel`, `MarkupLinks`, `MarkupGlyphs`, `MarkupTheme`; build with `MarkupOptions.create level |> withLinks |> withGlyphs |> withTheme`). `[link=url]text[/]`, `[link]url[/]` and `[icon=name]` are described in [Links and symbols](links-and-symbols.md#markup).

| Function | Returns | Notes |
|---|---|---|
| `Markup.tryParse text` | `Result<MarkupSpan list, MarkupError>` | Strict: the first problem is an error |
| `Markup.parse text` | `MarkupSpan list` | Lenient: invalid constructs stay as literal text, open tags apply to the end. Never throws |
| `Markup.describe error` | `string` | e.g. `unknown tag 'foo' at 5` |
| `Markup.escape text` | `string` | `[` becomes `[[`, `]` becomes `]]`. Use on untrusted text |
| `Markup.render level text` | `string` | Lenient. ANSI text with colours downgraded to `level`; plain at `NoColour` |
| `Markup.tryRender level text` | `Result<string, MarkupError>` | Strict `render` |
| `Markup.renderSpans level spans` | `string` | Render already parsed spans (links as `text (url)`, icons in Unicode) |
| `Markup.renderWith options text` / `tryRenderWith` / `renderSpansWith options spans` | `string` / `Result` | Render with links as OSC 8 or `text (url)`, icons in the glyph set and an optional theme |
| `Markup.wrapWith options width text` / `wrapIndentedWith options initial subsequent width text` | `string list` | `wrap` rendered with `options`; a link that wraps stays linked on each line |
| `Markup.link url text` | `string` | A `[link=...]` tag from untrusted input: escaped, control characters removed, just the text when the URL is unsafe |
| `Terminal.printMarkup term text` / `Terminal.printlnMarkup term text` | `unit` | See `Terminal` below |
| `Markup.wrap level width text` | `string list` | Renders for `level`, then word-wraps like `Width.wrap`; an open style is re-applied on each line |
| `Markup.wrapIndented level initial subsequent width text` | `string list` | Like `wrap` with a plain-text hanging indent |
| `Markup.strip text` | `string` | Text without tags, escapes resolved |
| `Markup.width text` | `int` | Display width of the stripped text |

### `Capability` and `Terminal`

| Function | Returns | Notes |
|---|---|---|
| `Capability.colourLevel env isTty` | `ColourLevel` | Pure. `NoColour`, `Colour16`, `Colour256` or `TrueColour` from the `env` lookup (`NO_COLOR`, `FORCE_COLOR`, `CLICOLOR_FORCE`, `CLICOLOR`, `TERM`, `COLORTERM`, `WT_SESSION`, ...). See [Colour output](../how-to/colour-output.md#respect-no_color-pipes-and-dumb-terminals) for the precedence |
| `Terminal.print term style text` / `Terminal.println term style text` | `unit` | Writes `Style.renderAt term.ColourLevel style text` (plain when colour is off) via `term.Write`; `println` adds a newline. Compiles under Fable |
| `Terminal.markup term markup` | `string` | `Markup.renderWith (Terminal.markupOptions term) markup`: the terminal's colours, links, glyphs and theme, for spinner messages, progress labels and table cells. Compiles under Fable |
| `Terminal.markupOptions term` | `MarkupOptions` | The terminal's level, `Links`, `Glyphs` and theme |
| `Terminal.printMarkup term markup` / `Terminal.printlnMarkup term markup` | `unit` | Writes `Terminal.markup term markup` (plain when colour is off) via `term.Write`; `println` adds a newline. Compiles under Fable |
| `Terminal.link term url text` / `Terminal.printLink term url text` | `string` / `unit` | A hyperlink in the theme's `Link` style, or `text (url)`. See [Links and symbols](links-and-symbols.md) |
| `Terminal.withLinks links term` / `Terminal.withGlyphs glyphs term` / `Terminal.withColour level term` | `Terminal` | Force hyperlinks on or off, the glyph set, or the colour level (`NoColour` for a `--no-color` option; sets `SupportsColour` too) |
| `Terminal.symbol term symbol` | `string` | A `Symbol` in the terminal's glyphs and theme |
| `Terminal.size term` / `Terminal.withSize w h term` / `Terminal.resizable w h term` / `Terminal.noResize` / `Terminal.watchResize handler` | | `Terminal` has `Height` and `OnResize` next to `Width`. See [Terminal, size and recording](terminal-and-recording.md) |
| `Recording.capture term` / `Recording.tee term` and `Recording.plain` / `html` / `htmlPage` | `Recorder` / `string` | Record what is written to a terminal and export it. See [Terminal, size and recording](terminal-and-recording.md) |
| `Ansi.toHtml options text` / `Ansi.toHtmlPage options text` / `Ansi.toPlain text` | `string` | ANSI text to an HTML snippet, a standalone page or plain text. Pure. See [Export output to HTML](../how-to/export-output-to-html.md) |
| `Capability.supportsLinks env isTty level` / `Capability.glyphSet env isWindows` | `bool` / `GlyphSet` | Pure detection; the rules are in [Links and symbols](links-and-symbols.md) |
| `Terminal.colourLevel ()` | `ColourLevel` | .NET only. `Capability.colourLevel` for stdout |
| `Color.downgrade level c` | `Color option` | Pure. The colour a terminal at `level` can show; `None` at `NoColour` |
| `Style.renderAt level style text` | `string` | Like `render`, with colours downgraded to `level`; plain text at `NoColour`. A link is written as `text (url)`; `Style.renderFor level links style text` writes it as OSC 8 when `links` |
| `Style.link url style` | `Style` | Sets `Style.Link` (see [Links and symbols](links-and-symbols.md)) |
| `Capability.supportsColour isTty noColor term` | `bool` | Pure. False when not a TTY, when `noColor` is `Some` non-empty (`NO_COLOR`), or when `term` is `Some "dumb"` |
| `Terminal.supportsColour ()` | `bool` | .NET only (not under Fable). `Terminal.colourLevel () <> NoColour` (reads `Console.IsOutputRedirected` and the environment) |
| `Capability.supportsAnimation isTty term` | `bool` | Pure. False when not a TTY or when `term` is `Some "dumb"`. `NO_COLOR` does not affect it |
| `Terminal.isOutputTty ()` / `Terminal.isErrorTty ()` | `bool` | .NET only. Whether stdout / stderr is a terminal |
| `Terminal.system ()` | `Terminal` | .NET only. The real stdout terminal, for data such as tables (see below) |
| `Terminal.stderr ()` | `Terminal` | .NET only. The real stderr terminal, for spinners, progress and prompts. TTY and colour are decided from stderr |

`Terminal` is also a record, so output can be faked or implemented for another platform. It compiles under Fable.

| Field | Type | Notes |
|---|---|---|
| `Write` | `string -> unit` | Writes text as given, no newline added |
| `Width` | `unit -> int` | Current width in columns (`system`/`stderr` fall back to 80) |
| `IsTty` | `bool` | Interactive: a terminal and `TERM` not `dumb` (`system`/`stderr` use `Capability.supportsAnimation` on their own stream) |
| `SupportsColour` | `bool` | `ColourLevel <> NoColour` (from `Capability.colourLevel` on the stream in `system`/`stderr`) |
| `ColourLevel` | `ColourLevel` | How many colours the stream supports |
| `Links` | `bool` | Whether to write hyperlinks (OSC 8) rather than `text (url)` (from `Capability.supportsLinks` in `system`/`stderr`; `Terminal.withLinks` sets it) |
| `Glyphs` | `GlyphSet` | `Unicode` or `Ascii` (from `Capability.glyphSet` in `system`/`stderr`; `Terminal.withGlyphs` sets it). The driver, `Multi` and prompts follow it |
| `Theme` | `Theme` | The theme prompts and the driver draw with; `Terminal.withTheme theme term` sets it. `system`/`stderr` use `Theme.defaultTheme`. See [Themes](themes.md) |

### Links and symbols

Hyperlinks (OSC 8) and symbols with an ASCII fallback. The detection rules, the symbol table and every function are in the [Links and symbols reference](links-and-symbols.md); the short version:

| Function | Returns | Notes |
|---|---|---|
| `Style.link url style` | `Style` | Text with this style is a link; an unsafe URL gives no link. `Style.renderFor level links style text` writes it |
| `Link.create url text`, `Link.render enabled link`, `Link.tryUrl url` | `Link`, `string`, `string option` | Checked URL and text, OSC 8 or `text (url)` |
| `Symbols.glyph glyphs symbol` | `string` | `✔ ✘ ⚠ ℹ 💡 • → … ❯ › ◉ ◯` or `OK x ! i * * -> ... > > (x) ( )` |
| `Symbols.paint level theme glyphs symbol` | `string` | The glyph in its theme element's style |
| `Width.truncateWith ellipsis width text` | `string` | `truncate` with another ellipsis |
| `Spinner.forGlyphs`, `Progress.styleFor`, `Line.forGlyphs`, `Line.renderFor`, `Multi.renderFor` | | ASCII spinners, bars, icons and group lines for `GlyphSet.Ascii` |
| `Table.forGlyphs`, `Panel.forGlyphs`, `TreeOptions.forGlyphs`, `BulletOptions.forGlyphs`, `Divider.forGlyphs` | same type | ASCII borders, guides and bullets for `GlyphSet.Ascii`; unchanged for `GlyphSet.Unicode` |

### `Theme`

A style for each element of console output (`Header`, `Literal`, `Placeholder`, `Muted`, `Accent`, `Success`, `Warning`, `Failure`, `Info`, `Tip`, `Link`), seven named themes and builders for your own. See [How to theme console output](../how-to/themes.md) and the [Themes reference](themes.md) for every function, element and named theme.

### `Key` and `TerminalInput`

The input side of a terminal, used by the prompts. Like `Terminal`, a record of functions that can be faked; it compiles under Fable (only `system` is .NET only). Its field names differ from `Terminal`'s, so literals of both infer without annotations.

| Member | Type | Notes |
|---|---|---|
| `Key` | union | `Character of char`, `Enter`, `Escape`, `Backspace`, `Delete`, `Tab`, `Up`, `Down`, `Left`, `Right`, `Home`, `End`, `PageUp`, `PageDown`, `Ctrl of char` (lower case: Ctrl+C is `Ctrl 'c'`). Always qualified: `Key.Enter` |
| `TerminalInput.IsInputTty` | `bool` | stdin is a terminal and `TERM` is not `dumb` |
| `TerminalInput.ReadKey` | `unit -> Key option` | Next key press; `None` at the end of the input. Only valid when `IsInputTty` |
| `TerminalInput.ReadLine` | `unit -> string option` | Next line; `None` at the end of the input. Works for pipes |
| `TerminalInput.scripted isTty keys lines` | `TerminalInput` | Pure. Hands out the given keys and lines, then `None` |
| `TerminalInput.typeText text` | `Key list` | One `Key.Character` per character |
| `TerminalInput.system ()` | `TerminalInput` | .NET only. The real stdin. While a key is awaited Ctrl+C arrives as `Ctrl 'c'` rather than ending the process; the setting is put back after each read |
| `Terminal.isInputTty ()` | `bool` | .NET only. Whether stdin is a terminal (not redirected) |

### `Ask` (prompts)

Pure state machines with a thin driver. See [Prompts](../how-to/prompts.md). `Ask.run`, `update` and `view` compile under Fable; `system` is .NET only.

| Member | Type | Notes |
|---|---|---|
| `Ask.system ()` | `PromptEnv` | .NET only. Output `Terminal.stderr ()`, input `TerminalInput.system ()`, `NonInteractive.UseDefault`, `IsCi` from `CI` |
| `Ask.env output input` | `PromptEnv` | `UseDefault`, not CI. For tests and other platforms |
| `Ask.withNonInteractive policy env` / `Ask.withCi isCi env` | `PromptEnv` | Change the policy / the CI flag |
| `Ask.isCi lookup` | `bool` | Pure. `CI` set to anything but empty, `0` or `false` |
| `Ask.text env cfg` | `Result<'T, PromptError>` | Text prompt (`cfg` from `Ask.Text.config`) |
| `Ask.select env cfg` | `Result<'a, PromptError>` | Pick one item (`cfg` from `Ask.Select.config message label items`) |
| `Ask.multiSelect env cfg` | `Result<'a list, PromptError>` | Pick any number, in list order (`Ask.MultiSelect.config message label items`) |
| `Ask.password env cfg` | `Result<string, PromptError>` | Secret input, masked by default (`cfg` from `Ask.Password.config message`). Never defaulted: no terminal is `NotInteractive` |
| `Ask.editor env cfg` | `Result<string, PromptError>` | .NET only. Press Enter, edit a temp file in `$VISUAL` / `$EDITOR`, get the text back (`cfg` from `Ask.Editor.config message`). Needs a terminal |
| `Ask.confirm env cfg` | `Result<bool, PromptError>` | Yes/no (`cfg` from `Ask.Confirm.config message defaultValue`) |
| `Ask.toggle env cfg` | `Result<bool, PromptError>` | Yes/no as two highlighted labels (`cfg` from `Ask.Toggle.config message defaultValue`) |
| `Ask.ifMissing value ask` | `Result<'T, PromptError>` | `Ok v` for `Some v`, otherwise `ask ()`. Arg or prompt |
| `Ask.run env machine` | `Result<'a, PromptError>` | Run any `PromptMachine` |
| `Ask.describe error` | `string` | A sentence for a `PromptError` |
| `Ask.Text.config message` | `Config<string>` | Then `withDefault`, `withParser (string -> Result<'U, string>)`, `masked char`; `nonEmpty` is a ready-made parser |
| `Ask.Text.init` / `update cfg key state` / `view cfg level width state` | | The pure state machine: edit the buffer or parse on Enter, and the lines to draw |
| `Ask.Select.withDefault index` / `withPageSize rows` / `withFilter` | `Config<'a>` | Start item (and the non-interactive answer); rows per page (default 7); typing filters (case-insensitive substring, start-of-label matches first) |
| `Ask.MultiSelect.withSelected predicate` / `withPageSize` / `withFilter` | `Config<'a>` | Items selected at the start (and the non-interactive answer); as for `Select` |
| `Ask.Select.withMatcher score` / `Ask.MultiSelect.withMatcher score` | `Config<'a>` | Score the typed filter with `score: query -> label -> int option` (`None` hides the item, best first); default `Viewport.containsScore`, fzf-style with `Viewport.searchScore` |
| `Ask.Select.withWrap` / `Ask.MultiSelect.withWrap` | `Config<'a>` | Wrap a label too wide for the terminal onto more lines (indented under its text) instead of cutting it with `…` |
| `Ask.Select.visible cfg query` / `Ask.MultiSelect.visible cfg query` | `(int * 'a) list` | The items in view for a filter query, with their index in `Items`, best match first |
| `Ask.usesKeys env` | `bool` | Whether `Ask.run` asks with key presses in `env` (terminals to read and draw on, not CI unless the policy is `NonInteractive.Ask`); such a prompt leaves one line behind |
| `Ask.Select` / `Ask.MultiSelect` `init`, `update`, `view`, `machine` | | The pure state machines. Keys: arrows, PageUp/PageDown, Home/End, Enter; Space and Ctrl+A in multi-select |
| `Ask.Password.withMask char` / `silent` / `withConfirm` / `withConfirmMessage text` / `withValidation f` | `Config` | Mask character, no echo, ask twice (and how), reject weak answers |
| `Ask.Editor.withInitial text` / `withExtension ext` | `Config` | .NET only. Starting text; temp file extension (with the dot) |
| `Ask.Editor.command lookup isWindows` / `split command` / `edit launcher command cfg` / `askWith launcher command env cfg` | | .NET only. Pick the editor command, split it into program and arguments, edit a file through a `Launcher`, or run the whole prompt with one (tests) |
| `Ask.Password.init` / `update` / `view` / `machine` | | The pure state machine: validation, then the confirmation step |
| `Ask.Confirm.config`, `hint`, `update`, `view` | | `[Y/n]` / `[y/N]`; `y`/`n` answer at once |
| `Ask.Toggle.config`, `withLabels yes no`, `update`, `view` | | Arrows, `h`/`l` and Tab move the highlight, Enter takes it; `y`/`n` answer at once |
| `Viewport.windowStart count page cursor` | `int` | The first row of the `page`-row window that keeps `cursor` in view, roughly centred; 0 when everything fits. Pure, shared by the select prompts and reusable by other list widgets |
| `Viewport.windowLines linesOf budget page count cursor` | `int * int` | The window when rows take different numbers of lines (`linesOf i`): its first row and how many rows, at most `page` rows and `budget` lines, the cursor row near the middle and always in. With one-line rows, `windowStart`'s window. Pure |
| `Viewport.navigate page count cursor key` | `int option` | The new cursor for Up/Down (wrapping), PageUp/PageDown (clamped), Home or End; `None` for any other key or an empty list |
| `Viewport.filter label items query` | `(int * 'a) list` | Items (with their index in the full list) whose label contains `query`, case-insensitively, prefix matches first; empty query keeps all |
| `Viewport.rank score label items query` | `(int * 'a) list` | Items `score query label` accepts, best score first, ties in list order; a blank query keeps all |
| `Viewport.containsScore query text` | `int option` | The score of `filter`: 1 for a prefix, 0 for a match inside, `None` otherwise (case-insensitive) |
| `Viewport.searchScore query text` / `Viewport.search label items query` | `int option` / `(int * 'a) list` | fzf-style search: space-separated terms that must all match; plain terms fuzzy, `'exact`, `^prefix`, `suffix$`, `^whole$`, `!not`; consecutive characters and word starts score higher |
| `Viewport.clamp lo hi v` | `int` | `v` limited to `lo`..`hi` |
| `EditBuffer` (`{ Text; Cursor }`) | record | One line of text being edited. `Cursor` is a grapheme index (`0`..number of graphemes), so it is never inside an emoji sequence or a letter with its combining marks, and does not depend on UTF-16 length or column width. Every function clamps an out-of-range cursor |
| `EditBuffer.empty` / `ofText text` / `clear` / `length` / `clamp` | | A new buffer (`ofText` puts the cursor at the end), its number of graphemes, and the cursor limited to range |
| `EditBuffer.insert text buffer` | `EditBuffer` | Insert at the cursor (a typed character or a paste) and move after it. Line breaks and tabs become a space; escape sequences and other control characters are dropped |
| `EditBuffer.backspace` / `delete` | `EditBuffer` | Delete the grapheme before or after the cursor |
| `EditBuffer.left` / `right` / `toStart` / `toEnd` | `EditBuffer` | Move the cursor by a grapheme, or to either end |
| `EditBuffer.wordLeft` / `wordRight` / `deleteWordLeft` / `deleteWordRight` | `EditBuffer` | Move over or delete a word: a run of letters and digits; spaces, punctuation, symbols and emoji separate words, however many in a row |
| `EditBuffer.killToEnd` / `killToStart` | `EditBuffer` | Delete from the cursor to the end, or from the start to the cursor |
| `EditBuffer.cursorColumn buffer` | `int` | The display column of the cursor (a wide character is two columns) |
| `EditBuffer.window room buffer` | `string * int` | The text to draw in a field `room` columns wide with the cursor in view, and the cursor's column in it. Never cuts a wide character |
| `EditBuffer.windowFrom start room buffer` | `int * string * int` | The same, but scrolls only as far as it must from the grapheme `start` the last window began with, and returns the new start to keep in the model |

| Type | Cases |
|---|---|
| `PromptError` | `Cancelled`, `EndOfInput`, `NotInteractive of string`, `EditorFailed of string` |
| `NonInteractive` | `UseDefault`, `Fail`, `Ask` |
| `PromptEnv` | `Output: Terminal`, `Input: TerminalInput`, `NonInteractive`, `IsCi` |
| `PromptStep<'state, 'a>` | `Continue of 'state`, `Done of 'a`, `Abort` |
| `PromptMachine<'state, 'a>` | `Title`, `Init`, `Update: int -> int -> Key -> 'state -> PromptStep` (width, height, key, state), `View: Look -> int -> int -> 'state -> string list` (look, width, height, state), `Answer`, `Fallback`, `HideCursor`, `Reset`. On a pipe the height is `Int32.MaxValue` |
| `EchoMode` | `Plain`, `Masked of char`, `Silent` |

### `Width`

ANSI-aware display widths. Escape sequences and combining marks count as 0 columns, East Asian wide characters and emoji as 2. See [Tables](../how-to/tables.md).

| Function | Returns | Notes |
|---|---|---|
| `Width.display s` | `int` | Columns the text occupies, measured by grapheme cluster (ZWJ emoji, flags, VS15/VS16, skin tones and combining marks included). See [How display width is measured](../explanation/how-width-is-measured.md) |
| `Width.graphemes s` | `string list` | The grapheme clusters of the text; escape sequences come back whole |
| `Width.displayAmbiguous wide s` / `Width.ambiguousWide` | `int` / `bool` | Measure with East Asian Ambiguous characters one or two columns wide; the setting (also `FLAP_AMBIGUOUS_WIDE=1`) for `display` |
| `Width.takeColumns n s` / `Width.takeEndColumns n s` | `string` | The start / end of the text that fits in `n` columns, cut between clusters |
| `Width.sliceColumns start n s` | `string` | The `n` columns from `start` (scrolling sideways): colour and link escapes kept, half a wide character at either edge becomes a space |
| `Width.expandTabs tabWidth s` | `string` | Tabs to spaces up to the next tab stop, counting display columns |
| `Width.dropLastGrapheme s` | `string` | The text without its last cluster (what Backspace deletes) |
| `Width.stripAnsi s` | `string` | Removes escape sequences |
| `Width.truncate max s` | `string` | At most `max` columns, ending in `…` if cut; keeps escapes and trailing resets |
| `Width.pad align width s` | `string` | Pads to `width` with spaces. `Align` is `Left`, `Right` or `Centre` |
| `Width.wrap width s` | `string list` | Word-wraps to `width` columns. `\n` starts a paragraph, long words are broken by columns, open styles are reset and re-applied across breaks. See [Wrap text](../how-to/wrap-text.md) |
| `Width.wrapIndented initial subsequent width s` | `string list` | Like `wrap`, with an indent for the first line and a hanging indent for the rest (both count towards `width`) |

### `Table`

See [Tables](../how-to/tables.md), [Style and export tables](../how-to/style-and-export-tables.md) and the [Tables reference](tables.md) for borders, styles, separators, footer, title, caption, padding, expand, structured output and every new type. Types: `Border` (`Ascii`, `Unicode`, `NoBorder`, `Described of BorderChars`), `Overflow` (`Truncate`, `Wrap`), `Column` `{ Header; Align; MinWidth; MaxWidth; Overflow; Key; Grow; Percent }`, `Table` `{ Columns; Rows; Border; ShowHeader; Values; Title; TitleAlign; Caption; CaptionAlign; Footer; Separators; Padding; Layout }`.

| Function | Returns | Notes |
|---|---|---|
| `Table.empty` | `Table` | No columns; renders `""`. Defaults to `Unicode` with a header |
| `Table.column header` | `Table -> Table` | Appends a left-aligned column |
| `Table.alignAs col align` | `Table -> Table` | 0-based column index |
| `Table.maxWidth col w` / `Table.minWidth col w` | `Table -> Table` | Bounds when fitting to a width |
| `Table.wrapCol col` | `Table -> Table` | Wrap the column's cells onto several lines instead of truncating them. Newlines in the cell are honoured |
| `Table.overflowAs col o` | `Table -> Table` | `Truncate` (the default) or `Wrap` |
| `Table.row cells` / `Table.rows rows` | `Table -> Table` | Missing cells render empty, extras are dropped |
| `Table.border b` / `Table.noHeader` | `Table -> Table` | `b` is `Ascii`, `Unicode`, `NoBorder` or a preset: `Border.rounded`, `heavy`, `double`, `minimal`, `horizontal`, `markdown` |
| `Table.renderStyled style theme level table width` | `string` | Like `render`, coloured per a `TableStyle` (header, border, title, caption, footer, column, cell); equals `render` at `NoColour` |
| `Table.renderThemed theme level table width` | `string` | Like `render`, with the header in the theme's `Header` style and the borders in `Muted`; equals `render` at `NoColour` |
| `Table.render table width` | `string` | Lines joined with `\n`, no trailing newline. Overflowing cells truncate with `…` in `Truncate` columns (newlines become a space) and wrap in `Wrap` columns, which makes the row several lines. Wrap columns shrink first when fitting; see [Tables](../how-to/tables.md#how-width-is-shared) |

### `Block`, `Panel`, `Tree`, `Divider`, `Bullets`, `Region` (layout)

Pure renderers that return strings and take the width, all ANSI-aware and wide-character aware. See the [Layout reference](layout.md) for every function with rendered examples, and [Compose layouts](../how-to/compose-layouts.md).

| Module | What it does |
|---|---|
| `Block` | `lines`, `width`, `height`, `padTo`, `rectangle`, `indent`, `margin`, `joinH` (`VAlign`: `Top`, `Middle`, `Bottom`), `joinV`, `columns`, `fit`, `fitLines`, `grid`, `gridCells` (`cell`, `span`, `fullRow`), `titledRule`; `GridOptions` (`defaults`, `columns`, `maxColumns`, `equal`, `content`, `fill`, `gap`, `rowGap`, `valign`, `align`, `noWrap`), `GridColumns` (`Auto`, `Count`), `GridSizing` (`Equal`, `Content`), `GridCell` |
| `Panel` | `create text` / `contentWith (fun innerWidth -> string)`, `title`, `subtitle` (with `titleAlign`, `subtitleAlign`), `border`, `ascii`, `padding`, `margin`, `width`, `fit`, `expand` (`PanelWidth`), `noWrap`, `render`, `renderStyled` (`PanelStyle`), `renderThemed` |
| `Tree` | `node`, `leaf`, `collapsed`, `withRoot`, `ofRecursive`, `ofFlat id parent label items`, `render`, `renderWith`, `renderAll`, `renderStyled` (`TreeStyle`), `renderThemed`, `size`; `TreeGuides` (`unicode`, `rounded`, `heavy`, `double`, `compact`, `ascii`, `toAscii`), `TreeOptions` (`guides`, `ascii`, `marks`) |
| `Divider` | `create`, `titled`, `title`, `titleAlign`, `border`, `glyph`, `ascii`, `render`, `renderStyled` (`DividerStyle`), `renderThemed` |
| `Region` | `leaf name size draw`, `leafIn name size draw` (width, height), `unboundedHeight`, `row gap regions`, `column gap regions`, `sized`, `render region width`, `renderIn region width height`, `measure`; `RegionSize` (`Fixed`, `Ratio`, `Fill`; used qualified) |
| `Bullets` | `item`, `leaf`, `ofStrings`, `render`, `renderWith`, `renderStyled` (`BulletStyle`), `renderThemed`; `BulletOptions` (`symbols`, `numbered`, `numberedBy`, `custom`, `startAt`, `gap`, `ascii`), `NumberStyle` (`Decimal`, `Paren`, `Alpha`, `Roman`, `Dotted`), `BulletMarker` |

### `BarChart`, `Breakdown`, `Sparkline`, `JsonHighlight`, `YamlHighlight`, `MarkdownHighlight` (charts and highlighters)

Pure renderers like the layout ones (data in, string out, width passed in, a `renderStyled` / `renderThemed` equal to the plain output at `NoColour`). See the [Charts reference](charts.md), the [Highlighting reference](highlighting.md), [Draw charts](../how-to/charts.md) and [Highlight JSON and Markdown](../how-to/highlight-text.md).

| Module | What it does |
|---|---|
| `BarChart` | `create items`, `title`, `max`, `format`, `labelsLeft`, `labelsRight`, `labelAlign`, `glyphs` (`ChartGlyphs`: `Blocks`, `Ascii`, `Custom`), `ascii`, `vertical`, `horizontal`, `height`, `barWidth`, `render`, `renderStyled` (`ChartStyle`), `renderThemed`; `ChartDirection` (`Horizontal`, `Vertical`) |
| `Breakdown` | `create items`, `title`, `format`, `glyphs`, `ascii`, `legend`, `legendStacked`, `legendFlow`, `noLegend`, `segmentWidths`, `percentages`, `render`, `renderStyled` (`BreakdownStyle`), `renderThemed`; `LegendLayout` (`Stacked`, `Flow`, `Hidden`) |
| `Sparkline` | `create values`, `max`, `levels`, `absent`, `ascii`, `render`, `renderStyled` (`SparklineStyle`), `renderThemed` |
| `JsonHighlight` | `tokens` (`JsonTokenKind`), `renderStyled` (`JsonStyle`), `renderThemed`, `renderWrapped`, `pretty indent json`; lenient, no dependencies |
| `YamlHighlight` | `tokens` (`YamlTokenKind`), `renderStyled` (`YamlStyle`), `renderThemed`, `renderWrapped`; lenient, no dependencies |
| `MarkdownHighlight` | `tokens` (`MarkdownTokenKind`), `renderStyled` (`MarkdownStyle`), `renderThemed`, `renderWrapped`; lenient, no dependencies |

### `Figlet` (banner text)

Large text from a FIGlet font, pure like the charts (a plain `render` and a `renderStyled` / `renderThemed` equal to the plain output at `NoColour`). Nine fonts are bundled as strings. See the [FIGlet reference](figlet.md) and [Draw a banner](../how-to/banners.md).

| Module | What it does |
|---|---|
| `Figlet` | `parse flf` (`Result<FigletFont, string>`), the fonts `standard`, `small`, `mini`, `digital`, `lean`, `big`, `script`, `slant`, `banner`, `bundled`, `tryFindFont`, `isAscii`, `forTheme theme`, `render`, `renderWith`, `renderIn`, `renderInWith`, `renderStyled`, `renderStyledIn`, `renderStyledInWith`, `renderThemed`, `renderThemedWith`, `renderThemedIn`, `renderThemedInWith` |
| `FigletOptions` | `defaults`, `fullWidth`, `fitting`, `smushing`, `fontLayout`, `align`, `ascii`; `FigletMode` (`FontDefault`, `FullWidth`, `Fitting`, `Smushing`) |
| `FigletStyle` | `empty`, `themed`, `themedGradient`, `look`, `gradient` |

### `Calendar` (months and years)

A month as a grid of days, with marked days, a run of months or a year; pure like the charts (a plain `render` and a `renderStyled` / `renderThemed` equal to the plain output at `NoColour`). Dates are a hand-written `CalendarDate` for years 1 to 9999 with no `System.DateTime`, culture or clock. See the [Calendar reference](calendar.md) and [Show a calendar](../how-to/calendar.md).

| Module | What it does |
|---|---|
| `CalendarDate` | `tryCreate`, `isLeapYear`, `daysInMonth`, `dayOfWeek`, `weekdayIndex`, `isoWeek`, `addDays`, `daysBetween`, `toIso`; `CalendarDate` is `{ DayYear; DayMonth; DayOfMonth }` and `Weekday` is `Monday` ... `Sunday` (used qualified) |
| `Calendar` | `month`, `ofDate`, `firstDay`, `mondayFirst`, `sundayFirst`, `names`, `headerWidth`, `weekNumbers`, `neighbours` (`Neighbours.Hidden`, `Shown`), `border`, `noBorder`, `ascii`, `today`, `mark`, `markDates`, `markRange`, `noMarks`, `render`, `renderStyled`, `renderThemed`, `run`, `yearOf`, `renderMonths`, `renderMonthsWith`, `monthsGrid`, `renderYear`, `renderYearOf`, and coloured `renderMonthsStyled`, `renderMonthsThemed`, `renderMonthsStyledWith`, `renderYearStyled`, `renderYearThemed`, `renderYearOfStyled`, `renderYearOfThemed` |
| `CalendarStyle` | `empty`, `themed`, `title`, `weekdays`, `day`, `weekend`, `today`, `marked`, `markedBy`, `outside`, `weekNumber`, `frame` |

### `Progress`

See [Progress bars](../how-to/progress-bars.md). Types: `BarStyle` `{ Fill; Empty; Left; Right }`, `ProgressBar` `{ Label; ShowPercent; Style }`.

| Function | Returns | Notes |
|---|---|---|
| `Progress.bar` | `ProgressBar` | No label, percentage shown, `blocks` style |
| `Progress.blocks` / `Progress.ascii` | `BarStyle` | `[██░░]` / `[##--]` |
| `Progress.withLabel l` / `withPercent b` / `withStyle s` | `ProgressBar -> ProgressBar` | |
| `Progress.clamp p` | `float` | To 0.0..1.0; `NaN` is 0.0 |
| `Progress.percent p` | `int` | Clamped, rounded half up |
| `Progress.pulse style tick width` | `string` | An indeterminate bar: a block bouncing with `tick`; exactly `width` columns |
| `Progress.renderThemed theme level bar p width` | `string` | Like `render`, with the filled part in `Accent` and the empty part and brackets in `Muted`; equals `render` at `NoColour` |
| `Progress.render bar p width` | `string` | At most `width` columns; shortens the label, then drops it, the percentage and the brackets as space runs out |

### `Format`, `Line` (progress lines)

See [Progress bars](../how-to/progress-bars.md#show-position-eta-rate-and-bytes). Pure, and compiled under Fable. Types: `ProgressUnit` (`Items | Bytes`), `TaskView` `{ Message; Pos; Len; Unit; ElapsedMs; Finished; Tick }`, `LineColumn` (`Text`, `Message`, `Spin`, `Icon`, `Percent`, `Position`, `Length`, `PosLen`, `Bar`, `Classic`, `Eta`, `Elapsed`, `Rate`, `Styled`, `As`, `Fixed`), `TemplateError`.

| Function | Returns | Notes |
|---|---|---|
| `Format.bytes n` | `string` | `0 B`, `1.5 KiB`, `12.3 MiB`, `118 MiB` |
| `Format.duration ms` | `string` | `m:ss`, `h:mm:ss` |
| `Format.rate pos elapsedMs` | `float option` | Average per second; `None` when stalled |
| `Format.eta pos len elapsedMs` | `int64 option` | Milliseconds left; `None` while unknown |
| `Format.perSecond asBytes rate` | `string` | `42/s`, `7.4 MiB/s`, `-/s` |
| `Line.render level columns view width` | `string` | At most `width` columns |
| `Line.ofTemplate t` / `Line.template t` | `Result<LineColumn list, TemplateError>` / `LineColumn list` | `template` throws `ArgumentException` |
| `Line.classic` / `Line.spinner` / `Line.defaultFor len` | `LineColumn list` | `classic` is `Progress.render`'s output |
| `Line.tracked` / `Line.counter` | `LineColumn list` | What `Driver.track` draws for a known and an unknown length |
| `Line.describe e` | `string` | |

### `Spinner`

See [Spinners](../how-to/spinners.md). Types: `Spinner` `{ Frames }`, `SpinnerState` `{ Spinner; Index }`.

| Function | Returns | Notes |
|---|---|---|
| `Spinner.dots` / `line` / `arrow` / `ascii` | `Spinner` | Built-in frame sequences |
| `Spinner.dots2` / `dots3` / `simpleDots` / `balloon` / `bounce` / `star` / `grow` / `toggle` / `arc` / `circle` / `pipe` / `moon` | `Spinner` | More styles; `line`, `simpleDots`, `balloon` and `ascii` are ASCII only |
| `Spinner.all` | `(string * Spinner) list` | Every built-in with its name |
| `Spinner.ofFrames frames` | `Spinner` | Your own; an empty list is a blank frame |
| `Spinner.start spinner` | `SpinnerState` | |
| `Spinner.frameAt spinner tick` | `string` | The frame for a step counter, wrapping; no state needed |
| `Spinner.tryName name` | `Spinner option` | Any name in `Spinner.all` |
| `Spinner.tick state` | `SpinnerState * string` | Pure: the next state and the frame to draw. Wraps |

### `Multi`

Pure. `Multi.render level tasks width` (one `string` per `TaskLine`), `Multi.finishedLine level ok message width` (`Multi.renderThemed theme` and `Multi.finishedLineThemed theme` take a `Theme` for the `✔` and `✘`), `Multi.erase lines` and `Multi.redraw previous lines` (the cursor-up and clear sequences). `TaskLine` is `{ Columns; View; Outcome }`.

### `Driver` (.NET only)

Not compiled under Fable. On a terminal it redraws one line; otherwise it prints static lines (`message...` then `done: ...`/`failed: ...`).

| Function | Returns | Notes |
|---|---|---|
| `Driver.run term spinner message work` | `'a` | Runs `work` under a spinner; success line, or failure line and re-raise |
| `Driver.runTask term spinner message work` | `Task<'a>` | Same for `unit -> Task<'a>` |
| `Driver.start term spinner message` | `Handle` | Starts an 80 ms spinner |
| `Driver.update handle message` | `unit` | Changes the message (ignored when not a terminal) |
| `Driver.succeed handle message` / `Driver.fail handle message` | `unit` | Stop, clear the line, restore the cursor, write the final line. Safe to call twice |
| `Driver.progress term bar` | `float -> unit` | Reporter: redraws on a terminal at most every 50 ms (first and final updates always drawn, unchanged lines skipped); prints at 0% and 100% only otherwise |
| `Driver.progressWith clock minIntervalMs term bar` | `float -> unit` | Like `progress` with an injected `Driver.Clock` and redraw interval (for tests, or a different rate) |
| `Driver.systemClock` | `Driver.Clock` | Monotonic milliseconds from `Stopwatch` |
| `Driver.startWith` / `runWith` / `runTaskWith` `ticker ...` | | Like the above with an injected `Driver.Ticker` (for tests) |
| `Driver.tickOnce handle` | `unit` | Advance one frame and redraw now |
| `Driver.every ms` | `Driver.Ticker` | A `System.Threading.Timer` ticker |
| `Driver.frameLine width frame message` | `string` | Pure: clear line + frame + message shortened to fit |

#### `Driver` groups: several bars and spinners

See [Several progress bars](../how-to/multiple-progress-bars.md). Safe from several threads or tasks.

| Function | Returns | Notes |
|---|---|---|
| `Driver.group term` | `Group` | Redraws a block in place at most every 50 ms; static lines off a terminal. `IDisposable` |
| `Driver.groupWith clock ticker guard minIntervalMs term` | `Group` | Injected clock, ticker and guard, for tests |
| `Driver.addBar g message len` / `addSpinner g message` / `addTask g columns message len` | `TaskHandle` | `addTask` takes any `LineColumn list` |
| `Driver.setPos h n` / `incBy h n` / `setMessage h m` / `setLen h len` / `setUnit h u` | `unit` | Ignored once the task is finished or removed |
| `Driver.finish h message` / `failTask h message` | `unit` | The line becomes `✔ message` / `✘ message` and stays |
| `Driver.remove h` | `unit` | |
| `Driver.println g text` | `unit` | A line above the block, in one write |
| `Driver.suspend g work` | `'a` | Block cleared and cursor shown while `work` runs |
| `Driver.dispose g` | `unit` | Final state, cursor restored. Safe to call twice |
| `Driver.track term message source` / `trackN term message len source` | `seq<'a>` | Wraps a sequence on a group of its own: a bar with ETA when the length is known, a spinner with a count otherwise. Items unchanged |
| `Driver.trackIn g message source` / `trackInN g message len source` | `seq<'a>` | Same, as a task of an existing group |
| `Driver.asIProgress h` | `IProgress<float>` | `Report p` sets the position to `p` of the length (100 if none); synchronous |
| `Driver.toIProgress report` | `IProgress<float>` | Wraps a `float -> unit` reporter such as `Driver.progress term bar` |
