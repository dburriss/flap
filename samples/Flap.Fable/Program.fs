module Flap.FableSample

open Flap

let cmd =
    Command.create "fable-sample"
    |> Command.version "0.1.0"
    |> Command.arg (Arg.create "name" |> Arg.short 'n' |> Arg.long "name" |> Arg.defaultValue "world")
    |> Command.arg (Arg.create "loud" |> Arg.long "loud" |> Arg.flag)
    |> Command.arg (Arg.create "greeting" |> Arg.long "greeting" |> Arg.env "FABLE_GREETING" |> Arg.defaultValue "hello")
    |> Command.subcommand (Command.create "build" |> Command.arg (Arg.create "release" |> Arg.long "release" |> Arg.flag))

// Fable has no portable environment access, so supply your own lookup.
// Here it is a plain map; on Node you could use `fun name -> Option.ofObj (emitJsExpr ...)`,
// e.g. via Fable.Core: `[<Emit("process.env[$0]")>] let private processEnv (name: string) : string = jsNative`.
let fakeEnv : Map<string, string> = Map.ofList [ "FABLE_GREETING", "hi from env" ]
let env (name: string) : string option = Map.tryFind name fakeEnv

for argv in [ [ "-n"; "fable"; "--loud" ]; [ "build"; "--release" ]; [ "--bogus" ]; [ "--help" ] ] do
    match Command.tryParseWith env argv cmd with
    | Ok m ->
        let sub =
            match Matches.subcommand m with
            | Some(n, sm) -> n + " release=" + string (Matches.flag "release" sm)
            | None -> "-"
        System.Console.WriteLine("ok name=" + Matches.getString "name" m + " greeting=" + Matches.getString "greeting" m + " loud=" + string (Matches.flag "loud" m) + " sub=" + sub)
    | Error e -> System.Console.WriteLine(ParseError.render e)

