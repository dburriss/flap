# How to describe, alias and hide possible values

`Arg.possibleValues [ "fast"; "slow" ]` restricts an arg to a list of names. When a value needs more than a name, build a `PossibleValue` and add it with `Arg.possibleValue`:

```fsharp
let mode =
    Arg.create "mode"
    |> Arg.long "mode"
    |> Arg.help "How to run"
    |> Arg.possibleValue (
        PossibleValue.create "turbo"
        |> PossibleValue.help "Skip safety checks"
        |> PossibleValue.alias "t")
    |> Arg.possibleValue (PossibleValue.create "safe" |> PossibleValue.help "Run every check")
    |> Arg.possibleValue (PossibleValue.create "debug" |> PossibleValue.hidden)
    |> Arg.defaultValue "safe"
```

`Arg.possibleValues` (names only) and `Arg.possibleValue` mix freely. `Arg.possibleValuesWith` replaces the list with a `PossibleValue list`.

## Aliases and case

`--mode t` is accepted, and the value in `Matches` is the name as declared: `turbo`. That holds for the command line, environment variables, defaults and `defaultMissingValue`, and `Value.oneOf`, `Arg.parser`, `Arg.validate` and `Arg.typed` all see the declared name, so your parser only lists the names.

```fsharp
let key = mode |> Arg.typed (Value.oneOf [ "turbo", Turbo; "safe", Safe; "debug", Debug ])
```

`Arg.ignoreCase` makes names and aliases match in any case (`--mode TURBO`, `--mode T`); the stored value is still `turbo`. It is a setting of the arg, not of each value.

## What help shows

Without descriptions, help is unchanged: `[possible values: turbo, safe]`. With a description on any value:

- `-h` keeps the compact `[possible values: turbo, safe]`.
- `--help` lists them, one per line, wrapped to `Command.helpWidth` with the description hanging under the name:

```text
      --mode <MODE>
          How to run

          [default: safe]

          Possible values:
          - turbo: Skip safety checks
          - safe: Run every check
```

Because the values are listed one per line, `--help` then uses the long layout for all args (a name with its description below, a blank line between args), as it does for `Arg.longHelp`.

Aliases are not shown in help. `Arg.hidePossibleValues` leaves the list out of both helps. `Arg.hideDefaultValue` and `Arg.hideEnv` leave `[default: ..]` and `[env: ..]` out.

## Hidden values

A hidden value is still accepted when parsing. It is left out of help, the `expected one of:` list, shell completions (static and runtime) and did-you-mean suggestions.

## Mistakes get a tip

```text
error: invalid value 'turb' for '--mode': expected one of: turbo, safe

  tip: a similar value exists: 'turbo'
```

The suggestion uses the same similarity as unknown arguments, over visible names and aliases. It shows for values from the command line and from an environment variable. `ParseError.InvalidValue` carries it as its fourth field.

## Completions

Every shell that can show a description does: Zsh, Fish, PowerShell, Nushell and Elvish. Bash offers the names only. Runtime completion (`<NAME>_COMPLETE`) returns the description in its second column. Aliases and hidden values are not offered. See the [Completions reference](../reference/completions.md).

## Check the definition

`Command.check` (run by every parse) reports a name or alias that appears twice within an arg (compared ignoring case with `ignoreCase`), and a default or `defaultMissingValue` that is not a possible value. An alias or a hidden value is a valid default.
