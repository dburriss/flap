# How to customize help output

## Longer text for `--help` only

`Command.about` shows in both `-h` and `--help`. Use `Command.longAbout` for text shown by `--help` only:

```fsharp
Command.create "myapp"
|> Command.about "Does things"
|> Command.longAbout "Does things, in much more detail than fits in -h."
```

## Add examples or notes around the help

```fsharp
|> Command.beforeHelp "Note: requires a config file."
|> Command.afterHelp "Examples:\n  myapp build --release"
```

`beforeHelp` prints above the help sections, `afterHelp` below.

## Group options under your own heading

```fsharp
Arg.create "token" |> Arg.long "token" |> Arg.helpHeading "Auth"
```

Options with the same heading appear together under `Auth:` instead of `Options:`.

## Group subcommands under your own heading

```fsharp
Command.create "tool"
|> Command.subcommand (Command.create "list" |> Command.about "List items" |> Command.helpHeading "Explore")
|> Command.subcommand (Command.create "show" |> Command.about "Show one" |> Command.helpHeading "Explore")
|> Command.subcommand (Command.create "new" |> Command.about "Scaffold" |> Command.helpHeading "Generate")
|> Command.subcommand (Command.create "completions" |> Command.about "Shell completions")
```

Subcommands with the same heading appear together under `Explore:` and `Generate:`. Subcommands without a heading, plus the built-in `help`, stay under `Commands:`. Headings print after `Commands:` in the order they first appear.

The heading applies in the parent's help only, so nested subcommands group their own children independently. It does not affect parsing or shell completion.

## Hide things

`Arg.hidden` and `Command.hidden` omit an argument or subcommand from help (and from completions).
