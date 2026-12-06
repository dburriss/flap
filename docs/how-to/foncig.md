# Use Foncig for the config layers

[Foncig](https://github.com/dburriss/foncig) is a layered configuration library for F# (JSON and YAML files,
`APP__Db__Host` environment variables, provenance down to `file:line:col`, typed decoding). Flap's own loaders
are deliberately small: one file per layer, JSON and YAML. If you want more, build the layers with Foncig and
hand the result to Flap's parser, which only needs a `Flap.Config`.

Flap does not depend on Foncig. You add it to your app and convert once.

```
dotnet add package Foncig.Defaults
```

## Convert a Foncig config to a Flap config

Foncig keys are flat and separated by `:` (`Db:Host`, `Tags:0`); Flap's are separated by `.` and a list is one
entry. The conversion groups the `Tags:0`, `Tags:1` items into a list and keeps each value's provenance as its
origin, so an error says `from config ./local.json:1:10 (key 'port')`:

```fsharp
open Foncig
open Flap    // after Foncig: `Config` then means Flap's module; Foncig's is written out

let toFlap (cfg: Foncig.Config) : Flap.Config =
    let parts (key: string) = key.Split ':' |> List.ofArray
    let isIndex (s: string) = s <> "" && s |> Seq.forall System.Char.IsDigit
    let rows =
        Foncig.Config.entries cfg
        |> List.map (fun (key, value) ->
            let origin =
                Foncig.Config.tryOrigin cfg key |> Option.map Provenance.describe |> Option.defaultValue "foncig"
            parts key, value, origin)
    // `Tags:0`, `Tags:1` become the list `tags`; everything else is a single value
    let items, singles = rows |> List.partition (fun (p, _, _) -> p.Length > 1 && isIndex (List.last p))
    let lists =
        items
        |> List.groupBy (fun (p, _, _) -> p |> List.take (p.Length - 1))
        |> List.map (fun (prefix, group) ->
            let sorted = group |> List.sortBy (fun (p, _, _) -> int (List.last p))
            let (_, _, origin) = List.head sorted
            String.concat "." prefix, sorted |> List.map (fun (_, v, _) -> v), origin)
    let all = (singles |> List.map (fun (p, v, o) -> String.concat "." p, [ v ], o)) @ lists
    all |> List.fold (fun c (k, v, o) -> Config.add k v o c) Config.empty
```

Flap normalises keys (case-insensitive, `_` is `-`), so `Db:Host` is read as `db.host`.

## Parse with it

Foncig can read the command line too, but Flap owns it, so switch that layer off:

```fsharp
let options = { Defaults.options "myapp" with BaseName = "myapp"; Args = fun () -> [] }
let builder = Defaults.builder options    // myapp.yaml, myapp.{ENV}.yaml, ~/.myapp/config.yaml, MYAPP__* variables

match ConfigBuilder.build builder with
| Error errors -> errors |> List.iter (ConfigError.describe >> eprintfn "%s"); 2
| Ok cfg ->
    let env (name: string) = Option.ofObj (System.Environment.GetEnvironmentVariable name)
    let input = ParseInput.defaults |> ParseInput.withEnv env |> ParseInput.withConfig (toFlap cfg)
    match Command.tryParseIn input (List.ofArray argv) cmd with
    | Ok m -> run m
    | Error e -> eprintfn "%s" (ParseError.render e); ParseError.exitCode e
```

The precedence is unchanged: command line, then Flap's env vars (`Arg.env`, `Command.envPrefix`), then everything
Foncig layered, then the defaults. For an `--config FILE` option, add the file to the builder before building:
`ConfigBuilder.add (HostSources.file Defaults.formats true path) builder`.

Use `Command.tryParseIn` with `ParseInput.withConfig` here, not `parseWithConfigFiles`: that one reads Flap's own
files. To print errors like `Command.parse`, use `Command.parseIn` with the same input and end the program with the
code it returns.

## When to use which

| You want | Use |
|---|---|
| A config file or two, JSON or YAML, with `--config` | Flap's [own loaders](config-file.md) |
| `MYAPP__Section__Key` environment variables as config, `appsettings.{ENV}.yaml`, overrides with an explanation (`Config.explain`), typed decoding of the same settings into a record | Foncig, through the conversion above |
| Another file format (TOML) | Foncig, once it has an adapter; Flap has none yet |
