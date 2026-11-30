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

## Colour

Help and error output is coloured automatically on a terminal: section headings are bold and underlined, flag and command names are green, and `<PLACEHOLDERS>` are cyan. The `error:` prefix is bold red and `tip:` is green. `NO_COLOR`, `TERM=dumb` and piped output turn it off, so redirected output stays clean.

Override the choice with `Command.colour` (only the root command's setting is used):

```fsharp
Command.create "myapp"
|> Command.colour ColourChoice.Never   // or Always, or Auto (the default)
```

`Always` wins over `NO_COLOR`; wire it to your own `--color` flag if you want users to choose. `Command.tryParse*` and `Command.parseWith` have no TTY information, so `Auto` is plain there; pass it yourself with `Command.tryParseWithTty` / `Command.parseWithTty`. Colouring is built on the separate [Flap.Console](colour-output.md) package.

## Hide things

`Arg.hidden` and `Command.hidden` omit an argument or subcommand from help (and from completions).
