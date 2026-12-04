module Flap.Tests.DocsFixture

open Flap

/// A representative tree: subcommands, aliases, globals, hidden items, possible values with descriptions,
/// env, defaults, examples, a required group, a negatable flag and nasty characters.
let app : Command =
    Command.create "greet"
    |> Command.version "1.2.0"
    |> Command.about "Greets people"
    |> Command.longAbout "Says hello to everyone you name.\n\nSecond paragraph with a back\\slash and a 'quote'.\n.not a macro"
    |> Command.author "Ada <ada@example.com>"
    |> Command.arg (
        Arg.create "name" |> Arg.short 'n' |> Arg.long "name" |> Arg.required
        |> Arg.valueName "NAME" |> Arg.env "GREET_NAME" |> Arg.help "Who to greet")
    |> Command.arg (
        Arg.create "style" |> Arg.long "style" |> Arg.defaultValue "plain" |> Arg.help "Output style"
        |> Arg.possibleValuesWith
            [ PossibleValue.create "plain" |> PossibleValue.help "Plain text" |> PossibleValue.alias "p"
              PossibleValue.create "fancy" |> PossibleValue.help "Boxed output"
              PossibleValue.create "secret" |> PossibleValue.help "Not for you" |> PossibleValue.hidden ])
    |> Command.arg (
        Arg.create "colour" |> Arg.long "colour" |> Arg.alias "color" |> Arg.flag |> Arg.negatable
        |> Arg.help "Colour the output")
    |> Command.arg (
        Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "fast"; "slow" ] |> Arg.helpHeading "Tuning"
        |> Arg.help "Speed, as a | b *c* `d` <e>")
    |> Command.arg (Arg.create "trace" |> Arg.long "trace" |> Arg.flag |> Arg.hidden |> Arg.help "Trace everything")
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag |> Arg.global' |> Arg.help "Print more")
    |> Command.arg (Arg.create "file" |> Arg.positional 1 |> Arg.valueName "FILE" |> Arg.numArgs 0 10 |> Arg.help "Files to greet")
    |> Command.example "greet --name Ada" "Greet Ada."
    |> Command.example "greet --name 'it''s' -v" ""
    |> Command.subcommand (
        Command.create "send"
        |> Command.alias "s"
        |> Command.about "Send a greeting"
        |> Command.arg (Arg.create "to" |> Arg.long "to" |> Arg.required |> Arg.valueName "ADDR" |> Arg.help "Where to send it")
        |> Command.arg (Arg.create "a" |> Arg.long "by-post" |> Arg.flag |> Arg.group "channel")
        |> Command.arg (Arg.create "b" |> Arg.long "by-mail" |> Arg.flag |> Arg.group "channel")
        |> Command.group "channel" [] true false
        |> Command.example "greet send --to bob --by-post" "Post it.")
    |> Command.subcommand (Command.create "debug" |> Command.about "Internal" |> Command.hidden)

/// Compare `actual` with `snapshots/<name>`. Set `FLAP_UPDATE_SNAPSHOTS=1` to rewrite the snapshots (then
/// review the diff).
let checkSnapshot (name: string) (actual: string) =
    let dir = System.IO.Path.Combine(__SOURCE_DIRECTORY__, "snapshots")
    let path = System.IO.Path.Combine(dir, name)
    if not (isNull (System.Environment.GetEnvironmentVariable "FLAP_UPDATE_SNAPSHOTS")) then
        System.IO.Directory.CreateDirectory dir |> ignore
        System.IO.File.WriteAllText(path, actual)
    else
        Xunit.Assert.Equal(System.IO.File.ReadAllText path, actual)
