# Run a default subcommand

Some tools run one command most of the time: `serve` for a server, `build` for a build tool. `Command.defaultSubcommand` makes `app` mean `app serve`, and `app --port 80` mean `app serve --port 80`, like commander's `isDefault` and Spectre's `SetDefaultCommand`.

```fsharp
let serve =
    Command.create "serve"
    |> Command.about "Start the server"
    |> Command.arg (Arg.create "port" |> Arg.short 'p' |> Arg.long "port" |> Arg.defaultValue "8080")

let app =
    Command.create "app"
    |> Command.arg (Arg.create "quiet" |> Arg.long "quiet" |> Arg.flag)
    |> Command.subcommand serve
    |> Command.subcommand (Command.create "build")
    |> Command.defaultSubcommand "serve"
```

| Command line | Runs |
| --- | --- |
| `app` | `serve` with its defaults |
| `app --port 80` | `serve --port 80` |
| `app --quiet --port 80` | `serve --port 80`, with `--quiet` read by the root |
| `app build` | `build` |
| `app serve -p 2` | `serve -p 2` |

## How the arguments are split

The root reads its **own** options first. The first option or positional it does not know starts the default subcommand's arguments.

- A word that names a subcommand always selects that subcommand.
- A positional the root declares itself wins over the default.
- If the default takes positional arguments, an unknown word goes to it (`app notes.txt` is `app run notes.txt`). If it takes none, a stray word is still an unknown subcommand error with a suggestion (`did you mean 'serve'?`), instead of a confusing complaint from `serve`.
- After `--` every word goes to the default as a positional.
- Required arguments of the default are checked, and reported with its usage (`Usage: app serve ...`).

## In help

`app --help` marks the default in the command list and lists its options under the root's, so users see what `app --port 80` accepts:

```
Commands:
  serve  Start the server (default)
  build
  help   Print this message or the help of the given subcommand(s)

Options of the default command 'serve':
  -p, --port <PORT>  [default: 8080]
```

The help model has `HelpCommand.Default` for [custom renderers](custom-help-renderer.md).

## Mistakes `Command.check` catches

- the name is not one of the subcommands;
- `Command.subcommandRequired`, `Command.argRequiredElseHelp` or `Command.allowExternalSubcommands` on the same command: each contradicts a default;
- an arg of the default that reuses a flag of the root (the root would read it, so the default could never get it). Use a global arg if both should share it.

## With handlers

Handlers work as usual: `Command.run` picks the default subcommand's handler when none is named. See [Handlers and dispatch](handlers-and-dispatch.md).

Generated docs (man, markdown, spec) give the default's options on its own page, not on the root's. Shell completions are generated from the definition and do not (yet) offer the default's options at the root.
