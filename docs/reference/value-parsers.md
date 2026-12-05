# Value parsers reference

A value parser is a function `string -> Result<'T, string>`. The error is only the reason; `Arg.parser`, `Arg.typed` and `Matches.tryGetWith` put it in the usual frame:

```text
error: invalid value '70000' for '--port': must be between 1 and 65535
```

Every parser here is written by hand, works the same under .NET and Fable, and ignores the current culture: the decimal point is always `.`, and there is no digit grouping. To build your own, see [Write your own value parser](../how-to/write-a-value-parser.md).

## Parsers

| Parser | Accepts | Gives | Value name |
|---|---|---|---|
| `Value.string` | anything | `string` | |
| `Value.int`, `int64` | optional sign and digits | `int`, `int64` | |
| `Value.uint`, `uint64` | digits only (no sign, no spaces) | `uint32`, `uint64` | |
| `Value.float` | a number, `.` as decimal point | `float` | |
| `Value.decimal` | optional sign, digits, optional `.digits`; no exponent, no `1,000` | `decimal` | |
| `Value.bool` | `true yes 1 on` / `false no 0 off`, any case | `bool` | |
| `Value.oneOf [ "a", A ]` | one of the names | your type | |
| `Value.guid` | `8-4-4-4-12` hex digits, any case | `Guid` | `GUID` |
| `Value.ipv4` | dotted quad: four decimal parts of 0 to 255, no leading zeros, no `127.1` shorthand | `byte[]` (4 bytes) | `IPV4` |
| `Value.uri` | absolute URI with a scheme of two or more letters; a path is not a URI | `Uri` | `URI` |
| `Value.duration` | `d h m s ms` parts, see below | `TimeSpan` | `DURATION` |
| `Value.durationOrSeconds` | like `duration`; a bare number is seconds | `TimeSpan` | `DURATION` |
| `Value.timeSpan` | `[d.]hh:mm:ss[.fffffff]` | `TimeSpan` | `TIME` |
| `Value.date` | `yyyy-MM-dd` | `DateTime` | `DATE` |
| `Value.dateTime` | `yyyy-MM-ddTHH:mm[:ss[.f..]]`, optional `Z` | `DateTime` | `DATETIME` |
| `Value.dateTimeOffset` | the same, then `Z` or `+hh:mm` / `-hh:mm` (required) | `DateTimeOffset` | `DATETIME` |
| `Value.size`, `sizeWith` | `number[unit]`, see below | `int64` bytes | `SIZE` |
| `Value.file`, `dir` | any non-empty path; nothing is checked | `string` | `FILE`, `DIR` |
| `Value.existingFile fs`, `existingDir fs` | a path that exists according to `fs` | `string` | `FILE`, `DIR` |
| `Value.fileOrStdin` | `-` or a path | `Input` | `FILE` |
| `Value.existingFileOrStdin fs` | `-` or a path of an existing file | `Input` | `FILE` |

The value name appears when you finish the arg with `Arg.typedWith Value.Described.duration` (or `parserWith`): help shows `--timeout <DURATION>`. The arg's own `valueName` and `valueHint` win. Plain `Arg.typed Value.duration` leaves the arg as it is. `Value.Described` has `duration`, `durationOrSeconds`, `timeSpan`, `size`, `date`, `dateTime`, `dateTimeOffset`, `guid`, `ipv4`, `uri`, `file`, `dir`, `existingFile fs`, `existingDir fs`, `fileOrStdin` and `existingFileOrStdin fs`. The file ones also set a completion hint (`FilePath` or `DirPath`).

## Combinators

| Function | Does |
|---|---|
| `Value.map f p` | Convert the result |
| `Value.andThen f p`, `bind` | Convert with a function that can fail |
| `Value.filter pred message p` | Reject values for which `pred` is false |
| `Value.mapError f p` | Rewrite the reason |
| `Value.range lo hi p` | Inclusive bounds, any comparable result: `must be between 1 and 65535` |
| `Value.atLeast lo p`, `atMost hi p` | One bound: `must be at least 1` |
| `Value.uriWithSchemes [ "http"; "https" ] p` | Restrict a `Uri` parser: `scheme 'ftp' not allowed (expected one of: http, https)` |
| `Value.describe name hint p` | A `ValueParser` with a value name and completion hint |

## Duration grammar

```text
duration = part { part }
part     = number unit
number   = digits [ "." digits ]
unit     = d | h | m | s | ms        (lower case; m is minutes)
```

