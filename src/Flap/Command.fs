namespace Flap

open System
open System.Threading
open System.Threading.Tasks

/// Builder functions for `Command`, designed for piping.
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Command =

    let create (name: string) : Command = Defaults.command name

    let version (v: string) (c: Command) = { c with VersionText = Some v }

    /// A longer version text for `--version`, after the command name: `--version` prints
    /// `app 1.2.3 (build 4f2c1a, 2026-12-04)` while `-V` prints `app 1.2.3`. Without `version`, `-V` shows it too.
    let longVersion (v: string) (c: Command) = { c with LongVersion = Some v }

    /// Let subcommands answer `-V` and `--version` too, printing the version they inherit from their parent, with
    /// the subcommand's own path (`app sub 1.2.3`). A subcommand with its own `version` keeps it. Opt-in, like
    /// clap's `propagate_version`: `Command.check` then reports a subcommand arg that uses `-V` or `--version`,
    /// which would hide the built-in flag.
    let propagateVersion (c: Command) = { c with PropagateVersion = true }
    let about (a: string) (c: Command) = { c with About = Some a }
    let longAbout (a: string) (c: Command) = { c with LongAbout = Some a }
    let beforeHelp (a: string) (c: Command) = { c with BeforeHelp = Some a }
    let afterHelp (a: string) (c: Command) = { c with AfterHelp = Some a }
    /// Add an example to the `Examples:` section of `--help` (not `-h`), printed after the options and before
    /// the after-help text: `example "app build --release" "Build for release"`. The description may be empty.
    let example (commandLine: string) (description: string) (c: Command) =
        { c with Examples = c.Examples @ [ commandLine, description ] }
    /// Add a check across several arguments. It runs after the whole command line has parsed without a
    /// built-in error, on the `Matches` of this command (including `Sub`), outermost command first; the first
    /// `Error` becomes a `Custom` parse error (exit code 2) with this command's usage. Can be repeated.
    /// Use `Matches.tryGet` for typed access: `Matches.get` throws when the arg is absent.
    let validate (f: Matches -> Result<unit, string>) (c: Command) = { c with Validators = c.Validators @ [ f ] }
    let author (a: string) (c: Command) = { c with Author = Some a }
    let arg (a: Arg) (c: Command) = { c with Args = c.Args @ [ a ] }
    let args (xs: Arg list) (c: Command) = { c with Args = c.Args @ xs }
    /// Add the argument behind a typed handle (see `Arg.typed`).
    let argKey (k: ArgKey<'T>) (c: Command) = arg k.Arg c
    let subcommand (s: Command) (c: Command) = { c with Subcommands = c.Subcommands @ [ s ] }
    let subcommands (xs: Command list) (c: Command) = { c with Subcommands = c.Subcommands @ xs }
    /// Another name for the subcommand, shown in help and offered by completions.
    let alias (a: string) (c: Command) = { c with CommandAliases = c.CommandAliases @ [ a ] }
    /// Another name that is accepted but left out of help, docs and completions (clap's `alias`).
    let hiddenAlias (a: string) (c: Command) = { c with HiddenCommandAliases = c.HiddenCommandAliases @ [ a ] }
    /// Run `f` when this is the deepest command matched by `Command.run`; its result is the exit code. Parsing
    /// ignores handlers, so `Command.tryParse` and `Command.parse` behave as before. With `allowExternalSubcommands`
    /// the handler also receives the external subcommand (`Context.External`).
    let handler (f: Context -> int) (c: Command) : Command = { c with Handler = Some(SyncHandler(fun ctx -> Ok(f ctx))) }

    /// Like `handler`, but it can fail: `Error e` prints `error: ...` (and `tip: ...`) to stderr in the theme and
    /// exits with `e.Code` (1 unless set with `HandlerError.withCode`). No usage is shown: it is not a usage error.
    let handlerResult (f: Context -> Result<int, HandlerError>) (c: Command) : Command =
        { c with Handler = Some(SyncHandler f) }

    /// Like `handlerResult`, but it returns a `Task`. `ctx.Cancel` is cancelled by the first Ctrl+C under
    /// `Command.runTask`, `runAsync` or `run`; pass it on to whatever you await. If the task ends with
    /// `OperationCanceledException` the exit code is 130. Under Fable `Task` is a JavaScript promise.
    let handlerTaskResult (f: Context -> Task<Result<int, HandlerError>>) (c: Command) : Command =
        { c with Handler = Some(TaskHandler f) }

    /// A handler returning `Task<int>`; see `handlerTaskResult`.
    let handlerTask (f: Context -> Task<int>) (c: Command) : Command =
        handlerTaskResult
            (fun ctx ->
                task {
                    let! code = f ctx
                    return Ok code
                })
            c

    /// A handler returning `Async<int>`, started with `ctx.Cancel` as its cancellation token, so the first
    /// Ctrl+C cancels it. See `handlerTaskResult`.
    let handlerAsyncResult (f: Context -> Async<Result<int, HandlerError>>) (c: Command) : Command =
        handlerTaskResult (fun ctx -> Async.StartAsTask(f ctx, cancellationToken = ctx.Cancel)) c

    /// A handler returning `Async<int>`; see `handlerAsyncResult`.
    let handlerAsync (f: Context -> Async<int>) (c: Command) : Command =
        handlerAsyncResult
            (fun ctx ->
                async {
                    let! code = f ctx
                    return Ok code
                })
            c

    let private addMiddleware (persistent: bool) (kind: MiddlewareKind) (c: Command) : Command =
        { c with Middleware = c.Middleware @ [ { Persistent = persistent; Kind = kind } ] }

    /// Wrap the handler of this command **and of every subcommand below it** (cobra's `PersistentPreRun`, as one
    /// function): `f ctx next` may do things before, call `next ctx` to run what is inside, do things after (a
    /// `try/finally`, a stopwatch, a `use`), change the exit code it returns, or skip `next` to stop the run
    /// with its own code. The root's middleware is outermost, then each subcommand's, then the handler; the first
    /// one added to a command is outside the next. It runs only when a handler is about to run, not for help,
    /// version, completion or usage errors. A handler's `Error` is printed before it reaches the middleware as an
    /// exit code. Around a `Task` or `Async` handler on .NET a sync middleware blocks a thread while `next` runs;
    /// use `middlewareTask` / `middlewareAsync` (or `before` / `after`) to avoid it, and under Fable.
    let middleware (f: Context -> (Context -> int) -> int) (c: Command) : Command = addMiddleware true (SyncMiddleware f) c

    /// Like `middleware`, but only for this command's own handler, not for its subcommands (cobra's `PreRun`).
    let middlewareHere (f: Context -> (Context -> int) -> int) (c: Command) : Command = addMiddleware false (SyncMiddleware f) c

    /// `middleware` with `Task` in place of `int`.
    let middlewareTask (f: Context -> (Context -> Task<int>) -> Task<int>) (c: Command) : Command =
        addMiddleware true (TaskMiddleware f) c

    /// `middlewareHere` with `Task` in place of `int`.
    let middlewareTaskHere (f: Context -> (Context -> Task<int>) -> Task<int>) (c: Command) : Command =
        addMiddleware false (TaskMiddleware f) c

    let private asyncToTask (f: Context -> (Context -> Async<int>) -> Async<int>) : Context -> (Context -> Task<int>) -> Task<int> =
        fun ctx next ->
            Async.StartAsTask(
                f ctx (fun c -> async { return! Async.AwaitTask(next c) }),
                cancellationToken = ctx.Cancel
            )

    /// `middleware` with `Async` in place of `int`.
    let middlewareAsync (f: Context -> (Context -> Async<int>) -> Async<int>) (c: Command) : Command =
        addMiddleware true (TaskMiddleware(asyncToTask f)) c

    /// `middlewareHere` with `Async` in place of `int`.
    let middlewareAsyncHere (f: Context -> (Context -> Async<int>) -> Async<int>) (c: Command) : Command =
        addMiddleware false (TaskMiddleware(asyncToTask f)) c

    /// Run `f` before the handler of this command and of every subcommand below it (set up logging from `-v`, check
    /// a login). `Error e` stops the run: it is printed like a handler error and the exit code is `e.Code`. Works
    /// with sync and async handlers without blocking.
    let before (f: Context -> Result<unit, HandlerError>) (c: Command) : Command = addMiddleware true (Hooks(Some f, None)) c

    /// Run `f ctx code` after the handler of this command and of every subcommand below it, with the exit code
    /// so far; it returns the final exit code. It does not run when a `before` hook or middleware stopped the run
    /// earlier in the chain, or when something threw.
    let after (f: Context -> int -> int) (c: Command) : Command = addMiddleware true (Hooks(None, Some f)) c

    let subcommandRequired (c: Command) = { c with SubcommandRequired = true }

    /// When a subcommand is given, don't enforce this command's required args or required groups
    /// (for tools like `tool <input>` that also have `tool completions <shell>`).
    let subcommandNegatesRequired (c: Command) = { c with SubcommandNegatesRequired = true }
    let argRequiredElseHelp (c: Command) = { c with ArgRequiredElseHelp = true }
    /// Run the subcommand `name` when none is given: `app` and `app --port 80` behave as `app serve` and
    /// `app serve --port 80` (commander's `isDefault`, Spectre's `SetDefaultCommand`). The root's own options are
    /// still read at the root; the first option or positional it does not know starts the default command's
    /// arguments, so the default's flags work at the root. A positional the root declares wins, and a word that
    /// names another subcommand always selects it. A stray word that is not a flag still reports an unknown
    /// subcommand (with a suggestion) when the default takes no positional arguments. Help marks it `(default)`
    /// and lists its options under the root's. `Command.check` rejects a name that is not a subcommand,
    /// `subcommandRequired`, `argRequiredElseHelp`, `allowExternalSubcommands`, and a default arg that reuses a
    /// root arg's flag.
    let defaultSubcommand (name: string) (c: Command) = { c with DefaultSubcommand = Some name }
    let allowExternalSubcommands (c: Command) = { c with AllowExternalSubcommands = true }

    /// Make this subcommand a passthrough: help, man pages, docs, the spec and completions describe it in full
    /// (its own args, flags and subcommands), but the parser does not read what follows its name. Every word
    /// after it, `--help` and `--` included, is forwarded untouched to `Matches.externalArgs` of the
    /// subcommand's matches and, with handlers, to `Context.External` as `(name, words)`. The parent's global
    /// args do not apply inside it, so `Command.check` does not compare its flags with the globals (a clash is
    /// not an error) and its help does not list them. This is what a plugin stub is: the real program
    /// parses its own command line.
    let passthrough (c: Command) = { c with Passthrough = true }
    let disableHelpFlag (c: Command) = { c with HelpFlag = false }
    let disableVersionFlag (c: Command) = { c with VersionFlag = false }
    let hidden (c: Command) = { c with HiddenCommand = true }

    /// Still accept the subcommand, but warn when it is named: `message` says why. Help marks it `[deprecated]`
    /// (add `hidden` to leave it out). The warning is in `Matches.warnings` and `Command.parse` / `run` print it.
    let deprecated (message: string) (c: Command) : Command =
        { c with Deprecated = Some { Message = message; Replacement = None } }

    /// Like `deprecated`, naming the subcommand to use instead.
    let deprecatedWith (message: string) (replacement: string) (c: Command) : Command =
        { c with Deprecated = Some { Message = message; Replacement = Some replacement } }

    /// Accept `name` as another name of this subcommand, but warn when it is used (the subcommand's own name is
    /// the replacement).
    let deprecatedAlias (name: string) (message: string) (c: Command) : Command =
        { c with
            CommandAliases = c.CommandAliases @ [ name ]
            DeprecatedAliases = c.DeprecatedAliases @ [ name, { Message = message; Replacement = Some c.Name } ] }

    /// Where this subcommand is listed in its parent's help among the commands under its heading: lower numbers
    /// first. Commands with the same number keep the order they were added (or go alphabetically with
    /// `Command.sortHelp`). Default 0. Help only; it does not affect parsing or completions.
    let displayOrder (n: int) (c: Command) = { c with DisplayOrder = n }

    /// List args and subcommands alphabetically within each heading, instead of in the order they were added.
    /// Args are sorted by long name (or short name, or id) and commands by name, ignoring case; `displayOrder`
    /// still comes first. Opt-in. Subcommands inherit it. `-h` and `-V` stay last.
    let sortHelp (c: Command) = { c with SortHelp = true }

    /// Also show short help for the Windows-style `-?` and `/?`, as `-h` does. Opt-in. Only the whole words
    /// `-?` and `/?` count: `-v?` is still an unknown argument, and after `--` they are plain values.
    /// `Command.check` reports an arg that uses `-?` as its short flag, which the alias would hide. Subcommands
    /// inherit it; it does nothing on a command with `disableHelpFlag`.
    let windowsHelp (c: Command) = { c with WindowsHelp = true }

    /// Accept a long option shortened to any unambiguous prefix (clap's `infer_long_args`): `--verb` for `--verbose`,
    /// `--no-col` for `--no-colour`. The whole name always wins (`--out` stays `--out` when `--output` exists), and
    /// aliases count, so `--col` matches `--colour` and its alias `--color` as one option. A prefix that fits
    /// several options is an `AmbiguousArgument` error listing them. A command's own setting: subcommands do not
    /// inherit it. Off by default.
    let inferLongArgs (c: Command) = { c with InferLongArgs = true }

    /// Accept a subcommand named by any unambiguous prefix (clap's `infer_subcommands`, cobra's
    /// `EnablePrefixMatching`): `app ins` for `install`, also `app help ins`. The whole name or alias always wins,
    /// the name and aliases of one subcommand are not ambiguous with each other, and a prefix that fits several
    /// subcommands is an `AmbiguousSubcommand` error listing them. Hidden subcommands are only reached by their
    /// whole name, and a word is only read as a prefix once the command's positionals are filled. The built-in
    /// `help` subcommand is not abbreviated. A command's own setting, off by default. `Command.check` rejects it
    /// together with `allowExternalSubcommands`.
    let inferSubcommands (c: Command) = { c with InferSubcommands = true }

    /// Read options only up to the first positional: from there on every word is a positional value, even one that
    /// looks like an option (`--verbose`, `-x`, `--help`, `--`). For wrapper tools such as `time`, `sudo` or `xargs`:
    /// `wrap --quiet cmd --flag x` has `quiet` and the positionals `cmd`, `--flag`, `x`, where `--flag` belongs to
    /// the wrapped program (cobra's `SetInterspersed(false)`, getopt's `+`). The command needs a positional that
    /// takes several values (`Arg.numArgs 1 n` or `trailingVarArg`) for the rest; a subcommand name still selects the
    /// subcommand, which uses its own setting. Not inherited, off by default; `Command.check` rejects it on a
    /// command with no positionals and no subcommands.
    let stopAtFirstPositional (c: Command) = { c with StopAtFirstPositional = true }

    /// Leave out the built-in `help` subcommand of this command: `app help x` is no longer help, and `help` is not
    /// listed under Commands (`-h` and `--help` stay). A subcommand you name `help` is unaffected. Off by default.
    let disableHelpSubcommand (c: Command) = { c with DisableHelpSubcommand = true }

    /// Args of this command (not globals, not environment or default values) cannot be typed together with a
    /// subcommand: `app --verbose sub` is an `ArgumentConflict` of `--verbose` and `sub` (clap's
    /// `args_conflicts_with_subcommands`). Without it they are accepted. `Command.check` rejects it on a command
    /// without subcommands or args, with a default subcommand, and with required args unless
    /// `subcommandNegatesRequired` is set. Off by default.
    let argsConflictWithSubcommands (c: Command) = { c with ArgsConflictWithSubcommands = true }

    /// A subcommand name ends the values of a multi-value option once it has the values it needs: with
    /// `--files a b` taking up to ten values, `app --files a b sub` is `sub` the subcommand, not a third file
    /// (clap's `subcommand_precedence_over_arg`). The first value is always a value (`--files sub`). Off by
    /// default; `Command.check` rejects it on a command without subcommands.
    let subcommandPrecedenceOverArg (c: Command) = { c with SubcommandPrecedenceOverArg = true }

    /// Show where each arg can be set in a config file, like `[env: ..]`: `--port <PORT>  [config: server.port]`
    /// (opt-in; subcommands inherit it). The key is the arg's own: a subcommand arg shows `remote.add.url`, an
    /// inherited global the root-level key. Args that are not read from config (`Arg.noConfig`, positionals
    /// without `Arg.configKey`, `-h`, `-V`) and args with `Arg.hideConfigKey` show nothing. Help, man pages and
    /// the spec carry it; without this call they are unchanged.
    let showConfigKeys (c: Command) = { c with ShowConfigKeys = true }


    /// List this command under a custom heading in its parent's help instead of `Commands:`.
    /// Affects help output only; parsing and shell completion are unchanged.
    let helpHeading (h: string) (c: Command) = { c with CommandHelpHeading = Some h }

    /// Declare a group. Members are arg ids.
    let group (id: string) (members: string list) (required: bool) (multiple: bool) (c: Command) =
        { c with Groups = c.Groups @ [ { GroupId = id; Members = members; GroupRequired = required; Multiple = multiple } ] }


    /// An error raised by the app in the parser's style: `error: <msg>`, then the usage line of `cmd` (as a
    /// root command), worded in English. The usage line is drawn when the error is rendered, in the theme of the
    /// stream. Add a tip with `ParseError.withTip`; `ParseError.exitCode` is 2. Use `App.error` to word the usage
    /// line with the app's own messages.
    let error (cmd: Command) (msg: string) : ParseError =
        Custom(msg, None, Help.errorUsage Messages.english cmd.Name cmd [])

    /// Like `error`, for a subcommand: `path` is the subcommand names from `root` (`["remote"; "add"]`). The usage
    /// shows the full path and the inherited global args. An unknown name is a `DefinitionError`.
    let errorAt (path: string list) (root: Command) (msg: string) : ParseError = App.errorAt path (App.ofCommand root) msg

    /// Validate a command definition. Returns a list of problems (empty when OK). `App.check` also checks the
    /// settings of a program.
    let check (c: Command) : string list = App.check (App.ofCommand c)

    /// Throw if the definition is invalid (use in tests / at startup, like clap's debug_assert).
    let debugAssert (c: Command) : Command =
        App.debugAssert (App.ofCommand c) |> ignore
        c

    // ---- Parsing and running a command with the default settings ----
    // Each of these is `App.ofCommand` and the `App` function of the same name; use `App` for a program with
    // settings (`App.theme`, `App.envPrefix`, ...).

    /// `App.tryParseIn` for a command with the default settings.
    let tryParseIn (input: ParseInput) (argv: string list) (cmd: Command) : Result<Matches, ParseError> =
        App.tryParseIn input argv (App.ofCommand cmd)

    /// `tryParseIn` with an environment lookup for `Arg.env` and nothing else.
    let tryParseWith (env: string -> string option) (argv: string list) (cmd: Command) : Result<Matches, ParseError> =
        App.tryParseWith env argv (App.ofCommand cmd)

    /// Parse without side effects and without environment variables: the way to use Flap as a plain
    /// parser. The result is `Matches` or a `ParseError` that is data (draw it with `ParseError.render*`).
    let tryParse (argv: string list) (cmd: Command) : Result<Matches, ParseError> = App.tryParse argv (App.ofCommand cmd)

    /// `App.tryParseAllIn` for a command with the default settings.
    let tryParseAllIn (input: ParseInput) (argv: string list) (cmd: Command) : Result<Matches, ParseError list> =
        App.tryParseAllIn input argv (App.ofCommand cmd)

    /// `App.tryParseAll` for a command with the default settings.
    let tryParseAll (argv: string list) (cmd: Command) : Result<Matches, ParseError list> = App.tryParseAll argv (App.ofCommand cmd)

    /// `App.tryParsePartialIn` for a command with the default settings.
    let tryParsePartialIn (input: ParseInput) (argv: string list) (cmd: Command) : Matches * ParseError list =
        App.tryParsePartialIn input argv (App.ofCommand cmd)

    /// `App.tryParsePartial` for a command with the default settings.
    let tryParsePartial (argv: string list) (cmd: Command) : Matches * ParseError list = App.tryParsePartial argv (App.ofCommand cmd)

    /// `App.tryRunIn` for a command with the default settings.
    let tryRunIn (input: ParseInput) (argv: string list) (cmd: Command) : Result<Invocation, ParseError> =
        App.tryRunIn input argv (App.ofCommand cmd)

    /// `App.tryRun` for a command with the default settings.
    let tryRun (argv: string list) (cmd: Command) : Result<Invocation, ParseError> = App.tryRun argv (App.ofCommand cmd)

    /// `App.parseIn` for a command with the default settings.
    let parseIn (io: RunIo) (input: ParseInput) (argv: string list) (cmd: Command) : Result<Matches, int> =
        App.parseIn io input argv (App.ofCommand cmd)

    /// `App.runIn` for a command with the default settings.
    let runIn (io: RunIo) (input: ParseInput) (argv: string list) (cmd: Command) : int = App.runIn io input argv (App.ofCommand cmd)

    /// `App.runWith` for a command with the default settings.
    let runWith (io: RunIo) (argv: string list) (cmd: Command) : int = App.runWith io argv (App.ofCommand cmd)

    /// `App.runTaskIn` for a command with the default settings.
    let runTaskIn (io: RunIo) (input: ParseInput) (argv: string list) (cmd: Command) : Task<int> =
        App.runTaskIn io input argv (App.ofCommand cmd)

    /// `App.runTaskWith` for a command with the default settings.
    let runTaskWith (io: RunIo) (argv: string list) (cmd: Command) : Task<int> = App.runTaskWith io argv (App.ofCommand cmd)

    /// `App.runAsyncIn` for a command with the default settings.
    let runAsyncIn (io: RunIo) (input: ParseInput) (argv: string list) (cmd: Command) : Async<int> =
        App.runAsyncIn io input argv (App.ofCommand cmd)

    /// `App.runAsyncWith` for a command with the default settings.
    let runAsyncWith (io: RunIo) (argv: string list) (cmd: Command) : Async<int> = App.runAsyncWith io argv (App.ofCommand cmd)

#if !FABLE_COMPILER
    /// `App.parseWithConfigFiles` for a command with the default settings. .NET only.
    let parseWithConfigFiles (search: ConfigSearch) (argv: string list) (cmd: Command) : Matches =
        App.parseWithConfigFiles search argv (App.ofCommand cmd)

    /// `App.parse` for a command with the default settings: prints help/version/errors and exits like clap. Not
    /// available under Fable; use `parseIn` or `tryParse` there.
    let parse (argv: string list) (cmd: Command) : Matches = App.parse argv (App.ofCommand cmd)

    /// `App.run` for a command with the default settings: parse the real process arguments, run the handler of
    /// the deepest matched command and return its exit code (return it from `main`). Not available under Fable;
    /// use `runWith` there.
    let run (argv: string list) (cmd: Command) : int = App.run argv (App.ofCommand cmd)

    /// `App.runTask` for a command with the default settings. .NET only.
    let runTask (argv: string list) (cmd: Command) : Task<int> = App.runTask argv (App.ofCommand cmd)

    /// `App.runAsync` for a command with the default settings. .NET only.
    let runAsync (argv: string list) (cmd: Command) : Async<int> = App.runAsync argv (App.ofCommand cmd)
#endif
