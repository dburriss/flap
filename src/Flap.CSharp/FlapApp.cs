#pragma warning disable CS8619

namespace Flap.CSharp;

/// <summary>C# twins of the F# <c>App</c> module: the same functions, named in PascalCase, as extension methods where the F# function takes the app last.</summary>
public static partial class FlapApp
{
    /// <summary>
    /// The look of a program that sets none of it: the default theme, automatic colour, no help width.
    /// </summary>
    public static global::Flap.Look DefaultLook => global::Flap.AppModule.defaultLook;

    /// <summary>
    /// The options of a program that sets none of them: no environment prefix, no response files, English messages.
    /// </summary>
    public static global::Flap.AppOptions DefaultOptions => global::Flap.AppModule.defaultOptions;

    /// <summary>
    /// Validate a program: the command tree (see `Command.check`) and the settings, such as a response file
    /// prefix, `multicall` without subcommands, or two args that read the same environment variable. Returns a
    /// list of problems (empty when OK).
    /// </summary>
    public static global::System.Collections.Generic.IReadOnlyList<string> Check(this global::Flap.App app)
    {
        var result = global::Flap.AppModule.check(app);
        return global::Flap.CSharp.Fs.ListTo<string, string>(result, v1 => v1);
    }

    /// <summary>
    /// Choose when help and error output is coloured (default `ColourChoice.Auto`). `Always` wins over
    /// `NO_COLOR`.
    /// </summary>
    public static global::Flap.App Colour(this global::Flap.App app, global::Flap.ColourChoice choice) =>
        global::Flap.AppModule.colour(choice, app);

    /// <summary>
    /// The root command of the program.
    /// </summary>
    public static global::Flap.Command Command(this global::Flap.App app) =>
        global::Flap.AppModule.command(app);

    /// <summary>
    /// What to do with config keys that match no arg: `UnknownConfigKeys.Ignore` (the default), `Warn` (the parse
    /// works; `parseIn` and `parseWithConfigFiles` print a warning per key) or `Reject` (`tryParseIn` with a
    /// config fails and names the key and its origin).
    /// </summary>
    public static global::Flap.App ConfigUnknownKeys(this global::Flap.App app, global::Flap.UnknownConfigKeys mode) =>
        global::Flap.AppModule.configUnknownKeys(mode, app);

    /// <summary>
    /// Throw if the definition is invalid (use in tests / at startup, like clap&apos;s debug_assert).
    /// </summary>
    public static global::Flap.App DebugAssert(this global::Flap.App app) =>
        global::Flap.AppModule.debugAssert(app);

    /// <summary>
    /// Give every option and flag an environment variable named from `prefix`: `App.envPrefix &quot;MYAPP&quot;` makes
    /// `--port` read `MYAPP_PORT`, `--dry-run` read `MYAPP_DRY_RUN`, and `remote add --url` read
    /// `MYAPP_REMOTE_ADD_URL` (the subcommand path, then the long name or id; upper case, `-` as `_`). A global
    /// arg has one variable, named from the command that declares it. An explicit `Arg.env` wins and `Arg.noEnv`
    /// opts out; positionals and `-h` / `-V` get none. Help, man pages and the spec show the names as `[env: ..]`
    /// (`Arg.hideEnv` hides them). `App.check` reports two args with the same variable, and one that would be the
    /// completion variable (`MYAPP_COMPLETE`). The names are filled in now, so the tree you get from
    /// `App.command` has them; later `App.map` calls keep doing it.
    /// </summary>
    public static global::Flap.App EnvPrefix(this global::Flap.App app, string prefix) =>
        global::Flap.AppModule.envPrefix(prefix, app);

    /// <summary>
    /// An error raised by the app in the parser&apos;s style: `error: &lt;msg&gt;`, then the usage line of the root command,
    /// worded with the app&apos;s messages. The usage line is drawn when the error is rendered, in the theme of the
    /// stream. Add a tip with `ParseError.withTip`; `ParseError.exitCode` is 2.
    /// </summary>
    public static global::Flap.ParseError Error(global::Flap.App app, string msg) =>
        global::Flap.AppModule.error(app, msg);