`5s`, `250ms`, `1h30m`, `2d`, `1.5h`, `1d2h3m4s5ms`. Units go from largest to smallest and none repeats. A number without a unit (`5`) is rejected, because the unit would be a guess; use `durationOrSeconds` for that, or `timeSpan` for `01:30:00`. No negative values. Resolution is a tick (100 ns) on .NET, a millisecond under Fable.

| Input | Message |
|---|---|
| `5` | `missing unit (use d, h, m, s or ms, e.g. 5s)` |
| `1h2h` | `unit 'h' given twice` |
| `30m1h` | `units must go from largest to smallest (e.g. 1h30m)` |
| `5x` | `unknown unit 'x' (use d, h, m, s or ms)` |

## Date and time

Dates and times are ISO 8601 and checked against the calendar (`2026-02-30` fails; leap years work). Hours are 0-23, minutes and seconds 0-59, offsets up to `±14:00`. `dateTime` gives `Kind=Utc` for a trailing `Z` and `Unspecified` otherwise, and rejects another offset (use `dateTimeOffset`). `dateTimeOffset` requires the offset, so a value never silently means local time.

## Byte sizes

`number[unit]`, no spaces, units in any case, result a whole number of bytes as `int64`.

| Unit | Bytes |
|---|---|
| none, `B` | 1 |
| `KB MB GB TB PB` | 1000, 1000², ... (SI) |
| `KiB MiB GiB TiB PiB` | 1024, 1024², ... |
| `k m g t p` (one letter) | 1024, 1024², ... (like `curl`, `ls -h`, `java -Xmx`) |

`Value.sizeWith SizeBase.Si` makes the single letters SI (`512k` = 512000). The number can have a fraction (`1.5GiB` = 1610612736) if the result is a whole number of bytes (`1.5B` is `not a whole number of bytes`); at most 9 decimals. Too large for an `int64` is `size is too large`.

## `-` means standard input

`Value.fileOrStdin` parses `-` to `Input.Stdin` and anything else to `Input.Path p`. It never reads anything. A lone `-` is never a flag: it works as an option value (`--input -`, `-i-`), as a positional, and after `--`, without `allowHyphenValues`. `allowHyphenValues` is only needed for paths that start with `-` (`-weird.txt`). An empty value is rejected.

Open the input at the edge of the program (.NET only):

| Function | Does |
|---|---|
| `Input.openRead i` | A `Stream`: the file, or the process's stdin |
| `Input.readAllText i` | All of it as UTF-8 text (a byte order mark is honoured) |
| `Input.openReadWith stdin i`, `readAllTextWith stdin i` | The same, with `stdin: unit -> Stream` (a fake in tests) |
| `Input.isStdin i` | Whether it is `Stdin` (all platforms) |

Stdin can only be read once. `Value.Described.fileOrStdin` marks its arg as reading stdin (`Arg.readsStdin` does it for your own parser), and `Command.check` reports a command where two args can both read it.

## File system checks

`Value.file` and `Value.dir` only check that the value is not empty. Whether the path exists is I/O, so the check takes a `FileSystem` record, like `Command.tryParseWith` takes the environment:

```fsharp
type FileSystem = { FileExists: string -> bool; DirectoryExists: string -> bool }
FileSystem.create fileExists directoryExists   // any lookup
FileSystem.system                              // the real one, .NET only
```

```fsharp
let config = Arg.create "config" |> Arg.long "config" |> Arg.typedWith (Value.Described.existingFile FileSystem.system)
```

| Parser | Messages |
|---|---|
| `existingFile fs` | `file not found`, `is a directory, not a file` |
| `existingDir fs` | `directory not found`, `is a file, not a directory` |

Parsing stays pure for the lookup it is given: tests pass a fake, and only the program's entry point creates `FileSystem.system`. The check runs for command-line, env and default values; `Command.check` calls it for defaults. Relative paths are relative to the current directory. Under Fable, pass your own `FileSystem` or leave the check out.

## Defaults

| Function | Does |
|---|---|
| `Arg.defaultValue "8080"` | A default as text |
| `Arg.defaultTyped string 8080` | A typed default, formatted once; the text is what the parser reads and help shows |
| `Arg.defaultWith (fun () -> ...)` | A default computed each time it is needed: at parse time, and for help, docs and `Command.check` |
| `Arg.defaultOf a` | The default of an arg (`defaultValue`, else `defaultWith`) |

Both keep `ValueSource.DefaultValue`, show as `[default: ...]` (`hideDefaultValue` hides it), go through the possible values, the parser and `validate`, and lose to env, the command line and a matching `defaultValueIf`. Format a typed default culture-invariantly (`string` does for numbers). Keep a `defaultWith` function cheap and consistent; `Command.check` reports an arg with both `defaultValue` and `defaultWith`, and a `required` arg with `defaultWith`.
