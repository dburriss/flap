# Help model reference

The types a [help renderer](../how-to/custom-help-renderer.md) works with. All are plain records; build a page with `Help.page`.

## Functions

| Function | Purpose |
|---|---|
| `App.helpRenderer r` | Draw `-h`, `--help` and `help <sub>` with `r`. Root command only; subcommands use it |
| `Help.page messages long path cmd globals` | The `HelpPage` of `cmd` (`long` = the `--help` variant). `globals` are the global args it inherits; hidden items are left out |
| `Help.pageWith messages includeHidden long path cmd globals` | As `page`; with `includeHidden`, hidden items are listed (`Hidden = true`) |
| `Help.renderPage ctx page` | Flap's own renderer, a `HelpRenderer` |
| `Help.show theme path cmd globals long` | What the parser prints: the command's renderer, or `renderPage` |
| `Help.usageOf path cmd globals` | The `HelpUsage` of a command |
| `LabelPart.plain parts` | A label as plain text |

## `HelpRenderer` and `HelpContext`

```fsharp
type HelpRenderer = HelpContext -> HelpPage -> string
type HelpContext = { Theme: Theme; Width: int option }
```

`Theme` is converted to the stream's colour level; with colour off every style is empty. `Width` is `App.helpWidth`, or the terminal width (at most 100) under `Command.parse`; `None` means do not wrap.

## `HelpPage`

| Field | Type | |
|---|---|---|
| `Path` | `string` | `app remote add` |
| `Long` | `bool` | `--help` (long texts) rather than `-h` |
| `Before` / `After` | `string option` | Before- and after-help text |
| `About` | `string option` | The long about when `Long` and one is set, otherwise the about |
| `Usage` | `HelpUsage` | `Command` (the path) and `Parts` (`--name <NAME>`, `[OPTIONS]`, `<COMMAND>`...); `Text` joins them |
| `Commands` | `HelpGroup<HelpCommand> list` | `Commands` (ending with the built-in `help`), then one group per `Command.helpHeading`. Empty without subcommands |
| `Args` | `HelpGroup<HelpArg> list` | `Arguments`, `Options`, then one group per `Arg.helpHeading`. Empty groups are left out |
| `Examples` | `(string * string) list` | Command line and description; empty for `-h` |

A `HelpGroup<'T>` is `{ Heading: string; Items: 'T list }`. The heading has no colon.

## `HelpArg`

| Member | Type | |
|---|---|---|
| `Arg` | `Arg` | The definition |
| `Label` | `LabelPart list` | `-n, --name <NAME>`, `<FILE>...`, `--[no-]color`. Flap's layout indents options without a short name by four spaces; the label does not |
| `Paragraphs` | `string list` | Long text split at blank lines for `--help`; the short text as one paragraph for `-h` |
| `Default` | `string option` | Unless `hideDefaultValue` |
| `DefaultMissing` | `string option` | |
| `Env` | `string option` | Unless `hideEnv` |
| `PossibleValues` | `PossibleValue list` | Visible values; empty with `hidePossibleValues`. Flap lists them one per line when one has a description |
| `Builtin` | `bool` | `-h` or `-V` added by Flap |
| `Inherited` | `bool` | A global arg of a parent command |
| `Hidden` | `bool` | Hidden from this variant; only `true` with `pageWith true` |
| `Id`, `Positional`, `Required` | | Shortcuts for `Arg.Id`, `Arg.Index.IsSome`, `Arg.Required` |

`LabelPart` is `Text` (punctuation), `Name` (`--name`) or `Value` (`<NAME>`).

## `HelpCommand`

`Name`, `Aliases`, `About`, `Hidden` (only with `pageWith true`) and `Builtin` (the `help` subcommand Flap adds).

## Compatibility

`Help.render`, `renderWith`, `renderThemed` and the usage functions keep their signatures and output; they draw a page with `Help.renderPage`. Fields are only added to these records between releases, so build them with `Help.page`, not by record literal.
