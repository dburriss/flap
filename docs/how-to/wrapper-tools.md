# How to write a wrapper tool

A wrapper runs another program: `wrap [options] <program> [args...]`, like `time`, `sudo`, `env` or `xargs`. Its own options come first. Everything from the program name on belongs to the program, including words that look like options.

## Stop at the first positional

```fsharp
let wrap =
    Command.create "wrap"
    |> Command.about "Run a program with a clean environment"
    |> Command.arg (Arg.create "quiet" |> Arg.short 'q' |> Arg.long "quiet" |> Arg.flag |> Arg.help "Say nothing")
    |> Command.arg (Arg.create "env" |> Arg.short 'e' |> Arg.long "env" |> Arg.action Append |> Arg.valueName "KEY=VALUE")
    |> Command.arg (Arg.create "program" |> Arg.positional 1 |> Arg.required)
    |> Command.arg (Arg.create "args" |> Arg.positional 2 |> Arg.numArgs 0 1000 |> Arg.valueName "ARG")
    |> Command.stopAtFirstPositional
```

```text
wrap --quiet -e A=1 git log --oneline --help
  quiet   = true
  env     = [A=1]
  program = git
  args    = [log; --oneline; --help]
```

Without `stopAtFirstPositional`, `--oneline` would be an unknown option of `wrap` and `--help` would print wrap's help. With it, the first word that is not an option (or an option's value) ends option parsing.

- `wrap --help` before the program still prints wrap's help; `wrap git --help` gives `git` its `--help`.
- `--` still ends the options before the program (`wrap -- -weird-program`).
- Read the result with `Matches.tryString "program"` and `Matches.getMany "args"` and start the process yourself; the parser never does.

See the [reference](../reference/parsing-options.md#stop-parsing-options-at-the-first-positional) for the details and the interaction with subcommands, globals and `check`.

## Act on what was understood

A wrapper often wants to use the options it did understand even when the rest of the line is wrong, for example to honour `--quiet` while reporting the problem, or to offer fixes in an editor. `Command.tryParsePartial` returns the matches that parsed together with the errors:

```fsharp
let matches, errors = Command.tryParsePartial argv wrap
let quiet = Matches.flag "quiet" matches      // still read when other words failed
if not quiet then
    for e in errors do eprintfn "%s" (ParseError.render e)
```

- An empty error list is a normal success.
- Help and version requests are returned as the single error with empty matches, so check for `DisplayHelp` / `DisplayVersion` first if you handle them yourself.
- Combine with `stopAtFirstPositional`: the wrapped program's words are positionals and are never errors.

See the [reference](../reference/parsing-options.md#partial-parsing).

## One binary, several programs

A toolbox such as busybox ships one executable that behaves as `ls`, `cp` and `cat` depending on the name it is called by. Mark the root with `App.multicall` and give each program a subcommand:

```fsharp
let app =
    Command.create "toolbox"
    |> Command.subcommand (Command.create "ls" |> Command.arg (Arg.create "all" |> Arg.short 'a' |> Arg.flag))
    |> Command.subcommand (Command.create "cat" |> Command.arg (Arg.create "file" |> Arg.positional 1 |> Arg.numArgs 1 10))
    |> App.ofCommand
    |> App.multicall

[<EntryPoint>]
let main argv = Command.run argv app     // reads argv[0] for you
```

Install by linking (`ln -s toolbox ls`) or copying; `toolbox ls -a` still works. Usage, errors and `--help` read `Usage: ls`, and a handler on the `ls` subcommand runs.

In tests, or where you build the command line yourself (Fable), choose the program with `App.forProgram`:

```fsharp
let ls = App.forProgram "ls" app                // the ls subcommand as the root
App.tryParse [ "-a" ] ls                        // Matches with CommandName = "ls"
```

To generate completions or man pages for a link, apply the generator to the same command: `Completions.generate Shell.Bash (App.forProgram "ls" app)`.

See the [reference](../reference/parsing-options.md#multicall).

