# Documentation generation reference

All functions are pure: they return text or `(path, content)` pairs and never touch files, the console or the clock. For a walkthrough see [How to generate documentation](../how-to/generate-docs.md).

```fsharp
Docs.manPages : ManOptions -> Command -> (string * string) list   // one page per command
Docs.man      : ManOptions -> Command -> string                   // the whole tree in one page

Docs.markdown      : MarkdownOptions -> Command -> string                   // one document
Docs.markdownFiles : MarkdownOptions -> Command -> (string * string) list   // one file per command
Docs.spec        : SpecOptions -> Command -> string       // JSON
Docs.specVersion : int                                   // 1

Docs.replaceBetween : startMarker: string -> endMarker: string -> replacement: string -> text: string -> Result<string, string>
```

## What is documented

The same view of the tree as `--help` (`--help` text: long help, long about):

- **Visible only.** Args hidden from `--help`, hidden commands and hidden possible values are left out unless `includeHidden` is set. With it they are marked `[hidden]` / `(hidden)`.
- **Inherited globals** are listed once per command under their own heading, not repeated in the declaring command.
- **Notes** use the help's wording: `[required]`, `[default: x]`, `[default missing: x]`, `[env: X]`, `[possible values: a, b]`. Possible values with a description are listed one per line, with their aliases.
- **The usage line** is `Help.usage`, never wrapped, with required options spelled out.

## Man pages

```fsharp
type ManOptions =
    { Section: int            // 1
      Date: string            // the header date, supplied by you
      Manual: string          // "User Commands"
      Source: string option   // None = "<name> <version>"
      IncludeHidden: bool }

ManOptions.create        : date: string -> ManOptions
ManOptions.section       : int -> ManOptions -> ManOptions
ManOptions.manual        : string -> ManOptions -> ManOptions
ManOptions.source        : string -> ManOptions -> ManOptions
ManOptions.includeHidden : ManOptions -> ManOptions
```

File names are `<path joined with ->.<section>`: `greet.1`, `greet-send.1`.

Escaping: a backslash is `\e`; a line starting with `.` or `'` gets `\&`; hyphens in option names, command names and examples are `\-`; quotes in header values are `\(dq`. Prose keeps plain hyphens.

Exit status: `0` success (also help and version), `2` usage error, like `Command.parse`.

## Markdown

```fsharp
type MarkdownOptions = { Title: string option; IncludeHidden: bool }

MarkdownOptions.create        : MarkdownOptions            // title "<name> reference", hidden items left out
MarkdownOptions.title         : string -> MarkdownOptions -> MarkdownOptions
MarkdownOptions.includeHidden : MarkdownOptions -> MarkdownOptions
```

`Docs.markdown` returns one document: `# <title>`, the about text, the version, a `## Commands` table of every command (linked to `#app-remote-add`), then `## app remote add` sections. `Docs.markdownFiles` returns `app.md`, `app-remote.md`, ... each with a `Parent:` link and a subcommand table linking to the other files, and the version in the root file.

Each section has the description, `**Usage:**`, `**Aliases:**`, a `**Subcommands:**` table, `**Arguments:**`, `**Options:**` (one list per help heading), `**Inherited options:**` and `**Examples:**` in a code block. Option notes read `*Required.*`, `Default: `x`.`, `Env: `X`.`, `Possible values: `a`, `b`.`; possible values with descriptions are a nested list.

### replaceBetween

`Docs.replaceBetween start end replacement text` returns `text` with what is between the first `start` marker and the next `end` marker replaced by `replacement` (on lines of its own, markers kept). `Error` when a marker is empty or missing, the end is missing after the start, or the start marker occurs more than once.

## JSON spec

```fsharp
type SpecOptions = { IncludeHidden: bool }

SpecOptions.create        : SpecOptions
SpecOptions.includeHidden : SpecOptions -> SpecOptions
Docs.spec                 : SpecOptions -> Command -> string
Docs.specVersion          : int    // 1
```

The output is one JSON object (UTF-8, two-space indent, ending in a newline). Every key is always present: an absent value is `null` and an empty list is `[]`. Strings escape `"`, `\`, `\n`, `\r`, `\t`, `\b`, `\f` and other control characters as `\u00XX`; every other character, including non-ASCII, is written as is.

### Versioning

`specVersion` (an integer on the root object) changes only when a field is renamed, removed or changes meaning. Adding a field does not change it, so readers must ignore keys they do not know. This page describes version `1`.

### Command object

The root has `specVersion` too; subcommands are the same object without it.

| Key | Type | Meaning |
|---|---|---|
| `specVersion` | integer | Format version (root only). |
| `name` | string | The command name. |
| `aliases` | string[] | Other names of a subcommand. |
| `about`, `longAbout` | string or null | Short and long description. |
| `version` | string or null | Version text. |
| `author` | string or null | Author text. |
| `hidden` | boolean | A hidden command (`true` only with `includeHidden`). |
| `usage` | string | The usage line without `Usage: `, e.g. `greet --name <NAME> [OPTIONS] [COMMAND]`. |
| `subcommandRequired` | boolean | A subcommand must be given. |
| `args` | Arg[] | Positionals (in order), then options, then `-h` / `-V` (`"builtin": true`). Global args are listed on the command that declares them. |
| `groups` | Group[] | `{ id, members: string[], required, multiple }`, including groups implied by `Arg.group`. |
| `examples` | `{ command, description }`[] | From `Command.example`; `description` may be `""`. |
| `commands` | Command[] | The subcommands. |

### Arg object

| Key | Type | Meaning |
|---|---|---|
| `id` | string | The arg id (what `Matches` uses). |
| `kind` | `"flag"`, `"option"` or `"positional"` | A flag takes no value. |
| `action` | `set`, `append`, `setTrue`, `setFalse`, `count`, `help`, `version` | What the arg does. |
| `builtin` | boolean | `-h` / `-V`, added by Flap. |
| `short` | string or null | The short name without the dash. |
| `long`, `aliases` | string or null, string[] | Long name and long aliases, without the dashes. |
| `index` | integer or null | Position of a positional. |
| `valueName` | string or null | The placeholder, e.g. `NAME`; null for flags. |
| `help`, `longHelp` | string or null | What `-h` and `--help` show. |
| `required`, `global`, `hidden` | boolean | |
| `multiple` | boolean | Can be given more than once, or takes several values. |
| `minValues`, `maxValues` | integer, integer or null | Value count bounds; `maxValues` is null when unbounded. |
| `delimiter` | string or null | Splits one value into several. |
| `default`, `defaultMissing`, `env` | string or null | Default, default when the option has no value, env var. |
| `negatable`, `requireEquals`, `ignoreCase` | boolean | `--no-x`, `--opt=value` only, case-insensitive values. |
| `possibleValues` | `{ name, help, aliases, hidden }`[] | `help` is string or null. |
| `valueHint` | string or null | `anyPath`, `filePath`, `dirPath`, `fileWithExt` or `other`. |
| `extensions` | string[] | The extensions of `fileWithExt`. |
| `helpHeading` | string or null | The help section. |
| `requires`, `conflictsWith`, `requiredUnless`, `groups` | string[] | Relationships, as arg or group ids. |
| `exclusive` | boolean | Must be used alone. |
