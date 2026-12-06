# Design

Flap is a clap-style parser for F#. This page explains the main choices behind it.

## Why a builder API, not attributes

Parsers such as clap's derive API, or F# libraries built on attributes and discriminated unions, rely on reflection to read the shape of your types. Reflection is the one thing Native AOT and Fable cannot do well.
Flap describes a command as plain data (records built by piping functions), so the parser walks values it already holds. There is nothing to discover at run time.

This also explains the `--reflectionfree` requirement: F# generates reflection-based `ToString` for `%A`, so the library avoids `%A` and asks AOT apps to compile reflection-free.

## Why a pure core

`Command.tryParseIn` (and its short forms `tryParse` and `tryParseWith`) returns `Result<Matches, ParseError>` and never touch the console, the environment or the process. Console I/O lives only in `Command.parse`.
This keeps the core testable, makes it work under Fable (where there is no portable console or environment), and lets you decide how to present errors. `Command.parseIn` sits in between: it takes a `RunIo` for output and a `ParseInput` for everything else, prints, and returns `Error exitCode` instead of exiting, so only `Command.parse` and `parseWithConfigFiles` call `exit`.

## Why one input record

Everything a parse reads besides the command line (the environment, config values, a reader for `@file` words, config files that could not be read) is one `ParseInput` record, the way the edges of a run are one `RunIo`. Each family of functions has one core taking it (`tryParseIn`, `tryParseAllIn`, `tryParsePartialIn`, `tryRunIn`, `parseIn`, `runIn`), plus short forms for the common case (`tryParse`, `tryParseWith env`, `parse`, `run`). Before this, each new concern (terminals, config, response files) doubled the functions: `tryParseWithConfigTty`, `parseWithConfigLoaderTty` and so on. A new input is now one field and one `ParseInput.withX` setter, and every function that takes the record gets it. Terminal information is not in the record because it is not an input to parsing: a `ParseError` is data, and the stream's colour only matters when it is drawn (see [Why colour is a separate package](#why-colour-is-a-separate-package-resolved-per-stream)).

## Why `Matches` and explicit parsers

A parse result stores strings. You convert with explicit parsers (`Value.int`, `Value.oneOf`, ...) rather than a generic `get<'T>`, because generic conversion needs reflection or statically resolved type machinery that does not survive AOT/Fable.
Getters that parse a value by its string id (`Matches.getInt`, `getWith`, `tryGetWith`, ...) return `Result`, so a bad value is a value you handle, not an exception. The getters that take an `ArgKey` (`Matches.get`, `tryGet`, `getAll`) and `getString` throw instead, but only for a mistake in the app, never for anything the user typed: the parser already checked the value when it parsed the command line, so a failure means the arg was not added with `Command.argKey`, the key reads another command's matches, or a required arg was never defined. Use `tryString` or `tryGet` for an arg that may be absent.

## Why follow clap

Flap copies clap's vocabulary (`Arg`, `Command`, `conflictsWith`, `requires`, groups, external subcommands) and conventions (exit code 2 for usage errors, did-you-mean suggestions, help layout). People who know clap know what to expect, and the behaviour has been worked out by a mature tool.

## Why completions are generated from the definition

Because the command is data, `Completions.generate` can derive scripts for every shell from the same tree the parser uses. This keeps completions in step with the parser, including per-subcommand scoping of global args and possible values.

## Why runtime completion is hybrid

A script can only list values it knew when it was generated. Values that change (ids, project names) have to come from the running program, so an arg can carry a completer and the script then calls back into the program for that arg.

Only those args call back. Everything else (subcommands, flags, fixed values, paths) stays in the generated script, because launching a process on every Tab press costs time, more so for apps that are not compiled ahead of time. An app with no completers gets the same static script as before.

The call-back is signalled with an environment variable named after the app (`MY_TOOL_COMPLETE`) rather than a shared name. A process inherits its parent's environment, so a shared name set while completing one Flap app would also switch any Flap app it starts into completion mode.

Computing candidates is a pure function of the command tree and the words typed so far (`Complete.candidates`). Only reading the variable and printing happen at the edge, in `Command.parse`, which matches the rule that console I/O stays out of the parsing core and keeps the code Native AOT and Fable friendly.

## Why colour is a separate package, resolved per stream

