# How to generate documentation from your command definition

Flap can turn a `Command` into a man page, Markdown reference docs and a machine-readable spec. Like `Completions.generate`, the generators are pure functions: a command and some options in, text out. Writing the files is your job, so the library does no I/O and the same definition always gives the same output.

This page uses a small tool called `greet`:

```fsharp
let greet =
    Command.create "greet"
    |> Command.version "1.2.0"
    |> Command.about "Greets people"
    |> Command.arg (Arg.create "name" |> Arg.short 'n' |> Arg.long "name" |> Arg.required |> Arg.env "GREET_NAME" |> Arg.help "Who to greet")
    |> Command.example "greet --name Ada" "Greet Ada."
    |> Command.subcommand (Command.create "send" |> Command.about "Send a greeting")
```

Everything the help shows is in the docs: the usage line (with required options), long help, defaults, `env`, possible values with their descriptions, help headings, aliases, globals and examples. Hidden args, commands and possible values are left out unless you ask for them with `includeHidden`.

## Man pages

```fsharp
let o = ManOptions.create "2026-12-04"    // the date is an input: Flap never reads the clock

// one page per command: ("greet.1", ...), ("greet-send.1", ...)
for name, page in Docs.manPages o (App.ofCommand greet) do
    File.WriteAllText(Path.Combine("man", name), page)

// or the whole tree in one page
File.WriteAllText("man/greet.1", Docs.man o (App.ofCommand greet))
```

- **One page per command** is what `git` and `cargo` ship. Each page has NAME, SYNOPSIS (the usage line), DESCRIPTION, ARGUMENTS, OPTIONS, GLOBAL OPTIONS, SUBCOMMANDS, EXAMPLES, ENVIRONMENT, EXIT STATUS (0 and 2), VERSION, AUTHOR and SEE ALSO (the parent and the subcommands).
- **One page for the tree** has the root command's sections, then a COMMANDS section with a subsection per subcommand.
- `ManOptions.section 8`, `manual "Admin Commands"`, `source "Acme 9"` and `includeHidden` change the header and what is included.

Check a page with `mandoc -T lint greet.1` and read it with `man ./greet.1`. To install, copy the files to `<prefix>/share/man/man1/`.

A complete example is in `samples/Flap.Sample`: `sample --generate-docs docs/` writes its own man pages, Markdown docs and JSON spec.

## Markdown reference docs

```fsharp
let md = MarkdownOptions.create

// one document: a title, an index of every command with anchors, then a section per command
File.WriteAllText("docs/cli.md", Docs.markdown md (App.ofCommand greet))

// or one file per command, linked to each other: ("greet.md", ...), ("greet-send.md", ...)
for name, doc in Docs.markdownFiles md (App.ofCommand greet) do
    File.WriteAllText(Path.Combine("docs/cli", name), doc)
```

Each command has its usage line, aliases, a table of subcommands, and lists of arguments, options and inherited (global) options, then examples. Options are a list rather than a table because possible values, defaults and notes don't fit a table cell. The output uses plain CommonMark plus tables, so it renders on GitHub. Headings are `## greet send`, so the anchor is `#greet-send`; the top heading is `<name> reference` so it never takes the root command's anchor. Prose and code are escaped for Markdown (`|`, `*`, `_`, `<`, backticks, and lines that look like headings or lists).

### Keep a README section up to date

Put two marker comments in the README and let `Docs.replaceBetween` refresh what is between them:

```markdown
<!-- cli-docs:start -->
<!-- cli-docs:end -->
```

```fsharp
let readme = File.ReadAllText "README.md"
match Docs.replaceBetween "<!-- cli-docs:start -->" "<!-- cli-docs:end -->" (Docs.markdown md (App.ofCommand greet)) readme with
| Ok updated -> File.WriteAllText("README.md", updated)
| Error msg -> failwith msg      // a marker is missing or duplicated
```

The markers stay, running it twice changes nothing, and a missing, misordered or duplicated marker is an `Error` instead of a damaged README. Run it in CI and fail when `git diff` is not empty to keep the docs in step with the code.

## A JSON spec for tools and agents

```fsharp
File.WriteAllText("greet.spec.json", Docs.spec SpecOptions.create (App.ofCommand greet))
```

The whole command tree as JSON: names, aliases, usage, every arg (kind, short and long names, value name, required, default, env, possible values with descriptions, relationships), groups, examples and subcommands. Use it to feed an external completion engine (carapace, Fig, usage), to give an AI agent a precise description of your CLI, or to diff the command surface between releases. The format is versioned (`specVersion`, currently `1`) and documented in the [reference](../reference/docs.md#json-spec); it is built with `Flexi.Json`, so there is no `System.Text.Json` and no reflection.

## Hidden items

Each generator leaves out hidden args, commands and possible values. `ManOptions.includeHidden`, `MarkdownOptions.includeHidden` and `SpecOptions.includeHidden` put them back (marked `[hidden]`, `*Hidden.*` or `"hidden": true`), which is useful for internal documentation.

## Wiring it into your app

Flap has no built-in `docs` or `man` subcommand: a man page needs a date, which the library will not read from the clock, and writing files is the app's job. Add a hidden option or a small build step that calls the generators (see `samples/Flap.Sample`), or generate the files in CI and commit or publish them.

See the [documentation generation reference](../reference/docs.md) for every function and option.
