# How to turn flags off, override earlier flags and take optional values

## Add a `--no-` form to a flag

```fsharp
Arg.create "color" |> Arg.long "color" |> Arg.flag |> Arg.negatable
```

`--color` sets the flag to true and `--no-color` sets it to false. Aliases get a `--no-` form too (`--no-colour`).

- The last one given wins: `--color --no-color` is false and `--no-color --color` is true. It is not an error.
- The command line beats `Arg.env`, in both directions: with `APP_COLOR=1`, `--no-color` reads false and its source is `CommandLine`.
- Help shows one row, `--[no-]color`, rather than two. It stays short and shows the two spellings belong together. The `--no-` form appears as its own entry in every shell completion, and in did-you-mean suggestions.
- A negated flag counts as **not given** for `requires`, `conflictsWith`, `requiredUnless` and groups, so `--no-color --json` does not conflict with `color` `conflictsWith "json"`. It still satisfies `required`.
- `Command.check` rejects `negatable` on anything but a `flag` with a long name, and a clash with an existing `--no-color` arg.

## Let the later argument win

```fsharp
let json = Arg.create "json" |> Arg.long "json" |> Arg.flag |> Arg.overridesWith "yaml"
let yaml = Arg.create "yaml" |> Arg.long "yaml" |> Arg.flag
```

Whichever of `--json` and `--yaml` comes last is the one set; the other is removed. Declaring it on one arg is enough, and the id can be a group id. An overridden option falls back to its default and ignores its environment variable.

Options given twice already keep the last value (`--format a --format b` reads `b`), so there is no separate "override self" setting. For an `append` option, give it its own id to keep only the last occurrence: `Arg.append |> Arg.overridesWith "tag"`.

## An option whose value is optional

```fsharp
Arg.create "color" |> Arg.long "color"
|> Arg.possibleValues [ "always"; "auto"; "never" ]
|> Arg.defaultValue "auto"
|> Arg.defaultMissingValue "always"
```

| Given | Value |
|---|---|
| nothing | `auto` (default) |
| `--color` | `always` (missing value) |
| `--color=never` | `never` |

Without `requireEquals`, a following word that is not a flag is taken as the value, so `--color notes.txt` reads `notes.txt` as the colour. Add `requireEquals` to avoid that. The missing value is checked against `possibleValues`, `parser` and `validate` like a default, by `Command.check` and when parsing.

## Accept `--opt=value` only

```fsharp
... |> Arg.defaultMissingValue "always" |> Arg.requireEquals
```

`--color` then means `always` and never takes the next word, so `app --color notes.txt` keeps `notes.txt` as a positional. Only `--color=never` and `-c=never` give a value. `--color never` is a usage error (exit code 2):

```text
error: equal sign is needed when assigning a value to '--color'

  tip: use '--color=never'
```

Help shows `--color[=<COLOR>]`. `Arg.requireEquals` works without `defaultMissingValue` too: a bare `--out` is then the same error.
