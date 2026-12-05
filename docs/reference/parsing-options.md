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
Command.tryParseAllWith env argv cmd         // with an environment lookup
```

```text
tryParseAll [ "--bogus"; "--mode"; "turbo"; "-z" ]
  → Error [ UnknownArgument "--bogus"; InvalidValue ("--mode", "turbo", ...); UnknownArgument "-z"; MissingRequired ["--name"] ]
```

- Errors come in the order found: unknown and invalid words in the command line order, a subcommand's own checks before its parent's, then the checks of each command (all missing required args in one `MissingRequired`, then required-if, group, conflict, requires, and `MissingSubcommand`).
- A failing word is skipped, and so is the value of an option whose value was invalid (`--mode turbo`), so one mistake does not turn the next word into a stray positional. Several bad environment values, config values or defaults are all reported.
- Help, version and completion requests still stop at once: the list holds only that `DisplayHelp` / `DisplayVersion` / `DisplayCompletion`. A bad definition is a single `DefinitionError`.
- Validators from `Command.validate` run only when nothing else failed, since their `Matches` would be incomplete.
- The first error of the list is the one `tryParse` reports, except that a later `--help` or `--version` wins in `tryParseAll`.
- `Command.parse` keeps printing one error and exiting with 2; to print several, call `tryParseAll` and use `ParseError.render` on each. Success is the same `Matches` as `tryParse`.
