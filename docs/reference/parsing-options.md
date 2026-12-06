# Parsing options

Settings that change how a command line is read. Every one is opt-in: a command that uses none of them parses, prints help and reports errors exactly as before.

## Aliases

An arg can be spelled in more than one way, and each extra spelling is either *visible* (help lists it, completions offer it) or *hidden* (accepted, never listed).

| Function | Spelling | Listed in help, docs and completions |
|---|---|---|
| `Arg.alias "color"` | `--color` | yes: `-c, --colour, --color` |
| `Arg.hiddenAlias "kolor"` | `--kolor` | no |
| `Arg.visibleShortAlias 'C'` | `-C` | yes: `-c, -C, --colour` |
| `Arg.shortAlias 'k'` | `-k` | no |
| `Command.alias "add"` | `app add` | yes: `install, add` |
| `Command.hiddenAlias "inst"` | `app inst` | no |

```fsharp
Arg.create "colour" |> Arg.short 'c' |> Arg.long "colour"
|> Arg.alias "color" |> Arg.hiddenAlias "kolor" |> Arg.visibleShortAlias 'C' |> Arg.shortAlias 'k'
```

- Every alias reaches the same arg and the same stored value. Short aliases work in clusters (`-pkalways`) and with an attached value.
- A hidden name is still known to the parser and to completions: `app --md <TAB>` completes the values of the arg that `--md` names, and `app inst <TAB>` completes the options of `install`. It is only never *offered*.
- `Arg.hiddenAlias` of a negatable flag also gives a `--no-` form. `Arg.deprecatedAlias` stays visible, marked as deprecated.
- Completions offer a visible short alias (Bash, Zsh, PowerShell, Elvish, Nushell through the flag list; Fish with another `-s`). Long aliases are offered only by Fish, as before.
- The JSON spec leaves hidden aliases out and has a `shortAliases` array for args that have visible short aliases (it is absent otherwise, so specs without them are unchanged).
- `Command.check` reports a duplicate short or long name across all kinds (`duplicate short '-q'`, `duplicate long '--same'`), a duplicate subcommand name or alias, and an alias that hides `-h`, `--help`, `-V` or `--version`.

## Unknown short flags

An unknown short flag now carries advice, like clap's:

```text
$ app -x
error: unexpected argument '-x' found

  tip: to pass '-x' as a value, use '-- -x'

Usage: app [OPTIONS] [FILE]
```

- The `-- -x` tip shows when a positional could still take the value (an unfilled positional of the command being parsed). Commands without positionals, or with every positional taken, get no tip.
- A token longer than one flag whose rest is close to a long name suggests it: `-verbose` is read as `-v` and then `-e`, so the error names `-e` and adds `tip: a similar argument exists: '--verbose'`. A lone `-z` has nothing to compare, so no suggestion.
- Unknown *long* arguments are unchanged (a did-you-mean when one is close, no `--` tip).
- `ParseError.UnknownArgument` has a fourth field, `tip: string option`: `UnknownArgument(arg, suggestion, tip, usage)`.

## Reporting all errors

`Command.tryParse` and `Command.parse` report the first error, like clap. To see every problem at once (an editor integration, a linter, a friendlier CLI), use:

```fsharp
Command.tryParseAll argv cmd                 // Result<Matches, ParseError list>
Command.tryParseAllIn input argv cmd         // with a ParseInput (environment, config, response files)
```

```text
tryParseAll [ "--bogus"; "--mode"; "turbo"; "-z" ]
  → Error [ UnknownArgument "--bogus"; InvalidValue ("--mode", "turbo", ...); UnknownArgument "-z"; MissingRequired ["--name"] ]
```

