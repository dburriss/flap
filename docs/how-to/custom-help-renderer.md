# How to draw help yourself

Flap draws `-h`, `--help` and `help <sub>` with its own layout. To change that layout, give the app a **help renderer** (`App.helpRenderer`): a function from a `HelpPage` (the help as data) to text. Use it to print help as Markdown, as a compact list, as JSON for another tool, or in a house style.

A renderer does not parse anything and does no I/O, so it works under Native AOT and Fable. Errors, usage lines in errors and `--version` are not drawn by it.

## Set a renderer

```fsharp
open Flap

let markdown : HelpRenderer =
    fun ctx page ->
        let arg (a: HelpArg) =
            "- `" + LabelPart.plain a.Label + "`: " + String.concat " " a.Paragraphs
        [ yield "# " + page.Path
          yield! page.About |> Option.toList
          for g in page.Args do
              yield "## " + g.Heading
              yield! g.Items |> List.map arg ]
        |> String.concat "\n"

Command.create "myapp"
|> Command.about "Does things"
|> App.ofCommand
|> App.helpRenderer markdown
```

`ctx` is a `HelpContext`: the `Theme` to draw in (already converted to what the terminal can show, and plain when colour is off) and the `Width` to wrap to (`None` = do not wrap). Style with `Style.render ctx.Theme.Header "Options:"` and wrap with `Width.wrap`.

Set it on the app with `App.helpRenderer`. Subcommands use it too, so `myapp sub --help` and `myapp help sub` go through the same function, each with the page of the command asked about.

## What a page contains

A `HelpPage` is what help shows for one command, with hidden args, commands and possible values already left out:

- `Path`, `About`, `Before`, `After`: the command path (`app remote add`) and the texts. `About` is the long about for `--help` and the short one for `-h`.
- `Usage`: the usage line as data (`Usage.Text` is `app --name <NAME> [OPTIONS]`), without `Usage: `.
- `Commands`: groups of `HelpCommand` (`Commands` first, ending with Flap's own `help`, then each help heading).
- `Args`: groups of `HelpArg`: `Arguments`, `Options` (own options, inherited globals, then `-h` and `-V`), then each `helpHeading`.
- `Examples`: from `Command.example`; empty for `-h`.
- `Long`: whether this is the `--help` variant.

A `HelpArg` has the `Label` (`-n, --name <NAME>`, as `LabelPart`s you can style), `Paragraphs` (long text for `--help`, short for `-h`), `Default`, `DefaultMissing`, `Env`, `PossibleValues`, and flags: `Required`, `Builtin`, `Inherited`. `Arg` is the full definition for anything else (`ValueHint`, `Group`, ...).

See the [help model reference](../reference/help-model.md) for every field.

## Wrapping

The model has no line breaks of its own: wrapping is the renderer's job. `ctx.Width` carries `App.helpWidth` (or the terminal width under `Command.parse`). Flap's own layout is available as `Help.renderPage`, so a renderer can fall back to it:

```fsharp
let r : HelpRenderer =
    fun ctx page ->
        if page.Path = "myapp" then myRoot ctx page else Help.renderPage ctx page
```

## Build a page without a command line

`Help.page messages long path cmd globals` builds the page for any command, for example to put help in a web page or a test:

```fsharp
let page = Help.page Messages.english true "myapp" cmd []
```

`Help.pageWith true ...` also includes hidden items (they have `Hidden = true`).

The [`Flap.Help` sample](../../samples/Flap.Help) renders help as Markdown or as a compact list, chosen with `HELP_STYLE=markdown` or `HELP_STYLE=compact`, and takes its version from the build ([Version from the build](version-from-the-build.md)).
