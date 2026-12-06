# How to ship shell completions

Flap generates completion scripts for Bash, Zsh, Fish, PowerShell, Nushell and Elvish from your command definition. This page uses a small tool called `convert`:

```sh
convert photo.png --format webp --out ./images
```

There are two separate jobs:

1. **In your command definition:** say what can be completed (part 1).
2. **In the shell:** print the script and load it (parts 2 and 3).

## Part 1: choose what gets completed

Subcommands, flags and options are completed automatically. For the values after them, add the following to the `Arg` definitions:

```fsharp
let cmd =
    Command.create "convert"
    |> Command.arg (Arg.create "input" |> Arg.positional 1 |> Arg.required |> Arg.valueHint FilePath)
    |> Command.arg (Arg.create "format" |> Arg.long "format" |> Arg.possibleValues [ "png"; "jpg"; "webp" ])
    |> Command.arg (Arg.create "out" |> Arg.long "out" |> Arg.valueHint DirPath)
```

With that definition:

| The user types | The shell offers |
|---|---|
| `convert --format <TAB>` | `png`, `jpg`, `webp` |
| `convert --format=<TAB>` | `png`, `jpg`, `webp` |
| `convert --out <TAB>` | directories |
| `convert <TAB>` | files (the `input` positional) |

- **Fixed choices:** `Arg.possibleValues` completes after `--format <TAB>`, `--format=<TAB>` and at a positional's slot. With [`PossibleValue.help`](possible-values.md), shells that show descriptions (Zsh, Fish, PowerShell, Nushell) show them next to each value.
- **Paths:** `Arg.valueHint` takes `FilePath`, `DirPath` or `AnyPath`. `FileWithExt [ "json"; "yaml" ]` completes only files with those extensions (and directories); Nushell completes every file.
- **Values computed at runtime:** see [Offer values that are only known at runtime](dynamic-completions.md).

## Part 2: add the `completion` subcommand

One line adds a `completion <shell>` subcommand that prints the script for the chosen shell, using the command's name:

```fsharp
let cmd =
    Command.create "convert"
    // ... the arguments from part 1 ...
    |> App.ofCommand
    |> App.withCompletionCommand
```

```text
$ convert completion zsh            # the script
$ convert completion zsh --instructions   # how to install it
$ convert completion --help         # the shells, and setup text for each
```

- The shell names are possible values with descriptions, so `convert completion <TAB>` completes them.
- `convert completion bash` works even when `convert` itself has required args: Flap treats this subcommand like `subcommandNegatesRequired`, but only for it.
- It works with `subcommandRequired`, `argRequiredElseHelp` and `allowExternalSubcommands` (a known subcommand wins over the external fallback).
- Rename it, hide it or limit the shells with `App.withCompletionCommandWith`:

```fsharp
|> Command.withCompletionCommandWith (
    CompletionOptions.named "completions"
    >> CompletionOptions.hidden
    >> CompletionOptions.shells [ Bash; Zsh; Fish ])
```

A hidden subcommand still works; it is just left out of help and completions.

`Command.parse` prints the text and exits with code 0, like `--help`. `Command.tryParse` stays pure and returns `Error(DisplayOutput text)`; print it yourself:

```fsharp
match Command.tryParse argv cmd with
| Error(DisplayOutput text) -> printf "%s" text
| _ -> ()
```

### Write the subcommand yourself

To control the subcommand completely, skip `App.withCompletionCommand` and call `Completions.generate shell app` (and `Completions.install shell cmd` for the setup text) from your own subcommand.

## Part 3: load the script in the shell

`convert completion <shell> --instructions` prints the same thing. Run the matching line in your shell, and add it to your shell's startup file to keep it.

| Shell | Command | Startup file |
|---|---|---|
| Bash | `eval "$(convert completion bash)"` | `~/.bashrc` |
| Zsh | `source <(convert completion zsh)` (after `compinit`) | `~/.zshrc` |
| Fish | `convert completion fish \| source` | `~/.config/fish/config.fish` |
| PowerShell | `convert completion powershell \| Out-String \| Invoke-Expression` | `$PROFILE` |
| Elvish | `eval (convert completion elvish \| slurp)` | `~/.config/elvish/rc.elv` |
| Nushell | `convert completion nushell \| save -f ($nu.default-config-dir \| path join completions convert.nu)`, then `source ($nu.default-config-dir \| path join completions convert.nu)` | `config.nu` |

You can also install the script as a file once instead of generating it at every start: Bash `~/.local/share/bash-completion/completions/convert`, Zsh `_convert` in a directory on `$fpath`, Fish `~/.config/fish/completions/convert.fish`.

In Bash, use `eval` rather than `source <(...)`: the system Bash 3.2 on macOS does not load the script with `source <(...)`.

Nushell's `source` needs a file that exists before the script runs, which is why it takes two steps. `use` does not work when the module would have the same name as the command.

## Test a generated script

`mise.toml` pins nushell, powershell and fish so you can load the output in each shell.

See [Completions reference](../reference/completions.md) for what each shell receives.
