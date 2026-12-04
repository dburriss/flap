# How to require arguments depending on values, or use one on its own

`Arg.requires`, `conflictsWith` and `requiredUnless` look only at whether an arg is present. These functions look at its value too. They follow clap's `required_if_eq`, `required_unless_present_all`, `requires_if` and `default_value_if`.

```fsharp
let mode =
    Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "local"; "remote" ]

let host =
    Arg.create "host" |> Arg.long "host" |> Arg.requiredIfEq "mode" "remote"
```

```
$ app --mode remote
error: the argument '--host' is required when '--mode' is 'remote'

Usage: app [OPTIONS]
```

The error is `ParseError.MissingRequiredIf(arg, reason, usage)` and has exit code 2.

## The functions

| Function | The arg is required / used when |
|---|---|
| `requiredIfEq id value` | arg `id` has `value`. Repeated calls are alternatives: any one is enough |
| `requiredIfEqAny [ id, v; … ]` | any of the pairs matches (one `requiredIfEq` per pair) |
| `requiredIfEqAll [ id, v; … ]` | every pair matches |
| `requiredUnlessAll [ id; … ]` | not all of these args (or groups) are present. `requiredUnless` is the "any" form: required unless at least one is present |
| `requiresIf value id` | **this** arg has `value`, and then `id` (an arg or group) must be present. The same rule as `requiredIfEq`, declared on the other side |
| `requiresIfs [ value, id; … ]` | several `requiresIf` rules |
| `defaultValueIf id value default` | arg `id` has `value`: the arg takes `default` when absent |
| `defaultValueIfPresent id default` | arg `id` is present |
| `defaultValueIfs [ id, value option, default; … ]` | several rules; the first match wins |

```fsharp
// --token is needed unless both --user and --password are given
Arg.create "token" |> Arg.long "token" |> Arg.requiredUnlessAll [ "user"; "password" ]
// error: the argument '--token' is required unless both '--user' and '--password' are given

// --mode remote needs --host
Arg.create "mode" |> Arg.long "mode" |> Arg.requiresIf "remote" "host"

// port 443 for remote, 80 otherwise
Arg.create "port" |> Arg.long "port" |> Arg.defaultValue "80" |> Arg.defaultValueIf "mode" "remote" "443"
```

## Which values count

A condition looks at values from the **command line and environment variables**. A **default value does not count**, the same as for `requires` and `conflictsWith`. If `--mode` defaults to `remote`, `requiredIfEq "mode" "remote"` does not fire when `--mode` is not given. (clap's `default_value_if` does see earlier defaults, but only in the order the args were added; Flap keeps it deterministic.) A value from `defaultValueIf` is a default too, so it never makes another condition true.

- The condition value is matched like the other arg's possible values, so an alias (`r` for `remote`) and a different case (with `Arg.ignoreCase`) work.
- A flag compares against `true` or `false`. A negated flag (`--no-color`) has the value `false`.
- `requiredIfEq` is satisfied by the arg's own command line value or environment variable.
- Where a value comes from, highest first: command line, environment variable, the first matching `defaultValueIf`, then `defaultValue`. A conditional default has the source `DefaultValue`.
- With `subcommandNegatesRequired`, `requiredIfEq` and `requiredUnlessAll` are not enforced when a subcommand is given, like `required`.
- If several rules are unmet, one error is reported: the first in declaration order.

## In help and completions

Like `requiredUnless`, a conditionally required arg is not listed as required in the usage line: it stays under `[OPTIONS]`. Help, completions and `[default: ..]` are unchanged by these functions, as in clap.

## `Command.check`

The definition is rejected when:

- a rule names an arg that does not exist, an arg that is the arg itself, or (for the value rules `requiredIfEq` and `defaultValueIf`) a group;
- a condition value is not one of the compared arg's possible values (names and aliases);
- a `defaultValueIf` default fails the arg's possible values, `parser` or `validate`;
- an arg is `required` and has a `defaultValueIf` rule, or is conditionally required (`requiredIfEq`, `requiredUnlessAll`) and has a `defaultValue` or `defaultValueIf` rule: the default would satisfy the requirement before it is checked.

## Use an arg on its own: `Arg.exclusive`

Some args stand alone, like `--list-templates` or `--init`. `Arg.exclusive` follows clap's `exclusive`:

```fsharp
let list = Arg.create "list" |> Arg.long "list" |> Arg.flag |> Arg.exclusive
```

```
$ app --list --name x
error: the argument '--list' cannot be used with one or more of the other specified arguments

Usage: app [OPTIONS] <INPUT>
```

The error is `ParseError.ExclusiveConflict(arg, usage)`, exit code 2. Used alone, `app --list` succeeds even though `<INPUT>` is required: when an exclusive arg is used alone, the command's other required args, required groups and `subcommandRequired` are not enforced (like `subcommandNegatesRequired`). Validators from `Command.validate` still run.

How it treats other sources of values:

- **Command line only.** Only occurrences on the command line count, for the exclusive arg and for the others. An environment variable of another arg never conflicts (the user cannot see it, and it must not break `app --list`), and an environment variable on the exclusive arg does not make a run exclusive. This is different from clap, which counts environment values, and from `conflictsWith`, which does.
- **Defaults.** Defaults and environment values of the other args are still applied and appear in `Matches`; they just do not conflict.
- **Globals.** Global args are exempt, declared on the command or inherited, so `app --verbose --list` works.
- **Positionals and subcommands** count as other args: `app file --list` and `app --list sub` are errors.
- **Two exclusive args** conflict with each other.
- **Help.** Help, usage and completions are unchanged, as in clap.

`Command.check` rejects an exclusive arg that is also `required`, conditionally required (`requiredIfEq`, `requiredUnlessAll`, `requiredUnless`), `requires` / `requiresIf` another arg, is `requires`d by another arg, or is global.