- Errors come in the order found: unknown and invalid words in the command line order, a subcommand's own checks before its parent's, then the checks of each command (all missing required args in one `MissingRequired`, then required-if, group, conflict, requires, and `MissingSubcommand`).
- A failing word is skipped, and so is the value of an option whose value was invalid (`--mode turbo`), so one mistake does not turn the next word into a stray positional. Several bad environment values, config values or defaults are all reported.
- Help, version and completion requests still stop at once: the list holds only that `DisplayHelp` / `DisplayVersion` / `DisplayOutput`. A bad definition is a single `DefinitionError`.
- Validators from `Command.validate` run only when nothing else failed, since their `Matches` would be incomplete.
- The first error of the list is the one `tryParse` reports, except that a later `--help` or `--version` wins in `tryParseAll`.
- `Command.parse` keeps printing one error and exiting with 2; to print several, call `tryParseAll` and use `ParseError.render` on each. Success is the same `Matches` as `tryParse`.

## Partial parsing

`tryParseAll` gives the errors but throws the matches away. For an editor integration, a linter, or a wrapper that wants to act on what was understood, use:

```fsharp
Command.tryParsePartial argv cmd             // Matches * ParseError list
Command.tryParsePartialIn input argv cmd     // with a ParseInput
```

```text
tryParsePartial [ "--name"; "x"; "--bogus"; "--mode"; "turbo" ]
  → matches { name = x }, errors [ UnknownArgument "--bogus"; InvalidValue ("--mode", "turbo", ...) ]
```

- The errors are exactly those of `tryParseAll`, in the same order. An empty list is a success, and the matches are those of `tryParse`.
- A failing word is left out, and so is the value of an option whose value was invalid. A failing short-flag cluster (`-vz`) is skipped as one word. Everything else, including subcommand matches, is kept.
- Words after `--` are positionals, as always.
- Help, version and completion requests, and a definition error, are not partial results: the list holds only that error and the matches are empty.
- It never prints or exits. `Command.parse` is unchanged.

## Prefix-matched long options