    /// <summary>
    /// Like `errorAtWith`, ignoring the environment: `error` for a subcommand.
    /// </summary>
    public static global::Flap.ParseError ErrorAt(global::System.Collections.Generic.IEnumerable<string> path, global::Flap.App app, string msg) =>
        global::Flap.AppModule.errorAt(global::Flap.CSharp.Fs.ListFrom<string, string>(path, v1 => v1), app, msg);

    /// <summary>
    /// Like `errorWith`, for a subcommand: `path` is the subcommand names from the root (`[&quot;remote&quot;; &quot;add&quot;]`). The
    /// usage shows the full path and the inherited global args. An unknown name is a `DefinitionError`.
    /// </summary>
    public static global::Flap.ParseError ErrorAtWith(global::System.Func<string, string?> env, global::System.Collections.Generic.IEnumerable<string> path, global::Flap.App app, string msg) =>
        global::Flap.AppModule.errorAtWith(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpOption<string>>((v1) => global::Flap.CSharp.Fs.OptionFromRef<string, string>(env(v1), v2 => v2)), global::Flap.CSharp.Fs.ListFrom<string, string>(path, v3 => v3), app, msg);

    /// <summary>
    /// Like `error`, for a plugin: with the environment (`FLAP_PLUGIN_HOST` and `FLAP_PLUGIN_NAME`, see
    /// `App.plugin`) the usage line says `app foo`, as the parser&apos;s own errors do. Without a plugin it is `error`.
    /// </summary>
    public static global::Flap.ParseError ErrorWith(global::System.Func<string, string?> env, global::Flap.App app, string msg) =>
        global::Flap.AppModule.errorWith(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpOption<string>>((v1) => global::Flap.CSharp.Fs.OptionFromRef<string, string>(env(v1), v2 => v2)), app, msg);

