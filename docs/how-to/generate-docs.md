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
for name, page in Docs.manPages o greet do
    File.WriteAllText(Path.Combine("man", name), page)

// or the whole tree in one page
File.WriteAllText("man/greet.1", Docs.man o greet)
```

- **One page per command** is what `git` and `cargo` ship. Each page has NAME, SYNOPSIS (the usage line), DESCRIPTION, ARGUMENTS, OPTIONS, GLOBAL OPTIONS, SUBCOMMANDS, EXAMPLES, ENVIRONMENT, EXIT STATUS (0 and 2), VERSION, AUTHOR and SEE ALSO (the parent and the subcommands).
- **One page for the tree** has the root command's sections, then a COMMANDS section with a subsection per subcommand.
- `ManOptions.section 8`, `manual "Admin Commands"`, `source "Acme 9"` and `includeHidden` change the header and what is included.

Check a page with `mandoc -T lint greet.1` and read it with `man ./greet.1`. To install, copy the files to `<prefix>/share/man/man1/`.

A complete example is in `samples/Flap.Sample`: `sample --generate-docs docs/` writes its own man pages.

See the [documentation generation reference](../reference/docs.md) for every function and option.