`Command.inferLongArgs` (clap's `infer_long_args`) lets users shorten a long option to any unambiguous prefix.

```fsharp
Command.create "app" |> Command.arg verbose |> Command.inferLongArgs
```

| Input | Result |
|---|---|
| `--verb` | `--verbose` |
| `--output` when `--out` and `--output` both exist | the whole name wins: `--output` |
| `--outp` | `--output` |
| `--ver` when `--verbose` and `--version-tag` exist | `error: the argument '--ver' is ambiguous; it could be '--verbose', '--version-tag'` (exit 2) |
| `--col` for `--colour` with alias `--color` | `--colour`: the spellings of one option are not ambiguous with each other |
| `--no-col` for a negatable `--colour` | the negated form |
| `--hel` | help (the built-in flags count) |

- Off by default: without it `--verb` is an unknown argument. It is a setting of the command it is set on; subcommands do not inherit it (set it on each one that should use it). Inherited global args can be abbreviated in a subcommand that opted in.
- It applies to long options only: `-v` and clusters are untouched, a bare `--` ends the options as before, and after `--` nothing is inferred. `--opt=value` works with a prefix.
- Only what help shows can be abbreviated: a hidden arg (`Arg.hidden`) or a hidden alias (`Arg.hiddenAlias`) needs its whole name, so it can never make a visible option ambiguous.
- A prefix that reaches an alias spelled only by it (`--leg` for a deprecated `--legacy-colour`) still warns about the alias; a prefix shared by an option's name and its aliases resolves to the name.
- `ParseError.AmbiguousArgument(arg, candidates, usage)` lists the full spellings in declaration order. `tryParseAll` reports it like any other error and carries on.
- There is nothing for `Command.check` to reject: an option whose name is a prefix of another keeps working, because the whole name wins.

## Prefix-matched subcommands

`Command.inferSubcommands` (clap's `infer_subcommands`, cobra's `EnablePrefixMatching`) lets users name a subcommand by any unambiguous prefix.

```fsharp
Command.create "app" |> Command.subcommand install |> Command.subcommand init |> Command.inferSubcommands
```

| Input | Result |
|---|---|
| `app ins` | `install` |
| `app install` | the whole name or alias always wins |
| `app ad` with `install` aliased `add` | `install`: a prefix of an alias reaches its subcommand |
| `app in` | `error: the subcommand 'in' is ambiguous; it could be 'install', 'init'` (exit 2) |
| `app help ins` | help of `install` (an ambiguous prefix is an error here too) |

- Off by default: without it `app ins` is an unknown subcommand. A command's own setting: a subcommand's own subcommands are abbreviated only when that subcommand sets it too.
- The name and aliases of one subcommand never make each other ambiguous. `ParseError.AmbiguousSubcommand(name, candidates, usage)` lists the subcommands' names.
- Hidden subcommands (`Command.hidden`) and hidden aliases (`Command.hiddenAlias`) need their whole name, like hidden options under `inferLongArgs`.
- A word is read as a prefix only when no positional of the command is still waiting for a value; a whole name always selects the subcommand, as it does without the setting. After `--` nothing is a subcommand.
- Deprecations still apply: a prefix of a deprecated alias that only it reaches warns about the alias.
- The built-in `help` subcommand is not abbreviated.
- `Command.check` rejects `inferSubcommands` together with `allowExternalSubcommands`: an external name would be read as a prefix of a subcommand.

## Stop parsing options at the first positional

`Command.stopAtFirstPositional` (cobra's `SetInterspersed(false)`, getopt's leading `+`) reads options only up to the first positional. From there on every word is a positional value, even one that looks like an option. It is for wrapper tools: see [Write a wrapper tool](../how-to/wrapper-tools.md).

```fsharp
Command.create "wrap"
|> Command.arg (Arg.create "quiet" |> Arg.long "quiet" |> Arg.flag)
|> Command.arg (Arg.create "cmd" |> Arg.positional 1 |> Arg.numArgs 1 100 |> Arg.required)
|> Command.stopAtFirstPositional
```

| Input | Result |
|---|---|
| `wrap --quiet git --verbose log` | `quiet`; `cmd` = `git --verbose log` |
| `wrap git --quiet` | `cmd` = `git --quiet` (without the setting, `--quiet` would be the wrapper's flag) |
| `wrap git --help` | `cmd` = `git --help`: `--help` after the first positional is a value |
| `wrap --help` | help, as before |
| `wrap -e A=1 git` | `A=1` is the value of `-e`, so `git` is the first positional |
| `wrap -- --quiet` | `--` still ends the options before the first positional |
| `wrap git -- x` | `cmd` = `git -- x`: after the first positional `--` is a value too |

- Off by default; the setting belongs to the command it is set on. A subcommand name still selects the subcommand, and the subcommand uses its own setting.
- Globals are options too: after the first positional they are values. Clusters and attached values work before it (`-qeA=1 prog`).
- Give the command a positional that takes several values (`Arg.numArgs 1 n`, or a fixed first positional followed by `Arg.numArgs 0 n`); a word with no slot left is an error as usual.
- Completions stop offering flags after the first positional.
- `Command.check` rejects it on a command with no positionals, no subcommands and no external subcommands.

## Response files

`App.responseFiles "@"` lets a long command line live in a file (javac, MSBuild, System.CommandLine). Off by default.

```fsharp
Command.create "app"
|> Command.arg (Arg.create "n" |> Arg.long "n")
|> App.ofCommand
|> App.responseFiles "@"            // or App.responseFilesWithDepth "@" 3
```

| Input | Result |
|---|---|
| `app @args.txt` (file: `--n` / `5`) | `--n 5` |
| `app @@x` | the literal word `@x` |
| `app @` | the literal word `@` |
| `app -- @args.txt` | `@args.txt` stays literal: nothing after `--` is expanded |
| `app @missing.txt` | `error: response file 'missing.txt': cannot be read` (exit 2) |
| `a.txt` contains `@a.txt` | `error: response file 'a.txt': includes itself` |
| nesting deeper than the limit (default 8) | `error: response file 'c': is nested more than 2 deep` |

- A file holds one argument per line. Empty lines are skipped and `\r` is dropped; there is no quoting, comment syntax or trimming, so a line is exactly one argument (`--n=5` is fine, `--n 5` on one line is a single word).
- Files can name files. A path is read as written (relative to the working directory, not to the including file). A file that names itself, directly or through others, is an error; the depth limit catches the rest.
- A `--` inside a file ends expansion for everything after it, in that file and after it on the command line.
- Expansion happens before parsing, so the words of a file can be options, values, subcommand names or globals. `stopAtFirstPositional` applies to the expanded words.
- The core is pure. `Command.tryParse` and `tryParseWith` leave `@file` literal. To use the setting, give the parse a reader, a `string -> string option` (`None` = cannot be read): `Command.tryParseIn (ParseInput.defaults |> ParseInput.withResponseFiles read) argv cmd` (also `tryParseAllIn`, `tryParsePartialIn`, `tryRunIn`, `parseIn` and `runIn`), or call `App.expandResponseFiles read argv cmd` yourself and parse the result. `Command.parse`, `run`, `runTask`, `runAsync` and `parseWithConfigFiles` (.NET) read the real files. Your own reader is for tests and Fable.
- A completion request (`<NAME>_COMPLETE`) is never expanded: the words being completed are not files.
- It is a setting of the app (`App.responseFiles`). `App.check` rejects an empty prefix, one starting with `-` or containing whitespace, and a depth below 1.
- New `ParseError.ResponseFileError(path, reason, usage)`.

## Occurrences and indices

`Matches.getMany` is flat: `-x a b -x c` gives `a b c`. To know which values went together, and where they were typed, use:

```fsharp
Matches.occurrences "x" m      // string list list
Matches.indicesOf "x" m        // int list
Matches.occurrenceList "x" m   // Occurrence list: { Position; Values; Indices }
```

| Input (`x` is `Arg.append` with `Arg.numArgs 1 2`) | `occurrences "x"` | `indicesOf "x"` |
|---|---|---|
| `-x a b -x c` | `[["a";"b"];["c"]]` | `[1;2;4]` |
| `-xa --x=b` | `[["a"];["b"]]` | `[0;1]` |
| `--tag a,b --tag c` (delimiter `,`) | `[["a";"b"];["c"]]` | `[1;1;3]` |
| `--x --x a` (`numArgs 0 1`) | `[[];["a"]]` | `[1]` |
| not typed (env, config or default only) | `[]` | `[]` |

- Occurrences describe what was *typed*: values from the environment, config files and defaults are not occurrences, and with a plain (non-append) option `--mode a --mode b` has `getMany` = `[b]` but occurrences `[[a];[b]]`.
- An index is a position in the argument list that was parsed, so with `App.responseFiles` it counts the expanded words. A subcommand's indices count from the start of the whole list (`--g 1 run --y a` gives `y` index 4), and so do the globals recorded on it.
- A value split by `Arg.delimiter` shares the index of its word, an attached value (`-xa`, `--x=a`) has the index of that word, and everything after `--` has an index too.
- All the values of a positional form one occurrence; `Position` is the index of its first value (for an option, of the option word).
- Flags and counters have no values, so they have no occurrences (`Matches.count` has the number).
- `tryParsePartial` keeps the occurrences of what parsed. New field `Matches.Occurrences`, so code that builds a `Matches` literal needs it.

## Multicall

`App.multicall` (clap's `multicall`, busybox) lets one binary act as several programs: the name it is called by picks the subcommand. Link `ls` and `cp` to `app` and `ls -l` runs `app ls -l`. Off by default.

```fsharp
Command.create "app"
|> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.flag |> Arg.global')
|> Command.subcommand (Command.create "ls" |> Command.arg (Arg.create "all" |> Arg.short 'a' |> Arg.flag))
|> Command.subcommand (Command.create "cp" |> Command.arg (Arg.create "src" |> Arg.positional 1 |> Arg.required))
|> App.ofCommand
|> App.multicall
```

```text
$ ln -s app ls
$ ./ls -a              # same as: app ls -a
$ ./ls --help          # Usage: ls [OPTIONS]
$ ./app ls -a          # still works
$ ./app --help         # the whole tree, as before
```

| Program name | Command parsed |
|---|---|
| `ls`, `/usr/bin/ls`, `C:\bin\ls.EXE` | the `ls` subcommand, as a program of its own |
| an alias or hidden alias of `ls` (`dir`) | the same, shown as `ls` |
| `app` (the root's own name) or a name that matches nothing | the root, as usual: `app ls -a` |

- `App.forProgram argv0 cmd` is the pure step: it returns the subcommand promoted to the root, or `cmd` when nothing matches. `Command.parse`, `run`, `runTask`, `runAsync` and `parseWithConfigFiles` (.NET) call it with the real `argv[0]`. Everywhere else, pass its result to the function you use: `Command.tryParse argv (App.forProgram "ls" cmd)`, `Command.runWith io argv (App.forProgram "ls" cmd)`.
- The applet is a program of its own: usage, errors and help say `ls`, `Matches.CommandName` is `ls` and values are on the matches themselves, not under `Sub` as with `app ls`. Its handler runs under `run`, and its own subcommands work (`ls deep`).
- It takes what the root shares: global args, theme and colour, help width and renderer, the version when the applet has none, response files, and environment variables under the same names (`MYAPP_LS_ALL`, with `App.envPrefix "MYAPP"`). The root's other args do not exist for an applet (`ls --root-only` is unknown).
- Help, completion scripts, man pages, Markdown and the JSON spec of an applet are the usual functions on `App.forProgram "ls" cmd`, so they are consistent by construction: `Completions.generate Shell.Bash (App.forProgram "ls" cmd)` completes the `ls` program, and the script of `app` completes `app ls`. Install a script per link you want completed.
- Config file keys are the applet's own (`all`, not `ls.all`): sections are not nested under the applet name.
- A setting of the app, not of a command. `App.check` rejects `multicall` on a program without subcommands.

## Help subcommand and args versus subcommands

Three opt-in settings of the command they are set on (not inherited), after clap.

```fsharp
Command.create "app"
|> Command.arg (Arg.create "files" |> Arg.long "files" |> Arg.append |> Arg.numArgs 1 10)
|> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.flag)
|> Command.subcommand (Command.create "sub")
|> Command.disableHelpSubcommand
|> Command.argsConflictWithSubcommands
|> Command.subcommandPrecedenceOverArg
```

### `disableHelpSubcommand`

| Input | Default | Disabled |
|---|---|---|
| `app help sub` | help of `sub` | `error: unrecognized subcommand 'help'` |
| `app --help` | lists `help` under Commands | no `help` row; `-h` and `--help` work |
| `app help` where you declared a `help` subcommand | yours | yours |

The setting is this command's own: `app g help` is still help for a subcommand `g` that did not set it. Help, man pages, Markdown and the JSON spec follow, since they are built from the same help model.

### `argsConflictWithSubcommands`

| Input | Result |
|---|---|
| `app --verbose sub` | `error: the argument '--verbose' cannot be used with 'sub'` |
| `app --verbose` or `app sub` | fine |
| `app --g sub` (a global) | fine: globals are for the subcommand too |
| `APP_LEVEL=3 app sub`, a default value | fine: only what was typed counts |
| `app f.txt go` (a positional, then a subcommand) | conflict of `<FILE>` and `go` |
| `app -- go` | `go` is a value after `--`, no subcommand |

- The error is `ArgumentConflict(arg, subcommand, usage)`, reported with the other conflicts, so `tryParseAll` and `tryParsePartial` list it.
- `Command.check` rejects it on a command without subcommands, without args of its own, with a default subcommand (which takes the command's options), and with required args unless `subcommandNegatesRequired` is also set, since no subcommand could ever be used.

### `subcommandPrecedenceOverArg`

A multi-value option reads values until something stops it. By default a subcommand name is just another value; with the setting it ends the values once the option has the values it needs.

| Input | Default | With the setting |
|---|---|---|
| `app --files a b sub` | `files` = `a b sub`, no subcommand | `files` = `a b`, subcommand `sub` |
| `app -f a s` (`s` an alias) | `files` = `a s` | `files` = `a`, subcommand `sub` |
| `app --files sub` | `files` = `sub` | `files` = `sub`: the first value is always a value |
| `app --files=a sub` | `files` = `a sub` | `files` = `a`, subcommand `sub` |
| `app --files a b c` | `a b c` | `a b c` |
| `app -- sub` | positional `sub` | positional `sub` |

Only whole names and aliases count (not prefixes from `inferSubcommands`). `Command.check` rejects it on a command without subcommands.