    /// <summary>
    /// Expand the `@file` words of `argv` (see `App.responseFiles`), reading each file with `read` (`None`: it
    /// cannot be read). Pure: the file system is only touched by the `read` you pass. A command without
    /// `responseFiles` gets `argv` back unchanged. The first problem is a `ResponseFileError`.
    /// </summary>
    public static global::Flap.CSharp.Result<global::System.Collections.Generic.IReadOnlyList<string>, global::Flap.ParseError> ExpandResponseFiles(this global::Flap.App app, global::System.Func<string, string?> read, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.AppModule.expandResponseFiles(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpOption<string>>((v1) => global::Flap.CSharp.Fs.OptionFromRef<string, string>(read(v1), v2 => v2)), global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v3 => v3), app);
        return global::Flap.CSharp.Fs.ResultTo<global::Microsoft.FSharp.Collections.FSharpList<string>, global::Flap.ParseError, global::System.Collections.Generic.IReadOnlyList<string>, global::Flap.ParseError>(result, v4 => global::Flap.CSharp.Fs.ListTo<string, string>(v4, v5 => v5), v6 => v6);
    }

    /// <summary>
    /// The path of the config file the end user named: the value of the arg `explicitArg` (`--config FILE`, see
    /// `Arg.configFile`; its id is `ConfigSearch.ExplicitArg`), found with a lenient parse of the command line and
    /// the environment, so `--config FILE` and `MYAPP_CONFIG` both work. Pure.
    /// </summary>
    public static string? ExplicitConfigPath(this global::Flap.App app, global::System.Func<string, string?> env, string? explicitArg, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.AppModule.explicitConfigPath(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpOption<string>>((v1) => global::Flap.CSharp.Fs.OptionFromRef<string, string>(env(v1), v2 => v2)), global::Flap.CSharp.Fs.OptionFromRef<string, string>(explicitArg, v3 => v3), global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v4 => v4), app);
        return global::Flap.CSharp.Fs.OptionToRef<string, string>(result, v5 => v5);
    }

    /// <summary>
    /// The app to parse when the program is called `argv0` (see `App.multicall`): the subcommand named by the
    /// program (a name or alias, hidden ones too) becomes the root, as a program of its own, with the root&apos;s
    /// globals, version (when it has none), options (messages, response files, config handling), look (theme,
    /// colour, help width and renderer) and environment variable names (`MYAPP_LS_ALL` for `ls --all`). Matches,
    /// help, usage, completions and docs then name it (`ls`), and a handler on it runs. `app` itself when
    /// `multicall` is off or the program name is not a subcommand. Pure.
    /// </summary>
    public static global::Flap.App ForProgram(this global::Flap.App app, string argv0) =>
        global::Flap.AppModule.forProgram(argv0, app);

    /// <summary>
    /// Draw help yourself. `-h`, `--help` and `help &lt;sub&gt;` call `renderer` with the `HelpPage` of the command
    /// asked about (see `Help.page`) and a `HelpContext` with the theme, width and messages, and print what it
    /// returns. Subcommands use it too. Errors, usage lines in errors and `--version` are not drawn by it.
    /// `Help.renderPage` is the built-in renderer, so a custom one can fall back to it.
    /// </summary>
    public static global::Flap.App HelpRenderer(this global::Flap.App app, global::System.Func<global::Flap.HelpContext, global::Flap.HelpPage, string> renderer) =>
        global::Flap.AppModule.helpRenderer(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.HelpContext, global::Flap.HelpPage, string>((v1, v2) => renderer(v1, v2)), app);

    /// <summary>
    /// Wrap help text to `width` columns. Without it, `parse` wraps to the terminal width (at most 100) when
    /// stdout is a terminal, and the other parse functions do not wrap.
    /// </summary>
    public static global::Flap.App HelpWidth(this global::Flap.App app, int width) =>
        global::Flap.AppModule.helpWidth(width, app);

    /// <summary>
    /// Change the command tree (add an arg, a subcommand, ...): `app |&gt; App.map (Command.arg a)`. With
    /// `envPrefix` the variable names of anything new are filled in.
    /// </summary>
    public static global::Flap.App Map(this global::Flap.App app, global::System.Func<global::Flap.Command, global::Flap.Command> f) =>
        global::Flap.AppModule.map(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.Command, global::Flap.Command>((v1) => f(v1)), app);

    /// <summary>
    /// The text Flap writes itself (help headings, `error:` and `tip:`, every parse error, notes and warnings)
    /// from a `Messages` record, such as `Messages.dutch`, or your own copy of `Messages.english` with some
    /// fields replaced. Subcommands use it too. The default is `Messages.english`, which is Flap&apos;s output
    /// unchanged. Set it before `withCompletionCommand`, whose texts it words.
    /// </summary>
    public static global::Flap.App Messages(this global::Flap.App app, global::Flap.Messages m) =>
        global::Flap.AppModule.messages(m, app);

    /// <summary>
    /// The messages of an app: the record set with `messages`, or `Messages.english`. Draw an error that
    /// `tryParse` returned with `ParseError.renderMessages (App.messagesOf app) theme error`; `parse` and `run`
    /// do that themselves.
    /// </summary>
    public static global::Flap.Messages MessagesOf(this global::Flap.App app) =>
        global::Flap.AppModule.messagesOf(app);

    /// <summary>
    /// Busybox style (clap&apos;s `multicall`): the program name picks the subcommand. A binary called `ls` (a symlink or
    /// copy of `app`) runs `app ls` and shows `Usage: ls`. `App.forProgram argv0 app` returns the app to parse: the
    /// matching subcommand (by name or alias, directory and `.exe` ignored) promoted to the root, with the root&apos;s
    /// globals, options, look and version, or `app` itself when the program name is the root&apos;s or matches
    /// nothing. It is pure; `App.parse`, `run`, `runTask` and `parseWithConfigFiles` call it with the real
    /// `argv[0]` (.NET). Help, completion scripts, man pages and the JSON spec of an applet are those functions
    /// applied to `App.forProgram &quot;ls&quot; app`. Off by default; `App.check` rejects it on a program without
    /// subcommands.
    /// </summary>
    public static global::Flap.App Multicall(this global::Flap.App app) =>
        global::Flap.AppModule.multicall(app);

    /// <summary>
    /// The program whose root is `cmd`, with the default options and look.
    /// </summary>
    public static global::Flap.App OfCommand(global::Flap.Command cmd) =>
        global::Flap.AppModule.ofCommand(cmd);

    /// <summary>
    /// Parse real process arguments: prints help/version/errors and exits like clap. `@file` words are expanded
    /// when the command uses `App.responseFiles`. Not available under Fable; use `parseIn` or `tryParse` there.
    /// </summary>
    public static global::Flap.Matches Parse(this global::Flap.App app, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.AppModule.parse(global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);

    /// <summary>
    /// The edge of parsing: answers completion requests, then parses with `tryParseIn` and prints what is not
    /// a successful parse. `Ok matches` after printing any deprecation warnings to `io.Err` (and, with
    /// `UnknownConfigKeys.Warn`, a warning per unknown config key). `Error code`: something was printed (help,
    /// version, output, an error or completion candidates) and the program should end with `code` (0 or 2);
    /// nothing here exits the process. Help and other exit-0 text goes to `io.Out`, errors to `io.Err`, each drawn
    /// in the theme of its stream (see `renderErrorWith`). The environment is `io.Env` (`input.Env` is ignored here).
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Matches, int> ParseIn(this global::Flap.App app, global::Flap.RunIo io, global::Flap.ParseInput input, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.AppModule.parseIn(io, input, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Matches, int, global::Flap.Matches, int>(result, v2 => v2, v3 => v3);
    }

    /// <summary>
    /// Parse real process arguments with config files: reads the layers of `search` (a missing file is skipped),
    /// then the file named by the explicit arg (`--config FILE`, see `Arg.configFile`; it must exist), merges
    /// them (the explicit file wins) and parses with `tryParseIn`&apos;s precedence: command line &gt; env &gt; config &gt;
    /// default. A file that cannot be read or parsed is an error (exit 2) that names it and the line;
    /// help and version still work. `App.configUnknownKeys Warn` prints unknown keys to stderr. .NET only.
    /// To do the same with your own files, build a `ParseInput` (`withConfig`, `withConfigProblems`) and call `parseIn`.
    /// </summary>
    public static global::Flap.Matches ParseWithConfigFiles(this global::Flap.App app, global::Flap.ConfigSearch search, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.AppModule.parseWithConfigFiles(search, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);

    /// <summary>
    /// `pluginWith` for a plugin of `host`: `App.plugin &quot;app&quot;`.
    /// </summary>
    public static global::Flap.App Plugin(this global::Flap.App app, string host) =>
        global::Flap.AppModule.plugin(host, app);

    /// <summary>
    /// `pluginWith` for a plugin of any Flap host (`PluginOptions.anyHost`): it names no host, and works as a
    /// plugin of whichever host starts it, taking the contract from the `--flap-contract key=value` words that host
    /// puts before its arguments (read before parsing, so they are not in help, docs or completions). Inherited
    /// `FLAP_PLUGIN_*` variables are ignored. The describe output says `&quot;host&quot;: &quot;*&quot;`.
    /// </summary>
    public static global::Flap.App PluginAnyHost(this global::Flap.App app) =>
        global::Flap.AppModule.pluginAnyHost(app);

    /// <summary>
    /// Make this program a plugin of a host, so `app foo` can run it as `app-foo` (see `docs/explanation/plugins.md`).
    /// Pure, and Fable compatible. It does three things:
    /// - adds the hidden root flag `--flap-describe`: it skips the required args and `tryParse` returns
    /// `Error(DisplayOutput json)` (`parse` prints it, exit code 0), where the JSON is
    /// `{ &quot;flapPlugin&quot;: 1, &quot;host&quot;, &quot;name&quot;, &quot;version&quot;, &quot;contractFlag&quot;: true, &quot;command&quot;: &lt;what Docs.spec prints&gt; }`;
    /// - when the host started it (`FLAP_PLUGIN_HOST` is the declared host **and** `FLAP_PLUGIN_NAME` is this
    /// command&apos;s name; see `PluginHost.isFor`; or the host gave the same contract as `--flap-contract` words,
    /// which are read before parsing, see `PluginHost.peel`), usage, help and errors say `app foo` instead of
    /// `foo`;
    /// - then takes the host&apos;s theme from `FLAP_PLUGIN_THEME` (the `themeFromEnv` variable still wins over it,
    /// and `PluginOptions.ownTheme` keeps the plugin&apos;s own theme). Colour follows `NO_COLOR` and
    /// `CLICOLOR_FORCE`, as always.
    /// Without those variables the program works as a normal one. The description is made when the flag is
    /// given, so args and subcommands added later are in it. A second call replaces the first.
    /// </summary>
    public static global::Flap.App PluginWith(this global::Flap.App app, global::System.Func<global::Flap.PluginOptions, global::Flap.PluginOptions> f) =>
        global::Flap.AppModule.pluginWith(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.PluginOptions, global::Flap.PluginOptions>((v1) => f(v1)), app);

    /// <summary>
    /// Draw an error as the terminal and environment call for: help (and other exit-0 output) in the stdout theme,
    /// errors in the stderr theme, with the command&apos;s messages and help renderer. Parsing never does this, so the
    /// colour and theme are decided here, after it.
    /// </summary>
    public static string RenderErrorWith(global::System.Func<string, string?> env, bool outTty, bool errTty, global::Flap.App app, global::Flap.ParseError e) =>
        global::Flap.AppModule.renderErrorWith(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpOption<string>>((v1) => global::Flap.CSharp.Fs.OptionFromRef<string, string>(env(v1), v2 => v2)), outTty, errTty, app, e);

    /// <summary>
    /// Read `@file` words as response files (javac, MSBuild, System.CommandLine): a word that starts with `prefix`
    /// (usually `&quot;@&quot;`) is replaced by the lines of that file, one argument per line (empty lines are skipped; no
    /// quoting). Files may name files, up to 8 deep (`responseFilesWithDepth`); a file that includes itself, is
    /// nested too deeply or cannot be read is a `ResponseFileError`. `@@x` is the literal word `@x`, a lone `@` is a
    /// word, and nothing after a `--` is expanded (in a file, a `--` also ends expansion for the rest of the
    /// line). Expansion happens before parsing, so the words of a file may be any option or value. Off by default.
    /// The parse stays pure: `App.tryParse*` do not read files (call `App.expandResponseFiles` with your reader),
    /// while `App.parse`, `run` and `parseWithConfigFiles` read the real files. `App.check` rejects an empty
    /// prefix or one that starts with `-`.
    /// </summary>
    public static global::Flap.App ResponseFiles(this global::Flap.App app, string prefix) =>
        global::Flap.AppModule.responseFiles(prefix, app);

    /// <summary>
    /// `responseFiles` with another nesting limit (1 = files may not name files).
    /// </summary>
    public static global::Flap.App ResponseFilesWithDepth(this global::Flap.App app, string prefix, int maxDepth) =>
        global::Flap.AppModule.responseFilesWithDepth(prefix, maxDepth, app);

    /// <summary>
    /// Parse the real process arguments, run the handler of the deepest matched command and return its exit code
    /// (return it from `main`; nothing here calls `exit`). Help, version and errors are printed as `parse` does.
    /// Not available under Fable; use `runWith` there.
    /// </summary>
    public static int Run(this global::Flap.App app, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.AppModule.run(global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);

    /// <summary>
    /// Parse and run the handler of the deepest matched command, with its I/O in `io`; returns the exit code.
    /// - help, version, completion and parse errors are printed as `Command.parse` does (code 0 or 2);
    /// - a command with subcommands but no handler prints its help to stdout (code 0);
    /// - a command with neither is an error (code 2), as is an external subcommand nobody handles;
    /// - a handler&apos;s `Error` prints `error:` to stderr and returns its code; an exception prints `error:` and returns 1;
    /// - a `Task` or `Async` handler is waited for on .NET (Ctrl+C cancels it, see `runTaskWith`); under Fable that
    /// is a definition error, use `runTaskWith` or `runAsyncWith`.
    /// The input (`ParseInput`) adds config values, a reader for `@file` words and config problems; the environment is
    /// `io.Env`. Never exits the process; `Command.run` is this with the process&apos;s I/O.
    /// </summary>
    public static int RunIn(this global::Flap.App app, global::Flap.RunIo io, global::Flap.ParseInput input, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.AppModule.runIn(io, input, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);

    /// <summary>
    /// Like `run`, returning a `Task` (see `runTaskIn`): Ctrl+C cancels the handler&apos;s token once, and exits with
    /// code 130 the second time. .NET only.
    /// </summary>
    public static global::System.Threading.Tasks.Task<int> RunTask(this global::Flap.App app, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.AppModule.runTask(global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);

    /// <summary>
    /// Like `runIn`, returning a `Task` so a `Task` or `Async` handler is awaited instead of blocked on. While
    /// such a handler (or `Task` middleware) runs, `io.OnInterrupt` is subscribed: the first Ctrl+C cancels
    /// `Context.Cancel`, the second calls `io.Exit 130`; a handler that ends with `OperationCanceledException`
    /// gives exit code 130.
    /// </summary>
    public static global::System.Threading.Tasks.Task<int> RunTaskIn(this global::Flap.App app, global::Flap.RunIo io, global::Flap.ParseInput input, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.AppModule.runTaskIn(io, input, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);

    /// <summary>
    /// `runTaskIn` with no config, response files or config problems (`ParseInput.defaults`).
    /// </summary>
    public static global::System.Threading.Tasks.Task<int> RunTaskWith(this global::Flap.App app, global::Flap.RunIo io, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.AppModule.runTaskWith(io, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);

    /// <summary>
    /// `runIn` with no config, response files or config problems (`ParseInput.defaults`).
    /// </summary>
    public static int RunWith(this global::Flap.App app, global::Flap.RunIo io, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.AppModule.runWith(io, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);

    /// <summary>
    /// Choose the colours of help, usage and error output: a `Flap.Console.Theme` such as `Theme.winter` or
    /// your own. Subcommands show their help in it too. The default is `Theme.defaultTheme`, the 16 standard
    /// colours. The theme is converted to what the terminal can show (see `Theme.downgrade`), and nothing is
    /// coloured when colour is off (see `colour`). With `ColourChoice.Always` the level the environment
    /// advertises is used, or 16 colours when it advertises none.
    /// </summary>
    public static global::Flap.App Theme(this global::Flap.App app, global::Flap.Console.Theme t) =>
        global::Flap.AppModule.theme(t, app);

    /// <summary>
    /// Let the end user choose the theme with the option whose id is `id`, for example `--theme winter`
    /// (the author defines the option, with `Arg.possibleValues Theme.names` to list the themes; see `Theme.names`,
    /// case-insensitive). It wins over `themeFromEnv` and `theme`, and it applies to help and errors too: the command
    /// line is searched for the option&apos;s names before it is parsed (up to a `--`; the last use wins, and a name that
    /// is not a theme is ignored). `Context.Theme` and `Context.Look` follow it. `App.check` reports an id that is
    /// not an option of the app.
    /// </summary>
    public static global::Flap.App ThemeFlag(this global::Flap.App app, string id) =>
        global::Flap.AppModule.themeFlag(id, app);

    /// <summary>
    /// Let the end user choose the theme by name in the environment variable `name`, for example
    /// `MYAPP_THEME=winter` (see `Theme.names`; case-insensitive). A name that is not a theme is ignored. The
    /// variable wins over `theme`.
    /// </summary>
    public static global::Flap.App ThemeFromEnv(this global::Flap.App app, string name) =>
        global::Flap.AppModule.themeFromEnv(name, app);

    /// <summary>
    /// `tryParseIn` ignoring environment variables.
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Matches, global::Flap.ParseError> TryParse(this global::Flap.App app, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.AppModule.tryParse(global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Matches, global::Flap.ParseError, global::Flap.Matches, global::Flap.ParseError>(result, v2 => v2, v3 => v3);
    }

    /// <summary>
    /// `tryParseAllIn` ignoring environment variables.
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Matches, global::System.Collections.Generic.IReadOnlyList<global::Flap.ParseError>> TryParseAll(this global::Flap.App app, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.AppModule.tryParseAll(global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Matches, global::Microsoft.FSharp.Collections.FSharpList<global::Flap.ParseError>, global::Flap.Matches, global::System.Collections.Generic.IReadOnlyList<global::Flap.ParseError>>(result, v2 => v2, v3 => global::Flap.CSharp.Fs.ListTo<global::Flap.ParseError, global::Flap.ParseError>(v3, v4 => v4));
    }

    /// <summary>
    /// Like `tryParseIn`, but reports every problem it can find instead of the first: each unknown or invalid
    /// word, and every failed check (missing required args, conflicts, a missing subcommand, ...) of the command
    /// and the subcommands it reached, in the order found. A word that fails is skipped (with the value of an
    /// option whose value was invalid), so one mistake does not cascade into others. Help, version and
    /// completion requests still stop at once and come back as the only error. Validators added with
    /// `Command.validate` run only when nothing else failed. `tryParseIn` and `Command.parse` are unchanged and
    /// report the first error only, like clap; the first error of this list is the one they report, except where
    /// a later help or version request wins.
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Matches, global::System.Collections.Generic.IReadOnlyList<global::Flap.ParseError>> TryParseAllIn(this global::Flap.App app, global::Flap.ParseInput input, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.AppModule.tryParseAllIn(input, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Matches, global::Microsoft.FSharp.Collections.FSharpList<global::Flap.ParseError>, global::Flap.Matches, global::System.Collections.Generic.IReadOnlyList<global::Flap.ParseError>>(result, v2 => v2, v3 => global::Flap.CSharp.Fs.ListTo<global::Flap.ParseError, global::Flap.ParseError>(v3, v4 => v4));
    }

    /// <summary>
    /// Parse without side effects: no console, no process, no terminal. Everything outside `argv` comes from
    /// `input` (see `ParseInput`): the environment for `Arg.env`, config values (command line &gt; env &gt; config &gt;
    /// default; `Matches.valueSource` says `Config origin` for a value that came from config), a reader for
    /// `@file` words, and config files that could not be read (an error, never over help or version). With
    /// `App.configUnknownKeys Reject`, a config key that matches no arg is an error.
    /// The result is data, so it holds no colour, theme or width: draw an error with `ParseError.render*` or
    /// `App.renderErrorWith`.
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Matches, global::Flap.ParseError> TryParseIn(this global::Flap.App app, global::Flap.ParseInput input, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.AppModule.tryParseIn(input, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Matches, global::Flap.ParseError, global::Flap.Matches, global::Flap.ParseError>(result, v2 => v2, v3 => v3);
    }

    /// <summary>
    /// `tryParsePartialIn` ignoring environment variables.
    /// </summary>
    public static (global::Flap.Matches, global::System.Collections.Generic.IReadOnlyList<global::Flap.ParseError>) TryParsePartial(this global::Flap.App app, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.AppModule.tryParsePartial(global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);
        return (result.Item1, global::Flap.CSharp.Fs.ListTo<global::Flap.ParseError, global::Flap.ParseError>(result.Item2, v2 => v2));
    }

    /// <summary>
    /// Best-effort parse that keeps what it could read. Returns the `Matches` built from every word that parsed,
    /// plus the errors `tryParseAllIn` would report (in the order found; none: a normal success, and the matches
    /// are then those of `tryParse`). A word that fails is left out, with the value of an option whose value was
    /// invalid. Help, version and completion requests, and a definition error, are not partial results: they
    /// come back as the only error with empty matches. `Command.validate` validators run only when nothing else
    /// failed, as in `tryParseAll`.
    /// </summary>
    public static (global::Flap.Matches, global::System.Collections.Generic.IReadOnlyList<global::Flap.ParseError>) TryParsePartialIn(this global::Flap.App app, global::Flap.ParseInput input, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.AppModule.tryParsePartialIn(input, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);
        return (result.Item1, global::Flap.CSharp.Fs.ListTo<global::Flap.ParseError, global::Flap.ParseError>(result.Item2, v2 => v2));
    }

    /// <summary>
    /// `tryParseIn` with an environment lookup for `Arg.env` and nothing else.
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Matches, global::Flap.ParseError> TryParseWith(this global::Flap.App app, global::System.Func<string, string?> env, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.AppModule.tryParseWith(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpOption<string>>((v1) => global::Flap.CSharp.Fs.OptionFromRef<string, string>(env(v1), v2 => v2)), global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v3 => v3), app);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Matches, global::Flap.ParseError, global::Flap.Matches, global::Flap.ParseError>(result, v4 => v4, v5 => v5);
    }

    /// <summary>
    /// `tryRunIn` ignoring the environment.
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Invocation, global::Flap.ParseError> TryRun(this global::Flap.App app, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.AppModule.tryRun(global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Invocation, global::Flap.ParseError, global::Flap.Invocation, global::Flap.ParseError>(result, v2 => v2, v3 => v3);
    }

    /// <summary>
    /// Parse like `tryParseIn` and pick the handler of the deepest matched command, without running
    /// anything. Pure: test dispatch by looking at `Context.Path`, `Context.External` and the values.
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Invocation, global::Flap.ParseError> TryRunIn(this global::Flap.App app, global::Flap.ParseInput input, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.AppModule.tryRunIn(input, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), app);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Invocation, global::Flap.ParseError, global::Flap.Invocation, global::Flap.ParseError>(result, v2 => v2, v3 => v3);
    }

    /// <summary>
    /// `withCompletionCommandWith` with the defaults: named `completion`, visible, all shells.
    /// </summary>
    public static global::Flap.App WithCompletionCommand(this global::Flap.App app) =>
        global::Flap.AppModule.withCompletionCommand(app);

    /// <summary>
    /// Add a `completion &lt;shell&gt;` subcommand that prints the completion script for the chosen shell
    /// (`Completions.generate`), or how to install it with `--instructions`. Shell names are possible values
    /// with descriptions; the script uses the command&apos;s name. The text comes back from `tryParse` as
    /// `Error(DisplayOutput text)` (exit code 0) and `parse` prints it, like help and version. The tree is
    /// complete when you call this on an `App`, and the texts are worded with the app&apos;s messages (set
    /// `App.messages` before it). A second call replaces the first.
    /// </summary>
    public static global::Flap.App WithCompletionCommandWith(this global::Flap.App app, global::System.Func<global::Flap.CompletionOptions, global::Flap.CompletionOptions> f) =>
        global::Flap.AppModule.withCompletionCommandWith(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.CompletionOptions, global::Flap.CompletionOptions>((v1) => f(v1)), app);

    /// <summary>
    /// Change the look for this app or a single run, as `Flap.Testing` and the terminal&apos;s width do.
    /// </summary>
    public static global::Flap.App WithLook(this global::Flap.App app, global::System.Func<global::Flap.Look, global::Flap.Look> f) =>
        global::Flap.AppModule.withLook(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.Look, global::Flap.Look>((v1) => f(v1)), app);

    /// <summary>
    /// Change the options (what the settings below set), for example `App.withOptions (fun o -&gt; { o with ... })`.
    /// </summary>
    public static global::Flap.App WithOptions(this global::Flap.App app, global::System.Func<global::Flap.AppOptions, global::Flap.AppOptions> f) =>
        global::Flap.AppModule.withOptions(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.AppOptions, global::Flap.AppOptions>((v1) => f(v1)), app);

}
