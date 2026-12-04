# Documentation generation reference

All functions are pure: they return text or `(path, content)` pairs and never touch files, the console or the clock. For a walkthrough see [How to generate documentation](../how-to/generate-docs.md).

```fsharp
Docs.manPages : ManOptions -> Command -> (string * string) list   // one page per command
Docs.man      : ManOptions -> Command -> string                   // the whole tree in one page

Docs.markdown      : MarkdownOptions -> Command -> string                   // one document
Docs.markdownFiles : MarkdownOptions -> Command -> (string * string) list   // one file per command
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
