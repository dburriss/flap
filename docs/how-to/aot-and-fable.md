# How to use Flap with Native AOT or Fable

## Native AOT

1. Compile your app with `--reflectionfree` so F# does not generate reflection-based `ToString` for `%A`:

   ```xml
   <OtherFlags>$(OtherFlags) --reflectionfree</OtherFlags>
   ```

2. Avoid `%A` / `sprintf "%A"` in your own code.
3. Publish:

   ```
   dotnet publish -c Release -r osx-arm64
   ```

See `samples/Flap.Sample` for a working project, or [Structure an application](structure-an-application.md) for a larger AOT-published example.

### `Output.render` and the `IL2104` / `IL3053` warnings

Referencing Flap never causes AOT warnings. If your app calls `Output` (`--output json|yaml|...`, see [Style and export tables](style-and-export-tables.md)), publishing with `TreatWarningsAsErrors` reports `IL2104` and `IL3053` for `FSharp.Core`. They come from `Flexi.Yaml`: its `YamlValue` carries a `[<StructuredFormatDisplay>]`, which makes FSharp.Core's reflection-based formatter reachable. `Output` never calls it (it emits YAML with the emitter, not `ToString()`), and the published binary runs correctly, but the analyser cannot know that. Suppress the two codes in the project that calls `Output`:

```xml
<NoWarn>$(NoWarn);IL2104;IL3053</NoWarn>
```

`samples/Flap.Sample` does exactly this. Apps that only use `Flap.Console.Table` (including `toCsv` and `toTsv`) or never call `Output` are unaffected.

The same two codes appear for an app that loads YAML config (`ConfigFiles.parseYaml`, `Command.parseWithConfigFiles`), for the same reason; suppress them the same way. Config files are checked in the published `Flap.Sample` binary (`sample.yaml`, `--config`). Under Fable, `ConfigFiles.parseYaml` / `parseJson` and `Command.tryParseIn` with `ParseInput.withConfig` work (checked in `samples/Flap.Fable`); reading files and `Dirs` are .NET only, so pass the text in yourself.

## Fable

`Command.parse` uses the console and process environment and is not available under Fable. Use the pure functions instead:

1. Parse with `Command.tryParse` (or `Command.tryParseWith` to supply environment lookup for `Arg.env`).
2. Handle the `Result<Matches, ParseError>` yourself. `ParseError.render` gives the message and `ParseError.exitCode` gives the clap-compatible code.

   ```fsharp
   match Command.tryParseWith env argv cmd with
   | Ok m -> ...
   | Error e -> System.Console.WriteLine(ParseError.render e)
   ```

3. Build:

   ```
   cd samples/Flap.Fable && dotnet fable --lang js
   ```

The `Flap` and `Flap.Console` NuGet packages ship their F# sources under `fable/`, which is where Fable looks, so a plain `PackageReference` to `Flap` is enough. `Flap` depends on `Flexi.Json` and `Flexi.Yaml` for `Output` and config files, and both compile under Fable the same way.

If you want output and exit handled for you instead of a `Result`, use `Command.parseIn io input argv cmd` with a `RunIo` that writes where you like: it prints help and errors and returns `Ok matches` or `Error exitCode`.

### Colour under Fable

Help and error colour is plain by default under Fable because there is no TTY information. Pass it yourself when you draw an error, `App.renderErrorWith env outTty errTty cmd error` (or the `OutTty` and `ErrTty` of the `RunIo` you give `parseIn`), or force it with `App.colour ColourChoice.Always`. If your `env` function reads `process.env` on Node, remember that an unset variable is `undefined`, not `null`: map it to `None` explicitly, or `NO_COLOR` will look set.

### Handlers under Native AOT and Fable

The handler layer ([Handlers and dispatch](handlers-and-dispatch.md)) uses no reflection and is checked in both: `samples/Flap.Handlers` is published as Native AOT (sync, async and failing handlers, a deprecation warning and Ctrl+C cancellation run in the published binary), and `samples/Flap.Fable` runs its handlers under Node.

- **AOT**: nothing to configure. `Command.run`, `runTask` and `runAsync` work as on the runtime.
- **Fable**: `Command.run`, `runTask` and `runAsync` read the process (environment, console, Ctrl+C) and are .NET only. Use `Command.runWith` for sync handlers and `Command.runTaskWith` / `runAsyncWith` for `Task` and `Async` handlers, with a `RunIo` you build. `Task`, `Async`, `CancellationTokenSource` and `Context.Cancel` work (a `Task` is a promise). `runWith` cannot wait for a `Task` handler, because JavaScript cannot block: it reports a definition error, so await `runTaskWith` or `runAsyncWith` instead. A sync `middleware` around a `Task` or `Async` handler is an error under Fable for the same reason (`before`, `after`, `middlewareTask` and `middlewareAsync` are fine). Pass your own `RunIo.OnInterrupt`, for example one that subscribes to `process.on("SIGINT", ...)` on Node.
- Console output goes through `ctx.Out` and `ctx.Err`, which you set in the `RunIo`: Fable has no `Console.Write` or `Console.Error`.