// The value parsers are hand-written, so they give the same answers on .NET and under Fable.
let show (name: string) (r: Result<'T, string>) =
    match r with
    | Ok v -> System.Console.WriteLine(name + " ok " + string v)
    | Error e -> System.Console.WriteLine(name + " error " + e)

show "duration ms" (Value.duration "1h30m" |> Result.map (fun t -> t.TotalMilliseconds))
show "duration" (Value.duration "5")
show "size" (Value.size "1.5GiB")
show "size" (Value.size "512k")
show "port" ((Value.int |> Value.range 1 65535) "70000")
show "decimal" (Value.decimal "12.5")
show "date" (Value.date "2026-12-04" |> Result.map (fun d -> string d.Year + "-" + string d.Month + "-" + string d.Day))
show "date" (Value.date "2026-02-30")
show "offset minutes" (Value.dateTimeOffset "2026-12-04T09:30:00+01:00" |> Result.map (fun d -> d.Offset.TotalMinutes))
show "guid" (Value.guid "0f8fad5b-d9cb-469f-a165-70867728950e")
show "ipv4" (Value.ipv4 "192.168.0.1" |> Result.map Value.formatIpv4)
show "ipv4 bad" (Value.ipv4 "127.1" |> Result.map Value.formatIpv4)
show "uri" (Value.uri "https://example.com/a")
show "uri" (Value.uri "/not/a/uri")

// Config values: the loaders take text (reading files is up to you), the parser takes the merged `Config`.
// Command line > env > config > default, and `Matches.valueSource` says where a value came from.
let configCmd =
    Command.create "config-sample"
    |> Command.arg (Arg.create "port" |> Arg.long "port" |> Arg.defaultValue "80" |> Arg.parser (Value.int |> Value.range 1 65535))
    |> Command.arg (Arg.create "tag" |> Arg.long "tag" |> Arg.action Append)
    |> Command.arg (Arg.create "debug" |> Arg.long "debug" |> Arg.flag)
    |> App.ofCommand
    |> App.envPrefix "CFG"

let layers =
    [ ConfigFiles.parseYaml "app.yaml" "port: 8080\ntag: [a, b]\ndebug: true\n"
      ConfigFiles.parseJson "local.json" """{ "port": 9090 }""" ]
    |> List.choose (function Ok c -> Some c | Error e -> (System.Console.WriteLine(ConfigError.render e); None))
let config = Config.layer layers
let cfgEnv (name: string) : string option = if name = "CFG_DEBUG" then Some "false" else None
let cfgInput = ParseInput.defaults |> ParseInput.withEnv cfgEnv |> ParseInput.withConfig config
for argv in [ []; [ "--port"; "1" ] ] do
    match App.tryParseIn cfgInput argv configCmd with
    | Ok m ->
        let src =
            match Matches.valueSource "port" m with
            | Some(Config origin) -> "config " + origin
            | Some CommandLine -> "command line"
            | Some EnvVar -> "env"
            | Some DefaultValue -> "default"
            | None -> "-"
        System.Console.WriteLine("config port=" + Matches.getString "port" m + " (" + src + ") tags=" + String.concat "," (Matches.getMany "tag" m) + " debug=" + string (Matches.flag "debug" m))
    | Error e -> System.Console.WriteLine(ParseError.render e)
match ConfigFiles.parseYaml "bad.yaml" "a: 1\n  b: 2\n" with
| Error e -> System.Console.WriteLine(ConfigError.render e)
| Ok _ -> ()
match App.tryParseIn (cfgInput |> ParseInput.withConfig (Config.ofList "c.yaml" [ "port", [ "abc" ] ])) [] configCmd with
| Error e -> System.Console.WriteLine((ParseError.render e).Split('\n').[0])
| Ok _ -> ()

// Handlers and dispatch. `Command.run` and the Ctrl+C wiring are .NET only, but `runWith` (sync handlers) and
// `runTaskWith` / `runAsyncWith` (Task and Async handlers) run under Fable. The `RunIo` is yours: here it writes
// to the console and has a Ctrl+C source that nobody presses; on Node you would subscribe to SIGINT.
let io: RunIo =
    { Env = env
      // Fable has no `Console.Write` or `Console.Error`: one line per call, stderr marked.
      Out = fun s -> System.Console.WriteLine(s.TrimEnd '\n')
      Err = fun s -> System.Console.WriteLine("[stderr] " + s.TrimEnd '\n')
      OutTty = false
      ErrTty = false
      OnInterrupt = fun _ -> ignore
      Exit = ignore }

let handlerApp =
    Command.create "handler-sample"
    |> Command.arg (Arg.create "who" |> Arg.long "who" |> Arg.deprecatedAlias "name" "renamed to --who" |> Arg.defaultValue "world")
    |> Command.before (fun ctx ->
        ctx.Out "before\n"
        Ok())
    |> Command.subcommand (
        Command.create "hello"
        |> Command.handler (fun ctx ->
            ctx.Out("hello " + Context.getString "who" ctx + "\n")
            0)
    )
    |> Command.subcommand (
        Command.create "later"
        |> Command.handlerAsync (fun ctx ->
            async {
                do! Async.Sleep 1
                ctx.Out("later, cancelled=" + string ctx.Cancel.IsCancellationRequested + "\n")
                return 3
            })
    )
    |> Command.subcommand (
        Command.create "task"
        |> Command.handlerTask (fun ctx ->
            task {
                ctx.Out "from a task\n"
                return 4
            })
    )
    |> Command.defaultSubcommand "hello"

System.Console.WriteLine("run hello -> " + string (Command.runWith io [ "--name"; "fable" ] handlerApp))

// Task and Async handlers are awaited, not blocked on (JavaScript cannot block).
let showCode (label: string) (run: Async<int>) =
    async {
        let! code = run
        System.Console.WriteLine(label + " -> " + string code)
    }
    |> Async.StartImmediate

showCode "run later" (Command.runAsyncWith io [ "later" ] handlerApp)
showCode "run task" (Command.runAsyncWith io [ "task" ] handlerApp)

// Cancellation: this source "presses Ctrl+C" as soon as the handler is wired, so the token is already cancelled.
// On Node you would pass `OnInterrupt = fun f -> process.on("SIGINT", f); ...`.
let interruptedIo = { io with OnInterrupt = fun f -> (f (); ignore) }
showCode "run later, interrupted" (Command.runAsyncWith interruptedIo [ "later" ] handlerApp)

// A Task handler under the blocking `runWith` is a definition error under Fable (nothing can block).
System.Console.WriteLine("blocking task -> " + string (Command.runWith io [ "task" ] handlerApp))

// Flap.Console links and symbols are pure, so they run under Fable too: the same detection from an environment
// function, links as OSC 8 or `text (url)`, and symbols in either glyph set.
let private envOf (pairs: (string * string) list) (name: string) =
    pairs |> List.tryFind (fun (k, _) -> k = name) |> Option.map snd

let private links = Flap.Console.Capability.supportsLinks (envOf [ "TERM_PROGRAM", "WezTerm" ]) true Flap.Console.TrueColour
let private glyphs = Flap.Console.Capability.glyphSet (envOf [ "LANG", "en_US.ISO-8859-1" ]) false

let private markupOptions =
    Flap.Console.MarkupOptions.create Flap.Console.NoColour
    |> Flap.Console.MarkupOptions.withLinks links
    |> Flap.Console.MarkupOptions.withGlyphs glyphs

System.Console.WriteLine("links " + string links + " glyphs " + string glyphs)
System.Console.WriteLine(Flap.Console.Markup.renderWith markupOptions "[icon=success] [link=https://github.com/dburriss/flap]flap[/] [icon=arrow] done")
System.Console.WriteLine(Flap.Console.Markup.renderWith (Flap.Console.MarkupOptions.create Flap.Console.NoColour) "[icon=failure] [link=https://github.com/dburriss/flap]flap[/]")
System.Console.WriteLine(string (Flap.Console.Width.display (Flap.Console.Markup.renderWith markupOptions "[link=https://example.com]docs[/]")))

// Display width is hand-written (grapheme clusters, generated Unicode 17 tables), so .NET and JS agree.
let widthCases : (string * string) list =
    [ "ascii", "hello world"
      "cjk", "日本語"
      "emoji", "🙂"
      "zwj woman technologist", "👩‍💻"
      "zwj family", "👨‍👩‍👧‍👦"
      "flag nl", "🇳🇱"
      "two flags", "🇳🇱🇩🇪"
      "skin tone", "👍🏽"
      "text smiley", "☺"
      "vs16 smiley", "☺️"
      "vs15 smiley", "☺︎"
      "combining acute", "é"
      "keycap", "1️⃣"
      "hangul jamo", "한"
      "devanagari conjunct", "क्ष"
      "zero width", "a​b⁠c"
      "controls", "a\tb\u0007c"
      "ansi", "\u001b[31mred\u001b[0m"
      "osc8", "\u001b]8;;https://x.io\u001b\\日本\u001b]8;;\u001b\\"
      "ambiguous", "°±─" ]

for (name, text) in widthCases do
    let n = Flap.Console.Width.display text
    let cut = Flap.Console.Width.truncate 3 text
    let wrapped = Flap.Console.Width.wrap 3 text |> List.length
    let clusters = Flap.Console.Width.graphemes text |> List.length
    System.Console.WriteLine("width " + name + " " + string n + " cut=" + string (Flap.Console.Width.display cut) + " wrap=" + string wrapped + " clusters=" + string clusters)

// ANSI to HTML and recording are pure too: the same string comes out on .NET and under Fable.
let ansiSample =
    "\u001b[1;38;2;255;85;85mfail\u001b[0m: \u001b]8;;https://x.io\u001b\\<a&b>\u001b]8;;\u001b\\ \u001b[32;48;5;196mok\u001b[0m \u001b[7mrev\u001b[0m"

System.Console.WriteLine("html " + Flap.Console.Ansi.toHtml Flap.Console.Ansi.defaultOptions ansiSample)
System.Console.WriteLine("plain " + Flap.Console.Ansi.toPlain ansiSample)

let recorder =
    Flap.Console.Recording.capture
        { Write = ignore
          Width = fun () -> 40
          Height = fun () -> 24
          OnResize = Flap.Console.Terminal.noResize
          IsTty = false
          SupportsColour = true
          ColourLevel = Flap.Console.TrueColour
          Links = true
          Glyphs = Flap.Console.GlyphSet.Unicode
          Theme = Flap.Console.Theme.cyberpunk }

Flap.Console.Terminal.printlnMarkup recorder.Terminal "[bold red]error:[/] <file> [link=https://x.io]docs[/]"
System.Console.WriteLine("recorded " + Flap.Console.Recording.html recorder)
System.Console.WriteLine("recorded plain " + Flap.Console.Recording.plain recorder)

let resizable, resize = Flap.Console.Terminal.resizable 80 24 recorder.Terminal
let seen = ref ""
resizable.OnResize(fun (w, h) -> seen.Value <- string w + "x" + string h) |> ignore
resize 100 30
System.Console.WriteLine("resized " + seen.Value + " " + string (resizable.Width()) + " " + string (resizable.Height()))

// Translated help and errors: the messages are a plain record, so they compile under Fable too.
let localised =
    Flap.Command.create "app"
    |> Flap.Command.arg (Flap.Arg.create "name" |> Flap.Arg.long "name" |> Flap.Arg.required)
    |> Flap.App.ofCommand
    |> Flap.App.messages Flap.Messages.dutch

match Flap.App.tryParse [ "--nmae"; "x" ] localised with
| Error e -> System.Console.WriteLine("nl " + Flap.ParseError.renderMessages (Flap.App.messagesOf localised) Flap.Console.Theme.plain e)
| Ok _ -> ()

match Flap.App.tryParse [] localised with
| Error e -> System.Console.WriteLine("nl " + Flap.ParseError.renderMessages (Flap.App.messagesOf localised) Flap.Console.Theme.plain e)
| Ok _ -> ()

System.Console.WriteLine("locale " + (Flap.Messages.fromLocale (fun n -> if n = "LANG" then Some "de_DE.UTF-8" else None)).LabelError)
