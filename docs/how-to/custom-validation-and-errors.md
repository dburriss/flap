# How to validate across arguments and raise your own errors

`Arg.validate` and `Arg.parser` check one value at a time. A rule that involves several arguments (`--from` must not be after `--until`) goes in `Command.validate`. When your own code finds a problem after parsing, `Command.error` gives it the same `error:` styling, usage line and exit code 2 as the built-in errors.

## Validate across arguments

```fsharp
let from = Arg.create "from" |> Arg.long "from" |> Arg.typed Value.int
let until = Arg.create "until" |> Arg.long "until" |> Arg.typed Value.int

let app =
    Command.create "app"
    |> Command.argKey from
    |> Command.argKey until
    |> Command.validate (fun m ->
        match Matches.tryGet from m, Matches.tryGet until m with
        | Some f, Some t when f > t -> Error "--from must not be after --until"
        | _ -> Ok())
```

```
$ app --from 9 --until 5
error: --from must not be after --until

Usage: app [OPTIONS]
```

- Use `Matches.tryGet` with the typed keys. `Matches.get` throws when the arg is absent, and validators run whether or not an optional arg was given.
- Add as many validators as you like; they run in the order they were added and the first `Error` wins.
- Validators run only after the whole command line parsed without a built-in error, so a missing required arg is always reported first. They never run for `--help` or `--version`.
- A failure is `ParseError.Custom(message, None, usage)`, so `Command.tryParse*` returns it and `Command.parse` prints it to stderr and exits with code 2.

### Validators and subcommands

A validator belongs to the command it is added to and gets that command's own `Matches`, including `Matches.subcommand`. Validators run outermost first: the root's, then the matched subcommand's, and so on down. A validator on a subcommand that was not used does not run. The usage line in the error is the one of the command that owns the validator (`Usage: app deploy [OPTIONS]`).

A global arg given before the subcommand (`app --verbose deploy`) is stored in the parent's `Matches`, so a validator on `deploy` cannot see it. Put a rule that needs it on the command that declares the global.

Subcommands taken by `allowExternalSubcommands` have no definition, so no validators run for them.

## Raise your own error

```fsharp
match Command.tryParse argv app with
| Ok m when portInUse (Matches.get port m) ->
    Error(Command.error app "the port is already in use" |> ParseError.withTip "try --port 0")
| other -> other
```

```
error: the port is already in use

  tip: try --port 0

Usage: app [OPTIONS]
```

- `Command.error cmd msg` builds the error with the usage line of `cmd`, treated as the root command (worded in English; `App.error app msg` words it with the app's messages).
- `Command.errorAt [ "remote"; "add" ] root msg` (or `App.errorAt path app msg`) does the same for a subcommand: the usage shows the full path (`app remote add`) and the inherited globals. A name that does not exist gives a `DefinitionError`.
- `ParseError.withTip tip e` adds a `tip:` line to an error built this way.
- Show it with `ParseError.renderWith colour e` and exit with `ParseError.exitCode e` (always 2 for these).

The usage text inside an error is built when the error is made. the usage line is drawn when the error is rendered, in the theme and width it is rendered with, so it matches the stream like any other error; the `error:` and `tip:` prefixes follow the `colour` you pass to `renderWith`. Errors from `Command.validate` are built inside the parse and are drawn the same way.
