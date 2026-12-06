# How to localise help and errors

Flap writes some text itself: help headings (`Usage:`, `Options:`), `[default: ..]` notes, `error:` and `tip:`, every parse error, deprecation warnings. It all comes from a `Messages` record, so you can ship your CLI in another language without touching the parser. Your own text (`Arg.help`, `Command.about`) is yours to translate. For every field see the [Messages reference](../reference/messages.md).

## Use a built-in language

Dutch (`Messages.dutch`) and German (`Messages.german`) ship with Flap, next to `Messages.english`, the default. Set one on the app with `App.messages`; subcommands use it too:

```fsharp
open Flap

Command.create "app"
|> App.ofCommand
|> App.messages Messages.dutch
|> App.parse (List.ofArray argv)
```

```
fout: onverwacht argument '--nmae' gevonden

  tip: er bestaat een vergelijkbaar argument: '--name'

Gebruik: app [OPTIES] [OPDRACHT]
```

Set it before `App.withCompletionCommand`, which words its own help when it is added. The translations are written for Flap and a native speaker's corrections are welcome.

## Let the user choose

The parser never reads the environment, so choose the language at the edge of your program and pass the record in. `Messages.fromLocale` takes a function that looks up a variable and follows the POSIX order, the first of `LC_ALL`, `LC_MESSAGES` and `LANG` that is set and not empty (`nl_NL.UTF-8` is Dutch; `C`, `POSIX` and languages without messages are English):

```fsharp
let env (name: string) =
    match System.Environment.GetEnvironmentVariable name with
    | null -> None
    | v -> Some v

// --lang wins, then MYAPP_LANG, then the locale, then English
let messages =
    langFromArgs argv                                       // your own lookup of --lang in argv
    |> Option.orElse (env "MYAPP_LANG" |> Option.bind Messages.tryFind)
    |> Option.defaultWith (fun () -> Messages.fromLocale env)

Command.create "app" |> App.ofCommand |> App.messages messages |> App.parse argv
```

`Messages.tryFind` takes `nl`, `nl-NL` and `nl_NL.UTF-8`, so on .NET `Messages.tryFind System.Globalization.CultureInfo.CurrentUICulture.Name` follows the culture too. `Messages.names` lists the codes, handy as the possible values of a `--lang` option. `samples/Flap.Sample` does all of this (`--lang nl`, `SAMPLE_LANG`, `LANG`).

If you call `App.tryParse` yourself, draw the error with the app's record: `ParseError.renderMessages (App.messagesOf app) Flap.Console.Theme.plain error` (or `ParseError.renderUsing app.Look.HelpRenderer { Theme = Flap.Console.Theme.plain; Width = app.Look.HelpWidth; Messages = App.messagesOf app } error` to use its help renderer and width). `App.parse` and `run` do that for you.

## Change a few messages

A record is plain data, so copy it and replace what you want:

```fsharp
let mine =
    { Messages.english with
        LabelError = "oops:"
        ErrUnexpectedArgument = fun arg -> "I don't know " + arg }
```

## Write a translation

Copy `Messages.english` from [`src/Flap/Messages.fs`](../../src/Flap/Messages.fs) and translate the values. Templates are functions, so you control word order and plurals:

```fsharp
// Dutch puts the verb last, and the count picks the plural
ErrRequired = fun n -> if n = 1 then "het volgende verplichte argument is niet opgegeven:" else "de volgende verplichte argumenten zijn niet opgegeven:"
ErrAmbiguousSubcommand = fun name candidates -> "de subopdracht '" + name + "' is dubbelzinnig; het kan " + quoted candidates + " zijn"
```

- Write headings without the colon and set `HeadingColon` (French: `" :"`).
- A reason such as `WhyRequiredWhen` is inserted into `ErrRequiredIf`, so write them to fit together in your language.
- Keep each argument in the sentence: the quotes are yours to place.

Check a translation with the tools in [Snapshot test a CLI](snapshot-test-a-cli.md): `Snapshot.help` and `Snapshot.errors` with `cmd |> App.messages myLanguage` give files a translator can read. Flap's own tests check that every field of a built-in translation differs from English, keeps its arguments and is not empty.

## Resource files

If your app keeps its text in `.resx` files, build the record from them at startup (`Messages.english` with fields replaced from `ResourceManager`). Flap does not read resources itself: they need reflection and satellite assemblies, which the library avoids for Native AOT and Fable, and the current culture is global state that would make parsing impure.

## What is not translated

The bodies of `Command.check` messages (for you, the developer), the reasons of the built-in `Value` parsers and of your own validators, the per-shell completion install instructions, config file loading problems, and generated man pages and Markdown. See the [Messages reference](../reference/messages.md#what-is-not-covered).
