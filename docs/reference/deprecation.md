# Deprecation reference

Mark an arg, a possible value, a subcommand or an alias as deprecated: it is **still accepted**, but using it produces a **warning** on stderr, and help marks it `[deprecated]`. This is cobra's `Deprecated` and `MarkDeprecated`. Parsing stays pure: the warnings come back with the `Matches`, and only `Command.parse` and `Command.run` print them.

## What can be deprecated

| What | Mark it with | Warning subject |
| --- | --- | --- |
| an arg (option, flag or positional) | `Arg.deprecated message` / `Arg.deprecatedWith message replacement` | `argument '--old'` |
| a long alias of an arg | `Arg.deprecatedAlias "old" message` (adds the alias; the arg's own long name is the replacement) | `alias '--old' of '--new'` |
| a possible value | `PossibleValue.deprecated message` / `deprecatedWith message replacement` | `value 'xml' of '--format'` |
| a subcommand | `Command.deprecated message` / `deprecatedWith message replacement` | `subcommand 'app old'` |
| an alias of a subcommand | `Command.deprecatedAlias "ls" message` (adds the alias; the command's name is the replacement) | `alias 'ls' of subcommand 'app list'` |

```fsharp
let app =
    Command.create "app"
    |> Command.arg (Arg.create "out" |> Arg.long "out" |> Arg.deprecatedWith "renamed" "--output")
    |> Command.arg (
        Arg.create "format" |> Arg.long "format"
        |> Arg.possibleValuesWith
            [ PossibleValue.create "json"
              PossibleValue.create "xml" |> PossibleValue.deprecatedWith "XML is going away" "json" ])
    |> Command.subcommand (Command.create "list" |> Command.deprecatedAlias "ls" "use the full name")
```

## The warning

```
warning: argument '--out' is deprecated: renamed; use '--output' instead
warning: value 'xml' of '--format' is deprecated: XML is going away; use 'json' instead
warning: alias 'ls' of subcommand 'app list' is deprecated: use the full name; use 'list' instead
```

- Written to **stderr**, never stdout, so piped output is unchanged. Nothing is printed when the parse fails: only the error is.
- `warning:` is drawn with the theme's `Warning` role, in bold, and follows the same colour rules as `error:` ([Themes](../how-to/themes.md)).
- Each thing warns **once**, however often it is used, in the order it appeared on the command line. The subcommand's own warning comes before the warnings of its args.
- It warns when the arg is given on the command line **or** by its environment variable (`argument '--tok' (from environment variable APP_TOK) is deprecated`). A **default** never warns, including a deprecated value used as the default. Config files do not warn yet.
- The message may be empty: the line is then `warning: argument '--x' is deprecated`.

## Reading the warnings yourself

`Matches.warnings` on the **root** matches lists the warnings of the whole command line:

```fsharp
match Command.tryParse argv app with
| Ok m ->
    for w in Matches.warnings m do
        eprintfn "%s" (Warning.render w)         // or Warning.renderThemed theme w
| Error e -> ...
```

A `Warning` is `{ Kind; Subject; Deprecation }`; `Kind` is `DeprecatedArg`, `DeprecatedAlias`, `DeprecatedValue` or `DeprecatedSubcommand`, and a `Deprecation` is `{ Message; Replacement }`. Apps that call `Command.tryParse` themselves decide whether and where to print; `Command.parse`, `Command.run` and the other edge functions print them for you.

## In help

- An arg shows `[deprecated]` after its description, a subcommand after its about text, and a possible value `xml (deprecated)` in the list.
- To leave one out of help entirely, add `Arg.hidden`, `Command.hidden` or `PossibleValue.hidden`: it is then still accepted and still warns.
- The help model carries it: `HelpArg.Arg.Deprecated`, `HelpCommand.Deprecated`, `PossibleValue.Deprecated`.
- Shell completions, man pages, Markdown and the JSON spec do not mention deprecation yet.

## Retire it later

A deprecated item behaves exactly as before, so removal is a normal definition change. Use `Command.check`'s duplicate checks as usual: a deprecated alias is a regular alias and takes part in them.
