# Read settings from a config file

Let users set options in a JSON or YAML file instead of typing them every time. A value on the command line
still wins, then an environment variable, then the config file, then the default:

```
command line  >  environment  >  config file  >  default
```

This guide adds a `--config <FILE>` option, a default search path and an env var per option to an existing
command. The [config reference](../reference/config.md) has every rule.

## 1. Add the options

```fsharp
open Flap

let cmd =
    Command.create "myapp"
    |> Command.arg Arg.configFile                         // --config <FILE>
    |> Command.arg (Arg.create "port" |> Arg.long "port" |> Arg.defaultValue "8080" |> Arg.parser (Value.int |> Value.range 1 65535))
    |> Command.arg (Arg.create "tag" |> Arg.long "tag" |> Arg.action Append)
    |> Command.arg (Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.action Count |> Arg.global')
    |> Command.subcommand (
    |> App.ofCommand
    |> App.envPrefix "MYAPP"                          // MYAPP_PORT for --port, MYAPP_CONFIG for --config
    |> App.configUnknownKeys UnknownConfigKeys.Warn   // a typo in a config file is reported
        Command.create "remote"
        |> Command.subcommand (Command.create "add" |> Command.arg (Arg.create "url" |> Arg.long "url"))
    )
```

`App.envPrefix` is optional. Without it, only args with `Arg.env` read the environment.

## 2. Write a config file

A section per subcommand, a key per option (its long name):

```yaml
# .myapp.yaml
port: 9000
tag: [a, b]
verbose: 2
remote:
  add:
    url: https://example.com/repo.git
```

JSON works the same way, with the same keys. A list of plain values is a list; use it for `Append` and
multi-value options. A key that is not the long name is set with `Arg.configKey "server.port"`. Positionals
are only read from config when they have an explicit key.

## 3. Parse with the files

```fsharp
[<EntryPoint>]
let main argv =
    let m = cmd |> Command.parseWithConfigFiles (ConfigSearch.defaultFor "myapp") (List.ofArray argv)
    printfn "port %s" (Matches.getString "port" m)
    0
```

`ConfigSearch.defaultFor "myapp"` reads, from the least to the most specific, the first of these that exists in
each place:

1. `/etc/myapp/config.{yaml,yml,json}` (`%PROGRAMDATA%\myapp` on Windows)
2. `~/.config/myapp/config.{yaml,yml,json}` (`$XDG_CONFIG_HOME`, or `%APPDATA%\myapp` on Windows)
3. `.myapp.{yaml,yml,json}` in the current directory

Then the file named by `--config FILE` (or `MYAPP_CONFIG`) is read last, so it wins. It must exist; the others
may be missing. Add your own layers with `ConfigSearch.layer [ "myapp.yaml" ]`. Use the `Dirs` module
([reference](../reference/config.md#directories)) if you also keep data or a cache.

To see where a value came from:

```fsharp
match Matches.valueSource "port" m with
| Some(Config origin) -> printfn "port is set in %s" origin
| Some EnvVar -> printfn "port is set in the environment"
| Some CommandLine -> printfn "port is on the command line"
| _ -> printfn "port is the default"
```

## 4. Show the keys in help

```fsharp
cmd |> Command.showConfigKeys
```

adds `[env: MYAPP_PORT] [config: port]` to each option in `--help`. `Arg.hideConfigKey` hides it for one arg and
`Arg.noConfig` stops an arg from being read from config at all (the `--config` option is one).

## What happens when something is wrong

| Problem | Result |
|---|---|
| A value that does not fit the option (`port: abc`) | `error: invalid value 'abc' for '--port <PORT>': from config /home/d/.myapp.yaml (key 'port'): not a valid integer` (exit 2) |
| A file that is not valid YAML or JSON | `error: cannot read config file ./.myapp.yaml (line 4, column 3): ...` (exit 2) |
| `--config` names a file that does not exist | `error: cannot read config file nope.yaml: file not found` (exit 2) |
| A key that matches no option | ignored, a `warning:` line (`Warn`) or an error with a did-you-mean tip (`Reject`) |

`--help` and `--version` still work when a config file is broken.

## Test without files

The parser takes the config as data, like it takes the environment:

```fsharp
let config = Config.ofList "test" [ "port", [ "9000" ]; "tag", [ "a"; "b" ] ]
let result = Command.tryParseIn (ParseInput.defaults |> ParseInput.withConfig config) [] cmd
```

`ConfigFiles.parseYaml "name.yaml" text` and `parseJson` build a `Config` from text, so you can test loaders
without touching the disk too. For Fable, where there is no file system, read the text yourself and pass it in.

## Use a different config library

To layer files, environment variables and more with a dedicated library, see
[Use Foncig for the config layers](foncig.md).
