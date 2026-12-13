namespace Flap

open System
open System.Threading.Tasks

/// A program as a whole: the settings only the root has (`App.theme`, `App.envPrefix`, `App.responseFiles`, ...),
/// and everything that parses or runs it (`App.tryParse`, `App.run`, ...). Build the tree with `Command` and lift
/// it once with `App.ofCommand`:
///
///     Command.create "app" |> Command.arg ... |> Command.subcommand ...
///     |> App.ofCommand |> App.theme Theme.winter |> App.run argv
///
/// A subcommand is a plain `Command`: it has no field for these settings, so it cannot be given one by mistake.
/// `Command.tryParse` and `Command.run` take a plain `Command` and stand for `App.ofCommand` followed by the `App`
/// function, for programs that need none of the settings.
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module App =

    /// The options of a program that sets none of them: no environment prefix, no response files, English messages.
    let defaultOptions: AppOptions = Defaults.options

    /// The look of a program that sets none of it: the default theme, automatic colour, no help width.
    let defaultLook: Look = Defaults.look

    /// The program whose root is `cmd`, with the default options and look.
    let ofCommand (cmd: Command) : App = Defaults.app cmd

    /// The root command of the program.
    let command (app: App) : Command = app.Command

    /// Change the command tree (add an arg, a subcommand, ...): `app |> App.map (Command.arg a)`. With
    /// `envPrefix` the variable names of anything new are filled in.
    let map (f: Command -> Command) (app: App) : App =
        let c = f app.Command
        { app with
            Command =
                match app.Options.EnvPrefix with
                | Some prefix -> EnvPrefix.resolve prefix c
                | None -> c }

    /// Change the options (what the settings below set), for example `App.withOptions (fun o -> { o with ... })`.
    let withOptions (f: AppOptions -> AppOptions) (app: App) : App = { app with Options = f app.Options }

    /// Change the look for this app or a single run, as `Flap.Testing` and the terminal's width do.
    let withLook (f: Look -> Look) (app: App) : App = { app with Look = f app.Look }

    // ---- The look ----

    /// Choose when help and error output is coloured (default `ColourChoice.Auto`). `Always` wins over
    /// `NO_COLOR`.
    let colour (choice: ColourChoice) (app: App) : App = withLook (fun l -> { l with Colour = choice }) app

    /// Choose the colours of help, usage and error output: a `Flap.Console.Theme` such as `Theme.winter` or
    /// your own. Subcommands show their help in it too. The default is `Theme.defaultTheme`, the 16 standard
    /// colours. The theme is converted to what the terminal can show (see `Theme.downgrade`), and nothing is
    /// coloured when colour is off (see `colour`). With `ColourChoice.Always` the level the environment
    /// advertises is used, or 16 colours when it advertises none.
    let theme (t: Flap.Console.Theme) (app: App) : App = withLook (fun l -> { l with Theme = t }) app

    /// Let the end user choose the theme by name in the environment variable `name`, for example
    /// `MYAPP_THEME=winter` (see `Theme.names`; case-insensitive). A name that is not a theme is ignored. The
    /// variable wins over `theme`.
    let themeFromEnv (name: string) (app: App) : App = withLook (fun l -> { l with ThemeEnv = Some name }) app

    /// Let the end user choose the theme with the option whose id is `id`, for example `--theme winter`
    /// (the author defines the option, with `Arg.possibleValues Theme.names` to list the themes; see `Theme.names`,
    /// case-insensitive). It wins over `themeFromEnv` and `theme`, and it applies to help and errors too: the command
    /// line is searched for the option's names before it is parsed (up to a `--`; the last use wins, and a name that
    /// is not a theme is ignored). `Context.Theme` and `Context.Look` follow it. `App.check` reports an id that is
    /// not an option of the app.
    let themeFlag (id: string) (app: App) : App = withLook (fun l -> { l with ThemeFlag = Some id }) app

    /// Wrap help text to `width` columns. Without it, `parse` wraps to the terminal width (at most 100) when
    /// stdout is a terminal, and the other parse functions do not wrap.
    let helpWidth (width: int) (app: App) : App = withLook (fun l -> { l with HelpWidth = Some width }) app

    /// Draw help yourself. `-h`, `--help` and `help <sub>` call `renderer` with the `HelpPage` of the command
    /// asked about (see `Help.page`) and a `HelpContext` with the theme, width and messages, and print what it
    /// returns. Subcommands use it too. Errors, usage lines in errors and `--version` are not drawn by it.
    /// `Help.renderPage` is the built-in renderer, so a custom one can fall back to it.
    let helpRenderer (renderer: HelpRenderer) (app: App) : App = withLook (fun l -> { l with HelpRenderer = Some renderer }) app

    // ---- The options ----

    /// The text Flap writes itself (help headings, `error:` and `tip:`, every parse error, notes and warnings)
    /// from a `Messages` record, such as `Messages.dutch`, or your own copy of `Messages.english` with some
    /// fields replaced. Subcommands use it too. The default is `Messages.english`, which is Flap's output
    /// unchanged. Set it before `withCompletionCommand`, whose texts it words.
    let messages (m: Messages) (app: App) : App = withOptions (fun o -> { o with Messages = Some m }) app

    /// The messages of an app: the record set with `messages`, or `Messages.english`. Draw an error that
    /// `tryParse` returned with `ParseError.renderMessages (App.messagesOf app) theme error`; `parse` and `run`
    /// do that themselves.
    let messagesOf (app: App) : Messages = AppErrors.messagesOf app

    /// Give every option and flag an environment variable named from `prefix`: `App.envPrefix "MYAPP"` makes
    /// `--port` read `MYAPP_PORT`, `--dry-run` read `MYAPP_DRY_RUN`, and `remote add --url` read
    /// `MYAPP_REMOTE_ADD_URL` (the subcommand path, then the long name or id; upper case, `-` as `_`). A global
    /// arg has one variable, named from the command that declares it. An explicit `Arg.env` wins and `Arg.noEnv`
    /// opts out; positionals and `-h` / `-V` get none. Help, man pages and the spec show the names as `[env: ..]`
    /// (`Arg.hideEnv` hides them). `App.check` reports two args with the same variable, and one that would be the
    /// completion variable (`MYAPP_COMPLETE`). The names are filled in now, so the tree you get from
    /// `App.command` has them; later `App.map` calls keep doing it.
    let envPrefix (prefix: string) (app: App) : App =
        { app with
            Options = { app.Options with EnvPrefix = Some prefix }
            Command = EnvPrefix.resolve prefix app.Command }

    /// What to do with config keys that match no arg: `UnknownConfigKeys.Ignore` (the default), `Warn` (the parse
    /// works; `parseIn` and `parseWithConfigFiles` print a warning per key) or `Reject` (`tryParseIn` with a
    /// config fails and names the key and its origin).
    let configUnknownKeys (mode: UnknownConfigKeys) (app: App) : App = withOptions (fun o -> { o with ConfigUnknown = mode }) app

    /// Read `@file` words as response files (javac, MSBuild, System.CommandLine): a word that starts with `prefix`
    /// (usually `"@"`) is replaced by the lines of that file, one argument per line (empty lines are skipped; no
    /// quoting). Files may name files, up to 8 deep (`responseFilesWithDepth`); a file that includes itself, is
    /// nested too deeply or cannot be read is a `ResponseFileError`. `@@x` is the literal word `@x`, a lone `@` is a
    /// word, and nothing after a `--` is expanded (in a file, a `--` also ends expansion for the rest of the
    /// line). Expansion happens before parsing, so the words of a file may be any option or value. Off by default.
    /// The parse stays pure: `App.tryParse*` do not read files (call `App.expandResponseFiles` with your reader),
    /// while `App.parse`, `run` and `parseWithConfigFiles` read the real files. `App.check` rejects an empty
    /// prefix or one that starts with `-`.
    let responseFiles (prefix: string) (app: App) : App =
        withOptions (fun o -> { o with ResponseFiles = Some { Prefix = prefix; MaxDepth = 8 } }) app

    /// `responseFiles` with another nesting limit (1 = files may not name files).
    let responseFilesWithDepth (prefix: string) (maxDepth: int) (app: App) : App =
        withOptions (fun o -> { o with ResponseFiles = Some { Prefix = prefix; MaxDepth = maxDepth } }) app

    /// Busybox style (clap's `multicall`): the program name picks the subcommand. A binary called `ls` (a symlink or
    /// copy of `app`) runs `app ls` and shows `Usage: ls`. `App.forProgram argv0 app` returns the app to parse: the
    /// matching subcommand (by name or alias, directory and `.exe` ignored) promoted to the root, with the root's
    /// globals, options, look and version, or `app` itself when the program name is the root's or matches
    /// nothing. It is pure; `App.parse`, `run`, `runTask` and `parseWithConfigFiles` call it with the real
    /// `argv[0]` (.NET). Help, completion scripts, man pages and the JSON spec of an applet are those functions
    /// applied to `App.forProgram "ls" app`. Off by default; `App.check` rejects it on a program without
    /// subcommands.
    let multicall (app: App) : App = withOptions (fun o -> { o with Multicall = true }) app

    /// Add a `completion <shell>` subcommand that prints the completion script for the chosen shell
    /// (`Completions.generate`), or how to install it with `--instructions`. Shell names are possible values
    /// with descriptions; the script uses the command's name. The text comes back from `tryParse` as
    /// `Error(DisplayOutput text)` (exit code 0) and `parse` prints it, like help and version. The tree is
    /// complete when you call this on an `App`, and the texts are worded with the app's messages (set
    /// `App.messages` before it). A second call replaces the first.
    let withCompletionCommandWith (f: CompletionOptions -> CompletionOptions) (app: App) : App =
        let c = app.Command
        let defaults =
            { Name = "completion"
              Hidden = false
              Shells = [ Bash; Zsh; Fish; PowerShell; Nushell; Elvish ]
              About = None }
        let o = f defaults
        let m = Defaults.messagesOf app.Options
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
            { Defaults.command o.Name with
                About = Some(o.About |> Option.defaultValue m.CompletionAbout)
                AfterHelp = Some installing
                HiddenCommand = o.Hidden
                Args = [ shellArg; instructions ] }
        let others = c.Subcommands |> List.filter (fun s -> match app.Options.Completion with Some old -> s.Name <> old.Name | None -> true)
        map (fun _ -> { c with Subcommands = others @ [ sub ] }) (withOptions (fun opts -> { opts with Completion = Some o }) app)

    /// `withCompletionCommandWith` with the defaults: named `completion`, visible, all shells.
    let withCompletionCommand (app: App) : App = withCompletionCommandWith id app

    /// Make this program a plugin of a host, so `app foo` can run it as `app-foo` (see `docs/explanation/plugins.md`).
    /// Pure, and Fable compatible. It does three things:
    ///
    /// - adds the hidden root flag `--flap-describe`: it skips the required args and `tryParse` returns
    ///   `Error(DisplayOutput json)` (`parse` prints it, exit code 0), where the JSON is
    ///   `{ "flapPlugin": 1, "host", "name", "version", "contractFlag": true, "command": <what Docs.spec prints> }`;
    /// - when the host started it (`FLAP_PLUGIN_HOST` is the declared host **and** `FLAP_PLUGIN_NAME` is this
    ///   command's name; see `PluginHost.isFor`; or the host gave the same contract as `--flap-contract` words,
    ///   which are read before parsing, see `PluginHost.peel`), usage, help and errors say `app foo` instead of
    ///   `foo`;
    /// - then takes the host's theme from `FLAP_PLUGIN_THEME` (the `themeFromEnv` variable still wins over it,
    ///   and `PluginOptions.ownTheme` keeps the plugin's own theme). Colour follows `NO_COLOR` and
    ///   `CLICOLOR_FORCE`, as always.
    ///
    /// Without those variables the program works as a normal one. The description is made when the flag is
    /// given, so args and subcommands added later are in it. A second call replaces the first.
    let pluginWith (f: PluginOptions -> PluginOptions) (app: App) : App =
        let o = f { ForHost = ""; MinHostApi = None; OwnTheme = false; AnyHost = false }
        let describe =
            Arg.create PluginHost.describeFlag
            |> Arg.long PluginHost.describeFlag
            |> Arg.flag
            |> Arg.hidden
            |> Arg.noEnv
            |> Arg.noConfig
        let c = app.Command
        { app with
            Options = { app.Options with Plugin = Some o }
            // A second call replaces the flag it added; an arg of the app's own with that name stays, for `check`.
            Command =
                { c with Args = (c.Args |> List.filter (fun a -> not (a.Id = PluginHost.describeFlag && a.Hidden && a.Index.IsNone && a.Short.IsNone))) @ [ describe ] } }

    /// `pluginWith` for a plugin of `host`: `App.plugin "app"`.
    let plugin (host: string) (app: App) : App = pluginWith (PluginOptions.forHost host) app

    /// `pluginWith` for a plugin of any Flap host (`PluginOptions.anyHost`): it names no host, and works as a
    /// plugin of whichever host starts it, taking the contract from the `--flap-contract key=value` words that host
    /// puts before its arguments (read before parsing, so they are not in help, docs or completions). Inherited
    /// `FLAP_PLUGIN_*` variables are ignored. The describe output says `"host": "*"`.
    let pluginAnyHost (app: App) : App = pluginWith PluginOptions.anyHost app

    // ---- Errors raised by the app ----

    /// An error raised by the app in the parser's style: `error: <msg>`, then the usage line of the root command,
    /// worded with the app's messages. The usage line is drawn when the error is rendered, in the theme of the
    /// stream. Add a tip with `ParseError.withTip`; `ParseError.exitCode` is 2.
    let error (app: App) (msg: string) : ParseError = AppErrors.error app msg

    /// Like `error`, for a plugin: with the environment (`FLAP_PLUGIN_HOST` and `FLAP_PLUGIN_NAME`, see
    /// `App.plugin`) the usage line says `app foo`, as the parser's own errors do. Without a plugin it is `error`.
    let errorWith (env: string -> string option) (app: App) (msg: string) : ParseError = AppErrors.errorWith env app msg

    /// Like `errorWith`, for a subcommand: `path` is the subcommand names from the root (`["remote"; "add"]`). The
    /// usage shows the full path and the inherited global args. An unknown name is a `DefinitionError`.
    let errorAtWith (env: string -> string option) (path: string list) (app: App) (msg: string) : ParseError =
        AppErrors.errorAtWith env path app msg

    /// Like `errorAtWith`, ignoring the environment: `error` for a subcommand.
    let errorAt (path: string list) (app: App) (msg: string) : ParseError = errorAtWith (fun _ -> None) path app msg

    let internal programOf (env: string -> string option) (app: App) : string = AppErrors.programOf env app

    let internal pluginHostOf (env: string -> string option) (app: App) : PluginHost option = AppErrors.pluginHostOf env app

    let internal pluginDisplayVars (env: string -> string option) (app: App) : (string * string) list = AppErrors.pluginDisplayVars env app

    /// Validate a program: the command tree (see `Command.check`) and the settings, such as a response file
    /// prefix, `multicall` without subcommands, or two args that read the same environment variable. Returns a
    /// list of problems (empty when OK).
    let check (app: App) : string list = CommandCheck.ofApp app

    /// Throw if the definition is invalid (use in tests / at startup, like clap's debug_assert).
    let debugAssert (app: App) : App =
        match check app with
        | [] -> app
        | errs -> failwith (String.concat "; " errs)

    /// Draw an error as the terminal and environment call for: help (and other exit-0 output) in the stdout theme,
    /// errors in the stderr theme, with the command's messages and help renderer. Parsing never does this, so the
    /// colour and theme are decided here, after it.
    let renderErrorWith (env: string -> string option) (outTty: bool) (errTty: bool) (app: App) (e: ParseError) : string =
        AppErrors.renderErrorWith env outTty errTty app e

    // ---- Parsing ----

    /// Expand the `@file` words of `argv` (see `App.responseFiles`), reading each file with `read` (`None`: it
    /// cannot be read). Pure: the file system is only touched by the `read` you pass. A command without
    /// `responseFiles` gets `argv` back unchanged. The first problem is a `ResponseFileError`.
    let expandResponseFiles (read: string -> string option) (argv: string list) (app: App) : Result<string list, ParseError> =
        AppParse.expandResponseFiles read argv app

    /// Parse without side effects: no console, no process, no terminal. Everything outside `argv` comes from
    /// `input` (see `ParseInput`): the environment for `Arg.env`, config values (command line > env > config >
    /// default; `Matches.valueSource` says `Config origin` for a value that came from config), a reader for
    /// `@file` words, and config files that could not be read (an error, never over help or version). With
    /// `App.configUnknownKeys Reject`, a config key that matches no arg is an error.
    ///
    /// The result is data, so it holds no colour, theme or width: draw an error with `ParseError.render*` or
    /// `App.renderErrorWith`.
    let tryParseIn (input: ParseInput) (argv: string list) (app: App) : Result<Matches, ParseError> =
        AppParse.tryParseIn input argv app

    /// `tryParseIn` with an environment lookup for `Arg.env` and nothing else.
    let tryParseWith (env: string -> string option) (argv: string list) (app: App) : Result<Matches, ParseError> =
        tryParseIn (ParseInput.defaults |> ParseInput.withEnv env) argv app

    /// `tryParseIn` ignoring environment variables.
    let tryParse (argv: string list) (app: App) : Result<Matches, ParseError> =
        tryParseIn ParseInput.defaults argv app

    /// Like `tryParseIn`, but reports every problem it can find instead of the first: each unknown or invalid
    /// word, and every failed check (missing required args, conflicts, a missing subcommand, ...) of the command
    /// and the subcommands it reached, in the order found. A word that fails is skipped (with the value of an
    /// option whose value was invalid), so one mistake does not cascade into others. Help, version and
    /// completion requests still stop at once and come back as the only error. Validators added with
    /// `Command.validate` run only when nothing else failed. `tryParseIn` and `Command.parse` are unchanged and
    /// report the first error only, like clap; the first error of this list is the one they report, except where
    /// a later help or version request wins.
    let tryParseAllIn (input: ParseInput) (argv: string list) (app: App) : Result<Matches, ParseError list> =
        AppParse.tryParseAllIn input argv app

    /// `tryParseAllIn` ignoring environment variables.
    let tryParseAll (argv: string list) (app: App) : Result<Matches, ParseError list> =
        tryParseAllIn ParseInput.defaults argv app

    /// The app to parse when the program is called `argv0` (see `App.multicall`): the subcommand named by the
    /// program (a name or alias, hidden ones too) becomes the root, as a program of its own, with the root's
    /// globals, version (when it has none), options (messages, response files, config handling), look (theme,
    /// colour, help width and renderer) and environment variable names (`MYAPP_LS_ALL` for `ls --all`). Matches,
    /// help, usage, completions and docs then name it (`ls`), and a handler on it runs. `app` itself when
    /// `multicall` is off or the program name is not a subcommand. Pure.
    let forProgram (argv0: string) (app: App) : App = AppParse.forProgram argv0 app

    /// Best-effort parse that keeps what it could read. Returns the `Matches` built from every word that parsed,
    /// plus the errors `tryParseAllIn` would report (in the order found; none: a normal success, and the matches
    /// are then those of `tryParse`). A word that fails is left out, with the value of an option whose value was
    /// invalid. Help, version and completion requests, and a definition error, are not partial results: they
    /// come back as the only error with empty matches. `Command.validate` validators run only when nothing else
    /// failed, as in `tryParseAll`.
    let tryParsePartialIn (input: ParseInput) (argv: string list) (app: App) : Matches * ParseError list =
        AppParse.tryParsePartialIn input argv app

    /// `tryParsePartialIn` ignoring environment variables.
    let tryParsePartial (argv: string list) (app: App) : Matches * ParseError list =
        tryParsePartialIn ParseInput.defaults argv app

    /// The edge of parsing: answers completion requests, then parses with `tryParseIn` and prints what is not
    /// a successful parse. `Ok matches` after printing any deprecation warnings to `io.Err` (and, with
    /// `UnknownConfigKeys.Warn`, a warning per unknown config key). `Error code`: something was printed (help,
    /// version, output, an error or completion candidates) and the program should end with `code` (0 or 2);
    /// nothing here exits the process. Help and other exit-0 text goes to `io.Out`, errors to `io.Err`, each drawn
    /// in the theme of its stream (see `renderErrorWith`). The environment is `io.Env` (`input.Env` is ignored here).
    let parseIn (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : Result<Matches, int> =
        AppParse.parseIn io input argv app

    /// The path of the config file the end user named: the value of the arg `explicitArg` (`--config FILE`, see
    /// `Arg.configFile`; its id is `ConfigSearch.ExplicitArg`), found with a lenient parse of the command line and
    /// the environment, so `--config FILE` and `MYAPP_CONFIG` both work. Pure.
    let explicitConfigPath (env: string -> string option) (explicitArg: string option) (argv: string list) (app: App) : string option =
        AppParse.explicitConfigPath env explicitArg argv app

    // ---- Handlers and dispatch: an optional layer on top of parsing ----

    /// Parse like `tryParseIn` and pick the handler of the deepest matched command, without running
    /// anything. Pure: test dispatch by looking at `Context.Path`, `Context.External` and the values.
    let tryRunIn (input: ParseInput) (argv: string list) (app: App) : Result<Invocation, ParseError> =
        tryParseIn input argv app |> Result.map (Dispatch.resolve app.Command)

    /// `tryRunIn` ignoring the environment.
    let tryRun (argv: string list) (app: App) : Result<Invocation, ParseError> =
        tryRunIn ParseInput.defaults argv app

    /// Like `runIn`, returning a `Task` so a `Task` or `Async` handler is awaited instead of blocked on. While
    /// such a handler (or `Task` middleware) runs, `io.OnInterrupt` is subscribed: the first Ctrl+C cancels
    /// `Context.Cancel`, the second calls `io.Exit 130`; a handler that ends with `OperationCanceledException`
    /// gives exit code 130.
    let runTaskIn (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : Task<int> =
        Dispatch.runTaskIn io input argv app

    /// `runTaskIn` as an `Async`.
    let runAsyncIn (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : Async<int> =
        async { return! runTaskIn io input argv app |> Async.AwaitTask }

    /// `runTaskIn` with no config, response files or config problems (`ParseInput.defaults`).
    let runTaskWith (io: RunIo) (argv: string list) (app: App) : Task<int> = runTaskIn io ParseInput.defaults argv app

    /// `runAsyncIn` with `ParseInput.defaults`.
    let runAsyncWith (io: RunIo) (argv: string list) (app: App) : Async<int> = runAsyncIn io ParseInput.defaults argv app

    /// Parse and run the handler of the deepest matched command, with its I/O in `io`; returns the exit code.
    /// - help, version, completion and parse errors are printed as `Command.parse` does (code 0 or 2);
    /// - a command with subcommands but no handler prints its help to stdout (code 0);
    /// - a command with neither is an error (code 2), as is an external subcommand nobody handles;
    /// - a handler's `Error` prints `error:` to stderr and returns its code; an exception prints `error:` and returns 1;
    /// - a `Task` or `Async` handler is waited for on .NET (Ctrl+C cancels it, see `runTaskWith`); under Fable that
    ///   is a definition error, use `runTaskWith` or `runAsyncWith`.
    /// The input (`ParseInput`) adds config values, a reader for `@file` words and config problems; the environment is
    /// `io.Env`. Never exits the process; `Command.run` is this with the process's I/O.
    let runIn (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : int = Dispatch.runIn io input argv app

    /// `runIn` with no config, response files or config problems (`ParseInput.defaults`).
    let runWith (io: RunIo) (argv: string list) (app: App) : int = runIn io ParseInput.defaults argv app

    // The words to parse for a program that runs plugins: `@file` words expanded with `read` before the host
    // decides which plugin to run.
    let internal expandEdge (read: string -> string option) (io: RunIo) (argv: string list) (app: App) : Result<string list, string> =
        Edge.expandEdge read io argv app

#if !FABLE_COMPILER
    // The process's environment and terminals, and its I/O: see `Edge`.
    let internal edge (app: App) = Edge.edge app

    let internal processIo (env: string -> string option) (outTty: bool) (errTty: bool) : RunIo = Edge.processIo env outTty errTty

    /// Parse real process arguments with config files: reads the layers of `search` (a missing file is skipped),
    /// then the file named by the explicit arg (`--config FILE`, see `Arg.configFile`; it must exist), merges
    /// them (the explicit file wins) and parses with `tryParseIn`'s precedence: command line > env > config >
    /// default. A file that cannot be read or parsed is an error (exit 2) that names it and the line;
    /// help and version still work. `App.configUnknownKeys Warn` prints unknown keys to stderr. .NET only.
    /// To do the same with your own files, build a `ParseInput` (`withConfig`, `withConfigProblems`) and call `parseIn`.
    let parseWithConfigFiles (search: ConfigSearch) (argv: string list) (app: App) : Matches =
        Edge.parseWithConfigFiles search argv app

    /// Parse real process arguments: prints help/version/errors and exits like clap. `@file` words are expanded
    /// when the command uses `App.responseFiles`. Not available under Fable; use `parseIn` or `tryParse` there.
    let parse (argv: string list) (app: App) : Matches = Edge.parse argv app

    /// Parse the real process arguments, run the handler of the deepest matched command and return its exit code
    /// (return it from `main`; nothing here calls `exit`). Help, version and errors are printed as `parse` does.
    /// Not available under Fable; use `runWith` there.
    let run (argv: string list) (app: App) : int = Edge.run argv app

    /// Like `run`, returning a `Task` (see `runTaskIn`): Ctrl+C cancels the handler's token once, and exits with
    /// code 130 the second time. .NET only.
    let runTask (argv: string list) (app: App) : Task<int> = Edge.runTask argv app

    /// Like `runTask`, as an `Async`.
    let runAsync (argv: string list) (app: App) : Async<int> =
        async { return! runTask argv app |> Async.AwaitTask }
#endif