The styling code (`Color`, `Style`, `Capability`) lives in `Flap.Console`, not in `Flap`, so any F# console app can use it without parsing arguments, and it also holds tables, progress bars and spinners, so they grow without touching the parser. The dependency runs one way: `Flap` uses `Flap.Console`, never the reverse. Only the pure modules are used by the parser, which keeps it Native AOT and Fable friendly; the `Terminal` record is pure, while `Terminal.system` and the spinner `Driver` read the console and run timers, so they are .NET-only (the parser uses only `Terminal.isOutputTty`/`isErrorTty`, from `Command.parse`). Rendering (`Table.render`, `Progress.render`, `Spinner.tick`) is pure and returns strings; only the driver writes and sleeps, and it prints plain static lines when output is not a terminal.

A `ParseError` is data, so parsing decides nothing about colour. Each error carries what it needs to be drawn later (for a usage error, the usage line as data, `ErrorUsage`; for help, the page, `HelpRequest`) and nothing is coloured, themed or wrapped until it is rendered: not even the width is in the error, it comes from the `HelpContext` when it is drawn. Usage is built only when an error is raised, never on a successful parse. Colour, theme and width are decided at the edge: `App.parse` and `App.run` (and `Command.parse` and `Command.run`, which lift a plain command) look at `ColourChoice`, the environment and whether each stream is a terminal, then call `ParseError.renderUsing` with a `HelpContext` (the theme of the stream the text goes to, the app's width and messages) (stdout for help, stderr for errors). `Command.tryParse*` therefore never sees a TTY flag, and the same `ParseError` can be drawn plain in a test and coloured in a terminal. The cost is that `ParseError.render` draws help with the built-in layout, since a custom `HelpRenderer` is a function and keeping functions out of `ParseError` keeps it comparable with `=`; pass the app's renderer (`ParseError.renderUsing app.Look.HelpRenderer ctx`, or `App.renderErrorWith`) to use it.

Help goes to stdout and errors to stderr, and one can be a terminal while the other is redirected, so colour is decided for each stream separately. Spinners and progress are status too, so the docs and samples drive them on `Terminal.stderr ()`: `tool | jq` gets only the data, and the animation stays on the terminal. Columns are padded on the plain text before styling, so escape codes never affect alignment.

## Why config is data, and flat

The parser reads the environment through a lookup you pass in; config works the same way, as a `Config` value you
pass to `Command.tryParseIn` (`ParseInput.withConfig`). Reading files, finding directories and printing happen in a few functions at
the edge (`parseWithConfigFiles`, `ConfigFiles.loadFile`, `Dirs.configDir`), so the core stays pure, testable
without a disk and usable under Fable.

`Config` is a flat map of dotted keys, not a tree. A subcommand is a prefix (`remote.add.url`), a list is the entry's
list of values, and layering several files is a map merge in which the later file wins per key. A tree would give
the parser nothing more and would make merging and unknown-key checks harder. Each entry remembers where it came
from, so an error can say which file and key a bad value was in.

Config sits under the environment and over the defaults because that is the order of how specific and how
deliberate each source is: a flag typed now beats an exported variable, which beats a file written last month.

Flap keeps its own loaders small: one file per layer, JSON and YAML, with the packages it already uses for `Output`.
Libraries such as [Foncig](https://github.com/dburriss/foncig) do much more (environment layers, provenance,
typed decoding, other formats), so `Config` is the seam: build one from whatever you like. Flap does not depend on
Foncig; [a how-to](../how-to/foncig.md) shows the conversion. TOML would need a new dependency and is left for
later.

## Ideas not yet built

- **TSV and Markdown codecs.** It would be good to have small, Fable- and AOT-safe codecs for TSV and Markdown (GitHub pipe tables), in the same spirit as `Flexi.Json` and `Flexi.Yaml`: a writer for table rows, and ideally a reader back into rows. The table work hand-writes the encoders it needs inside `Flap.Console` (Markdown with column alignment markers and escaped pipes, CSV with RFC 4180 quoting, TSV with tab and newline escaping). A standalone package would let other tools share them and add decoding. `FuncyDown` was considered and rejected: its table element has no alignment markers or pipe escaping, and it uses `sprintf`.
- **Markdown rendering for the terminal.** Rendering Markdown text (headings, emphasis, code, lists, tables, quotes) as styled terminal output, like `glamour`, would be a separate package rather than part of `Flap.Console`. It would depend on `Flap.Console` and reuse `Width`, `Markup`, `Panel`, `Tree`, `Bullets` and `Table` for the pieces, with a Markdown parser of its own that stays Fable- and AOT-safe. Keeping it out of `Flap.Console` means the colour and layout package carries no parser and its dependency footprint stays as it is. Not started.
