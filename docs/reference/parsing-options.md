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
