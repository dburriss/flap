# How to write your own value parser

A value parser is `string -> Result<'T, string>`: the value in, a typed result or the reason it is wrong out. Build yours from the built-in ones with the combinators, which take the parser last so they pipe. Flap puts the reason in `invalid value 'x' for '--port': <reason>`, so write the reason only, in lower case, without a full stop.

## Add a check

```fsharp
let positive = Value.int |> Value.filter (fun n -> n > 0) "must be positive"
let port = Value.int |> Value.range 1 65535        // must be between 1 and 65535
let workers = Value.uint |> Value.atMost 64u        // must be at most 64
```

## Convert the result

```fsharp
let timeoutMs = Value.duration |> Value.map (fun t -> int t.TotalMilliseconds)
let megabytes = Value.size |> Value.map (fun bytes -> bytes / 1_000_000L)
```

## Convert with something that can fail

`Value.andThen` takes a function returning `Result<'b, string>`:

```fsharp
type Percent = Percent of int

let percent =
    Value.string
    |> Value.andThen (fun s ->
        if s.EndsWith "%" then Value.int (s.TrimEnd '%') else Error "expected a number followed by %")
    |> Value.range 0 100
    |> Value.map Percent
```

Use `Value.mapError` to replace a built-in message with one of your own:

```fsharp
let retries = Value.int |> Value.mapError (fun _ -> "expected a whole number") |> Value.range 0 10
```

## Use it on an arg

```fsharp
let retriesArg = Arg.create "retries" |> Arg.long "retries" |> Arg.defaultTyped string 3 |> Arg.typed retries
let cmd = Command.create "app" |> Command.argKey retriesArg
let n : int = Command.parse argv cmd |> Matches.get retriesArg
```

The parser runs while parsing, on command-line, env and default values, so a bad value is a usage error (exit code 2) and `Matches.get` cannot fail.

## Give it a value name and hint

Wrap it with `Value.describe`, and finish the arg with `typedWith`. Help then shows `--config <FILE>` and completions offer paths; the arg's own `valueName` and `valueHint` still win:

```fsharp
let configFile = Value.describe "FILE" (Some(FileWithExt [ "json"; "yaml" ])) Value.file
let config = Arg.create "config" |> Arg.long "config" |> Arg.typedWith configFile
```

If your parser reads standard input for `-`, add `Arg.readsStdin` so `Command.check` can reject two such args.

## Keep it portable

Flap itself must run under Native AOT and Fable, and so should parsers you share:

- No reflection and no `%A`.
- Don't use `Parse`/`TryParse` without a culture. Digits only and `.` as the decimal point is easiest to do by hand; if you call `Double.TryParse`, pass `CultureInfo.InvariantCulture` and `NumberStyles.Float`.
- `DateTime.TryParse`, `TimeSpan.TryParse` and `Uri` can differ under Fable. `Value.date`, `Value.duration` and friends are hand-written for that reason; compose them rather than calling `System` directly.
- Don't touch the file system or stdin inside a parser. Return `Value.fileOrStdin`'s `Input`, or take a `FileSystem` like `Value.existingFile`, and do the I/O at the edge.

Reference: [Value parsers](../reference/value-parsers.md).
