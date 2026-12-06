# How to customize help output

## Longer text for `--help` only

`Command.about` shows in both `-h` and `--help`. Use `Command.longAbout` for text shown by `--help` only:

```fsharp
Command.create "myapp"
|> Command.about "Does things"
|> Command.longAbout "Does things, in much more detail than fits in -h."
```

## Longer help for one option

`Arg.help` shows in both `-h` and `--help`. Use `Arg.longHelp` for more detail in `--help` only. Separate paragraphs with a blank line:

```fsharp
Arg.create "format" |> Arg.long "format"
|> Arg.help "Output format"
|> Arg.longHelp "The output format.\n\nUse json for scripts; the table format is meant for people."
```

`-h` keeps the compact table. When any visible option or argument has long help, `--help` switches its Arguments and Options sections to the long layout, like clap:

```text
Options:
      --format <FORMAT>
          The output format.

          Use json for scripts; the table format is meant for people.

          [default: table]

  -h, --help
          Print help (see a summary with '-h')
```

The fallbacks are:

- An arg with only `help` shows it in both (in the long layout, below its name, under `--help`).
- An arg with only `longHelp` shows its **first paragraph** in `-h` and in shell completions, and all of it in `--help`. Write the first paragraph as a one-line summary.
- Shell completions always use the short text, so a multi-paragraph long help never ends up in a completion menu (Fish's single-line description included).
- `Command.check` rejects `longHelp` on an `Arg.hidden` arg, since it would never be shown.

The long layout wraps to `App.helpWidth` like the rest of the help, and `app help sub` and `app sub --help` both use it.

## Add examples or notes around the help

```fsharp
|> Command.beforeHelp "Note: requires a config file."
|> Command.afterHelp "Examples:\n  myapp build --release"
```

`beforeHelp` prints above the help sections, `afterHelp` below.

For examples, use `Command.example`, which lists them in an `Examples:` section of `--help`:

```fsharp
Command.create "myapp"
|> Command.example "myapp build --release" "Build for release"
|> Command.example "myapp run" ""
```

```text
Examples:
  # Build for release
  myapp build --release

  myapp run
```

- Examples show in `--help` and `myapp help`, not in `-h`, which stays a short summary like `Command.longAbout`.
- The section goes after the options and before `afterHelp`. Each example belongs to the command that declares it, so `myapp help build` shows the examples on `build`.
- The description wraps to `App.helpWidth`; the command line never wraps, so it can be copied as is. An empty description prints just the command line.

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

## Order the options and commands

Help lists args and subcommands in the order you added them. To change that:

```fsharp
Command.create "app"
|> Command.sortHelp                                   // alphabetical within each heading
|> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.flag |> Arg.displayOrder 10)   // later
|> Command.subcommand (Command.create "init" |> Command.displayOrder -1)                         // first
```

- `Arg.displayOrder n` and `Command.displayOrder n`: lower numbers are listed first (default 0, negatives before the rest). Equal numbers keep the order they were added.
- `Command.sortHelp` (opt-in; a command and its subcommands inherit it): alphabetical by long name (or short name, or id; commands by name), ignoring case. `displayOrder` still comes first.
- Ordering is per heading: each `helpHeading` section is ordered on its own. Inherited global args are ordered together with the command's own.
- Positionals stay in index order, and `-h` / `-V` stay last. Parsing and completions are unaffected; man pages, Markdown and the help model follow the help order.

## Accept `-?` and `/?`

Windows tools often answer `/?` and `-?`. Opt in with `Command.windowsHelp`:

```fsharp
Command.create "app" |> Command.windowsHelp
```

Both show the short help, like `-h`, for the root command and every subcommand. Only the whole words `-?` and `/?` count: `-v?` is still an unknown argument (so short-flag clusters are untouched), and after `--` or as an option's value they are plain values. The help text itself does not list them. `Command.check` reports an arg that uses `-?` as its short flag, because the alias would hide it. A command with `Command.disableHelpFlag` ignores them.

## Colour

Help and error output is coloured automatically on a terminal: section headings are bold and underlined, flag and command names are green, and `<PLACEHOLDERS>` are cyan. The `error:` prefix is bold red and `tip:` is green. `NO_COLOR`, `CLICOLOR=0`, `TERM=dumb` and piped output turn it off, so redirected output stays clean; `FORCE_COLOR` and `CLICOLOR_FORCE` turn it on even when piped (`NO_COLOR` wins).

Override the choice with `App.colour` (a setting of the whole program, not of a command):

```fsharp
Command.create "myapp"
|> App.ofCommand
|> App.colour ColourChoice.Never   // or Always, or Auto (the default)
```

`Always` wins over `NO_COLOR`; wire it to your own `--color` flag if you want users to choose. `Command.tryParse*` returns errors as data and never colours them; colour is decided when you draw one. `Command.parse` and `run` do that from the terminal and environment; to draw it yourself, call `App.renderErrorWith env outTty errTty cmd error`. Colouring is built on the separate [Flap.Console](colour-output.md) package.

To change the colours, give the app a theme: `App.theme Theme.winter`, or let users choose with `App.themeFromEnv "MYAPP_THEME"`. See [How to theme console output](themes.md).

## Version

`Command.version "1.2.3"` adds `-V` and `--version`, which print `app 1.2.3`. Two options extend it:

```fsharp
Command.create "app"
|> Command.version "1.2.3"
|> Command.longVersion "1.2.3 (build 4f2c1a, 2026-12-04)"   // --version; -V keeps "app 1.2.3"
|> Command.propagateVersion                                  // subcommands answer -V too
```

- `Command.longVersion` is what `--version` prints (after the command name); `-V` prints the short one. With only a long version, both print it.
- `Command.propagateVersion` is opt-in. Subcommands without a version of their own then accept `-V` and `--version` and print their path with the inherited version (`app remote add 1.2.3`). A subcommand's own `version` wins and is passed on to its children. `Command.disableVersionFlag` on a subcommand opts it out.
- With propagation on, `Command.check` reports a subcommand arg that uses `-V` or `--version`, because it would hide the built-in flag. Rename the arg or call `Command.disableVersionFlag` on that subcommand.

To take the version from your project file instead of a string, see [Version from the build](version-from-the-build.md).

## Wrap help to the terminal width

`Command.parse` wraps help to the terminal width (at most 100 columns) when stdout is a terminal. Piped or redirected help (`myapp --help > help.txt`) is not wrapped.

- The about text and the before/after help are wrapped as paragraphs; `\n` in your text still starts a new line.
- Option and command descriptions wrap under their own column:

  ```text
  Options:
    -e, --env <ENV>  Deploys the current build to the chosen
                     environment, waiting for health checks to
                     pass before it reports success.
  ```

- When that column would be narrower than 20 columns, each description moves to the line below its name, indented by 10.
- A long `Usage:` line continues on the next line, aligned after `Usage: `.

Set a fixed width with `App.helpWidth` (a setting of the whole program). It is used whenever help or an error is drawn: by `parse` and `run`, which otherwise use the terminal's width, and by `App.renderErrorWith`; `tryParse*` still gives the same `ParseError`, which holds no width. That's useful for snapshot tests or generated docs:

```fsharp
Command.create "myapp"
|> App.ofCommand
|> App.helpWidth 80
```

## The usage line

The `Usage:` line spells out the required options and keeps `[OPTIONS]` for the rest:

```text
Usage: myapp --name <NAME> [OPTIONS] <INPUT>
```

- A required option shows its long name (or short name when it has no long one) and its value placeholder: `--name <NAME>`, `--name=<NAME>` with `Arg.requireEquals`, `--name <NAME>...` when repeatable. A required flag is just `--force`.
- A required group whose members are all options shows as alternatives, `<--json|--yaml>` (followed by `...` when the group allows several). A group with positional members is not spelled out.
- An option that is `Arg.requiredUnless` another, or conditionally required (`requiredUnlessAll`, `requiredIfEq`), is not always required, so it stays under `[OPTIONS]`.
- `[OPTIONS]` is left out when no optional option is left to list (for example when the built-in help flag is disabled).
- A required **global** option is listed in the usage of every subcommand, because the subcommand needs it too.
- A required option that is `Arg.hidden` is still listed, so the usage and the "missing required" error agree.

The usage line in errors such as `MissingRequired` is the same line.

## Describe the possible values

Give a possible value a description and `--help` lists the values one per line (`-h` stays compact). See [Possible values](possible-values.md).

## Hide things

`Arg.hidden` and `Command.hidden` omit an argument or subcommand from help (and from completions).

To hide an arg from only one of the two helps, use `Arg.hideShortHelp` (left out of `-h`, shown by `--help`) or `Arg.hideLongHelp` (left out of `--help`, shown by `-h`):

```fsharp
Arg.create "trace" |> Arg.long "trace" |> Arg.flag |> Arg.help "Print internals" |> Arg.hideShortHelp
```

- Two independent switches (clap's names) cover both cases and a combination of the two is exactly `Arg.hidden`; a single "visibility" setting would add a type for the same three states.
- Hidden from one help only, the arg still parses and is still offered by shell completions. Hidden from both (`hidden`, or both settings), it is left out of completions too.
- The usage line is the same for `-h` and `--help`: `[OPTIONS]` is shown unless every optional option is hidden from both.
- It works for positionals and inherited global args. There is no equivalent for subcommands: `Command.hidden` hides from every help, like clap.
- `Command.check` rejects `Arg.longHelp` on an arg hidden from `--help`, which would never be shown.
