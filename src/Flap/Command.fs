namespace Flap

open System
open System.Threading
open System.Threading.Tasks

/// Builder functions for `Command`, designed for piping.
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Command =

    let create (name: string) : Command =
        { Name = name
          VersionText = None
          LongVersion = None
          PropagateVersion = false
          About = None
          LongAbout = None
          BeforeHelp = None
          AfterHelp = None
          Examples = []
          Validators = []
          Author = None
          Args = []
          Subcommands = []
          Groups = []
          CommandAliases = []
          HiddenCommandAliases = []
          SubcommandRequired = false
          SubcommandNegatesRequired = false
          ArgRequiredElseHelp = false
          AllowExternalSubcommands = false
          Passthrough = false
          DefaultSubcommand = None
          Deprecated = None
          DeprecatedAliases = []
          HelpFlag = true
          VersionFlag = true
          HiddenCommand = false
          DisplayOrder = 0
          SortHelp = false
          WindowsHelp = false
          InferLongArgs = false
          InferSubcommands = false
          StopAtFirstPositional = false
          ResponseFiles = None
          Multicall = false
          DisableHelpSubcommand = false
          ArgsConflictWithSubcommands = false
          SubcommandPrecedenceOverArg = false
          Completion = None
          Plugin = None
          HostPlugins = None
          CommandHelpHeading = None
          Colour = ColourChoice.Auto
          HelpWidth = None
          Messages = None
          Theme = Flap.Console.Theme.defaultTheme
          ThemeEnv = None
          EnvPrefix = None
          ShowConfigKeys = false
          ConfigUnknown = UnknownConfigKeys.Ignore
          HelpRenderer = None
          Handler = None
          Middleware = [] }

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
    /// still comes first. Opt-in. Only the root command's setting is used. `-h` and `-V` stay last.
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

    /// Read `@file` words as response files (javac, MSBuild, System.CommandLine): a word that starts with `prefix`
    /// (usually `"@"`) is replaced by the lines of that file, one argument per line (empty lines are skipped; no
    /// quoting). Files may name files, up to 8 deep (`responseFilesWithDepth`); a file that includes itself, is
    /// nested too deeply or cannot be read is a `ResponseFileError`. `@@x` is the literal word `@x`, a lone `@` is a
    /// word, and nothing after a `--` is expanded (in a file, a `--` also ends expansion for the rest of the
    /// line). Expansion happens before parsing, so the words of a file may be any option or value. Off by default;
    /// read from the root command. The parse stays pure: `Command.tryParse*` do not read files (call
    /// `Command.expandResponseFiles` with your reader), while `Command.parse`, `run` and `parseWithConfigFiles`
    /// read the real files. `Command.check` rejects an empty prefix or one that starts with `-`.
    let responseFiles (prefix: string) (c: Command) =
        { c with ResponseFiles = Some { Prefix = prefix; MaxDepth = 8 } }

    /// Busybox style (clap's `multicall`): the program name picks the subcommand. A binary called `ls` (a symlink or
    /// copy of `app`) runs `app ls` and shows `Usage: ls`. `Command.forProgram argv0 cmd` returns the command to
    /// parse: the matching subcommand (by name or alias, directory and `.exe` ignored) promoted to the root, with
    /// the root's globals, theme, colour, version, env prefix and response files, or `cmd` itself when the program
    /// name is the root's or matches nothing. It is pure; `Command.parse`, `run`, `runTask`, `runAsync` and
    /// `parseWithConfigFiles` call it with the real `argv[0]` (.NET). Help, completion scripts, man pages and the
    /// JSON spec of an applet are those functions applied to `Command.forProgram "ls" cmd`. Root command only, off
    /// by default; `Command.check` rejects it on a command without subcommands.
    let multicall (c: Command) = { c with Multicall = true }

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

    /// `responseFiles` with another nesting limit (1 = files may not name files).
    let responseFilesWithDepth (prefix: string) (maxDepth: int) (c: Command) =
        { c with ResponseFiles = Some { Prefix = prefix; MaxDepth = maxDepth } }

    /// Add a `completion <shell>` subcommand that prints the completion script for the chosen shell
    /// (`Completions.generate`), or how to install it with `--instructions`. Shell names are possible values
    /// with descriptions; the script uses the command's name. The text comes back from `tryParse` as
    /// `Error(DisplayOutput text)` (exit code 0) and `parse` prints it, like help and version. Call it
    /// after the command's name is set. A second call replaces the first.
    let withCompletionCommandWith (f: CompletionOptions -> CompletionOptions) (c: Command) : Command =
        let defaults =
            { Name = "completion"
              Hidden = false
              Shells = [ Bash; Zsh; Fish; PowerShell; Nushell; Elvish ]
              About = None }
        let o = f defaults
        // The text is worded when the command is added, so set `Command.messages` before it.
        let m = defaultArg c.Messages Messages.english
        let shellArg =
            Arg.create "shell"
            |> Arg.positional 1
            |> Arg.required
            |> Arg.valueName "SHELL"
            |> Arg.help m.CompletionShellHelp
            |> Arg.possibleValuesWith (
                o.Shells
                |> List.map (fun s -> PossibleValue.create (Completions.shellName s) |> PossibleValue.help (Completions.shellDescription s))
            )
        let instructions =
            Arg.create "instructions"
            |> Arg.noEnv
            |> Arg.noConfig
            |> Arg.long "instructions"
            |> Arg.flag
            |> Arg.help m.CompletionInstructionsHelp
        let installing =
            m.CompletionInstalling + "\n"
            + (o.Shells
               |> List.map (fun s ->
                   let text = Completions.installWith o.Name s c
                   "  " + Completions.shellName s + ":\n" + (text.Split '\n' |> Array.map (fun l -> if l = "" then l else "    " + l) |> String.concat "\n"))
               |> String.concat "\n\n")
        let sub =
            { create o.Name with
                About = Some(o.About |> Option.defaultValue m.CompletionAbout)
                AfterHelp = Some installing
                HiddenCommand = o.Hidden }
            |> arg shellArg
            |> arg instructions
        let others = c.Subcommands |> List.filter (fun s -> match c.Completion with Some old -> s.Name <> old.Name | None -> true)
        { c with Completion = Some o; Subcommands = others @ [ sub ] }

    /// `withCompletionCommandWith` with the defaults: named `completion`, visible, all shells.
    let withCompletionCommand (c: Command) : Command = withCompletionCommandWith id c

    /// Make this program a plugin of a host, so `app foo` can run it as `app-foo` (see `docs/explanation/plugins.md`).
    /// Pure, and Fable compatible. It does three things:
    ///
    /// - adds the hidden root flag `--flap-describe`: it skips the required args and `tryParse` returns
    ///   `Error(DisplayOutput json)` (`parse` prints it, exit code 0), where the JSON is
    ///   `{ "flapPlugin": 1, "host", "name", "version", "command": <what Docs.spec prints> }`;
    /// - when the host started it (`FLAP_PLUGIN_HOST` is the declared host **and** `FLAP_PLUGIN_NAME` is this
    ///   command's name; see `PluginHost.isFor`), usage, help and errors say `app foo` instead of `foo`;
    /// - then takes the host's theme from `FLAP_PLUGIN_THEME` (the `themeFromEnv` variable still wins over it,
    ///   and `PluginOptions.ownTheme` keeps the plugin's own theme). Colour follows `NO_COLOR` and
    ///   `CLICOLOR_FORCE`, as always.
    ///
    /// Without those variables the program works as a normal one. Set it on the root command, after its name;
    /// the description is made when the flag is given, so args and subcommands added later are in it. A second
    /// call replaces the first.
    let pluginWith (f: PluginOptions -> PluginOptions) (c: Command) : Command =
        let o = f { ForHost = ""; MinHostApi = None; OwnTheme = false }
        let describe =
            Arg.create PluginHost.describeFlag
            |> Arg.long PluginHost.describeFlag
            |> Arg.flag
            |> Arg.hidden
            |> Arg.noEnv
            |> Arg.noConfig
        { c with
            Plugin = Some o
            // A second call replaces the flag it added; an arg of the app's own with that name stays, for `check`.
            Args = (c.Args |> List.filter (fun a -> not (a.Id = PluginHost.describeFlag && a.Hidden && a.Index.IsNone && a.Short.IsNone))) @ [ describe ] }

    /// `pluginWith` for a plugin of `host`: `Command.plugin "app"`.
    let plugin (host: string) (c: Command) : Command = pluginWith (PluginOptions.forHost host) c

    /// Choose when help and error output is coloured (default `ColourChoice.Auto`). Only the root command's
    /// setting is used. `Always` wins over `NO_COLOR`.
    let colour (choice: ColourChoice) (c: Command) = { c with Colour = choice }

    /// Choose the colours of help, usage and error output: a `Flap.Console.Theme` such as `Theme.winter` or
    /// your own. Only the root command's setting is used, and subcommands show their help in it too. The default
    /// is `Theme.defaultTheme`, the 16 standard colours. The theme is converted to what the terminal can show
    /// (see `Theme.downgrade`), and nothing is coloured when colour is off (see `colour`). With
    /// `ColourChoice.Always` the level the environment advertises is used, or 16 colours when it advertises
    /// none.
    let theme (t: Flap.Console.Theme) (c: Command) = { c with Theme = t }

    /// Let the end user choose the theme by name in the environment variable `name`, for example
    /// `MYAPP_THEME=winter` (see `Theme.names`; case-insensitive). A name that is not a theme is ignored. The
    /// variable wins over `theme`. Only the root command's setting is used.
    let themeFromEnv (name: string) (c: Command) = { c with ThemeEnv = Some name }

    /// The text Flap writes itself (help headings, `error:` and `tip:`, every parse error, notes and warnings)
    /// from a `Messages` record, such as `Messages.dutch`, or your own copy of `Messages.english` with some
    /// fields replaced. Only the root command's setting is used, and subcommands use it too. The default is
    /// `Messages.english`, which is Flap's output unchanged.
    let messages (m: Messages) (c: Command) = { c with Messages = Some m }

    /// The messages of a command: the record set with `messages`, or `Messages.english`. Draw an error that
    /// `tryParse` returned with `ParseError.renderMessages (Command.messagesOf cmd) theme error`;
    /// `parse` and `run` do that themselves.
    let messagesOf (c: Command) : Messages = defaultArg c.Messages Messages.english

    /// Give every option and flag an environment variable named from `prefix`: `Command.envPrefix "MYAPP"` makes
    /// `--port` read `MYAPP_PORT`, `--dry-run` read `MYAPP_DRY_RUN`, and `remote add --url` read
    /// `MYAPP_REMOTE_ADD_URL` (the subcommand path, then the long name or id; upper case, `-` as `_`). A global
    /// arg has one variable, named from the command that declares it. An explicit `Arg.env` wins and `Arg.noEnv`
    /// opts out; positionals and `-h` / `-V` get none. Help, man pages and the spec show the names as `[env: ..]`
    /// (`Arg.hideEnv` hides them). `Command.check` reports two args with the same variable, and one that would
    /// be the completion variable (`MYAPP_COMPLETE`). Set it on the root command, before or after adding subcommands.
    let envPrefix (prefix: string) (c: Command) = { c with EnvPrefix = Some prefix }

    /// Show where each arg can be set in a config file, like `[env: ..]`: `--port <PORT>  [config: server.port]`
    /// (opt-in; root command only). The key is the arg's own: a subcommand arg shows `remote.add.url`, an
    /// inherited global the root-level key. Args that are not read from config (`Arg.noConfig`, positionals
    /// without `Arg.configKey`, `-h`, `-V`) and args with `Arg.hideConfigKey` show nothing. Help, man pages and
    /// the spec carry it; without this call they are unchanged.
    let showConfigKeys (c: Command) = { c with ShowConfigKeys = true }

    /// What to do with config keys that match no arg: `UnknownConfigKeys.Ignore` (the default), `Warn` (the parse
    /// works; `parseWithConfig` and `parseWithConfigFiles` print a warning per key) or `Reject`
    /// (`tryParseWithConfig` fails and names the key and its origin). Only the root command's setting is used.
    let configUnknownKeys (mode: UnknownConfigKeys) (c: Command) = { c with ConfigUnknown = mode }

    /// Wrap help text to `width` columns. Only the root command's setting is used. Without it, `parse`
    /// wraps to the terminal width (at most 100) when stdout is a terminal, and the other parse functions
    /// do not wrap.
    let helpWidth (width: int) (c: Command) = { c with HelpWidth = Some width }

    /// Draw help yourself. `-h`, `--help` and `help <sub>` call `renderer` with the `HelpPage` of the command
    /// asked about (see `Help.page`) and a `HelpContext` with the theme and width, and print what it returns.
    /// Set it on the root command: subcommands use it too. Errors, usage lines in errors and `--version` are
    /// not drawn by it. `Help.renderPage` is the built-in renderer, so a custom one can fall back to it.
    let helpRenderer (renderer: HelpRenderer) (c: Command) = { c with HelpRenderer = Some renderer }

    /// List this command under a custom heading in its parent's help instead of `Commands:`.
    /// Affects help output only; parsing and shell completion are unchanged.
    let helpHeading (h: string) (c: Command) = { c with CommandHelpHeading = Some h }

    /// Declare a group. Members are arg ids.
    let group (id: string) (members: string list) (required: bool) (multiple: bool) (c: Command) =
        { c with Groups = c.Groups @ [ { GroupId = id; Members = members; GroupRequired = required; Multiple = multiple } ] }

    // The theme of a usage line built without a terminal at hand: coloured only with `ColourChoice.Always`,
    // at 16 colours.
    let private alwaysTheme (cmd: Command) : Flap.Console.Theme =
        if cmd.Colour = ColourChoice.Always then
            Flap.Console.Theme.downgrade Flap.Console.Colour16 cmd.Theme
        else
            Flap.Console.Theme.plain

    // Whether the host started this program as its plugin (`Command.plugin`).
    let private asPlugin (env: string -> string option) (cmd: Command) : PluginOptions option =
        cmd.Plugin |> Option.filter (fun o -> PluginHost.isFor o.ForHost cmd.Name env)

    // The name usage, help and errors use: `app foo` for a plugin its host started, the command's name otherwise.
    let private programOf (env: string -> string option) (cmd: Command) : string =
        match asPlugin env cmd with
        | Some o -> o.ForHost + " " + cmd.Name
        | None -> cmd.Name

    /// An error raised by the app in the parser's style: `error: <msg>`, then the usage line of `cmd` (as a
    /// root command). The usage is coloured only with `ColourChoice.Always`. Add a tip with `ParseError.withTip`;
    /// `ParseError.exitCode` is 2.
    let error (cmd: Command) (msg: string) : ParseError =
        Custom(msg, None, Help.usageThemed (alwaysTheme cmd) cmd.Name cmd)

    /// Like `error`, for a plugin: with the environment (`FLAP_PLUGIN_HOST` and `FLAP_PLUGIN_NAME`, see
    /// `Command.plugin`) the usage line says `app foo`, as the parser's own errors do. Without a plugin it is `error`.
    let errorWith (env: string -> string option) (cmd: Command) (msg: string) : ParseError =
        Custom(msg, None, Help.usageThemed (alwaysTheme cmd) (programOf env cmd) cmd)

    /// Like `errorWith`, for a subcommand: `path` is the subcommand names from `root` (`["remote"; "add"]`). The usage
    /// shows the full path and the inherited global args. An unknown name is a `DefinitionError`.
    let errorAtWith (env: string -> string option) (path: string list) (root: Command) (msg: string) : ParseError =
        let theme = alwaysTheme root
        let rec go (p: string) (cmd: Command) (globals: Arg list) (names: string list) =
            let inherited = globals |> List.filter (fun g -> not (cmd.Args |> List.exists (fun a -> a.Id = g.Id)))
            match names with
            | [] -> Custom(msg, None, Help.usageWithGlobalsThemed theme p cmd inherited)
            | n :: rest ->
                match cmd.Subcommands |> List.tryFind (fun s -> List.contains n (Help.commandNames s)) with
                | Some sub ->
                    go (p + " " + sub.Name) (Help.inheritWidth cmd sub) (if sub.Passthrough then [] else inherited @ (cmd.Args |> List.filter (fun a -> a.Global))) rest
                | None -> DefinitionError("no subcommand '" + n + "' under '" + p + "'")
        go (programOf env root) root [] path

    /// Like `errorAtWith`, ignoring the environment: `error` for a subcommand.
    let errorAt (path: string list) (root: Command) (msg: string) : ParseError = errorAtWith (fun _ -> None) path root msg

    let private dups (xs: 'a list) =
        xs |> List.countBy id |> List.filter (fun (_, n) -> n > 1) |> List.map fst

    let private flagNames (a: Arg) : string list =
        (Arg.shortNames a |> List.map (fun s -> "-" + string s))
        @ (Arg.longNames a |> List.map (fun l -> "--" + l))

    // `inherited` are the global args visible to `c` from its ancestors, as the parser sees them.
    let rec private checkWith (inherited: Arg list) (c: Command) : string list =
        let ids = c.Args |> List.map (fun a -> a.Id)
        // `Command.plugin` owns `--flap-describe`.
        let describeClash =
            if c.Plugin.IsSome && (c.Args |> List.filter (fun a -> a.Id = PluginHost.describeFlag || List.contains PluginHost.describeFlag (Arg.longNames a)) |> List.length) > 1 then
                [ c.Name + ": '--" + PluginHost.describeFlag + "' is reserved for Command.plugin, which adds it; rename the arg that uses it" ]
            else
                []
        let shorts = c.Args |> List.collect Arg.shortNames
        let longs = c.Args |> List.collect Arg.longNames
        let positions = c.Args |> List.choose (fun a -> a.Index)
        let known = set ids
        let groupIds = ArgGroup.all c |> List.map (fun g -> g.GroupId) |> set
        let refs =
            c.Args
            |> List.collect (fun a ->
                (a.Requires @ a.ConflictsWith @ a.RequiredUnless @ a.OverridesWith)
                |> List.filter (fun r -> not (known.Contains r) && not (groupIds.Contains r))
                |> List.map (fun r -> c.Name + ": arg '" + a.Id + "' references unknown arg '" + r + "'"))
        // Conditions compare values, so they name args (not groups); `requiredUnlessAll` / `requiresIf` targets may be groups.
        let condRefs =
            let argRef (a: Arg) (what: string) (id: string) =
                if id = a.Id then
                    [ c.Name + ": arg '" + a.Id + "' uses itself in " + what ]
                elif known.Contains id then
                    []
                elif groupIds.Contains id then
                    [ c.Name + ": arg '" + a.Id + "' uses group '" + id + "' in " + what + ", which needs an arg" ]
                else
                    [ c.Name + ": arg '" + a.Id + "' references unknown arg '" + id + "' in " + what ]
            let targetRef (a: Arg) (what: string) (id: string) =
                if id = a.Id then [ c.Name + ": arg '" + a.Id + "' uses itself in " + what ]
                elif known.Contains id || groupIds.Contains id then []
                else [ c.Name + ": arg '" + a.Id + "' references unknown arg '" + id + "' in " + what ]
            c.Args
            |> List.collect (fun a ->
                (a.RequiredIfEq |> List.collect (List.collect (fun (id, _) -> argRef a "requiredIfEq" id)))
                @ (a.RequiredUnlessAll |> List.collect (targetRef a "requiredUnlessAll"))
                @ (a.RequiresIf |> List.collect (fun (_, id) -> targetRef a "requiresIf" id))
                @ (a.DefaultIf |> List.collect (fun (id, _, _) -> argRef a "defaultValueIf" id)))
        // A condition value must be one the compared arg can have.
        let condValues =
            let findArg id = c.Args |> List.tryFind (fun x -> x.Id = id)
            let bad (owner: Arg) (what: string) (other: Arg option) (v: string) =
                match other with
                | Some o when not o.PossibleValues.IsEmpty && (Arg.tryFindValue o v).IsNone ->
                    [ c.Name + ": arg '" + owner.Id + "' uses " + what + " value '" + v + "' for arg '" + o.Id
                      + "', which is not one of: " + (Arg.visibleValues o |> List.map (fun pv -> pv.Name) |> String.concat ", ") ]
                | _ -> []
            c.Args
            |> List.collect (fun a ->
                (a.RequiredIfEq |> List.collect (List.collect (fun (id, v) -> bad a "requiredIfEq" (findArg id) v)))
                @ (a.RequiresIf |> List.collect (fun (v, _) -> bad a "requiresIf" (Some a) v))
                @ (a.DefaultIf |> List.collect (fun (id, v, _) -> match v with Some v -> bad a "defaultValueIf" (findArg id) v | None -> [])))
        // A `defaultValueIf` default goes through the same checks as `defaultValue`.
        let badCondDefaults =
            c.Args
            |> List.collect (fun a ->
                a.DefaultIf
                |> List.collect (fun (_, _, d) ->
                    (match a.Delimiter with
                     | Some sep -> d.Split sep |> List.ofArray
                     | None -> [ d ])
                    |> List.choose (fun v ->
                        match Arg.checkValue a v with
                        | Error e -> Some(c.Name + ": defaultValueIf default '" + v + "' for arg '" + a.Id + "' is invalid: " + e)
                        | Ok() -> None)))
        // A value from `defaultValueIf` or `defaultValue` would satisfy the requirement before it is checked.
        let requiredWithCondDefault =
            c.Args
            |> List.filter (fun a ->
                (not a.RequiredIfEq.IsEmpty || not a.RequiredUnlessAll.IsEmpty || a.Required)
                && not a.DefaultIf.IsEmpty)
            |> List.map (fun a -> c.Name + ": arg '" + a.Id + "' is required and has a defaultValueIf rule; use one or the other")
        let condRequiredWithDefault =
            c.Args
            |> List.filter (fun a -> (not a.RequiredIfEq.IsEmpty || not a.RequiredUnlessAll.IsEmpty) && Arg.hasDefault a)
            |> List.map (fun a -> c.Name + ": arg '" + a.Id + "' is conditionally required and has a default value; use one or the other")
        // An exclusive arg stands alone, so it cannot also need something else or be needed by something else.
        let exclusive =
            let exclusiveIds = c.Args |> List.filter (fun a -> a.Exclusive) |> List.map (fun a -> a.Id)
            let own =
                c.Args
                |> List.filter (fun a -> a.Exclusive)
                |> List.collect (fun a ->
                    (if a.Required then [ c.Name + ": arg '" + a.Id + "' is exclusive and required; an exclusive arg is used alone" ] else [])
                    @ (if not a.RequiredIfEq.IsEmpty || not a.RequiredUnlessAll.IsEmpty || not a.RequiredUnless.IsEmpty then
                           [ c.Name + ": arg '" + a.Id + "' is exclusive and conditionally required; an exclusive arg is used alone" ]
                       else
                           [])
                    @ (if not a.Requires.IsEmpty || not a.RequiresIf.IsEmpty then
                           [ c.Name + ": arg '" + a.Id + "' is exclusive but requires another arg; an exclusive arg is used alone" ]
                       else
                           [])
                    @ (if a.Global then [ c.Name + ": arg '" + a.Id + "' is exclusive and global; globals are exempt from exclusivity" ] else []))
            let needed =
                c.Args
                |> List.collect (fun a ->
                    (a.Requires @ (a.RequiresIf |> List.map snd))
                    |> List.filter (fun r -> List.contains r exclusiveIds)
                    |> List.map (fun r -> c.Name + ": arg '" + a.Id + "' requires '" + r + "', which is exclusive"))
            own @ needed
        let positional =
            let sorted = positions |> List.sort
            if sorted <> List.init sorted.Length (fun i -> i + 1) then
                [ c.Name + ": positional indexes must be contiguous starting at 1" ]
            else
                []
        let trailing =
            let last = positions |> List.sortDescending |> List.tryHead
            c.Args
            |> List.filter (fun a -> a.TrailingVarArg)
            |> List.collect (fun a ->
                (if a.Index.IsNone || a.Index <> last then
                     [ c.Name + ": trailingVarArg arg '" + a.Id + "' must be the last positional" ]
                 else
                     [])
                @ (if a.MaxValues <= 1 then
                       [ c.Name + ": trailingVarArg arg '" + a.Id + "' must accept multiple values" ]
                   else
                       []))
        let noSpec =
            c.Args
            |> List.filter (fun a -> a.Index.IsNone && a.Short.IsNone && a.Long.IsNone)
            |> List.map (fun a -> c.Name + ": arg '" + a.Id + "' has no short, long or index")
        let badDefaults =
            c.Args
            |> List.collect (fun a ->
                match Arg.defaultOf a with
                | None -> []
                | Some d ->
                    let pieces =
                        match a.Delimiter with
                        | Some sep -> d.Split sep |> List.ofArray
                        | None -> [ d ]
                    pieces
                    |> List.choose (fun v ->
                        if not a.PossibleValues.IsEmpty && (Arg.tryFindValue a v).IsNone then
                            Some(
                                c.Name + ": default '" + v + "' for arg '" + a.Id + "' is not one of: "
                                + (Arg.visibleValues a |> List.map (fun pv -> pv.Name) |> String.concat ", ")
                            )
                        else
                            match Arg.checkValue a v with
                            | Error e -> Some(c.Name + ": default '" + v + "' for arg '" + a.Id + "' is invalid: " + e)
                            | Ok() -> None))
        // A spelling (name or alias, ignoring case with `ignoreCase`) may only belong to one possible value.
        let duplicateValues =
            c.Args
            |> List.collect (fun a ->
                let key (x: string) = if a.IgnoreCase then x.ToLowerInvariant() else x
                a.PossibleValues
                |> List.collect (fun pv -> pv.Name :: pv.Aliases)
                |> List.groupBy key
                |> List.filter (fun (_, xs) -> xs.Length > 1)
                |> List.map (fun (_, xs) ->
                    c.Name + ": arg '" + a.Id + "' lists the possible value '" + xs.Head + "' more than once"
                    + (if a.IgnoreCase then " (ignoring case)" else "")
                    + " (as a name or an alias)"))
        // A default is applied before required args are checked, so `required` would never fire.
        let requiredWithDefault =
            c.Args
            |> List.filter (fun a -> a.Required && Arg.hasDefault a)
            |> List.map (fun a -> c.Name + ": arg '" + a.Id + "' is required and has a default value; use one or the other")
        let bothDefaults =
            c.Args
            |> List.filter (fun a -> a.Default.IsSome && a.DefaultFactory.IsSome)
            |> List.map (fun a -> c.Name + ": arg '" + a.Id + "' has both defaultValue and defaultWith; use one or the other")
        // Positionals are filled in order, so one that takes unbounded values leaves nothing for later ones.
        let afterUnbounded =
            let sorted = c.Args |> List.filter (fun a -> a.Index.IsSome) |> List.sortBy (fun a -> a.Index.Value)
            match sorted |> List.tryFindIndex (fun a -> a.MaxValues = System.Int32.MaxValue) with
            | Some i when i < sorted.Length - 1 ->
                sorted
                |> List.skip (i + 1)
                |> List.map (fun a ->
                    c.Name + ": positional '" + a.Id + "' comes after '" + sorted.[i].Id
                    + "', which takes unbounded values, so it can never be filled")
            | _ -> []
        // A user arg with the built-in -h/--help or -V/--version name silently replaces the built-in one.
        let shadowsBuiltins =
            let builtins =
                (if c.HelpFlag then [ "-h", "help", "Command.disableHelpFlag"; "--help", "help", "Command.disableHelpFlag" ] else [])
                @ (if Help.hasVersion c then
                       [ "-V", "version", "Command.disableVersionFlag"; "--version", "version", "Command.disableVersionFlag" ]
                   else
                       [])
            c.Args
            |> List.collect (fun a ->
                builtins
                |> List.filter (fun (n, _, _) -> List.contains n (flagNames a))
                |> List.map (fun (n, what, fix) ->
                    c.Name + ": arg '" + a.Id + "' uses '" + n + "', which hides the built-in " + what
                    + " flag; use " + fix + " to replace it"))
        let shadowsWindowsHelp =
            if c.WindowsHelp && c.HelpFlag then
                c.Args
                |> List.filter (fun a -> List.contains "-?" (flagNames a))
                |> List.map (fun a ->
                    c.Name + ": arg '" + a.Id + "' uses '-?', which hides the Windows-style help alias enabled by"
                    + " Command.windowsHelp; use another short name or leave windowsHelp out")
            else
                []
        // An inherited global whose flag a different arg here reuses is unreachable in this command.
        let shadowsGlobals =
            inherited
            |> List.filter (fun g -> not (List.contains g.Id ids))
            |> List.collect (fun g ->
                c.Args
                |> List.collect (fun a ->
                    flagNames a
                    |> List.filter (fun n -> List.contains n (flagNames g))
                    |> List.map (fun n ->
                        c.Name + ": arg '" + a.Id + "' uses '" + n + "', which is already used by global arg '" + g.Id + "'")))
        let negatedNames (a: Arg) =
            if a.Negatable then Arg.longNames a |> List.map (fun l -> "no-" + l) else []
        let negatable =
            c.Args
            |> List.filter (fun a -> a.Negatable)
            |> List.collect (fun a ->
                if a.Index.IsSome || a.Action <> SetTrue then
                    [ c.Name + ": arg '" + a.Id + "' is negatable but is not a boolean flag (use Arg.flag)" ]
                elif a.Long.IsNone then
                    [ c.Name + ": arg '" + a.Id + "' is negatable but has no long name, so there is no --no- form" ]
                else
                    // `--no-x` must not already mean something else here, or in the global args it sees.
                    (c.Args @ (inherited |> List.filter (fun g -> not (List.contains g.Id ids))))
                    |> List.filter (fun o -> o.Id <> a.Id)
                    |> List.collect (fun o ->
                        negatedNames a
                        |> List.filter (fun n -> List.contains n (Arg.longNames o))
                        |> List.map (fun n ->
                            c.Name + ": arg '" + a.Id + "' is negatable, but '--" + n + "' is already used by arg '" + o.Id + "'")))
        // An inherited negatable global takes `--no-x` in this command too, so an arg here cannot use that name.
        let shadowsNegated =
            inherited
            |> List.filter (fun g -> g.Negatable && not (List.contains g.Id ids))
            |> List.collect (fun g ->
                c.Args
                |> List.collect (fun a ->
                    negatedNames g
                    |> List.filter (fun n -> List.contains n (Arg.longNames a))
                    |> List.map (fun n ->
                        c.Name + ": arg '" + a.Id + "' uses '--" + n + "', which is the negated form of global arg '" + g.Id + "'")))
        let overrides =
            c.Args
            |> List.filter (fun a -> a.Index.IsSome && not a.OverridesWith.IsEmpty)
            |> List.map (fun a -> c.Name + ": positional '" + a.Id + "' cannot use overridesWith")
        let optionalValues =
            c.Args
            |> List.collect (fun a ->
                (if a.RequireEquals && (a.Index.IsSome || not (Arg.takesValue a)) then
                     [ c.Name + ": arg '" + a.Id + "' uses requireEquals but is not an option that takes a value" ]
                 else
                     [])
                @ (match a.DefaultMissing with
                   | None -> []
                   | Some _ when a.Index.IsSome || not (Arg.takesValue a) ->
                       [ c.Name + ": arg '" + a.Id + "' has a default missing value but is not an option that takes a value" ]
                   | Some _ when a.MinValues > 0 || a.MaxValues <> 1 ->
                       [ c.Name + ": arg '" + a.Id + "' has a default missing value, so it must take 0 or 1 values (numArgs 0 1)" ]
                   | Some d ->
                       (match a.Delimiter with
                        | Some sep -> d.Split sep |> List.ofArray
                        | None -> [ d ])
                       |> List.choose (fun v ->
                           match Arg.checkValue a v with
                           | Error e ->
                               Some(c.Name + ": default missing value '" + v + "' for arg '" + a.Id + "' is invalid: " + e)
                           | Ok() -> None)))
        // Long help of a hidden arg is never shown.
        let hiddenLongHelp =
            c.Args
            |> List.filter (fun a -> a.LongHelp.IsSome && (a.Hidden || a.HideLongHelp))
            |> List.map (fun a -> c.Name + ": arg '" + a.Id + "' has longHelp but is hidden from --help, so it is never shown; remove one of them")
        let subNames = c.Subcommands |> List.collect Help.commandNames
        let stopWithoutPositional =
            if c.StopAtFirstPositional && positions.IsEmpty && c.Subcommands.IsEmpty && not c.AllowExternalSubcommands then
                [ c.Name + ": stopAtFirstPositional has no positional to stop at; add a positional that takes several values" ]
            else
                []
        let responseFileErrors =
            match c.ResponseFiles with
            | Some o when o.Prefix = "" || o.Prefix.StartsWith "-" || o.Prefix |> Seq.exists System.Char.IsWhiteSpace ->
                [ c.Name + ": the response file prefix '" + o.Prefix + "' must be non-empty, not start with '-' and have no whitespace" ]
            | Some o when o.MaxDepth < 1 -> [ c.Name + ": the response file depth must be at least 1" ]
            | _ -> []
        let multicallErrors =
            [ (if c.Multicall && c.Subcommands.IsEmpty then
                   [ c.Name + ": multicall has no program name to pick a subcommand by; add subcommands" ]
               else
                   [])
              (if c.SubcommandPrecedenceOverArg && c.Subcommands.IsEmpty then
                   [ c.Name + ": subcommandPrecedenceOverArg needs subcommands" ]
               else
                   [])
              (if c.ArgsConflictWithSubcommands then
                   let own = c.Args |> List.filter (fun a -> not a.Global)
                   (if c.Subcommands.IsEmpty then [ c.Name + ": argsConflictWithSubcommands needs subcommands" ] else [])
                   @ (if own.IsEmpty && not c.Subcommands.IsEmpty then [ c.Name + ": argsConflictWithSubcommands has no args of its own to conflict" ] else [])
                   @ (if c.DefaultSubcommand.IsSome then [ c.Name + ": argsConflictWithSubcommands cannot be combined with a default subcommand, which takes this command's options" ] else [])
                   @ (if own |> List.exists (fun a -> a.Required) && not c.SubcommandNegatesRequired then
                          [ c.Name + ": argsConflictWithSubcommands with required args needs subcommandNegatesRequired, otherwise no subcommand could ever be used" ]
                      else
                          [])
               else
                   []) ]
            |> List.concat
        let inferExternal =
            if c.InferSubcommands && c.AllowExternalSubcommands then
                [ c.Name + ": inferSubcommands cannot be combined with allowExternalSubcommands, since an external name would be read as a prefix of a subcommand" ]
            else
                []
        let defaultErrors =
            match c.DefaultSubcommand with
            | None -> []
            | Some d ->
                let own = c.Name + ": default subcommand '" + d + "' "
                match c.Subcommands |> List.tryFind (fun s -> s.Name = d) with
                | None -> [ own + "is not one of its subcommands" ]
                | Some sub ->
                    (if c.SubcommandRequired then [ own + "cannot be combined with subcommandRequired" ] else [])
                    @ (if c.ArgRequiredElseHelp then [ own + "cannot be combined with argRequiredElseHelp" ] else [])
                    @ (if c.AllowExternalSubcommands then [ own + "cannot be combined with allowExternalSubcommands" ] else [])
                    @ (let rootFlags = c.Args @ inherited |> List.collect flagNames
                       sub.Args
                       |> List.collect flagNames
                       |> List.filter (fun f -> List.contains f rootFlags)
                       |> List.distinct
                       |> List.map (fun f -> own + "has an arg '" + f + "' that '" + c.Name + "' also takes, so the root would read it"))
        // Standard input can only be read once.
        let stdinReaders =
            match
                (inherited |> List.filter (fun g -> not (List.contains g.Id ids))) @ c.Args
                |> List.filter (fun a -> a.ReadsStdin)
            with
            | _ :: _ :: _ as xs ->
                [ c.Name + ": args " + (xs |> List.map (fun a -> "'" + a.Id + "'") |> String.concat ", ")
                  + " can all read standard input ('-'), but it can only be read once" ]
            | _ -> []
        // Two args of one command read from the same config key; or a key that is empty.
        let configKeys =
            let keyed = c.Args |> List.choose (fun a -> Config.candidateKeys [] false a |> List.tryHead |> Option.map (fun k -> a, k))
            (keyed
             |> List.map snd
             |> dups
             |> List.map (fun k ->
                 let owners = keyed |> List.filter (fun (_, x) -> x = k) |> List.map (fun (a, _) -> "'" + a.Id + "'")
                 c.Name + ": args " + String.concat ", " owners + " read the same config key '" + k + "'"))
            @ (c.Args
               |> List.filter (fun a -> match a.ConfigKey with Some k -> (Config.normalize k) = "" | None -> false)
               |> List.map (fun a -> c.Name + ": arg '" + a.Id + "' has an empty config key"))
        let mine =
            (dups ids |> List.map (fun d -> c.Name + ": duplicate arg id '" + d + "'"))
            @ (dups shorts |> List.map (fun d -> c.Name + ": duplicate short '-" + string d + "'"))
            @ (dups longs |> List.map (fun d -> c.Name + ": duplicate long '--" + d + "'"))
            @ (dups positions |> List.map (fun d -> c.Name + ": duplicate positional index " + string d))
            @ (dups subNames |> List.map (fun d -> c.Name + ": duplicate subcommand name or alias '" + d + "'"))
            @ describeClash @ stopWithoutPositional @ responseFileErrors @ multicallErrors @ inferExternal @ defaultErrors @ refs @ positional @ trailing @ afterUnbounded @ noSpec @ duplicateValues @ badDefaults @ bothDefaults @ requiredWithDefault
            @ exclusive @ condRefs @ condValues @ badCondDefaults @ requiredWithCondDefault @ condRequiredWithDefault
            @ stdinReaders @ shadowsBuiltins @ shadowsWindowsHelp @ shadowsGlobals @ negatable @ shadowsNegated @ overrides @ optionalValues @ hiddenLongHelp @ configKeys
        let forSubs = (inherited |> List.filter (fun g -> not (List.contains g.Id ids))) @ (c.Args |> List.filter (fun a -> a.Global))
        // A passthrough does not inherit the globals, so its flags may reuse their names.
        mine @ (c.Subcommands |> List.collect (fun s -> checkWith (if s.Passthrough then [] else forSubs) (Help.inheritWidth c s)))

    /// Validate a command definition. Returns a list of problems (empty when OK).
    let check (c: Command) : string list =
        let c' = EnvPrefix.resolve c
        let envNames = EnvPrefix.all c' |> List.map snd
        let envClashes =
            if c.EnvPrefix.IsNone then
                []
            else
                (dups envNames |> List.map (fun n -> c.Name + ": more than one arg reads the environment variable " + n))
                @ (if List.contains (Complete.envVarName c) envNames then
                       [ c.Name + ": an arg reads " + Complete.envVarName c + ", which is the shell completion variable; use Arg.noEnv or Arg.env" ]
                   else
                       [])
        checkWith [] c @ envClashes

    /// Throw if the definition is invalid (use in tests / at startup, like clap's debug_assert).
    let debugAssert (c: Command) : Command =
        match check c with
        | [] -> c
        | errs -> failwith (String.concat "; " errs)

    // The text the built-in `completion` subcommand prints, when the parse matched it.
    let private completionText (cmd: Command) (m: Matches) : string option =
        match cmd.Completion, m.Sub with
        | Some o, Some(name, sm) when name = o.Name ->
            let shell = Matches.tryString "shell" sm |> Option.bind Complete.tryParseShell
            shell
            |> Option.map (fun sh ->
                let text = if Matches.flag "instructions" sm then Completions.installWith o.Name sh cmd else Completions.generate sh cmd
                if text.EndsWith "\n" then text else text + "\n")
        | _ -> None

    // How many colours a stream shows. `Never` is none; `Auto` uses the pure capability rule (TTY, NO_COLOR,
    // FORCE_COLOR, CLICOLOR, CLICOLOR_FORCE, TERM); `Always` colours even when that rule says none, at the level
    // the environment advertises (as if on a TTY), or 16 colours when it advertises none (NO_COLOR, TERM=dumb).
    let private resolveLevel (env: string -> string option) (isTty: bool) (choice: ColourChoice) : Flap.Console.ColourLevel =
        match choice with
        | ColourChoice.Never -> Flap.Console.NoColour
        | ColourChoice.Auto -> Flap.Console.Capability.colourLevel env isTty
        | ColourChoice.Always ->
            match Flap.Console.Capability.colourLevel env true with
            | Flap.Console.NoColour -> Flap.Console.Colour16
            | level -> level

    // The theme the end user named in the environment wins over the host's (`FLAP_PLUGIN_THEME`), which wins over
    // the app's own.
    let private chosenTheme (env: string -> string option) (cmd: Command) : Flap.Console.Theme =
        let fromHost () =
            match asPlugin env cmd with
            | Some o when not o.OwnTheme -> env "FLAP_PLUGIN_THEME" |> Option.bind Flap.Console.Theme.tryFind
            | _ -> None
        cmd.ThemeEnv
        |> Option.bind env
        |> Option.bind Flap.Console.Theme.tryFind
        |> Option.orElseWith fromHost
        |> Option.defaultValue cmd.Theme

    // The text of `--flap-describe`, when it was given to a plugin.
    let private describeText (cmd: Command) (m: Matches) : string option =
        match cmd.Plugin with
        | Some o when Matches.flag PluginHost.describeFlag m -> Some(Docs.pluginEnvelope o.ForHost o.MinHostApi cmd)
        | _ -> None

    // What a host tells a plugin about how to draw, as environment variables: the host's theme by name when it is a
    // named one (a custom theme cannot be passed), and its colour choice when it overrides the environment
    // (`Command.colour Never` or `Always`; with `Auto` the plugin decides from the same environment and terminal).
    let internal pluginDisplayVars (env: string -> string option) (cmd: Command) : (string * string) list =
        let theme = chosenTheme env cmd
        let themeVar =
            match Flap.Console.Theme.tryFind theme.Name with
            | Some named when named = theme -> [ "FLAP_PLUGIN_THEME", theme.Name ]
            | _ -> []
        let colourVars =
            match cmd.Colour with
            | ColourChoice.Never -> [ "NO_COLOR", "1" ]
            | ColourChoice.Always -> [ "CLICOLOR_FORCE", "1" ] @ (if (env "NO_COLOR" |> Option.defaultValue "") <> "" then [ "NO_COLOR", "" ] else [])
            | ColourChoice.Auto -> []
        themeVar @ colourVars

    let private coloursFor (env: string -> string option) (outTty: bool) (errTty: bool) (cmd: Command) : Colours =
        let theme = chosenTheme env cmd
        let out = resolveLevel env outTty cmd.Colour
        let err = resolveLevel env errTty cmd.Colour

        { Out = out <> Flap.Console.NoColour
          Err = err <> Flap.Console.NoColour
          OutTheme = Flap.Console.Theme.downgrade out theme
          ErrTheme = Flap.Console.Theme.downgrade err theme }

    // The shared parse: definition check, parser with config, validators, built-in completion command, and
    // (in `Reject` mode) unknown config keys.
    let private tryParseCore
        (outTty: bool)
        (errTty: bool)
        (env: string -> string option)
        (config: Config)
        (argv: string list)
        (cmd: Command)
        : Result<Matches, ParseError> =
        match check cmd with
        | [] ->
            let colours = coloursFor env outTty errTty cmd
            let prog = programOf env cmd
            let parsed =
                Parser.parseCommandWithConfig colours env config prog cmd [] argv
                |> Result.bind (fun m ->
                    match describeText cmd m with
                    | Some text -> Error(DisplayOutput text)
                    | None -> Ok m)
                |> Result.bind (fun m -> Parser.runValidators colours prog cmd [] m |> Result.map (fun () -> m))
                |> Result.bind (fun m ->
                    match completionText cmd m with
                    | Some text -> Error(DisplayOutput text)
                    | None -> Ok m)
            // A typo in a config file is reported before other errors, but never hides help or version.
            match parsed with
            | Error(DisplayHelp _ | DisplayVersion _ | DisplayOutput _) -> parsed
            | _ when cmd.ConfigUnknown = UnknownConfigKeys.Reject ->
                match Config.unknownKeys cmd config with
                | [] -> parsed
                | (key, origin) :: _ ->
                    let known = Config.knownKeys cmd |> Set.toList
                    let tip =
                        Parser.suggest key known |> Option.map (fun s -> (Help.messagesOf cmd).TipSimilarKey s)
                    Error(Custom((Help.messagesOf cmd).ErrUnknownConfigKey key origin, tip, Help.usageThemed colours.ErrTheme prog cmd))
            | _ -> parsed
        | errs -> Error(DefinitionError(String.concat "; " errs))

    /// Parse without side effects. `outTty`/`errTty` say whether stdout/stderr are terminals, which
    /// `ColourChoice.Auto` uses to decide whether the help/error text in the result is coloured.
    let tryParseWithTty
        (outTty: bool)
        (errTty: bool)
        (env: string -> string option)
        (argv: string list)
        (cmd: Command)
        : Result<Matches, ParseError> =
        tryParseCore outTty errTty env Config.empty argv cmd

    /// Like `tryParseWithTty`, with config values layered under the command line and the environment and over
    /// the defaults: command line > env > config > default. `Matches.valueSource` says `Config origin` for a value
    /// that came from `config`.
    let tryParseWithConfigTty
        (outTty: bool)
        (errTty: bool)
        (env: string -> string option)
        (config: Config)
        (argv: string list)
        (cmd: Command)
        : Result<Matches, ParseError> =
        tryParseCore outTty errTty env config argv cmd

    /// Parse without side effects, with config values layered under the command line and the environment
    /// (see `tryParseWithConfigTty`). `Config` is plain data: build it with `Config.ofList`, or load files with
    /// `ConfigFiles`. With `Command.configUnknownKeys Reject`, a key that matches no arg is an error.
    let tryParseWithConfig
        (env: string -> string option)
        (config: Config)
        (argv: string list)
        (cmd: Command)
        : Result<Matches, ParseError> =
        tryParseCore false false env config argv cmd

    /// Parse without side effects. `env` resolves environment variables for `Arg.env`. Output is
    /// coloured only for `ColourChoice.Always` (no TTY information is available here).
    let tryParseWith (env: string -> string option) (argv: string list) (cmd: Command) : Result<Matches, ParseError> =
        tryParseWithTty false false env argv cmd

    /// Parse without side effects, ignoring environment variables.
    let tryParse (argv: string list) (cmd: Command) : Result<Matches, ParseError> =
        tryParseWith (fun _ -> None) argv cmd

    /// Like `tryParseWith`, but reports every problem it can find instead of the first: each unknown or invalid
    /// word, and every failed check (missing required args, conflicts, a missing subcommand, ...) of the command
    /// and the subcommands it reached, in the order found. A word that fails is skipped (with the value of an
    /// option whose value was invalid), so one mistake does not cascade into others. Help, version and
    /// completion requests still stop at once and come back as the only error. Validators added with
    /// `Command.validate` run only when nothing else failed. `tryParse` and `Command.parse` are unchanged and
    /// report the first error only, like clap; the first error of this list is the one they report, except where
    /// a later help or version request wins.
    let tryParseAllWith (env: string -> string option) (argv: string list) (cmd: Command) : Result<Matches, ParseError list> =
        match check cmd with
        | [] ->
            let colours = coloursFor env false false cmd
            match Parser.parseCommandCollect colours env Config.empty (programOf env cmd) cmd [] argv with
            | Error e -> Error [ e ]
            | Ok(_, (_ :: _ as errors)) -> Error errors
            | Ok(_, []) -> tryParseWith env argv cmd |> Result.mapError (fun e -> [ e ])
        | errs -> Error [ DefinitionError(String.concat "; " errs) ]

    /// `tryParseAllWith`, ignoring environment variables.
    let tryParseAll (argv: string list) (cmd: Command) : Result<Matches, ParseError list> =
        tryParseAllWith (fun _ -> None) argv cmd

    // The program name from `argv[0]`: no directory, no `.exe`.
    let private programName (argv0: string) : string =
        let n = argv0.Substring(max (argv0.LastIndexOf '/') (argv0.LastIndexOf '\\') + 1)
        if n.ToLowerInvariant().EndsWith ".exe" then n.Substring(0, n.Length - 4) else n

    /// The command to parse when the program is called `argv0` (see `Command.multicall`): the subcommand named by
    /// the program (a name or alias, hidden ones too) becomes the root, as a program of its own, with the root's
    /// globals, theme, colour, help width and renderer, version (when it has none), env prefix (so variables keep
    /// their names, `MYAPP_LS_ALL` for `ls --all`) and response files. Matches, help, usage, completions and
    /// docs then name it (`ls`), and a handler on it runs. `cmd` itself when `multicall` is off or the program name
    /// is not a subcommand. Pure.
    let forProgram (argv0: string) (cmd: Command) : Command =
        if not cmd.Multicall then
            cmd
        else
            let resolved = EnvPrefix.resolve cmd
            let name = programName argv0
            match resolved.Subcommands |> List.tryFind (fun s -> List.contains name (Help.commandNames s)) with
            | None -> cmd
            | Some sub ->
                let sub = Help.inheritWidth resolved sub
                let globals =
                    resolved.Args
                    |> List.filter (fun g -> g.Global && not (sub.Args |> List.exists (fun a -> a.Id = g.Id)))
                { sub with
                    Args = sub.Args @ globals
                    Colour = resolved.Colour
                    Theme = resolved.Theme
                    Messages = resolved.Messages
                    ThemeEnv = resolved.ThemeEnv
                    ConfigUnknown = resolved.ConfigUnknown
                    ResponseFiles = resolved.ResponseFiles
                    EnvPrefix = None
                    Multicall = false
                    VersionText = (if sub.VersionText.IsNone && sub.LongVersion.IsNone then resolved.VersionText else sub.VersionText)
                    LongVersion = (if sub.VersionText.IsNone && sub.LongVersion.IsNone then resolved.LongVersion else sub.LongVersion) }

    /// Expand the `@file` words of `argv` (see `Command.responseFiles`), reading each file with `read` (`None`: it
    /// cannot be read). Pure: the file system is only touched by the `read` you pass. A command without
    /// `responseFiles` gets `argv` back unchanged. The first problem is a `ResponseFileError`.
    let expandResponseFiles (read: string -> string option) (argv: string list) (cmd: Command) : Result<string list, ParseError> =
        match cmd.ResponseFiles with
        | None -> Ok argv
        | Some o ->
            let m = Help.messagesOf cmd
            let usage () = Help.usageThemed Flap.Console.Theme.plain cmd.Name cmd
            let fail path reason = Error(ResponseFileError(path, reason, usage ()))
            let lines (text: string) =
                text.Split('\n') |> Array.map (fun l -> l.TrimEnd '\r') |> Array.filter (fun l -> l <> "") |> List.ofArray
            // Returns the expanded words and whether a `--` was seen (it ends expansion for everything after it).
            let rec go (stack: string list) (afterDd: bool) (words: string list) : Result<string list * bool, ParseError> =
                match words with
                | [] -> Ok([], afterDd)
                | w :: rest ->
                    if afterDd then
                        go stack true rest |> Result.map (fun (r, d) -> w :: r, d)
                    elif w = "--" then
                        go stack true rest |> Result.map (fun (r, d) -> w :: r, d)
                    elif w.StartsWith(o.Prefix + o.Prefix) then
                        go stack false rest |> Result.map (fun (r, d) -> w.Substring o.Prefix.Length :: r, d)
                    elif w.StartsWith o.Prefix && w.Length > o.Prefix.Length then
                        let path = w.Substring o.Prefix.Length
                        if List.contains path stack then
                            fail path m.WhyIncludesItself
                        elif stack.Length >= o.MaxDepth then
                            fail path (m.WhyTooDeep o.MaxDepth)
                        else
                            match read path with
                            | None -> fail path m.WhyUnreadable
                            | Some text ->
                                match go (path :: stack) false (lines text) with
                                | Error e -> Error e
                                | Ok(inner, innerDd) ->
                                    go stack innerDd rest |> Result.map (fun (r, d) -> inner @ r, d)
                    else
                        go stack false rest |> Result.map (fun (r, d) -> w :: r, d)
            go [] false argv |> Result.map fst

    /// Best-effort parse that keeps what it could read. Returns the `Matches` built from every word that parsed,
    /// plus the errors `tryParseAll` would report (in the order found; none: a normal success, and the matches
    /// are then those of `tryParse`). A word that fails is left out, with the value of an option whose value was
    /// invalid. Help, version and completion requests, and a definition error, are not partial results: they
    /// come back as the only error with empty matches. `Command.validate` validators run only when nothing else
    /// failed, as in `tryParseAll`.
    let tryParsePartialWith (env: string -> string option) (argv: string list) (cmd: Command) : Matches * ParseError list =
        match check cmd with
        | [] ->
            let colours = coloursFor env false false cmd
            match Parser.parseCommandCollect colours env Config.empty (programOf env cmd) cmd [] argv with
            | Error e -> Matches.empty cmd.Name, [ e ]
            | Ok(m, (_ :: _ as errors)) -> m, errors
            | Ok(m, []) ->
                match tryParseWith env argv cmd with
                | Ok m2 -> m2, []
                | Error e -> m, [ e ]
        | errs -> Matches.empty cmd.Name, [ DefinitionError(String.concat "; " errs) ]

    /// `tryParsePartialWith`, ignoring environment variables.
    let tryParsePartial (argv: string list) (cmd: Command) : Matches * ParseError list =
        tryParsePartialWith (fun _ -> None) argv cmd

    // The edge: completion requests, config problems, printing and exiting. `configProblems` are config files that
    // could not be read; they are reported unless help or version was asked for (those must keep working).
    let private parseConfigured
        (outTty: bool)
        (errTty: bool)
        (env: string -> string option)
        (config: Config)
        (configProblems: string list)
        (out: string -> unit)
        (err: string -> unit)
        (exit: int -> Matches)
        (argv: string list)
        (cmd: Command)
        : Matches =
        // Completion mode: a generated script calls the program with `<NAME>_COMPLETE=<shell>`
        // and the words typed so far. Print candidates and exit instead of parsing.
        match Complete.respond env argv cmd with
        | Some text ->
            out text
            exit 0
        | None ->
        let result =
            match tryParseWithConfigTty outTty errTty env config argv cmd, configProblems with
            | (Error(DisplayHelp _ | DisplayVersion _ | DisplayOutput _ | DefinitionError _) as r), _ -> r
            | _, problem :: _ ->
                let theme = (coloursFor env outTty errTty cmd).ErrTheme
                Error(Custom(problem, None, Help.usageThemed theme (programOf env cmd) cmd))
            | r, [] -> r
        match result with
        | Ok m ->
            // Deprecations go to stderr only, so nothing the program prints to stdout is changed.
            let theme = (coloursFor env outTty errTty cmd).ErrTheme
            m.Warnings |> List.iter (fun w -> err (Warning.renderMessages (Help.messagesOf cmd) theme w + "\n"))
            if cmd.ConfigUnknown = UnknownConfigKeys.Warn then
                Config.unknownKeys cmd config
                |> List.iter (fun (key, origin) -> err ((Help.messagesOf cmd).LabelWarning + " " + (Help.messagesOf cmd).ErrUnknownConfigKey key origin + "\n"))
            m
        | Error e ->
            let rendered = ParseError.renderMessages (Help.messagesOf cmd) (coloursFor env outTty errTty cmd).ErrTheme e
            let text = if rendered.EndsWith "\n" then rendered else rendered + "\n"
            if ParseError.exitCode e = 0 then out text else err text
            exit (ParseError.exitCode e)

    /// Parse and handle help/version/errors through callbacks (testable edge), with config values (see
    /// `tryParseWithConfigTty`). In `UnknownConfigKeys.Warn` mode a warning for each unknown key goes to `err`.
    let parseWithConfigTty
        (outTty: bool)
        (errTty: bool)
        (env: string -> string option)
        (config: Config)
        (out: string -> unit)
        (err: string -> unit)
        (exit: int -> Matches)
        (argv: string list)
        (cmd: Command)
        : Matches =
        parseConfigured outTty errTty env config [] out err exit argv cmd

    /// Parse and handle help/version/errors through callbacks (testable edge). `outTty`/`errTty` say whether
    /// stdout/stderr are terminals, for `ColourChoice.Auto`.
    let parseWithTty
        (outTty: bool)
        (errTty: bool)
        (env: string -> string option)
        (out: string -> unit)
        (err: string -> unit)
        (exit: int -> Matches)
        (argv: string list)
        (cmd: Command)
        : Matches =
        parseWithConfigTty outTty errTty env Config.empty out err exit argv cmd

    /// Like `parseWithTty` with config values and no TTY information: coloured only for `ColourChoice.Always`.
    let parseWithConfig
        (env: string -> string option)
        (config: Config)
        (out: string -> unit)
        (err: string -> unit)
        (exit: int -> Matches)
        (argv: string list)
        (cmd: Command)
        : Matches =
        parseWithConfigTty false false env config out err exit argv cmd

    /// Parse and handle help/version/errors through callbacks (testable edge). No TTY information is
    /// available, so output is coloured only for `ColourChoice.Always`; use `parseWithTty` for `Auto`.
    let parseWith
        (env: string -> string option)
        (out: string -> unit)
        (err: string -> unit)
        (exit: int -> Matches)
        (argv: string list)
        (cmd: Command)
        : Matches =
        parseWithTty false false env out err exit argv cmd

    /// The testable form of `parseWithConfigFiles`: `load` is given the explicit file path (from `explicitArg`, found
    /// with a lenient parse of the command line and the environment, so `--config FILE` and `MYAPP_CONFIG` both
    /// work) and returns the merged `Config` and the files that could not be read. Those are reported as an
    /// error (exit 2) unless help or version was asked for.
    let parseWithConfigLoaderTty
        (outTty: bool)
        (errTty: bool)
        (env: string -> string option)
        (explicitArg: string option)
        (load: string option -> Config * ConfigError list)
        (out: string -> unit)
        (err: string -> unit)
        (exit: int -> Matches)
        (argv: string list)
        (cmd: Command)
        : Matches =
        let explicitPath =
            explicitArg
            |> Option.bind (fun id ->
                let rec chain (m: Matches) = m :: (match m.Sub with Some(_, s) -> chain s | None -> [])
                chain (Parser.parseLenient env cmd argv)
                |> List.rev
                |> List.tryPick (fun m -> Map.tryFind id m.Values |> Option.bind List.tryLast))
        let config, problems = load explicitPath
        parseConfigured outTty errTty env config (problems |> List.map ConfigError.render) out err exit argv cmd

    // ---- Handlers and dispatch: an optional layer on top of parsing ----

    // Follow `Sub` down the definition: the deepest command matched, the matches on the way (deepest first) and,
    // when the name is not a declared subcommand, the external subcommand taken by `allowExternalSubcommands`.
    let private resolve (root: Command) (m: Matches) : Invocation =
        let rec walk (cmd: Command) (m: Matches) (chain: Matches list) (path: string list) (wraps: Middleware list) =
            match m.Sub with
            | None -> cmd, m, chain, path, None, wraps @ cmd.Middleware
            | Some(name, sm) ->
                let persistent = wraps @ (cmd.Middleware |> List.filter (fun w -> w.Persistent))
                match cmd.Subcommands |> List.tryFind (fun s -> List.contains name (Help.commandNames s)) with
                | Some sub when sub.Passthrough ->
                    // The words after a passthrough's name are the external args; its own handler still runs.
                    let sub = Help.inheritWidth cmd sub
                    sub, sm, sm :: chain, path @ [ sub.Name ], Some(sub.Name, Matches.externalArgs sm), persistent @ sub.Middleware
                | Some sub -> walk (Help.inheritWidth cmd sub) sm (sm :: chain) (path @ [ sub.Name ]) persistent
                | None -> cmd, m, chain, path, Some(name, Matches.externalArgs sm), wraps @ cmd.Middleware
        let cmd, leaf, chain, path, ext, wraps = walk root m [ m ] [] []
        let ctx: Context =
            { Leaf = leaf
              Chain = chain
              Path = path
              Command = cmd
              External = ext
              Cancel = CancellationToken.None
              Out = ignore
              Err = ignore }
        { Context = ctx; Handler = cmd.Handler; Middleware = wraps }

    /// Parse like `tryParseWithTty` and pick the handler of the deepest matched command, without running
    /// anything. Pure: test dispatch by looking at `Context.Path`, `Context.External` and the values.
    let tryRunWithTty
        (outTty: bool)
        (errTty: bool)
        (env: string -> string option)
        (argv: string list)
        (cmd: Command)
        : Result<Invocation, ParseError> =
        tryParseWithTty outTty errTty env argv cmd |> Result.map (resolve cmd)

    /// Parse (ignoring the environment) and pick the handler without running it. See `tryRunWithTty`.
    let tryRun (argv: string list) (cmd: Command) : Result<Invocation, ParseError> =
        tryRunWithTty false false (fun _ -> None) argv cmd

    // What the run writes to stderr is drawn with: the error theme at the stream's colour level, and the messages.
    type private Look = { LookTheme: Flap.Console.Theme; LookMessages: Messages }

    let private handlerErrorText (look: Look) (e: HandlerError) : string =
        let theme = look.LookTheme
        let err =
            Flap.Console.Style.render
                (if theme.Failure = Flap.Console.Style.empty then Flap.Console.Style.empty else Flap.Console.Style.bold theme.Failure)
                look.LookMessages.LabelError
        let tip = Flap.Console.Style.render theme.Tip look.LookMessages.LabelTip
        err + " " + e.Message + (match e.Tip with Some t -> "\n\n  " + tip + " " + t | None -> "") + "\n"

    // Parse and pick the handler. `Error code`: help, version, a parse error or a completion request was printed
    // and the run is over.
    let private prepare (io: RunIo) (argv: string list) (cmd: Command) : Result<Context * Handler option * Middleware list * Look, int> =
        let failed: int option ref = ref None
        let m =
            parseConfigured
                io.OutTty
                io.ErrTty
                io.Env
                Config.empty
                []
                io.Out
                io.Err
                (fun c ->
                    failed.Value <- Some c
                    Matches.empty cmd.Name)
                argv
                cmd
        match failed.Value with
        | Some code -> Error code
        | None ->
            let inv = resolve cmd m
            let ctx = { inv.Context with Out = io.Out; Err = io.Err }
            Ok(ctx, inv.Handler, inv.Middleware, { LookTheme = (coloursFor io.Env io.OutTty io.ErrTty cmd).ErrTheme; LookMessages = Help.messagesOf cmd })

    let private definitionError (io: RunIo) (theme: Look) (message: string) : int =
        io.Err(ParseError.renderMessages theme.LookMessages theme.LookTheme (DefinitionError message) + "\n")
        ParseError.exitCode (DefinitionError message)

    // The commands without a handler: a group shows its help, anything else is a definition error.
    let private noHandler (io: RunIo) (theme: Look) (cmd: Command) (ctx: Context) : int =
        let name = String.concat " " (programOf io.Env cmd :: ctx.Path)
        match ctx.External with
        | Some(ext, _) -> definitionError io theme ("no handler for external subcommand '" + ext + "' of '" + name + "'")
        | None when ctx.Command.Subcommands.IsEmpty -> definitionError io theme ("no handler for '" + name + "'")
        | None ->
            // A group without a handler of its own shows its help, like `app group --help`.
            match tryParseWithTty io.OutTty io.ErrTty io.Env (ctx.Path @ [ "--help" ]) cmd with
            | Error(DisplayHelp text) ->
                io.Out(if text.EndsWith "\n" then text else text + "\n")
                0
            | _ -> definitionError io theme ("no handler for '" + name + "'")

    let private finish (io: RunIo) (theme: Look) (r: Result<int, HandlerError>) : int =
        match r with
        | Ok code -> code
        | Error e ->
            io.Err(handlerErrorText theme e)
            e.Code

    let private fromException (io: RunIo) (theme: Look) (ex: exn) : int =
        io.Err(handlerErrorText theme (HandlerError.fail ex.Message))
        1

    // The conventional exit code of a process that ended on SIGINT.
    [<Literal>]
    let private InterruptedCode = 130

    // Whether the handler and everything around it return exit codes directly (no Task anywhere).
    let private isSyncPipeline (handler: Handler) (wraps: Middleware list) : bool =
        (match handler with
         | SyncHandler _ -> true
         | TaskHandler _ -> false)
        && wraps |> List.forall (fun w ->
            match w.Kind with
            | TaskMiddleware _ -> false
            | _ -> true)

    // The handler wrapped in its middleware, outermost first, as one function. A hook's `Error` is printed here,
    // where the theme and the writers are known.
    let private syncPipeline
        (io: RunIo)
        (theme: Look)
        (h: Context -> Result<int, HandlerError>)
        (wraps: Middleware list)
        : Context -> int =
        let inner (ctx: Context) = finish io theme (h ctx)
        let wrap (w: Middleware) (next: Context -> int) : Context -> int =
            match w.Kind with
            | SyncMiddleware f -> fun ctx -> f ctx next
            | Hooks(b, a) ->
                fun ctx ->
                    match (match b with Some b -> b ctx | None -> Ok()) with
                    | Error e -> finish io theme (Error e)
                    | Ok() ->
                        let code = next ctx
                        match a with
                        | Some a -> a ctx code
                        | None -> code
            | TaskMiddleware _ -> failwith "a Task middleware needs the Task pipeline"
        List.foldBack wrap wraps inner

    let private taskPipeline
        (io: RunIo)
        (theme: Look)
        (h: Handler)
        (wraps: Middleware list)
        : Context -> Task<int> =
        let inner (ctx: Context) : Task<int> =
            match h with
            | SyncHandler f -> Task.FromResult(finish io theme (f ctx))
            | TaskHandler f ->
                task {
                    let! r = f ctx
                    return finish io theme r
                }
        let wrap (w: Middleware) (next: Context -> Task<int>) : Context -> Task<int> =
            match w.Kind with
            | TaskMiddleware f -> fun ctx -> f ctx next
            | Hooks(b, a) ->
                fun ctx ->
                    task {
                        match (match b with Some b -> b ctx | None -> Ok()) with
                        | Error e -> return finish io theme (Error e)
                        | Ok() ->
                            let! code = next ctx
                            match a with
                            | Some a -> return a ctx code
                            | None -> return code
                    }
            | SyncMiddleware f ->
                fun ctx ->
                    task {
#if FABLE_COMPILER
                        return failwith "a sync middleware cannot wrap a Task or Async handler under Fable: use middlewareTask, middlewareAsync, before or after"
#else
                        return f ctx (fun c -> (next c).GetAwaiter().GetResult())
#endif
                    }
        List.foldBack wrap wraps inner

    // Run a task pipeline. Ctrl+C: the first press cancels `ctx.Cancel`, the second leaves at once (code 130). A
    // task that ends cancelled is code 130 and prints nothing. The source is not disposed: it has no timer or wait
    // handle, so there is nothing to release (and it keeps this Fable-compatible).
    let private execTask (io: RunIo) (theme: Look) (ctx: Context) (run: Context -> Task<int>) : Task<int> =
        task {
            let cts = new CancellationTokenSource()
            let presses = ref 0
            let unsubscribe =
                io.OnInterrupt(fun () ->
                    presses.Value <- presses.Value + 1
                    if presses.Value = 1 then cts.Cancel() else io.Exit InterruptedCode)
            try
                try
                    return! run { ctx with Cancel = cts.Token }
                with
                | :? OperationCanceledException -> return InterruptedCode
                | ex -> return fromException io theme ex
            finally
                unsubscribe ()
        }

    /// Like `runWith`, returning a `Task` so a `Task` or `Async` handler is awaited instead of blocked on. While
    /// such a handler (or `Task` middleware) runs, `io.OnInterrupt` is subscribed: the first Ctrl+C cancels
    /// `Context.Cancel`, the second calls `io.Exit 130`; a handler that ends with `OperationCanceledException`
    /// gives exit code 130.
    let runTaskWith (io: RunIo) (argv: string list) (cmd: Command) : Task<int> =
        match prepare io argv cmd with
        | Error code -> Task.FromResult code
        | Ok(ctx, handler, wraps, theme) ->
            match handler with
            | None -> Task.FromResult(noHandler io theme cmd ctx)
            | Some(SyncHandler f as h) when isSyncPipeline h wraps ->
                Task.FromResult(
                    try
                        syncPipeline io theme f wraps ctx
                    with ex ->
                        fromException io theme ex
                )
            | Some h -> execTask io theme ctx (taskPipeline io theme h wraps)

    /// `runTaskWith` as an `Async`.
    let runAsyncWith (io: RunIo) (argv: string list) (cmd: Command) : Async<int> =
        async { return! runTaskWith io argv cmd |> Async.AwaitTask }

    /// Parse and run the handler of the deepest matched command, with its I/O in `io`; returns the exit code.
    /// - help, version, completion and parse errors are printed as `Command.parse` does (code 0 or 2);
    /// - a command with subcommands but no handler prints its help to stdout (code 0);
    /// - a command with neither is an error (code 2), as is an external subcommand nobody handles;
    /// - a handler's `Error` prints `error:` to stderr and returns its code; an exception prints `error:` and returns 1;
    /// - a `Task` or `Async` handler is waited for on .NET (Ctrl+C cancels it, see `runTaskWith`); under Fable that
    ///   is a definition error, use `runTaskWith` or `runAsyncWith`.
    /// Never exits the process; `Command.run` is this with the process's I/O.
    let runWith (io: RunIo) (argv: string list) (cmd: Command) : int =
        match prepare io argv cmd with
        | Error code -> code
        | Ok(ctx, handler, wraps, theme) ->
            match handler with
            | None -> noHandler io theme cmd ctx
            | Some(SyncHandler f as h) when isSyncPipeline h wraps ->
                try
                    syncPipeline io theme f wraps ctx
                with ex ->
                    fromException io theme ex
            | Some h ->
#if FABLE_COMPILER
                definitionError io theme ("'" + String.concat " " (programOf io.Env cmd :: ctx.Path) + "' has a Task or Async handler or middleware: use Command.runTaskWith or runAsyncWith")
#else
                (execTask io theme ctx (taskPipeline io theme h wraps)).GetAwaiter().GetResult()
#endif

    // The words to parse: `@file` words expanded with `read` (see `responseFiles`), unless a completion request is
    // being answered (its words are not files). `Error text` is the rendered message to print.
    let internal expandEdge (read: string -> string option) (env: string -> string option) (argv: string list) (cmd: Command) : Result<string list, string> =
        if cmd.ResponseFiles.IsNone || (Complete.respond env argv cmd).IsSome then
            Ok argv
        else
            match expandResponseFiles read argv cmd with
            | Ok a -> Ok a
            | Error e ->
                let text = ParseError.renderMessages (Help.messagesOf cmd) (coloursFor env false false cmd).ErrTheme e
                Error(if text.EndsWith "\n" then text else text + "\n")

    /// `parseWithTty` that first expands `@file` words (see `Command.responseFiles`) with `read`. A file problem is
    /// printed to `err` and exits with 2, like any parse error. `Command.parse` is this with the real files.
    let parseWithResponseFiles
        (read: string -> string option)
        (outTty: bool)
        (errTty: bool)
        (env: string -> string option)
        (out: string -> unit)
        (err: string -> unit)
        (exit: int -> Matches)
        (argv: string list)
        (cmd: Command)
        : Matches =
        match expandEdge read env argv cmd with
        | Ok a -> parseWithTty outTty errTty env out err exit a cmd
        | Error text ->
            err text
            exit 2

    /// `runWith` that first expands `@file` words with `read` (see `parseWithResponseFiles`); returns 2 for a
    /// file problem. `Command.run` is this with the real files.
    let runWithResponseFiles (read: string -> string option) (io: RunIo) (argv: string list) (cmd: Command) : int =
        match expandEdge read io.Env argv cmd with
        | Ok a -> runWith io a cmd
        | Error text ->
            io.Err text
            2

#if !FABLE_COMPILER
    // The real files for response files: `None` when a file is missing or cannot be read.
    let private readFile (path: string) : string option =
        try
            if System.IO.File.Exists path then Some(System.IO.File.ReadAllText path) else None
        with _ ->
            None

    // The process's environment and terminals; help is wrapped to the terminal when stdout is one.
    // The program name the process was started as (`argv[0]`), for `Command.multicall`.
    let private argv0 () : string =
        match System.Environment.GetCommandLineArgs() with
        | [||] -> ""
        | a -> a.[0]

    let internal edge (cmd: Command) =
        let cmd = forProgram (argv0 ()) cmd
        let env (name: string) : string option =
            match System.Environment.GetEnvironmentVariable name with
            | null -> None
            | v -> Some v
        let outTty = Flap.Console.Terminal.isOutputTty ()
        let cmd =
            match cmd.HelpWidth with
            | None when outTty -> { cmd with HelpWidth = Some(min 100 ((Flap.Console.Terminal.system ()).Width())) }
            | _ -> cmd
        env, outTty, Flap.Console.Terminal.isErrorTty (), cmd

    // The process's I/O for `run`: Ctrl+C is `Console.CancelKeyPress` (cancelled, so the process is not killed).
    let internal processIo (env: string -> string option) (outTty: bool) (errTty: bool) : RunIo =
        { Env = env
          Out = fun s -> System.Console.Out.Write s
          Err = fun s -> System.Console.Error.Write s
          OutTty = outTty
          ErrTty = errTty
          OnInterrupt =
            fun f ->
                let h = ConsoleCancelEventHandler(fun _ e ->
                    e.Cancel <- true
                    f ())
                System.Console.CancelKeyPress.AddHandler h
                fun () -> System.Console.CancelKeyPress.RemoveHandler h
          Exit = fun code -> exit code }

    /// Parse real process arguments with config files: reads the layers of `search` (a missing file is skipped),
    /// then the file named by the explicit arg (`--config FILE`, see `Arg.configFile`; it must exist), merges
    /// them (the explicit file wins) and parses with `tryParseWithConfig`'s precedence: command line > env >
    /// config > default. A file that cannot be read or parsed is an error (exit 2) that names it and the line;
    /// help and version still work. `Command.configUnknownKeys Warn` prints unknown keys to stderr. .NET only.
    let parseWithConfigFiles (search: ConfigSearch) (argv: string list) (cmd: Command) : Matches =
        let env, outTty, errTty, cmd = edge cmd
        match expandEdge readFile env argv cmd with
        | Error text ->
            System.Console.Error.Write text
            exit 2
        | Ok argv ->
        parseWithConfigLoaderTty
            outTty
            errTty
            env
            search.ExplicitArg
            (fun explicitPath -> ConfigSearch.load explicitPath search)
            (fun s -> System.Console.Out.Write s)
            (fun s -> System.Console.Error.Write s)
            (fun c -> exit c)
            argv
            cmd

    /// Parse real process arguments: prints help/version/errors and exits like clap.
    /// Not available under Fable; use `parseWith` or `tryParse` there.
    let parse (argv: string list) (cmd: Command) : Matches =
        let env (name: string) : string option =
            match System.Environment.GetEnvironmentVariable name with
            | null -> None
            | v -> Some v
        let outTty = Flap.Console.Terminal.isOutputTty ()
        let cmd = forProgram (argv0 ()) cmd
        // Help goes to stdout: wrap it to the terminal, capped so lines stay readable on wide screens.
        let cmd =
            match cmd.HelpWidth with
            | None when outTty -> { cmd with HelpWidth = Some(min 100 ((Flap.Console.Terminal.system ()).Width())) }
            | _ -> cmd
        parseWithResponseFiles
            readFile
            outTty
            (Flap.Console.Terminal.isErrorTty ())
            env
            (fun s -> System.Console.Out.Write s)
            (fun s -> System.Console.Error.Write s)
            (fun c -> exit c)
            argv
            cmd

    /// Parse the real process arguments, run the handler of the deepest matched command and return its exit code
    /// (return it from `main`; nothing here calls `exit`). Help, version and errors are printed as `parse` does.
    /// Not available under Fable; use `runWith` there.
    let run (argv: string list) (cmd: Command) : int =
        let env, outTty, errTty, cmd = edge cmd
        runWithResponseFiles readFile (processIo env outTty errTty) argv cmd

    /// Like `run`, returning a `Task` (see `runTaskWith`): Ctrl+C cancels the handler's token once, and exits with
    /// code 130 the second time. .NET only.
    let runTask (argv: string list) (cmd: Command) : Task<int> =
        let env, outTty, errTty, cmd = edge cmd
        match expandEdge readFile env argv cmd with
        | Ok argv -> runTaskWith (processIo env outTty errTty) argv cmd
        | Error text ->
            System.Console.Error.Write text
            Task.FromResult 2

    /// Like `runTask`, as an `Async`.
    let runAsync (argv: string list) (cmd: Command) : Async<int> =
        async { return! runTask argv cmd |> Async.AwaitTask }
#endif
